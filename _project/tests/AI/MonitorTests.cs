using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Codex_Buddy;

internal static class MonitorTests
{
    private static string Event(string type, string id, string status = "", DateTime? at = null) =>
        JsonSerializer.Serialize(new
        {
            timestamp = at ?? DateTime.UtcNow, ordinal = 1, type = "event_msg",
            payload = new { type, turn_attribution = new { turn_id = "nested" }, turn_id = id, status }
        }) + "\n";

    private static string Header(bool child = false, Guid? id = null) =>
        JsonSerializer.Serialize(new
        {
            timestamp = DateTime.UtcNow, type = "session_meta",
            payload = new
            {
                id = id ?? Guid.NewGuid(), originator = "Codex Desktop",
                source = child ? (object)new { subagent = "review" } : "vscode",
                thread_source = child ? "guardian_review" : "user",
                base_instructions = new string('x', 5000)
            }
        }) + "\n";

    public static void Run()
    {
        CheckUsageTitle();
        CheckUsage();
        CheckOpenWriterWithoutEvents();
        var folder = Directory.CreateTempSubdirectory("Codex_Buddy_");
        try
        {
            string day = folder.CreateSubdirectory(Path.Combine("2025", "02", "18")).FullName;
            string first = Path.Combine(day, "rollout-first.jsonl");
            string second = Path.Combine(day, "rollout-second.jsonl");
            string stale = Path.Combine(day, "rollout-stale.jsonl");
            string child = Path.Combine(day, "rollout-child.jsonl");
            DateTime past = DateTime.UtcNow.AddDays(-2);
            File.WriteAllText(first, Header() + Event("task_started", "one"));
            File.SetLastWriteTimeUtc(first, past);
            File.WriteAllText(second, Header() + Event("task_started", "old", at: past) +
                Event("task_complete", "old", at: past));
            File.WriteAllText(child, Header(true) + Event("task_started", "child"));
            File.WriteAllText(stale, Header() + Event("task_started", "stale", at: past));
            // A turn can begin outside a fixed-size tail and still be active.
            string large = Path.Combine(day, "rollout-large.jsonl");
            using var writer = new FileStream(large, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
            void Append(string text)
            {
                writer.Write(Encoding.UTF8.GetBytes(text));
                writer.Flush();
            }
            Append(Header() + Event("task_started", "long", at: past));
            byte[] padding = Encoding.UTF8.GetBytes("{\"type\":\"response_item\",\"padding\":\"" +
                new string('z', 65536) + "\"}\n");
            for (int i = 0; i < 260; i++)
                writer.Write(padding);
            Append(Event("token_count", "long"));

            using var events = new BlockingCollection<MonitorSnapshot>();
            using var monitor = new SessionMonitor(folder.FullName);
            monitor.Changed += events.Add;
            void Expect(int running, int complete, int interrupted, string check)
            {
                var wanted = new MonitorSnapshot(running, complete, interrupted, true);
                if (!events.TryTake(out var observed, 6000) || observed != wanted)
                    throw new InvalidOperationException($"{check}: expected {wanted}, observed {observed}");
            }

            monitor.Start();
            Expect(2, 0, 0, "fresh activity with old mtime, >16 MiB active turn, stale and child filters");
            Append(Event("task_complete", "long"));
            Expect(1, 1, 0, "completion while writer stays open");
            Append(Event("task_started", "next"));
            Expect(2, 0, 0, "next turn while writer stays open");
            Append(Event("turn_aborted", "next"));
            Expect(1, 0, 1, "abort while writer stays open");
            File.AppendAllText(child, Event("task_complete", "child"));
            File.AppendAllText(first, Event("task_complete", "different") +
                "{\"type\":\"event_msg\",\"payload\":{\"type\":\"item_completed\",\"item\":{\"type\":\"task_complete\"}}}\n" +
                "{\"type\":\"response_item\",\"payload\":{\"type\":\"task_complete\"}}\n");
            File.AppendAllText(second, Event("task_started", "two"));
            Expect(2, 0, 0, "two parallel root chats and nested events");
            string finish = Event("task_complete", "one");
            File.AppendAllText(first, finish[..^1]);
            if (events.TryTake(out _, 120)) throw new InvalidOperationException("Incomplete event was emitted");
            File.AppendAllText(first, "\n" + finish);
            Expect(1, 1, 0, "one completion, one running, no duplicate");
            File.AppendAllText(second, Event("turn_aborted", "two"));
            Expect(0, 0, 1, "abort is not success");

            string third = Path.Combine(day, "rollout-new.jsonl");
            File.WriteAllText(third, Header() + Event("task_started", "three"));
            Expect(1, 0, 0, "new chat after launch");
            File.AppendAllText(third, Event("task_complete", "three", "failed"));
            Expect(0, 0, 1, "failure is not success");
            File.AppendAllText(stale, Event("task_started", "resumed"));
            Expect(1, 0, 0, "resumed old file");
            string longFinish = JsonSerializer.Serialize(new
            {
                timestamp = DateTime.UtcNow, type = "event_msg",
                payload = new { type = "task_complete", turn_id = "resumed", last_agent_message = new string('y', 70000) }
            });
            File.AppendAllText(stale, longFinish + "\n", new UTF8Encoding(false));
            Expect(0, 1, 0, "large completion across I/O buffers");
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckUsageTitle()
    {
        var home = Directory.CreateTempSubdirectory("Codex_Buddy_Title_");
        try
        {
            string sessions = home.CreateSubdirectory("sessions").FullName;
            string index = Path.Combine(home.FullName, "session_index.jsonl");
            var id = Guid.NewGuid();
            string Entry(Guid key, string title, int hour) => JsonSerializer.Serialize(new
            {
                id = key, thread_name = title, updated_at = new DateTime(2026, 1, 1, hour, 0, 0, DateTimeKind.Utc)
            }) + "\n";
            if (UsageTitle.Lookup(sessions, id) != null) throw new InvalidOperationException("Missing title index");
            File.WriteAllText(index, new string('x', 270000) + "\n" +
                Entry(id, "  새\t제목\u202e\n작업  ", 4) + Entry(id, "Older", 2) +
                Entry(Guid.NewGuid(), "Unrelated", 6) + Entry(id, "\u2066 \r\n", 7) +
                Entry(id, new string('x', 5000), 8) + "{\"id\":");
            if (UsageTitle.Lookup(sessions, id) != "새 제목 작업" ||
                UsageTitle.Lookup(sessions, null) != null || UsageTitle.Lookup(sessions, Guid.NewGuid()) != null ||
                UsageTitle.Lookup(home.CreateSubdirectory("other").FullName, id) != null)
                throw new InvalidOperationException("Title identity, freshness or sanitization");
            File.WriteAllText(index, Entry(id, new string('x', 62) + "🌐", 9));
            if (UsageTitle.Lookup(sessions, id) != new string('x', 62) + "…")
                throw new InvalidOperationException("Title length must respect Unicode boundaries");
        }
        finally { home.Delete(recursive: true); }
    }

    private static void CheckUsage()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string Count(long total, long last, bool expired = false, bool nested = false, bool invalid = false,
                     decimal primary = 23.5m, decimal secondary = 38, int minutes = 300, int resetShift = 0,
                     string? turn = null, DateTime? at = null)
        {
            var usage = new
            {
                type = "token_count",
                info = new { total_token_usage = new { total_tokens = total },
                             last_token_usage = new { total_tokens = last } },
                rate_limits = new
                {
                    limit_id = "codex",
                    primary = new { used_percent = invalid ? 101 : primary, window_minutes = minutes, resets_at = now + (expired ? -60 : 3600 + resetShift) },
                    secondary = new { used_percent = invalid ? -1 : secondary, window_minutes = 10080, resets_at = now + (expired ? -60 : 86400) }
                }
            };
            object payload = nested ? new { type = "item_completed", item = usage } : usage;
            if (turn != null) payload = new { usage.type, turn_id = turn, usage.info, usage.rate_limits };
            return JsonSerializer.Serialize(new { timestamp = at ?? DateTime.UtcNow, type = "event_msg", payload }) + "\n";
        }

        CheckParallelUsage((total,last,used,shift) => Count(total,last,primary:used,resetShift:shift));
        var folder = Directory.CreateTempSubdirectory("Buddy_Usage_");
        try
        {
            string root = Path.Combine(folder.FullName, "rollout-main.jsonl");
            string other = Path.Combine(folder.FullName, "rollout-other.jsonl");
            string resumed = Path.Combine(folder.FullName, "rollout-resumed.jsonl");
            string gap = Path.Combine(folder.FullName, "rollout-gap.jsonl");
            File.WriteAllText(gap, Header() + Event("task_started","old") + Count(100,100,expired:true) +
                Event("task_complete","old",new string('x',70000)) + Event("task_started","live") +
                Count(100,100,expired:true) + Count(140,40,expired:true));
            File.WriteAllText(resumed, Header() + Event("task_started", "previous") + Count(400, 400, expired: true) +
                Event("task_complete", "previous") + Event("task_started", "resumed") + Count(445, 45, expired: true));
            File.WriteAllText(root, Header() + Event("task_started", "first") + Count(100, 100, expired: true) +
                Count(999, 999, nested: true));
            File.WriteAllText(other, Header());
            File.WriteAllText(Path.Combine(folder.FullName, "rollout-child.jsonl"),
                Header(true) + Event("task_started", "child") + Count(999, 999));
            using var events = new BlockingCollection<MonitorSnapshot>();
            using var monitor = new SessionMonitor(folder.FullName);
            monitor.Changed += events.Add;
            MonitorSnapshot Expect(string check, int running, int completed = 0, int stopped = 0, long? tokens = null,
                                   UsageDrop drop = default)
            {
                if (!events.TryTake(out var sample, 6000) || !sample.Available || sample.Running != running ||
                    sample.Completed != completed || sample.Interrupted != stopped || sample.TaskTokens != tokens ||
                    sample.Drop != drop)
                    throw new InvalidOperationException($"Usage {check}: unexpected snapshot {sample}");
                return sample;
            }

            monitor.Start();
            if (Expect("cold start", 3).Allowance is { Primary: not null } or { Secondary: not null })
                throw new InvalidOperationException("Expired, nested or child allowance leaked");
            File.AppendAllText(gap, Event("task_complete","live"));
            Expect("replayed total after missing pre-launch baseline",2,completed:1);
            File.AppendAllText(resumed, Event("task_complete", "resumed"));
            Expect("pre-launch baseline", 1, completed: 1, tokens: 45);
            string refresh = Count(160, 60);
            File.AppendAllText(root, refresh[..^1]);
            if (events.TryTake(out _, 120)) throw new InvalidOperationException("Unterminated usage record");
            File.AppendAllText(root, "\n");
            if (Expect("live refresh", 1).Allowance is not
                { Primary: { Minutes: 300, Remaining: 76.5m }, Secondary: { Minutes: 10080, Remaining: 62m } })
                throw new InvalidOperationException("Incorrect remaining quota");
            File.AppendAllText(root, refresh + Event("task_complete", "first"));
            Expect("duplicate counter", 0, completed: 1, tokens: 160);

            string start = Event("task_started", "measured") + Count(170, 10, primary: 24);
            string final = Count(180, 10, primary: 25, secondary: 38.5m);
            File.AppendAllText(root, start + final + final + Event("task_complete", "measured"));
            Expect("same-window percentage points once", 0, completed: 1, tokens: 20, drop: new(1.5m, 0.5m));
            File.AppendAllText(root, Event("task_started", "next"));
            Expect("no replay", 1);
            File.AppendAllText(other, Event("task_started", "unknown") + Count(850, 25));
            Expect("parallel chat", 2);
            File.AppendAllText(other, Event("task_complete", "unknown"));
            Expect("missing baseline", 1, completed: 1);
            File.AppendAllText(root, Count(240, 60, primary: 26, secondary: 39) +
                Count(260, 20, primary: 27, secondary: 40) + Event("task_complete", "next"));
            Expect("overlap hides shared drop but retains per-chat tokens", 0, completed: 1, tokens: 80);

            File.AppendAllText(root, Event("task_started", "cancel"));
            Expect("cancel start", 1);
            File.AppendAllText(root, Count(280, 20, primary: 28, secondary: 41) + Event("turn_aborted", "cancel"));
            Expect("aborted", 0, stopped: 1);
            File.AppendAllText(root, Event("task_started", "reset"));
            Expect("reset start", 1);
            File.AppendAllText(root, Count(4, 4) + Event("task_complete", "reset"));
            Expect("counter rollback", 0, completed: 1);
            File.AppendAllText(root, Count(4, 4, invalid:true));
            if (Expect("invalid percentages", 0).Allowance != default)
                throw new InvalidOperationException("Out-of-range quota shown");

            // An unreadable final count makes both the debit and the next baseline unknown.
            string oversized=Count(60, 40, expired:true).TrimEnd() + new string(' ',5000) + "\n";
            File.AppendAllText(root, Event("task_started","partial") + Count(20,16,expired:true) +
                oversized + Event("task_complete","partial"));
            Expect("oversized final reading",0,completed:1);
            File.AppendAllText(root, Event("task_started","replay") + Count(60,60,expired:true) +
                Count(80,20,expired:true) + Event("task_complete","replay"));
            Expect("unknown counter cannot imply zero",0,completed:1);
            File.AppendAllText(root, Event("task_started","recover") + Count(95,15,expired:true) +
                Event("task_complete","recover"));
            Expect("new known baseline",0,completed:1,tokens:15);
            File.AppendAllText(root, Count(95,15));
            Expect("fresh quota", 0);
            void Complete(string name, Func<string> readings, long? tokens, UsageDrop drop = default)
            {
                File.AppendAllText(root, Event("task_started", name) + readings() + Event("task_complete", name));
                Expect(name, 0, completed: 1, tokens: tokens, drop: drop);
            }
            Complete("unchanged", () => Count(100, 5), 5);
            Complete("new reset", () => Count(105, 5, primary: 26, secondary: 39, resetShift: 120), 5, new(null, 1));
            Complete("duration changed", () => Count(110, 5, primary: 27, secondary: 39, minutes: 60, resetShift: 120), 5);
            Complete("temporary rollback", () => Count(112, 2, primary: 25, secondary: 39, minutes: 60, resetShift: 120) +
                Count(115, 3, primary: 30, secondary: 40, minutes: 60, resetShift: 120), 5, new(null, 1));
            Complete("counter rollback", () => Count(1, 1, primary: 31, secondary: 41, minutes: 60, resetShift: 120), null);
            Complete("missing sample", () => "", null);
            Complete("no carry across gap", () => Count(10, 9, primary: 32, secondary: 42, minutes: 60, resetShift: 120), null);
            File.AppendAllText(other, Count(900, 50, primary: 33, secondary: 43));
            Expect("different root", 0);
            Complete("cannot borrow another baseline", () => Count(20, 10, primary: 34, secondary: 44), 10);
            Complete("delayed quota", () => Count(30, 10, primary: 35, secondary: 45, at: DateTime.UtcNow.AddHours(-2)), 10);
            File.AppendAllText(root, Count(30, 10, primary: 35, secondary: 45));
            Expect("recover fresh quota", 0);
            Complete("other turn", () => Count(40, 10, primary: 36, secondary: 46, turn: "unrelated"), null);
            Console.WriteLine("PASS local Codex quota, same-window percentage changes, token deltas and ambiguity guards");
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckParallelUsage(Func<long,long,decimal,int,string> reading)
    {
        foreach (string scenario in new[] { "staggered", "batch", "later-reading", "reset" })
        {
            var home = Directory.CreateTempSubdirectory("Buddy_Overlap_");
            try
            {
                string sessions = home.CreateSubdirectory("sessions").FullName;
                string index = Path.Combine(home.FullName, "session_index.jsonl");
                string Chat(string name, long baseline)
                {
                    var id = Guid.NewGuid();
                    string file = Path.Combine(sessions, $"rollout-{name}.jsonl");
                    File.AppendAllText(index, JsonSerializer.Serialize(new
                        { id, thread_name = name, updated_at = DateTime.UtcNow }) + "\n");
                    File.WriteAllText(file, Header(id:id) + reading(baseline,baseline,0,0));
                    return file;
                }
                string a = Chat("Layout",100), b = Chat("Compile",200);
                bool batch = scenario is "batch" or "later-reading";
                using var events = new BlockingCollection<MonitorSnapshot>();
                // Poll both open tasks together for the batch case instead of racing file notifications.
                using var monitor = new SessionMonitor(sessions,useNotifications:!batch);
                monitor.Changed += events.Add;
                void Expect(int running, int completed, decimal remaining, params (string title,decimal loss)[] expected)
                {
                    if (!events.TryTake(out var sample,6000) || !sample.Available || sample.Running != running ||
                        sample.Completed != completed || sample.Interrupted != 0 || sample.Drop != default ||
                        sample.Allowance.Primary?.Remaining != remaining)
                        throw new InvalidOperationException($"Parallel usage {scenario}, expected {running} running, {completed} done: {sample}");
                    var notices = sample.Notices;
                    if (notices.Length != expected.Length || Array.Exists(expected, item =>
                        !Array.Exists(notices, n => n.Title == item.title && n.Estimated && n.Drop == new UsageDrop(item.loss,null))))
                        throw new InvalidOperationException($"Parallel usage {scenario}: incorrect per-task estimate or title");
                }

                monitor.Start();
                Expect(0,0,100);
                File.AppendAllText(a, reading(100,100,0,0) + Event("task_started","a"));
                Expect(1,0,100);
                File.AppendAllText(b, Event("task_started","b"));
                Expect(2,0,100);
                File.AppendAllText(a, reading(105,5,5,0));
                Expect(2,0,95);
                File.AppendAllText(b, reading(208,8,13,scenario == "reset" ? 120 : 0));
                Expect(2,0,87);
                File.AppendAllText(a, Event("task_complete","a"));
                if (scenario == "later-reading")
                {
                    // Same poll, but this sample happened after Layout finished.
                    // The new 30% total must never revise the first 5% estimate.
                    File.AppendAllText(b,reading(212,4,30,0)+Event("task_complete","b"));
                    Expect(0,2,70,("Layout",5),("Compile",25));
                }
                else if (batch)
                {
                    File.AppendAllText(b, Event("task_complete","b"));
                    Expect(0,2,87,("Layout",5),("Compile",8));
                    // Two back-to-back turns in a single append still receive two notices.
                    File.AppendAllText(a,reading(105,5,13,0)+Event("task_started","first")+
                        reading(110,5,18,0)+Event("task_complete","first")+Event("task_started","second")+
                        reading(114,4,22,0)+Event("task_complete","second"));
                    if(!events.TryTake(out var serial,6000) || serial.Completed!=2 ||
                       serial.Notices is not [{Estimated:false,Title:"Layout",Drop.Primary:5},
                                              {Estimated:false,Title:"Layout",Drop.Primary:4}])
                        throw new InvalidOperationException("Serial turns lost or merged notices");
                }
                else if (scenario == "reset")
                {
                    Expect(1,1,87);
                    File.AppendAllText(b, Event("task_complete","b"));
                    Expect(0,1,87);
                }
                else
                {
                    Expect(1,1,87,("Layout",5));
                    File.AppendAllText(b, reading(212,4,17,0));
                    Expect(1,0,83);
                    File.AppendAllText(b, Event("task_complete","b"));
                    Expect(0,1,83,("Compile",12));
                }
            }
            finally { home.Delete(recursive: true); }
        }
        Console.WriteLine("PASS separate session estimates, title mapping, grouped completions and reset suppression");
    }

    private static void CheckOpenWriterWithoutEvents()
    {
        var folder=Directory.CreateTempSubdirectory("Buddy_NoEvents_");
        string path=Path.Combine(folder.FullName,"rollout-followup.jsonl");
        try
        {
            File.WriteAllText(path,Header()+Event("task_started","first"));
            using var writer=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite);
            using var events=new BlockingCollection<MonitorSnapshot>();
            using var monitor=new SessionMonitor(folder.FullName,useNotifications:false);
            monitor.Changed+=events.Add;
            void Observe(string name, int busy, int finished)
            {
                if(!events.TryTake(out var observed,5000) || observed!=new MonitorSnapshot(busy,finished,0,true))
                    throw new InvalidOperationException($"Open writer fallback failed at {name}: {observed}");
            }
            void Append(string type,string id)
            {
                writer.Write(Encoding.UTF8.GetBytes(Event(type,id)));
                writer.Flush();
            }
            monitor.Start();Observe("launch",1,0);
            Append("task_complete","first");Observe("first result",0,1);
            Append("task_started","second");Observe("follow-up turn",1,0);
            Append("task_complete","second");Observe("second result",0,1);
        }
        finally {File.Delete(path);folder.Delete();}
    }
}
