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

    private static string Header(bool child = false) =>
        JsonSerializer.Serialize(new
        {
            timestamp = DateTime.UtcNow, type = "session_meta",
            payload = new
            {
                originator = "Codex Desktop",
                source = child ? (object)new { subagent = "review" } : "vscode",
                thread_source = child ? "guardian_review" : "user",
                base_instructions = new string('x', 5000)
            }
        }) + "\n";

    public static void Run()
    {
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
