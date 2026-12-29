using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Codex_Buddy;

// One Chromium connectNative port carries lifecycle events for multiple tabs.
// Do not use a console code page, log the input or write text to this stdout.
internal static class BrowserHost
{
    // Chromium can terminate the native process before it receives EOF. The
    // OS closes its last handle even on a crash. No tab data or timer traffic.
    private const string Prefix=@"Local\Codex_Buddy_Web_";
    internal static EventWaitHandle Track(string key)=>
        new(false,EventResetMode.ManualReset,Prefix+key);
    internal static bool Alive(string key)
    {
        try
        {
            if(!EventWaitHandle.TryOpenExisting(Prefix+key,out var marker))return false;
            marker.Dispose();
            return true;
        }
        catch(UnauthorizedAccessException){return false;}
    }
    private const int MaxFrame = 1024;
    [DllImport("kernel32.dll")] private static extern nint GetStdHandle(int number);
    [DllImport("kernel32.dll")] private static extern uint GetFileType(nint handle);

    internal static bool Accepts(string[] args)
    {
        const string parent = "--parent-window=";
        if (args.Length is < 1 or > 2 || args[0] != BrowserLink.Origin) return false;
        return args.Length == 1 || (args[1].StartsWith(parent, StringComparison.Ordinal) &&
            ulong.TryParse(args[1].AsSpan(parent.Length), NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    private static bool ExtensionActive()=>BrowserLink.IsEnabled() && (!SimpleWeb.Enabled || BrowserLink.Pending);
    public static int Run(string[] args)
    {
        if (!Accepts(args)) return 2;
        try
        {
            if (!ExtensionActive()) return 0;
            nint input = GetStdHandle(-10), output = GetStdHandle(-11);
            if (GetFileType(input) != 3 || GetFileType(output) != 3) return 1; // FILE_TYPE_PIPE
            var worker = Task.Run(() =>
            {
                using var reader = new FileStream(new SafeFileHandle(input, false), FileAccess.Read, 1, false);
                using var writer = new FileStream(new SafeFileHandle(output, false), FileAccess.Write, 1, false);
                var live=new Dictionary<string,EventWaitHandle>();
                bool Send(string provider,string kind,string id)
                {
                    var signal=AiSignals.Create(provider,kind,id);
                    if(signal==null)return false;
                    if(kind=="start")live.Add(signal.Key,Track(signal.Key));
                    bool ok=AiSignals.SendBrowser(signal);
                    if((ok!=(kind=="start")) && live.Remove(signal.Key,out var marker))marker.Dispose();
                    return ok;
                }
                try {return Exchange(reader, writer, ExtensionActive, Send, BrowserLink.Confirm);}
                finally {foreach(var marker in live.Values)marker.Dispose();}
            });
            // An idle port may be blocked indefinitely on a read. Once unregistered,
            // exit this dedicated process without waiting for a new browser message.
            while (!worker.Wait(1500))
                if (!ExtensionActive()) return 0;
            return worker.GetAwaiter().GetResult();
        }
        catch (Exception) { return 1; }
    }

    internal static int Exchange(Stream input, Stream output, Func<bool> enabled,
        Func<string,string,string,bool> send, Func<bool>? confirm=null)
    {
        var running = new HashSet<(string Provider, string Id)>();
        Span<byte> header = stackalloc byte[4];
        Span<byte> payload = stackalloc byte[MaxFrame];
        try
        {
            while (true)
            {
                int read = input.ReadAtLeast(header, 4, false);
                if (read == 0) return 0;
                if (read != 4) return 1;
                int length = BinaryPrimitives.ReadInt32LittleEndian(header);
                if (length is < 0 or > MaxFrame || input.ReadAtLeast(payload[..length], length, false) != length)
                {
                    // Resynchronizing after a bogus length would require trusting it.
                    Reply(output, false);
                    return 1;
                }
                if (!enabled())
                {
                    Reply(output, false);
                    return 0;
                }
                Reply(output, Handle(payload[..length], running, send, confirm));
            }
        }
        finally
        {
            // A normal disconnect interrupts only jobs owned by this port. An
            // explicit unlink revokes permission for any further transmissions.
            foreach (var item in running)
            {
                if (!enabled()) break;
                send(item.Provider, "stop", item.Id);
            }
        }
    }

    private static void Reply(Stream output, bool ok)
    {
        ReadOnlySpan<byte> body = ok ? "{\"ok\":true}"u8 : "{\"ok\":false}"u8;
        Span<byte> frame = stackalloc byte[4 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, body.Length);
        body.CopyTo(frame[4..]);
        output.Write(frame);
        output.Flush();
    }

    private static bool Handle(ReadOnlySpan<byte> frame, HashSet<(string,string)> running,
        Func<string,string,string,bool> send, Func<bool>? confirm)
    {
        string? kind = null, provider = null, id = null;
        try
        {
            var reader = new Utf8JsonReader(frame);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return false;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                string? field = reader.GetString();
                if (!reader.Read() || reader.TokenType != JsonTokenType.String) return false;
                switch (field)
                {
                    case "kind" when kind == null: kind = reader.GetString(); break;
                    case "provider" when provider == null: provider = reader.GetString(); break;
                    case "id" when id == null: id = reader.GetString(); break;
                    default: return false; // Unknown or duplicate fields.
                }
            }
            if (reader.TokenType != JsonTokenType.EndObject || reader.Read()) return false;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            return false;
        }

        if (kind == "ping") return provider == null && id == null && (confirm?.Invoke() ?? true);
        if (kind is not ("start" or "done" or "stop") ||
            provider is not ("chatgpt-web" or "gemini-web" or "claude-web") ||
            id is not { Length: 32 }) return false;
        foreach (char c in id) if (!(c is >= 'a' and <= 'f' or >= '0' and <= '9')) return false;

        var key = (provider, id);
        bool start = kind == "start";
        if (running.Contains(key) == start) return true; // Duplicate start or orphan terminal.
        if (start && running.Count >= 512) return false;
        if (start && confirm!=null && !confirm()) return false;
        if (!send(provider, kind, id)) return false; // Keep state retryable on delivery failure.
        if (start) running.Add(key);
        else running.Remove(key);
        return true;
    }
}
