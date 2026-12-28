using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Codex_Buddy;

// The dedicated window uses the same button detector as the optional extension.
// Only an isolated top-frame world on the three exact origins can return flags.
internal sealed class DedicatedTabs(BrowserPipe pipe,Func<AiSignal,bool> send) : IDisposable
{
    private static readonly Dictionary<string,string> Sites=new(){
        ["chatgpt"]="https://chatgpt.com",
        ["gemini"]="https://gemini.google.com",
        ["claude"]="https://claude.ai"
    };
    internal static string Home(string site)=>Sites[site]+"/";
    internal static string? Site(string? address)=>WebMonitor.Provider(address) switch {
        "chatgpt-web"=>"chatgpt", "gemini-web"=>"gemini", "claude-web"=>"claude", _=>null
    };

    private static string Script(string site)
    {
        using var src=typeof(DedicatedTabs).Assembly.GetManifestResourceStream("Browser.detect.js")!;
        using var reader=new StreamReader(src,Encoding.UTF8);
        return """
            (() => {
              if (window !== top || location.origin !==
            """ + JsonSerializer.Serialize(Sites[site]) + """
              ) return null;
              if (!globalThis.__buddyTake) {
                const events = [];
                let running = false, lastEnd = '';
                const chrome = {runtime:{connect:() => ({
                  onDisconnect:{addListener(){}},
                  postMessage({kind}) {
                    const v = kind === 'start' ? 's' : kind === 'done' ? 'd' : 'x';
                    running = v === 's';
                    lastEnd = running ? '' : v;
                    if(events.length < 64) events.push(v);
                  }
                })}};
            """ + "\n" + reader.ReadToEnd() + "\n" + """
                // Re-read the last terminal state if its reply timed out.
                // A consumed terminal without a live signal is a no-op.
                globalThis.__buddyTake = () => (running ? '1' : '0') +
                  (events.length ? events.splice(0).join('') : lastEnd);
              }
              return globalThis.__buddyTake();
            })()
            """;
    }
    private static readonly Dictionary<string,string> Detectors=Sites.Keys.ToDictionary(k=>k,Script);
    private const string ReadFlags="globalThis.__buddyTake?.()";
    private readonly Dictionary<string,Tab> tabs=new();
    private sealed class Tab(string site)
    {
        internal readonly string Site=site;
        internal string? Session;
        internal long? World;
        internal AiSignal? Signal;
        internal EventWaitHandle? Lease;
        internal long LastGood=Environment.TickCount64;
    }

    internal void Open(string site)
    {
        using var opened=pipe.Call("Target.createTarget",new {url=Home(site)});
    }

    private string? Read(Tab tab,string target)
    {
        if(tab.Session==null)
        {
            using var attached=pipe.Call("Target.attachToTarget",new{targetId=target,flatten=true});
            tab.Session=attached.RootElement.GetProperty("result").GetProperty("sessionId").GetString()!;
        }
        bool install=tab.World==null;
        if(install)
        {
            using var tree=pipe.Call("Page.getFrameTree",new{},tab.Session);
            var main=tree.RootElement.GetProperty("result").GetProperty("frameTree").GetProperty("frame");
            if(Site(main.GetProperty("url").GetString())!=tab.Site)return null;
            using var context=pipe.Call("Page.createIsolatedWorld",new{
                frameId=main.GetProperty("id").GetString(),worldName="Codex Buddy response status"
            },tab.Session);
            tab.World=context.RootElement.GetProperty("result").GetProperty("executionContextId").GetInt64();
        }
        using var evaluated=pipe.Call("Runtime.evaluate",new {
            contextId=tab.World,expression=install?Detectors[tab.Site]:ReadFlags,
            returnByValue=true,silent=true,timeout=750,includeCommandLineAPI=false
        },tab.Session);
        var result=evaluated.RootElement.GetProperty("result");
        if(!result.TryGetProperty("exceptionDetails",out _) && result.TryGetProperty("result",out var output)
            && output.TryGetProperty("value",out var flags) && flags.ValueKind==JsonValueKind.String)
            return flags.GetString();
        tab.World=null;
        return null;
    }

    private void Start(Tab tab)
    {
        if(tab.Signal!=null)return;
        var first=AiSignals.Create(tab.Site+"-tabs","start",Guid.NewGuid().ToString("N"))!;
        var marker=BrowserHost.Track(first.Key);
        if(!send(first)){marker.Dispose();return;}
        tab.Lease=marker;
        tab.Signal=first;
    }
    private void Finish(Tab tab,string kind)
    {
        if(tab.Signal==null)return;
        try {send(tab.Signal with{Kind=kind});}
        finally {tab.Lease?.Dispose();tab.Lease=null;tab.Signal=null;}
    }
    private void Apply(Tab tab,string? value,long now)
    {
        if(value is not {Length:>0 and <=65} || value[0] is not ('0' or '1') ||
            value.AsSpan(1).IndexOfAnyExcept('s','d','x')>=0)
        {
            // Even a long suspension is not evidence of completion.
            if(now-tab.LastGood>=AiActivity.MaxAge)Finish(tab,"stop");
            return;
        }
        tab.LastGood=now;
        for(int i=1;i<value.Length;i++)
        {
            if(value[i]=='s')Start(tab);
            else Finish(tab,value[i]=='d'?"done":"stop");
        }
        if(value[0]=='1')Start(tab);
        // A page reload destroys the old world. No completion event survived.
        else if(tab.Signal!=null && value.Length==1)Finish(tab,"stop");
    }

    private void Remove(string target)
    {
        if(!tabs.Remove(target,out var old))return;
        Finish(old,"stop");
        if(old.Session is not string session)return;
        try {using var removed=pipe.Call("Target.detachFromTarget",new {sessionId=session});}
        catch(Exception ex) when(ex is InvalidOperationException or TimeoutException){}
    }
    internal void Poll()
    {
        using var pages=pipe.Call("Target.getTargets",new{filter=new[]{new{type="page",exclude=false}}});
        var active=new Dictionary<string,string>();
        foreach(var page in pages.RootElement.GetProperty("result").GetProperty("targetInfos").EnumerateArray())
        {
            if(page.GetProperty("type").GetString()!="page" ||
                (page.TryGetProperty("subtype",out var sub) && sub.GetString()=="prerender"))continue;
            string id=page.GetProperty("targetId").GetString()!;
            if(Site(page.GetProperty("url").GetString()) is string site)active[id]=site;
        }
        foreach(string id in tabs.Keys.ToArray())
            if(!active.TryGetValue(id,out string? site) || site!=tabs[id].Site)Remove(id);
        foreach(var (id,site) in active)
        {
            if(!tabs.TryGetValue(id,out var tab))tabs[id]=tab=new(site);
            string? value=null;
            try {value=Read(tab,id);}
            catch(InvalidOperationException)
            {
                // Retain a live attachment across navigation. If the session
                // itself was lost, attach again on the next iteration.
                if(tab.World==null)tab.Session=null;
                tab.World=null;
            }
            catch(TimeoutException){}
            Apply(tab,value,Environment.TickCount64);
        }
    }
    public void Dispose()
    {
        foreach(var tab in tabs.Values)Finish(tab,"stop");
        tabs.Clear();
    }

    internal static void Test()
    {
        static void Require(bool yes){if(!yes)throw new InvalidDataException("Dedicated tabs");}
        using var input=new MemoryStream(Encoding.UTF8.GetBytes(
            "{\"method\":\"unrelated\"}\0{\"id\":1,\"result\":{\"ok\":true}}\0"));
        using var output=new MemoryStream();
        using var pipe=new BrowserPipe(input,output);
        using var response=pipe.Call("Target.getTargets",new{});
        Require(response.RootElement.GetProperty("result").GetProperty("ok").GetBoolean() && output.ToArray()[^1]==0);
        var received=new List<AiSignal>();
        using var monitor=new DedicatedTabs(pipe,s=>{received.Add(s);return true;});
        var a=new Tab("chatgpt");var b=new Tab("chatgpt");
        Require(Site(Home("claude"))=="claude" && Site(Home("gemini"))=="gemini" &&
            Site("https://chatgpt.com.example")==null && Site("https://claude.ai@other.com")==null);
        foreach(var detector in Detectors.Values)Require(detector.Contains("MutationObserver"));
        monitor.Apply(a,"1s",0);monitor.Apply(b,"1s",0);
        monitor.Apply(a,"1",1000);monitor.Apply(a,null,9000);monitor.Apply(a,"0?",9100);
        Require(received.Count==2 && a.Signal!.Key!=b.Signal!.Key);
        monitor.Apply(a,"0d",9400);monitor.Apply(a,"0d",9700);
        Require(received.Count==3 && received[2].Kind=="done" && b.Signal!=null);
        monitor.Apply(b,"0x",9900);monitor.Apply(a,"0sd",10000);
        Require(received.Count==6 && received[3].Kind=="stop" && received[5].Kind=="done");
        Console.WriteLine("PASS background tab transport, source filtering, isolation, suspension and terminal signals");
    }
}
