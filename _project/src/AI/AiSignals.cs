using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Codex_Buddy;

internal sealed record AiSignal(string Provider, string Key, string Kind);

// The only data sent across processes are a short provider label, a provider-
// scoped digest and a lifecycle verb. The overlay never receives hook JSON.
internal sealed partial class AiSignals : IDisposable
{
    private const int MaxInput = 1024 * 1024;
    private const PipeOptions Options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly CancellationTokenSource stop = new();
    private readonly Task server;
    private int disposed;

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(value)));

    private static string Endpoint()
    {
        using var identity = WindowsIdentity.GetCurrent();
        using var process = Process.GetCurrentProcess();
        string sid = identity.User?.Value ?? throw new InvalidOperationException("Missing local account");
        return $"Codex_Buddy.Events.1.{process.SessionId}.{Hash(sid)[..24]}";
    }

    public AiSignals(Action<AiSignal> receive) : this(Endpoint(), receive) { }

    private AiSignals(string name, Action<AiSignal> receive)
    {
        var token = stop.Token;
        server = Task.Run(() => Task.WhenAll(Listen(name, receive, token), Listen(name, receive, token)));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stop.Cancel();
        _ = server.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }

    private static bool Provider(string value)
    {
        if (value.Length is < 1 or > 24 || value[0] is < 'a' or > 'z') return false;
        foreach (char c in value)
            if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')) return false;
        return true;
    }

    private static bool Kind(string value) => value is "start" or "done" or "stop" or "end";

    internal static AiSignal? Create(string provider, string kind, string? id)
    {
        if (!Provider(provider) || !Kind(kind) || string.IsNullOrWhiteSpace(id) || id.Length > 512)
            return null;
        foreach (char c in id) if (char.IsControl(c)) return null;
        return new AiSignal(provider, Hash(provider + "\0" + id), kind);
    }

    private static AiSignal? ParseHook(string provider, string kind, ReadOnlySpan<byte> json)
    {
        if (json.Length is 0 or > MaxInput || provider is not ("claude" or "gemini" or "copilot"))
            return null;
        try
        {
            if (json.StartsWith("\uFEFF"u8)) json = json[3..];
            _ = Utf8.GetCharCount(json);
            var reader = new Utf8JsonReader(json);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return null;
            string? id = null;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool session = reader.ValueTextEquals("session_id"u8) || reader.ValueTextEquals("sessionId"u8);
                bool agent = reader.ValueTextEquals("agent_id"u8) || reader.ValueTextEquals("agentId"u8) ||
                    reader.ValueTextEquals("subagent_id"u8) || reader.ValueTextEquals("subagentId"u8) ||
                    reader.ValueTextEquals("agent_transcript_path"u8) || reader.ValueTextEquals("parentSessionId"u8);
                bool sub = reader.ValueTextEquals("is_subagent"u8) || reader.ValueTextEquals("isSubagent"u8);
                bool label = reader.ValueTextEquals("hook_event_name"u8) || reader.ValueTextEquals("hookEventName"u8);
                bool recoverable = provider == "copilot" && kind == "stop" && reader.ValueTextEquals("recoverable"u8);
                if (!reader.Read()) return null;
                if (session)
                {
                    if (id != null || reader.TokenType != JsonTokenType.String || reader.ValueSpan.Length > 3072)
                        return null;
                    id = reader.GetString();
                }
                else if (agent && reader.TokenType != JsonTokenType.Null) return null;
                else if ((sub || recoverable) && reader.TokenType == JsonTokenType.True) return null;
                else if (label && reader.TokenType == JsonTokenType.String &&
                         (reader.ValueSpan.Length > 128 || reader.GetString()!.StartsWith("subagent",
                             StringComparison.OrdinalIgnoreCase))) return null;
                reader.Skip();
            }
            if (reader.TokenType != JsonTokenType.EndObject || reader.Read()) return null;
            return Create(provider, kind, id);
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // WinExe processes can have redirected handles without an attached console.
    // Read raw bytes, never the console's ANSI code page or a user's keyboard.
    [DllImport("kernel32.dll")] private static extern nint GetStdHandle(int number);
    [DllImport("kernel32.dll")] private static extern uint GetFileType(nint handle);
    [DllImport("kernel32.dll")] private static extern bool ReadFile(nint handle, [Out] byte[] buffer,
        int length, out int read, nint overlapped);
    [DllImport("kernel32.dll")] private static extern bool WriteFile(nint handle, byte[] buffer,
        int length, out int written, nint overlapped);

    private static AiSignal? ReadHook(string provider, string kind)
    {
        nint input = GetStdHandle(-10);
        if (GetFileType(input) is not (1 or 3)) return null; // disk or pipe
        using var bytes = new MemoryStream();
        var block = new byte[16384];
        while (ReadFile(input, block, block.Length, out int count, 0) && count > 0)
        {
            if (bytes.Length + count > MaxInput) return null;
            bytes.Write(block, 0, count);
            // Some hosts leave stdin open while waiting for the JSON reply.
            int end = count - 1;
            while (end >= 0 && block[end] <= 32) end--;
            if (end >= 0 && block[end] == (byte)'}')
            {
                var signal = ParseHook(provider, kind, bytes.GetBuffer().AsSpan(0, (int)bytes.Length));
                if (signal != null) return signal;
            }
        }
        return null;
    }

    public static int Run(string[] args)
    {
        bool hook = args.Length > 0 && args[0] == "--ai-hook";
        try
        {
            AiSignal? signal = null;
            if (hook && args.Length == 3)
                signal = Task.Run(() => ReadHook(args[1].ToLowerInvariant(), args[2].ToLowerInvariant()))
                    .WaitAsync(TimeSpan.FromMilliseconds(400)).GetAwaiter().GetResult();
            else if (args is ["--ai-event", var provider, var kind, var id])
                signal = Create(provider.ToLowerInvariant(), kind.ToLowerInvariant(), id);
            if (signal == null) return hook ? 0 : 2;
            bool sent = Deliver(Endpoint(), signal, Launch);
            return hook || sent ? 0 : 1;
        }
        catch (Exception) { return hook ? 0 : 1; }
        finally
        {
            if (hook)
            {
                try
                {
                    var reply = "{}\n"u8.ToArray();
                    WriteFile(GetStdHandle(-11), reply, reply.Length, out _, 0);
                }
                catch (Exception) { } // Never interfere with the host's own decision.
            }
        }
    }

    internal static bool SendBrowser(AiSignal signal)
    {
        try
        {
            return Deliver(Endpoint(), signal, Launch);
        }
        catch (Exception) { return false; }
    }

    private static byte[] Packet(AiSignal signal) =>
        Encoding.ASCII.GetBytes($"{signal.Provider}:{signal.Key}:{signal.Kind}");

    private static AiSignal? Unpack(ReadOnlySpan<byte> packet)
    {
        if (packet.Length is < 70 or > 95) return null;
        string[] fields = Encoding.ASCII.GetString(packet).Split(':');
        if (fields.Length != 3 || !Provider(fields[0]) || fields[1].Length != 64 || !Kind(fields[2]))
            return null;
        foreach (char c in fields[1])
            if (!(c is >= '0' and <= '9' or >= 'A' and <= 'F')) return null;
        return new AiSignal(fields[0], fields[1], fields[2]);
    }

    private static async Task Listen(string name, Action<AiSignal> receive, CancellationToken token)
    {
        var buffer = new byte[96];
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 2,
                    PipeTransmissionMode.Message, Options, 256, 256);
                await pipe.WaitForConnectionAsync(token).ConfigureAwait(false);
                using var io = CancellationTokenSource.CreateLinkedTokenSource(token);
                io.CancelAfter(500);
                int size = await pipe.ReadAsync(buffer, io.Token).ConfigureAwait(false);
                var signal = pipe.IsMessageComplete ? Unpack(buffer.AsSpan(0, size)) : null;
                if (signal == null || token.IsCancellationRequested) continue;
                receive(signal);
                await pipe.WriteAsync(new byte[] { 1 }, io.Token).ConfigureAwait(false);
                // Keep the pipe alive until the client has consumed the acknowledgement.
                await pipe.ReadAsync(buffer, io.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                // A broken client or transient pipe failure must not stop other sessions.
                if (!token.IsCancellationRequested) await Task.Delay(60).ConfigureAwait(false);
            }
        }
    }

    private static bool Deliver(string name, AiSignal signal, Func<bool> launch)
    {
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, Options,
            TokenImpersonationLevel.Identification);
        try { client.Connect(100); }
        catch (TimeoutException)
        {
            if (signal.Kind != "start" || !launch()) return false;
            client.Connect(1600);
        }
        // Once a write was attempted its effect may already be visible. Never replay it.
        using var timeout = new CancellationTokenSource(350);
        client.WriteAsync(Packet(signal), timeout.Token).AsTask().GetAwaiter().GetResult();
        byte[] ack = new byte[1];
        return client.ReadAsync(ack, timeout.Token).AsTask().GetAwaiter().GetResult() == 1 && ack[0] == 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, Width, Height, CharsX, CharsY, Fill, Flags;
        public short Show, ReservedSize;
        public nint ReservedData, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Child { public nint Process, Thread; public int Id, ThreadId; }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, EntryPoint="CreateProcessW", ExactSpelling=true)]
    private static extern bool CreateProcess(string application, StringBuilder command, nint processSecurity,
        nint threadSecurity, bool inheritHandles, uint flags, nint environment, string? directory,
        ref Startup startup, out Child child);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);

    private static bool Launch()=>Launch(false);
    internal static bool LaunchWatcher()=>Launch(true);
    private static bool Launch(bool watcher)
    {
        string? exe = Environment.ProcessPath;
        if (exe == null) return false;
        string program = string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet",
            StringComparison.OrdinalIgnoreCase) ? " \"" + Path.GetFullPath(Environment.GetCommandLineArgs()[0]) + "\"" : "";
        var command = new StringBuilder("\"" + exe + "\"" + program + (watcher?" --web-watch":" --external"));
        var startup = new Startup { Size = Marshal.SizeOf<Startup>() };
        // No shell or inherited hook pipes. CREATE_NO_WINDOW suppresses only a
        // console; do not use SW_HIDE on the overlay's first visible window.
        if (!CreateProcess(exe, command, 0, 0, false, 0x08000000, 0, AppContext.BaseDirectory,
            ref startup, out var child)) return false;
        CloseHandle(child.Thread);
        CloseHandle(child.Process);
        return true;
    }
}
