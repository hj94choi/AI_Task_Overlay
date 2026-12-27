using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Codex_Buddy;

// All sources are serialized on the UI thread. Running is a gauge. Terminal
// counts are deltas and must never be replayed on the next source's update.
internal sealed class AiActivity
{
    private readonly Dictionary<(string Provider,string Key),long> tasks=new();
    private readonly HashSet<string> notices=new();
    private int native;
    private bool available;
    internal int ExternalCount=>tasks.Count;
    internal const long MaxAge=6*60*60*1000L;

    internal MonitorSnapshot Desktop(MonitorSnapshot sample,bool standalone)
    {
        native=sample.Available?sample.Running:0;
        available=sample.Available || standalone;
        return Publish("codex",sample.Completed,sample.Interrupted);
    }

    private MonitorSnapshot Publish(string provider,int done,int stopped)
    {
        if(done+stopped>0)notices.Add(provider);
        return new(native+tasks.Count,done,stopped,available || tasks.Count>0 || notices.Count>0);
    }

    internal MonitorSnapshot? Accept(AiSignal e,long now)
    {
        var id=(e.Provider,e.Key);
        if(e.Kind=="start")
        {
            if(tasks.ContainsKey(id)){tasks[id]=now;return null;}
            if(tasks.Count>=512)return null;
            tasks.Add(id,now);
            return Publish(e.Provider,0,0);
        }
        if(e.Kind is not ("done" or "stop" or "end") || !tasks.Remove(id))return null;
        return Publish(e.Provider,e.Kind=="done"?1:0,e.Kind=="done"?0:1);
    }

    internal MonitorSnapshot? Expire(long now)
    {
        int count=0;
        foreach(var entry in tasks.Where(item=>now-item.Value>=MaxAge).ToArray())
        {
            tasks.Remove(entry.Key);
            notices.Add(entry.Key.Provider);
            count++;
        }
        return count==0?null:Publish("",0,count);
    }

    internal void Acknowledge()=>notices.Clear();
    internal static string Label(string source)=>source switch {
        "claude"=>"Claude", "gemini"=>"Gemini", "copilot"=>"Copilot",
        "ollama"=>"Ollama", "codex"=>"Codex", _=>source
    };

    internal IEnumerable<string> Breakdown()
    {
        if(native>0)yield return $"Codex  ·  작업 중 {native}";
        foreach(var group in tasks.Keys.GroupBy(k=>k.Provider).OrderBy(g=>g.Key).Take(8))
            yield return $"{Label(group.Key)}  ·  작업 중 {group.Count()}";
        foreach(var provider in notices.OrderBy(p=>p).Take(8))
            if(provider.Length!=0)yield return Label(provider)+"  ·  새 알림";
    }

    internal Face Describe(Face face)
    {
        if(native>0 || face.Pose is Pose.Idle or Pose.Offline || face.Text.Length>6)return face;
        var sources=tasks.Keys.Select(s=>s.Provider).Concat(notices).Distinct().Take(2).ToArray();
        if(sources.Length!=1 || sources[0] is "" or "codex")return face;
        string name=Label(sources[0]);
        return face with {Text=(name.Length<=8?name:"AI")+" "+face.Text};
    }

    internal static void Test()
    {
        var mix=new AiActivity();
        void Assert(bool ok){if(!ok)throw new InvalidDataException("Mixed AI states");}
        MonitorSnapshot? Send(string source,string id,string kind)=>mix.Accept(new(source,id,kind),0);
        Assert(Send("claude","one","done")==null);
        Assert(Send("claude","one","start")==new MonitorSnapshot(1,0,0,true));
        Assert(mix.Describe(new Face(Pose.Working,"작업 중")).Text=="Claude 작업 중");
        Assert(Send("claude","one","start")==null);
        Assert(Send("gemini","one","start")?.Running==2);
        Assert(mix.Desktop(new(1,0,0,true),false).Running==3);
        Assert(Send("gemini","one","done")==new MonitorSnapshot(2,1,0,true));
        Assert(Send("gemini","one","end")==null);
        Assert(mix.Desktop(new(0,1,0,true),false)==new MonitorSnapshot(1,1,0,true));
        Assert(Send("claude","one","stop")==new MonitorSnapshot(0,0,1,true));
        mix.Acknowledge();
        Assert(mix.Desktop(new(0,0,0,false),true)==new MonitorSnapshot(0,0,0,true));
        Assert(Send("copilot","two","start")?.Running==1);
        Assert(Send("copilot","two","end")?.Interrupted==1);
        Assert(Send("ollama","three","start")?.Running==1);
        Assert(mix.Expire(MaxAge-1)==null && mix.Expire(MaxAge)?.Interrupted==1 && mix.ExternalCount==0);
        Console.WriteLine("PASS mixed AI sessions, duplicate and orphan events, overlapping Codex and external tasks, expiry");
    }
}
