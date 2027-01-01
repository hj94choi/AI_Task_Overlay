using System;
using System.Text.Json;

namespace Codex_Buddy;

internal readonly record struct QuotaWindow(int Minutes, decimal Remaining, long Reset);

// A single account snapshot. Never combine windows from different events or chats.
internal readonly record struct Allowance(QuotaWindow? Primary, QuotaWindow? Secondary)
{
    public Allowance Live(long now) => new(
        Primary?.Reset > now ? Primary : null,
        Secondary?.Reset > now ? Secondary : null);
}

// One counter per root session. Repeated token_count events are snapshots, not charges.
internal sealed class CodexUsage
{
    private long? total, baseline;
    private bool measured, firstTurn = true;

    public void Begin()
    {
        baseline = total;
        measured = false;
    }

    public void Invalidate()
    {
        firstTurn = false;
        baseline = total = null;
    }

    public long? Finish()
    {
        firstTurn = false;
        if (!measured) total = null;
        return measured && total > baseline ? total - baseline : null;
    }

    private static JsonElement Field(JsonElement obj, string key) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) ? value : default;

    private static long? Number(JsonElement obj, string key)
    {
        var value = Field(obj, key);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long n) && n >= 0 ? n : null;
    }

    private static QuotaWindow? Window(JsonElement limits, string name)
    {
        var item = Field(limits, name);
        var used = Field(item, "used_percent");
        if (used.ValueKind != JsonValueKind.Number || !used.TryGetDecimal(out var percent) ||
            percent is < 0 or > 100 || Number(item, "window_minutes") is not long minutes ||
            minutes is < 1 or > 44640 || Number(item, "resets_at") is not long reset) return null;
        return new((int)minutes, 100 - percent, reset);
    }

    // Only complete, bounded token_count records reach this reader. No prompt, output,
    // account identifier or plan information is retained or forwarded.
    public Allowance? Read(ReadOnlySpan<byte> line, bool active)
    {
        var reader = new Utf8JsonReader(line);
        using var doc = JsonDocument.ParseValue(ref reader);
        var payload = Field(doc.RootElement, "payload");
        var info = Field(payload, "info");
        long? next = Number(Field(info, "total_token_usage"), "total_tokens");
        if (next.HasValue)
        {
            if (active)
            {
                // A brand-new counter can prove its own zero baseline. Never use
                // the last model request alone as the cost of a resumed task.
                if (firstTurn && !measured && total == null &&
                    next == Number(Field(info, "last_token_usage"), "total_tokens"))
                    baseline = 0;
                if (next < total) baseline = null;
                measured = true;
            }
            total = next;
        }
        else if (info.ValueKind == JsonValueKind.Object) Invalidate();

        var limits = Field(payload, "rate_limits");
        var id = Field(limits, "limit_id");
        if (id.ValueKind != JsonValueKind.String || !id.ValueEquals("codex"u8)) return null;
        return new Allowance(Window(limits, "primary"), Window(limits, "secondary"));
    }
}
