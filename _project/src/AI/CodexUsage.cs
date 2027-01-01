using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Codex_Buddy;

internal readonly record struct QuotaWindow(int Minutes, decimal Remaining, long Reset);
internal readonly record struct UsageDrop(decimal? Primary, decimal? Secondary);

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
    private Allowance initial, previous;
    internal long? ActiveTokens => measured && total > baseline ? total - baseline : null;

    public void Begin(Allowance before)
    {
        baseline = total;
        measured = false;
        initial = previous = before;
    }

    public void Invalidate()
    {
        firstTurn = false;
        baseline = total = null;
        initial = default;
    }

    public long? Finish(out UsageDrop drop)
    {
        firstTurn = false;
        if (!measured) total = null;
        static decimal? Difference(QuotaWindow? start, QuotaWindow? end) =>
            start?.Remaining - end?.Remaining is decimal delta && delta > 0 ? delta : null;
        drop = new(Difference(initial.Primary, previous.Primary), Difference(initial.Secondary, previous.Secondary));
        return ActiveTokens;
    }

    // Reject a discontinuity even if a later update appears to resume the old window.
    // The other window may still have an uninterrupted sequence of readings.
    private void Observe(Allowance next)
    {
        static bool Continuous(QuotaWindow? a, QuotaWindow? b) =>
            a is { } old && b is { } current && old.Minutes == current.Minutes &&
            old.Reset == current.Reset && old.Remaining >= current.Remaining;
        initial = new(Continuous(previous.Primary, next.Primary) ? initial.Primary : null,
                      Continuous(previous.Secondary, next.Secondary) ? initial.Secondary : null);
        previous = next;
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
                if (next < total)
                {
                    baseline = null;
                    initial = default;
                }
                measured = true;
            }
            total = next;
        }
        else if (info.ValueKind == JsonValueKind.Object) Invalidate();

        var limits = Field(payload, "rate_limits");
        var id = Field(limits, "limit_id");
        Allowance? sample = id.ValueKind == JsonValueKind.String && id.ValueEquals("codex"u8)
            ? new Allowance(Window(limits, "primary"), Window(limits, "secondary")) : null;
        if (active) Observe(sample ?? default);
        return sample;
    }
}

// Read only the local title index, on the monitor worker, for a completed task.
// No fallback to prompt text, conversation files, paths or session identifiers.
internal static class UsageTitle
{
    private const int TailBytes = 256 * 1024;

    internal static string? Lookup(string sessionsPath, Guid? sessionId)
    {
        if (sessionId is not Guid id || id == Guid.Empty || string.IsNullOrWhiteSpace(sessionsPath)) return null;
        try
        {
            var sessions = new DirectoryInfo(sessionsPath);
            if (!sessions.Name.Equals("sessions", StringComparison.OrdinalIgnoreCase) ||
                sessions.Parent is not { } home || !sessions.Exists) return null;
            for (DirectoryInfo? dir = sessions; dir != null; dir = dir.Parent)
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            var file = new FileInfo(Path.Combine(home.FullName, "session_index.jsonl"));
            if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long length = stream.Length;
            if (length is <= 0 or > 32 * 1024 * 1024) return null;
            byte[] data = new byte[Math.Min(length, TailBytes)];
            stream.Position = length - data.Length;
            stream.ReadExactly(data);
            // A tail read may start partway through a record. Never parse its suffix.
            int start = length > data.Length ? Array.IndexOf(data, (byte)'\n') + 1 : 0;
            if (length > data.Length && start == 0) return null;
            string? title = null;
            DateTimeOffset latest = default;
            while (start < data.Length)
            {
                int end = Array.IndexOf(data, (byte)'\n', start);
                if (end < 0) end = data.Length;
                var line = data.AsMemory(start, end - start);
                start = end + 1;
                if (line.Length is 0 or > 4096) continue;
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var item = doc.RootElement;
                    if (item.ValueKind != JsonValueKind.Object ||
                        !item.TryGetProperty("id", out var key) || key.ValueKind != JsonValueKind.String ||
                        !key.TryGetGuid(out var candidate) || candidate != id ||
                        !item.TryGetProperty("thread_name", out var name) || name.ValueKind != JsonValueKind.String)
                        continue;
                    DateTimeOffset updated = default;
                    if (item.TryGetProperty("updated_at", out var date) &&
                        (date.ValueKind != JsonValueKind.String || !date.TryGetDateTimeOffset(out updated))) continue;
                    if (updated < latest || Clean(name.GetString()!) is not { } text) continue;
                    latest = updated;
                    title = text;
                }
                catch (Exception e) when (e is JsonException or InvalidOperationException) { }
            }
            return title;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private static string? Clean(string name)
    {
        var result = new StringBuilder();
        bool space = false;
        foreach (var rune in name.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format) continue;
            if (Rune.IsControl(rune) || Rune.IsWhiteSpace(rune)) { space = result.Length > 0; continue; }
            if (result.Length + rune.Utf16SequenceLength + (space ? 1 : 0) > 63)
                return result.Append('…').ToString();
            if (space) result.Append(' ');
            result.Append(rune.ToString());
            space = false;
        }
        return result.Length == 0 ? null : result.ToString();
    }
}
