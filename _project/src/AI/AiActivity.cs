using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// All sources are serialized on the UI thread. Running is a gauge. Terminal
// counts are deltas and must never be replayed on the next source's update.
internal sealed class AiActivity
{
    private readonly Dictionary<(string Provider,string Key),long> tasks=new();
    private readonly HashSet<string> notices=new();
    private int native;
    private bool available;
    private Allowance allowance;
    private long? taskTokens;
    private UsageDrop drop;
    internal int ExternalCount=>tasks.Count;
    internal const long MaxAge=6*60*60*1000L;

    internal MonitorSnapshot Desktop(MonitorSnapshot sample,bool standalone)
    {
        if (sample.Allowance != allowance || !sample.Available || sample.Running > native ||
            sample.Completed + sample.Interrupted > 0)
            drop = default;
        allowance = sample.Available ? sample.Allowance : default;
        if (!sample.Available || sample.Interrupted > 0 || sample.Running > native)
            taskTokens = null;
        if (sample.Completed > 0)
            taskTokens = sample.Completed == 1 && sample.Interrupted == 0 ? sample.TaskTokens : null;
        if (sample.Available && sample is {Completed:1,Interrupted:0,Running:0} && tasks.Count==0)
            drop = sample.Drop;
        native=sample.Available?sample.Running:0;
        available=sample.Available || standalone;
        return Publish("codex",sample.Completed,sample.Interrupted);
    }

    private MonitorSnapshot Publish(string provider,int done,int stopped)
    {
        if(provider.Length!=0 && done+stopped>0)notices.Add(provider);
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

    private static bool Web(string provider)=>provider is "chatgpt-web" or "gemini-web" or "claude-web";
    internal MonitorSnapshot? ClearWeb()=>RemoveWhere(entry=>Web(entry.Key.Provider));
    internal MonitorSnapshot? Expire(long now)=>RemoveWhere(entry=>
        Web(entry.Key.Provider) && entry.Key.Key.Length==64
        ? now-entry.Value>=5000 && !BrowserHost.Alive(entry.Key.Key)
        : now-entry.Value>=MaxAge);

    private MonitorSnapshot? RemoveWhere(Func<KeyValuePair<(string Provider,string Key),long>,bool> match)
    {
        int count=0;
        foreach(var entry in tasks.Where(match).ToArray())
        {
            tasks.Remove(entry.Key);
            notices.Add(entry.Key.Provider);
            count++;
        }
        return count==0?null:Publish("",0,count);
    }

    internal void Acknowledge()
    {
        notices.Clear();
        taskTokens = null;
        drop = default;
    }
    internal static string Label(string source)=>source switch {
        "chatgpt-web"=>"ChatGPT", "claude" or "claude-web"=>"Claude",
        "gemini" or "gemini-web"=>"Gemini", "copilot"=>"Copilot",
        "ollama"=>"Ollama", "codex"=>"Codex", _=>source
    };

    internal IEnumerable<string> Breakdown()
    {
        static string Detail(string id)=>Label(id)+(Web(id)?T(" (웹)"," (web)"," (ウェブ)"):"");
        if(native>0)yield return $"Codex  ·  {Working} {Face.CountLabel(native)}";
        foreach(var group in tasks.Keys.GroupBy(k=>k.Provider).OrderBy(g=>g.Key).Take(8))
            yield return $"{Detail(group.Key)}  ·  {Working} {Face.CountLabel(group.Count())}";
        foreach(var provider in notices.OrderBy(p=>p).Take(8))
            yield return Detail(provider)+"  ·  "+T("새 알림","New alert","新着通知");
    }

    internal Face Describe(Face face)
    {
        // These counters belong to Codex Desktop only. Never attribute them
        // to another provider or to a combined task count.
        if (tasks.Count == 0 && (notices.Count == 0 || (notices.Count == 1 && notices.Contains("codex"))) &&
            face.Pose != Pose.Offline)
            return face with { Allowance = allowance, TaskTokens = face.Completed > 0 ? taskTokens : null,
                               Drop = face.Completed > 0 ? drop : default };
        if(native>0 || face.Pose is Pose.Idle or Pose.Offline || face.Mixed)return face;
        var sources=tasks.Keys.Select(s=>s.Provider).Concat(notices).Distinct().Take(2).ToArray();
        if(sources.Length!=1 || sources[0] is "" or "codex")return face;
        string name=Label(sources[0]);
        if(name.Length>8)name="AI";
        return face with {Text=name+" "+face.Text,Provider=name};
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
        mix.Acknowledge();
        Assert(mix.ClearWeb()==null);
        Assert(Send("chatgpt-web","1","start")?.Running==1);
        Assert(mix.Describe(new Face(Pose.Working,Working)).Text=="ChatGPT "+Working);
        Assert(Send("gemini-web","1","start")?.Running==2);
        Assert(Send("claude-web","1","start")?.Running==3);
        Assert(Send("claude","1","start")?.Running==4);
        Assert(mix.Breakdown().Count(s=>s.Contains("(웹)"))==3);
        Assert(mix.Desktop(new(1,0,0,true),false).Running==5);
        Assert(mix.ClearWeb()==new MonitorSnapshot(2,0,3,true) && mix.ClearWeb()==null);
        Assert(Send("claude-web","1","done")==null && Send("claude","1","done")?.Running==1);
        string task=AiSignals.Create("claude-web","start",Guid.NewGuid().ToString("N"))!.Key;
        using(BrowserHost.Track(task))
        {
            Assert(Send("claude-web",task,"start")?.Running==2);
            Assert(mix.Expire(6000)==null);
        }
        Assert(mix.Expire(6001)==new MonitorSnapshot(1,0,1,true));
        Console.WriteLine("PASS crashed browser host releases only its own web task");
        Console.WriteLine("PASS mixed AI sessions, duplicate and orphan events, overlapping Codex and external tasks, expiry");
    }
}
