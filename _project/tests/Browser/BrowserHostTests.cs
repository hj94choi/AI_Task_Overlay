using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Codex_Buddy;

// Isolated native-messaging fixtures. No browser, registry, overlay or real pipe.
internal static class BrowserHostTests
{
    private sealed class Fragments(byte[] bytes) : MemoryStream(bytes, false)
    {
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 2)]);
    }

    private sealed class Output : MemoryStream
    {
        public readonly List<long> Flushes = new();
        public override void Flush() => Flushes.Add(Position);
    }

    private static void Check(bool passed, string reason)
    {
        if (!passed) throw new InvalidDataException("Browser host: " + reason);
    }

    private static byte[] Frames(params string[] messages)
    {
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        foreach (string message in messages)
        {
            var bytes = Encoding.UTF8.GetBytes(message);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
        return data.ToArray();
    }

    public static void Run()
    {
        string origin = BrowserLink.Origin;
        Check(BrowserHost.Accepts([origin]) && BrowserHost.Accepts([origin, "--parent-window=0"]) &&
              !BrowserHost.Accepts([]) && !BrowserHost.Accepts([origin + "other"]) &&
              !BrowserHost.Accepts([origin,"--other"]) && !BrowserHost.Accepts([origin,"--parent-window=x"]),
              "extension origin or Windows launch arguments");

        const string a = "00112233445566778899aabbccddeeff", b = "abcdf0123456789abcdf0123456789ab";
        const string ping = """{"kind":"ping"}""";
        static string Event(string provider, string kind, string id) =>
            $$"""{"provider":"{{provider}}","id":"{{id}}","kind":"{{kind}}"}""";
        string start = Event("chatgpt-web", "start", a), done = Event("chatgpt-web", "done", a);
        var sent = new List<(string Provider, string Kind, string Id)>();
        bool enabled = true;
        Func<int,bool> deliver = _ => true;
        void Exchange(byte[] bytes, int result, params bool[] replies)
        {
            sent.Clear();
            using var input = new Fragments(bytes);
            using var output = new Output();
            int actual = BrowserHost.Exchange(input, output, () => enabled, (provider, kind, id) =>
            {
                sent.Add((provider, kind, id));
                return deliver(sent.Count);
            });
            Check(actual == result && output.Flushes.Count == replies.Length, "exit code or flush count");
            int offset = 0;
            byte[] wire = output.ToArray();
            for (int i = 0; i < replies.Length; i++)
            {
                ReadOnlySpan<byte> expected = replies[i] ? "{\"ok\":true}"u8 : "{\"ok\":false}"u8;
                Check(BinaryPrimitives.ReadInt32LittleEndian(wire.AsSpan(offset)) == expected.Length &&
                      wire.AsSpan(offset + 4, expected.Length).SequenceEqual(expected), "reply framing or payload");
                offset += 4 + expected.Length;
                Check(output.Flushes[i] == offset, "each reply must flush immediately");
            }
            Check(wire.Length == offset, "unexpected output bytes");
        }

        Exchange(Frames(ping, start, start, Event("gemini-web","start",a), Event("claude-web","start",b),
            Event("chatgpt-web","start",b), done, done, Event("gemini-web","stop",a)),
            0, true, true, true, true, true, true, true, true, true);
        Check(sent.Count == 8 && sent[0] == ("chatgpt-web","start",a) && sent[1] == ("gemini-web","start",a) &&
              sent[2] == ("claude-web","start",b) && sent[3] == ("chatgpt-web","start",b) &&
              sent[4] == ("chatgpt-web","done",a) && sent[5] == ("gemini-web","stop",a) &&
              sent.Contains(("chatgpt-web","stop",b)) && sent.Contains(("claude-web","stop",b)),
              "duplicate event, independent tabs, provider isolation or EOF cleanup");

        Exchange(Frames("", "[]", "{", ping + ping, """{"kind":"ping","kind":"ping"}""",
            """{"kind":"ping","extra":"ignored"}""", start[..^1] + ",\"text\":\"private\"}",
            Event("other","start",a), Event("claude-web","end",a), Event("gemini-web","start",a[..31]),
            Event("chatgpt-web","start",a.ToUpperInvariant()), ping),
            0, false, false, false, false, false, false, false, false, false, false, false, true);
        Check(sent.Count == 0, "malformed event reached the overlay");
        Exchange([255,255,255,255], 1, false);
        Exchange([1,4,0,0], 1, false);
        Exchange([1,0,0,0,255], 0, false);
        Exchange([4,0], 1);
        Exchange(Frames(start, done)[..^1], 1, true, false);
        Check(sent.Count == 2 && sent[1] == ("chatgpt-web","stop",a), "truncated frame left stale work");

        deliver = attempt => attempt % 2 == 0;
        Exchange(Frames(start, start, done, done), 0, false, true, false, true);
        Check(sent.Count == 4 && sent[3].Kind == "done", "delivery retry");
        deliver = _ => { enabled = false; return true; };
        Exchange(Frames(start, done, ping), 0, true, false);
        Check(sent.Count == 1 && sent[0].Kind == "start", "event forwarded after unlink");
        int confirmations=0;
        const string invalidPing="""{"kind":"ping","id":"not allowed"}""";
        using var probe=new Fragments(Frames("{}",invalidPing,done,ping,start,start,done));
        using var result=new Output();
        Check(BrowserHost.Exchange(probe,result,()=>true,(_,_,_)=>true,()=>{confirmations++;return true;})==0 &&
            confirmations==2, "only a valid ping or first start can switch detection modes");
        Console.WriteLine("PASS extension handoff rejects malformed, duplicate and orphan events");
        Console.WriteLine("PASS native messaging origin, framing, strict metadata, duplicate tabs, retries, EOF and unlink");
    }
}
