using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;

namespace Codex_Buddy;

internal sealed partial class AiSignals
{
    public static void Test()
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException("AI signal test: " + message);
        }
        var start = ParseHook("claude", "start",
            """{"session_id":"fixture-01","prompt":"private text","event":{"agent_id":"inert"}}"""u8);
        var done = ParseHook("claude", "done",
            """{"session_id":"fixture-01","agent_type":"custom","last_assistant_message":"unused"}"""u8);
        var stop = ParseHook("copilot", "stop", """{"sessionId":"fixture-01","recoverable":false}"""u8);
        var end = ParseHook("gemini", "end", """{"session_id":"fixture-01"}"""u8);
        if (start == null || done == null || stop == null || end == null)
            throw new InvalidDataException("AI signal test: valid provider events missing");
        Check(start.Key == done.Key && start.Key != stop.Key && stop.Key != end.Key, "session grouping");
        var packet = Packet(start);
        Check(Unpack(packet) == start && packet.AsSpan().IndexOf("fixture-01"u8) < 0 &&
              packet.AsSpan().IndexOf("private"u8) < 0, "minimal packet");
        Check(ParseHook("copilot", "stop", """{"sessionId":"abc","recoverable":true}"""u8) == null &&
              ParseHook("claude", "done", """{"session_id":"abc","agent_id":"child"}"""u8) == null &&
              ParseHook("gemini", "start", """{"session_id":"abc","is_subagent":true}"""u8) == null &&
              ParseHook("copilot", "done", """{"sessionId":"abc","hookEventName":"subagentStop"}"""u8) == null,
              "recoverable errors and nested agents");
        Check(ParseHook("claude", "start", """{"nested":{"session_id":"abc"}}"""u8) == null &&
              ParseHook("gemini", "done", """{"session_id":"abc","sessionId":"def"}"""u8) == null &&
              ParseHook("copilot", "end", """{"sessionId":"abc"} trailing"""u8) == null &&
              ParseHook("claude", "start", [255, 0]) == null &&
              ParseHook("claude", "start", new byte[MaxInput + 1]) == null,
              "malformed, ambiguous or oversized hook input");
        Check(Create("ollama", "start", "opaque") != null &&
              Create("custom-2_x", "end", "opaque") != null &&
              Create("bad:path", "start", "opaque") == null && Create("tool", "delete", "abc") == null &&
              Create("tool", "stop", " ") == null && Unpack(packet.AsSpan()[..^1]) == null &&
              Unpack(Encoding.ASCII.GetBytes("claude:" + new string('x',64) + ":done")) == null,
              "provider, verb, key and wire validation");

        // Private name, synthetic host and no real launcher or desktop connection.
        string name = "Codex_Buddy.Test." + Guid.NewGuid().ToString("N");
        var inbox = new ConcurrentQueue<AiSignal>();
        AiSignals? receiver = null;
        bool StartTestReceiver()
        {
            Check(receiver == null, "unexpected repeated launch");
            receiver = new AiSignals(name, inbox.Enqueue);
            return true;
        }
        try
        {
            Check(!Deliver(name, end, StartTestReceiver) && receiver == null, "orphan terminal launched UI");
            foreach (var signal in new[] { start, done, stop, end })
            {
                Check(Deliver(name, signal, StartTestReceiver), "unacknowledged signal");
                Check(inbox.TryDequeue(out var received) && received == signal && inbox.IsEmpty,
                    "wrong or duplicate signal");
            }
        }
        finally { receiver?.Dispose(); }
        Console.WriteLine("PASS AI hook metadata, session isolation, ignored subagents, local pipe and launch policy");
    }
}
