using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Codex_Buddy;

// Titles belong only to the local, transient hover label.
internal sealed record UsageNotice(UsageDrop Drop, string? Title, bool Estimated)
{
    public override string ToString() => nameof(UsageNotice);
}

// Running is a gauge. Completed and Interrupted are deltas, consumed exactly once.
internal sealed record MonitorSnapshot(int Running, int Completed, int Interrupted, bool Available,
    Allowance Allowance = default, long? TaskTokens = null, UsageDrop Drop = default)
{
    internal UsageNotice[] Notices { get; init; } = [];
    // --observe is a status diagnostic, not a usage export.
    public override string ToString() => $"MonitorSnapshot {{ Running = {Running}, Completed = {Completed}, Interrupted = {Interrupted}, Available = {Available} }}";
}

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
    private DateTime sampledAt;
    private Allowance allowance;
    private long? taskTokens;
    private Tail? sampledRoot, measuring;
    private DateTime measuringSince;
    private UsageDrop taskDrop;
    private Guid? completedSession;
    private readonly SharedAllowance shared = new();

    private sealed class Tail
    {
        internal Guid? Session;
        internal long Offset, Length;
        internal bool? Desktop;
        internal string? Turn;
        internal DateTime LastActivity;
        internal bool Deferred;
        internal readonly CodexUsage Usage = new();
    }

    private enum Change { Start, Reading, Finish }

    // Files can be scanned in either order. Replay only bounded metadata for the
    // current scan, and keep the overlap estimate out of the exact balance field.
    private sealed class SharedAllowance
    {
        private readonly List<(Tail Tail, DateTime At, Change Kind, Allowance Balance, long? Tokens, UsageDrop Direct)> batch = [];
        private readonly Dictionary<Tail, long?> active = [];
        private DateTime sampled, lastEvent;
        private Allowance initial, previous;
        private decimal paidPrimary, paidSecondary;
        private bool overlap, invalid;
        public bool Overlapped { get; private set; }

        public void Seed(DateTime at, Allowance balance) => (sampled, previous) = (at, balance);
        public void Invalidate() => invalid = true;

        public void Add(Tail tail, DateTime at, Change kind, Allowance balance = default,
            long? tokens = null, UsageDrop direct = default)
        {
            if (batch.Count >= 4096 || at > DateTime.UtcNow || (kind == Change.Start && tail.Turn == ""))
                invalid = true;
            if (!invalid) batch.Add((tail, at, kind, balance, tokens, direct));
        }

        private static QuotaWindow? Keep(QuotaWindow? start, QuotaWindow? before, QuotaWindow? after) =>
            before is { } a && after is { } b && a.Minutes == b.Minutes && a.Reset == b.Reset &&
            a.Remaining >= b.Remaining ? start : null;

        public UsageNotice[] Flush(string root, bool available, int running, Allowance live)
        {
            Overlapped = overlap;
            if (batch.Count == 0 && !invalid && available && active.Count == running) return [];
            var notices = new List<UsageNotice>();
            invalid |= !available;
            foreach (var item in batch.OrderBy(e => e.At))
            {
                if (invalid || item.At < lastEvent) { invalid = true; break; }
                lastEvent = item.At;
                var tail = item.Tail;
                if (item.Kind == Change.Start)
                {
                    if (active.Count == 0)
                    {
                        initial = item.At - sampled <= SilenceLimit ? previous : default;
                        paidPrimary = paidSecondary = 0;
                    }
                    else Overlapped = overlap = true;
                    if (!active.TryAdd(tail, null)) invalid = true;
                }
                else if (item.Kind == Change.Reading)
                {
                    if (active.Count > 0)
                    {
                        if (!active.ContainsKey(tail)) initial = default;
                        else active[tail] = item.Tokens;
                        initial = new(Keep(initial.Primary, previous.Primary, item.Balance.Primary),
                                      Keep(initial.Secondary, previous.Secondary, item.Balance.Secondary));
                    }
                    sampled = item.At;
                    previous = item.Balance;
                }
                else
                {
                    if (!active.ContainsKey(tail)) { invalid = true; break; }
                    active[tail] = item.Tokens;
                    // Freeze each share at the finish event. Later readings in the
                    // same scan must not change an already completed task's weight.
                    Settle(tail,item.Direct);
                    active.Remove(tail);
                    if (active.Count == 0) overlap = false;
                }
            }
            batch.Clear();
            if (invalid || active.Count != running)
            {
                active.Clear();
                previous = default;
                lastEvent = sampled = default;
                overlap = invalid = false;
                return [];
            }
            return notices.ToArray();

            // A finished task gets its share once. Keep the undistributed balance
            // for the still-running sessions, including their earlier token counts.
            void Settle(Tail member,UsageDrop direct)
            {
                static bool Same(QuotaWindow? a,QuotaWindow? b) =>
                    a is { } first && b is { } second && first.Reset==second.Reset && first.Minutes==second.Minutes;
                if(!overlap)
                {
                    var measured=new UsageDrop(Same(previous.Primary,live.Primary) ? direct.Primary : null,
                                               Same(previous.Secondary,live.Secondary) ? direct.Secondary : null);
                    if(measured!=default)notices.Add(new(measured,UsageTitle.Lookup(root,member.Session),false));
                    return;
                }
                if (active.Values.Any(n => n is not > 0) || lastEvent - sampled > SilenceLimit)
                    initial = previous = default;
                if (initial != default)
                {
                    decimal total = active.Values.Sum(n => (decimal)n.GetValueOrDefault());
                    decimal? Unpaid(QuotaWindow? start, QuotaWindow? end, QuotaWindow? current, decimal paid) =>
                        Same(end,current) &&
                        start?.Remaining - end?.Remaining - paid is decimal left && left > 0 ? left : null;
                    decimal? primary = Unpaid(initial.Primary, previous.Primary, live.Primary, paidPrimary);
                    decimal? secondary = Unpaid(initial.Secondary, previous.Secondary, live.Secondary, paidSecondary);
                    decimal tokens = active[member].GetValueOrDefault();
                    var drop = new UsageDrop(primary * tokens / total, secondary * tokens / total);
                    if (drop == default) return;
                    notices.Add(new(drop, UsageTitle.Lookup(root, member.Session), true));
                    paidPrimary += drop.Primary ?? 0;
                    paidSecondary += drop.Secondary ?? 0;
                }
            }
        }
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
                var live = available && sampledAt >= cutoff
                    ? allowance.Live(DateTimeOffset.UtcNow.ToUnixTimeSeconds()) : default;
                if (!available) measuring = sampledRoot = null;
                var notices = shared.Flush(root, available && interrupted == 0, running, live);
                if (last == null && running == 0 && sampledRoot != null && sampledAt < started)
                    shared.Seed(sampledAt, live);
                if (!stopped && (last == null || last.Running != running || last.Available != available ||
                                 live != last.Allowance || completed > 0 || interrupted > 0))
                {
                    bool single = completed == 1 && interrupted == 0;
                    var exact = single && running == 0 && !shared.Overlapped
                        ? new UsageDrop(live.Primary.HasValue ? taskDrop.Primary : null,
                                        live.Secondary.HasValue ? taskDrop.Secondary : null) : default;
                    if (exact != default && notices.Length==0)
                        notices = [new(exact, UsageTitle.Lookup(root, completedSession), false)];
                    // Keep titles out of the cached snapshot between notifications.
                    last = new MonitorSnapshot(running, completed, interrupted, available, live,
                        single ? taskTokens : null, exact);
                    completed = interrupted = 0;
                    completedSession = null;
                    taskTokens = null;
                    taskDrop = default;
                    Changed?.Invoke(notices.Length == 0 ? last : last with { Notices = notices });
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
        if (tail.Offset == 0 || tail.Deferred)
        {
            tail.Offset = FindBaseline(stream, length, tail);
            if (!tail.Deferred && tail.Offset > 0) SeedCounter(stream, tail);
        }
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

    // On a mid-turn launch, recover the previous total from at most one extra
    // block. A long previous response may hide it. In that case omit the debit.
    private void SeedCounter(FileStream stream, Tail tail)
    {
        int count = (int)Math.Min(block.Length, tail.Offset);
        if (tail.Offset > count) tail.Usage.Invalidate();
        stream.Position = tail.Offset - count;
        stream.ReadExactly(block.AsSpan(0, count));
        var before = block.AsSpan(0, count - 1);
        while (!before.IsEmpty)
        {
            int start = before.LastIndexOf((byte)'\n') + 1;
            if (start == 0 && tail.Offset > count) break;
            var line = before[start..];
            if (line.IndexOf("\"event_msg\""u8) >= 0 &&
                ReadMetadata(line[..Math.Min(line.Length,prefix.Length)], tail, false, seed: true)) break;
            if (start == 0) break;
            before = before[..(start - 1)];
        }
    }

    // Only inspect the envelope, immediate payload fields and usage counters. Nested tool output and
    // quoted event examples are never interpreted as real events or written anywhere.
    private bool ReadMetadata(ReadOnlySpan<byte> line, Tail tail, bool header, bool locate = false, bool seed = false)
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
                        if (!header && !seed && timestamp > tail.LastActivity) tail.LastActivity = timestamp;
                    }
                    if (key.SequenceEqual("payload"u8)) payload = reader.TokenType == JsonTokenType.StartObject;
                    if (envelope != null && envelope != (header ? "session_meta" : "event_msg")) return false;
                }
                else if (depth == 2 && payload)
                {
                    if (header)
                    {
                        if (key.SequenceEqual("id"u8) && reader.TokenType == JsonTokenType.String &&
                            reader.TryGetGuid(out var session)) tail.Session = session;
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
        if (type == "token_count")
        {
            if (!seed && turn != null && turn != tail.Turn) return false;
            if (line.Length >= prefix.Length || timestamp == default || timestamp > DateTime.UtcNow)
            {
                if (!seed) shared.Invalidate();
                tail.Usage.Invalidate();
                if (sampledRoot == tail) sampledRoot = null;
                return true;
            }
            var sample = tail.Usage.Read(line, !seed && tail.Turn != null);
            if (!seed && timestamp >= started)
                shared.Add(tail, timestamp, Change.Reading, sample ?? default, tail.Usage.ActiveTokens);
            if (measuring != tail || timestamp < measuringSince || timestamp < sampledAt) measuring = null;
            if (sample.HasValue && timestamp >= sampledAt)
            {
                sampledAt = timestamp;
                allowance = sample.Value;
                sampledRoot = tail;
                taskDrop = default;
            }
            else if (sampledRoot == tail) sampledRoot = null;
            return true;
        }
        if (seed)
        {
            if (type is not ("task_started" or "turn_started")) return false;
            tail.Usage.Invalidate();
            return true;
        }
        if (type is "task_started" or "turn_started")
        {
            if (tail.Turn != null && tail.Turn == turn) return true;
            if (tail.Turn != null) tail.Usage.Invalidate();
            // Quota is shared. Never borrow another chat's baseline or attribute a
            // change across concurrent root turns. Consume the baseline only once.
            bool eligible = sampledRoot == tail && !string.IsNullOrEmpty(turn) &&
                timestamp >= started && timestamp <= DateTime.UtcNow && timestamp >= sampledAt &&
                timestamp - sampledAt <= SilenceLimit &&
                !tails.Values.Any(t => t.Turn != null && t.LastActivity >= timestamp - SilenceLimit);
            measuring = eligible ? tail : null;
            measuringSince = timestamp;
            sampledRoot = null;
            taskDrop = default;
            tail.Turn = turn ?? "";
            tail.Usage.Begin(eligible ? allowance : default);
            if (timestamp >= started)
                shared.Add(tail, timestamp, Change.Start);
        }
        else if (tail.Turn != null && (turn == null || tail.Turn == "" || turn == tail.Turn) &&
                 type is "task_complete" or "turn_complete" or "turn_aborted" or "turn_failed" or
                         "task_failed" or "turn_cancelled" or "error")
        {
            bool matched = turn == tail.Turn;
            tail.Turn = null;
            var tokens = tail.Usage.Finish(out var drop);
            if (timestamp >= started)
            {
                if (!failed && type is "task_complete" or "turn_complete")
                {
                    completed++;
                    completedSession = tail.Session;
                    taskTokens = tokens;
                    taskDrop = matched && measuring == tail && sampledRoot == tail &&
                        timestamp >= sampledAt && timestamp <= DateTime.UtcNow && timestamp - sampledAt <= SilenceLimit
                        ? drop : default;
                    if (matched) shared.Add(tail, timestamp, Change.Finish, tokens: tokens, direct: taskDrop);
                    else shared.Invalidate();
                }
                else
                {
                    sampledRoot = null;
                    interrupted++;
                }
            }
            if (measuring == tail) measuring = null;
        }
        return true;
    }
}
