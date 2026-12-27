using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Codex_Buddy;

// Running is a gauge. Completed and Interrupted are deltas, consumed exactly once.
internal sealed record MonitorSnapshot(int Running, int Completed, int Interrupted, bool Available);

internal sealed class SessionMonitor : IDisposable
{
    private const string Pattern = "rollout-*.jsonl";
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromMinutes(60);
    private readonly string root;
    private readonly bool subscribe;
    private readonly Thread worker;
    private readonly object gate = new();
    private readonly HashSet<string> pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Tail> tails = new(StringComparer.OrdinalIgnoreCase);
    private readonly byte[] block = new byte[65536], prefix = new byte[4096];
    private volatile bool stopped, reset;
    private DateTime started;
    private int completed, interrupted;

    private sealed class Tail
    {
        internal long Offset, Length;
        internal bool? Desktop;
        internal string? Turn;
        internal DateTime LastActivity;
        internal bool Deferred;
    }

    public event Action<MonitorSnapshot>? Changed;

    public SessionMonitor(string sessionsPath, bool useNotifications=true)
    {
        root = Path.GetFullPath(sessionsPath);
        subscribe=useNotifications;
        worker = new Thread(Watch) { Name = "Codex session monitor", IsBackground = true };
    }

    public void Start()
    {
        started = DateTime.UtcNow;
        worker.Start();
    }

    public void Dispose()
    {
        lock (gate) { stopped = true; Monitor.Pulse(gate); }
        if (worker.IsAlive && Thread.CurrentThread != worker) worker.Join(1500);
    }

    private void Enqueue(object sender, FileSystemEventArgs e)
    {
        lock (gate)
        {
            if (e is RenamedEventArgs moved) pending.Add(moved.OldFullPath);
            pending.Add(e.FullPath);
            Monitor.Pulse(gate);
        }
    }

    private FileSystemWatcher Subscribe()
    {
        var watcher = new FileSystemWatcher(root, Pattern)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
        };
        watcher.Created += Enqueue;
        watcher.Changed += Enqueue;
        watcher.Deleted += Enqueue;
        watcher.Renamed += Enqueue;
        watcher.Error += (_, _) => { lock (gate) { reset = true; Monitor.Pulse(gate); } };
        try { watcher.EnableRaisingEvents = true; return watcher; }
        catch { watcher.Dispose(); throw; }
    }

    private void Watch()
    {
        FileSystemWatcher? watcher = null;
        long rescan = 0, probe = 0;
        MonitorSnapshot? last = null;
        try
        {
            while (!stopped)
            {
                bool available = Directory.Exists(root);
                if (!available || reset)
                {
                    reset = false;
                    watcher?.Dispose();
                    watcher = null;
                    rescan = 0;
                }

                var batch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                lock (gate) { batch.UnionWith(pending); pending.Clear(); }
                try
                {
                    if (available)
                    {
                        if(subscribe) watcher ??= Subscribe();
                        var recentBoundary = DateTime.UtcNow - SilenceLimit;
                        if (Environment.TickCount64 >= rescan)
                        {
                            // Reconcile missed changes, including chats resumed from old date folders.
                            var options = new EnumerationOptions { RecurseSubdirectories = true,
                                MaxRecursionDepth = 3, AttributesToSkip = FileAttributes.ReparsePoint };
                            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            foreach (var f in new DirectoryInfo(root).EnumerateFiles(Pattern, options))
                            {
                                if (stopped) return;
                                seen.Add(f.FullName);
                                // NTFS directory enumeration can return the pre-open size even
                                // after a writer has flushed. Refresh dormant chat metadata.
                                if (tails.TryGetValue(f.FullName, out var state) && state.Desktop!=false &&
                                    state.LastActivity < recentBoundary && state.Length==f.Length)
                                    f.Refresh();
                                if (state == null || !f.Exists || state.Length != f.Length)
                                    batch.Add(f.FullName);
                            }
                            foreach (var path in tails.Keys)
                                if (!seen.Contains(path)) batch.Add(path);
                            rescan = Environment.TickCount64 + 4000;
                        }
                        // Include just-finished conversations: a follow-up can reuse the same
                        // open handle and produce no directory event between two turns.
                        if(Environment.TickCount64>=probe)
                        {
                            var recent=recentBoundary;
                            foreach(var entry in tails)
                                if(entry.Value.LastActivity>=recent && entry.Value.Desktop==true)
                                    batch.Add(entry.Key);
                            probe=Environment.TickCount64+1250;
                        }

                        foreach (string path in batch)
                        {
                            if (stopped) return;
                            try { Update(path); }
                            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                            {
                                // A partial write or a temporary file lock is not a completed turn.
                                available = false;
                                rescan = 0;
                            }
                        }
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    available = false;
                    reset = true;
                }

                // A handle can stay open across hours of active work. Use JSONL activity
                // timestamps, never the filesystem's delayed last-write time. Expire
                // only the visible busy state, retaining the cursor and pending turn.
                DateTime cutoff = DateTime.UtcNow - SilenceLimit;
                int running = tails.Values.Count(t => t.Turn != null && t.LastActivity >= cutoff);
                if (!stopped && (last == null || last.Running != running || last.Available != available ||
                                 completed > 0 || interrupted > 0))
                {
                    last = new MonitorSnapshot(running, completed, interrupted, available);
                    completed = interrupted = 0;
                    Changed?.Invoke(last);
                }
                lock (gate)
                {
                    if (!stopped && pending.Count == 0)
                    {
                        long delay = Math.Clamp(Math.Min(rescan,probe)-Environment.TickCount64, 1L, 4000L);
                        Monitor.Wait(gate, !available ? 3000 : (int)delay);
                    }
                }
            }
        }
        finally { watcher?.Dispose(); }
    }

    private void Update(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            tails.Remove(path);
            return;
        }
        tails.TryGetValue(path, out var tail);
        if (tail?.Desktop == false && file.Length>=tail.Length) {tail.Length=file.Length;return;}
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess);
        long length = stream.Length;
        if (tail == null || length < tail.Length)
        {
            tail = new Tail();
            tails[path] = tail;
        }
        if (tail.Length == length) return;
        if (!tail.Desktop.HasValue)
        {
            int count = stream.ReadAtLeast(prefix, (int)Math.Min(prefix.Length, length), false);
            int end = prefix.AsSpan(0, count).IndexOf((byte)'\n');
            if (end < 0 && count < prefix.Length) { tail.Length = length; return; }
            tail.Desktop = ReadMetadata(prefix.AsSpan(0, end < 0 ? count : end), tail, true);
            if (tail.Desktop != true) { tail.Length = length; return; }
        }

        // The cursor advances only past newlines. A split JSONL record is retried on append.
        if (tail.Offset == 0 || tail.Deferred) tail.Offset = FindBaseline(stream, length, tail);
        stream.Position = tail.Offset;
        int used = 0;
        while (stream.Position < length && !stopped)
        {
            int n = stream.Read(block, 0, (int)Math.Min(block.Length, length - stream.Position));
            if (n == 0) break;
            ReadOnlySpan<byte> rest = block.AsSpan(0, n);
            while (!rest.IsEmpty)
            {
                int end = rest.IndexOf((byte)'\n');
                int take = Math.Min(end < 0 ? rest.Length : end, prefix.Length - used);
                rest[..take].CopyTo(prefix.AsSpan(used));
                used += take;
                if (end < 0) break;
                ReadMetadata(prefix.AsSpan(0, used), tail, false);
                rest = rest[(end + 1)..];
                tail.Offset = stream.Position - rest.Length;
                used = 0;
            }
        }
        tail.Length = length;
    }

    // Start with an 8 KiB tail probe. An inactive history needs no full scan. For a
    // live thread, walk back by blocks to the last pre-launch start, even when a
    // single long turn has produced many MiB of tool output. Do not replay deltas
    // in reverse. The normal forward reader consumes everything from this offset.
    private long FindBaseline(FileStream stream, long length, Tail tail)
    {
        long position = length, lineEnd = -1, completeEnd = -1;
        tail.Deferred = false;
        while (position > 0 && !stopped)
        {
            int n = (int)Math.Min(position == length ? 8192 : block.Length, position);
            position -= n;
            stream.Position = position;
            stream.ReadExactly(block.AsSpan(0, n));
            int boundary = n;
            while (boundary > 0)
            {
                int separator = block.AsSpan(0, boundary).LastIndexOf((byte)'\n');
                if (separator < 0 && position != 0) break;
                int local = separator + 1;
                long start = position + local;
                if (lineEnd > start)
                {
                    int size = (int)Math.Min(lineEnd - start, prefix.Length);
                    ReadOnlySpan<byte> line;
                    if (local + size <= n) line = block.AsSpan(local, size);
                    else
                    {
                        stream.Position = start;
                        stream.ReadExactly(prefix.AsSpan(0, size));
                        line = prefix.AsSpan(0, size);
                    }
                    bool begin = ReadMetadata(line, tail, false, locate: true);
                    if (tail.LastActivity != default && tail.LastActivity < DateTime.UtcNow - SilenceLimit)
                    {
                        tail.Deferred = true;
                        return completeEnd;
                    }
                    if (begin) return start;
                }
                lineEnd = start - 1;
                if (completeEnd < 0) completeEnd = start;
                boundary = separator;
            }
        }
        return 0;
    }

    // Only inspect the envelope and immediate payload fields. Nested tool output and
    // quoted event examples are never interpreted as real events or written anywhere.
    private bool ReadMetadata(ReadOnlySpan<byte> line, Tail tail, bool header, bool locate = false)
    {
        string? envelope = null, type = null, turn = null, originator = null, source = null;
        DateTime timestamp = default;
        bool child = false, failed = false, payload = false;
        try
        {
            var reader = new Utf8JsonReader(line, isFinalBlock: line.Length < prefix.Length, state: default);
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject && reader.CurrentDepth == 1)
                    payload = false;
                if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth > 2) continue;
                int depth = reader.CurrentDepth;
                var key = reader.ValueSpan;
                if (!reader.Read()) break;
                if (depth == 1)
                {
                    if (key.SequenceEqual("type"u8)) envelope = reader.GetString();
                    if (key.SequenceEqual("timestamp"u8) && reader.TokenType == JsonTokenType.String &&
                        reader.TryGetDateTimeOffset(out var time))
                    {
                        timestamp = time.UtcDateTime;
                        if (!header && timestamp > tail.LastActivity) tail.LastActivity = timestamp;
                    }
                    if (key.SequenceEqual("payload"u8)) payload = reader.TokenType == JsonTokenType.StartObject;
                    if (envelope != null && envelope != (header ? "session_meta" : "event_msg")) return false;
                }
                else if (depth == 2 && payload)
                {
                    if (header)
                    {
                        if (key.SequenceEqual("originator"u8)) originator = reader.GetString();
                        if (key.SequenceEqual("source"u8) && reader.TokenType == JsonTokenType.String)
                            source = reader.GetString();
                        if (key.SequenceEqual("thread_source"u8) && reader.TokenType == JsonTokenType.String)
                            child |= reader.GetString() is "subagent" or "guardian_review";
                    }
                    else
                    {
                        if (key.SequenceEqual("type"u8)) type = reader.GetString();
                        if (key.SequenceEqual("turn_id"u8)) turn = reader.GetString();
                        if (key.SequenceEqual("error"u8)) failed |= reader.TokenType != JsonTokenType.Null;
                        if (key.SequenceEqual("status"u8) && reader.TokenType == JsonTokenType.String)
                            failed |= reader.GetString() is "failed" or "cancelled" or "canceled" or "interrupted";
                    }
                }
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return false; }

        if (header) return envelope == "session_meta" && originator == "Codex Desktop" &&
                           source == "vscode" && !child;
        if (envelope != "event_msg") return false;
        if (locate) return timestamp < started && type is "task_started" or "turn_started";
        if (type is "task_started" or "turn_started")
            tail.Turn = turn ?? "";
        else if (tail.Turn != null && (turn == null || tail.Turn == "" || turn == tail.Turn) &&
                 type is "task_complete" or "turn_complete" or "turn_aborted" or "turn_failed" or
                         "task_failed" or "turn_cancelled" or "error")
        {
            tail.Turn = null;
            if (timestamp >= started)
            {
                if (!failed && type is "task_complete" or "turn_complete") completed++;
                else interrupted++;
            }
        }
        return true;
    }
}
