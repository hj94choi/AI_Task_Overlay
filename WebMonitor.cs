using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace Codex_Buddy;

// Detect the selected document in each desktop Chrome/Edge window. The
// transient URL is used to identify the site only. Never inspect the title,
// edit controls or transcript. The worker stores no browsing history.
internal sealed class WebMonitor(Func<AiSignal,bool> send) : IDisposable
{
    private delegate bool EnumCallback(nint hwnd,nint data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback,nint data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(nint hwnd,StringBuilder name,int capacity);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);

    internal static string? Provider(string? address)
    {
        if(!Uri.TryCreate(address,UriKind.Absolute,out var url) || url.Scheme!="https" ||
            !url.IsDefaultPort || url.UserInfo.Length!=0)return null;
        return url.Host switch {
            "chatgpt.com"=>"chatgpt-web",
            "gemini.google.com"=>"gemini-web",
            "claude.ai"=>"claude-web",
            _=>null
        };
    }

    private static readonly Condition Document=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document);
    private static readonly string[] StopNames={
        "Stop generating","Stop generation","Stop streaming","Stop response","Stop responding",
        "Stop generating response","Stop generating answer","생성 중지","생성 중단","응답 중지","응답 중단",
        "응답 생성 중지","응답 생성 중단","스트리밍 중지","대답 중지","답변 중지","답변 생성 중지","답변 생성 중단",
        "生成を停止","生成を中止","応答を停止","応答を中止","回答を停止","回答を中止","回答の生成を停止","応答の生成を停止","ストリーミングを停止"
    };
    private static readonly Condition StopButton=new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
        new OrCondition(StopNames.Select(name=>(Condition)new PropertyCondition(
            AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase)).ToArray()));

    private static bool Browser(nint hwnd)
    {
        if(!IsWindowVisible(hwnd))return false;
        var cls=new StringBuilder(64);
        if(GetClassName(hwnd,cls,cls.Capacity)==0 || cls.ToString()!="Chrome_WidgetWin_1")return false;
        GetWindowThreadProcessId(hwnd,out uint pid);
        try
        {
            using var app=Process.GetProcessById((int)pid);
            return app.ProcessName is "chrome" or "msedge";
        }
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {return false;}
    }

    private sealed record Sample(string? Provider,string DocumentId,bool Busy,AutomationElement? Control=null);

    // Skip child frames. Only the main document may authorize a window.
    private static Sample? Read(nint hwnd)
    {
        try
        {
            var window=AutomationElement.FromHandle(hwnd);
            var doc=window.FindFirst(TreeScope.Descendants,Document);
            if(doc==null)return null;
            string? provider=Provider(doc.GetCurrentPropertyValue(ValuePattern.ValueProperty) as string);
            if(provider==null)return new(null,"",false);
            string key=string.Join(".",doc.GetRuntimeId());
            var stop=doc.FindFirst(TreeScope.Descendants,StopButton);
            if(stop!=null)
            {
                var parent=TreeWalker.ControlViewWalker.GetParent(stop);
                while(parent!=null && parent.Current.ControlType!=ControlType.Document)
                    parent=TreeWalker.ControlViewWalker.GetParent(parent);
                if(parent==null || !Automation.Compare(parent,doc))stop=null;
            }
            return new(provider,key,stop!=null,stop);
        }
        catch(Exception ex) when(Transient(ex)){return null;}
    }

    private static bool Transient(Exception e)=>e is ElementNotAvailableException or InvalidOperationException
        or COMException or ArgumentException or UnauthorizedAccessException or TimeoutException
        or System.ComponentModel.Win32Exception or NotSupportedException;

    private sealed class Turn(AiSignal first,string documentId,long now) : IDisposable
    {
        internal readonly AiSignal First=first;
        internal readonly string DocumentId=documentId;
        internal readonly EventWaitHandle Live=BrowserHost.Track(first.Key);
        internal long LastSeen=now, Absent=-1;
        internal volatile bool Interrupted;
        private AutomationElement? control;
        private void OnInvoke(object sender,AutomationEventArgs args)=>Interrupted=true;
        internal void Subscribe(AutomationElement? button)
        {
            if(button==null)return;
            try
            {
                Automation.AddAutomationEventHandler(InvokePattern.InvokedEvent,button,TreeScope.Element,OnInvoke);
                control=button;
            }
            catch(Exception ex) when(Transient(ex)){}
        }
        public void Dispose()
        {
            Live.Dispose();
            if(control!=null)
            {
                try {Automation.RemoveAutomationEventHandler(InvokePattern.InvokedEvent,control,OnInvoke);}
                catch(Exception ex) when(Transient(ex)){}
            }
        }
    }

    private readonly Dictionary<nint,Turn> active=new();

    private void Finish(nint hwnd,string kind)
    {
        if(!active.Remove(hwnd,out var task))return;
        using(task)send(task.First with {Kind=kind});
    }

    private void Observe(nint hwnd,Sample? sample,long now)
    {
        if(active.TryGetValue(hwnd,out var task))
        {
            if(sample==null || sample.Provider!=task.First.Provider || sample.DocumentId!=task.DocumentId)
            {
                // A missing accessibility tree, switched tab or closed page
                // cannot prove successful completion.
                if((sample?.Busy!=true) && now-task.LastSeen<(sample==null?15000:3500))return;
                Finish(hwnd,"stop");
            }
            else
            {
                task.LastSeen=now;
                if(sample.Busy)task.Absent=-1;
                else if(task.Absent<0)task.Absent=now;
                else if(now-task.Absent>=650)Finish(hwnd,task.Interrupted?"stop":"done");
                return;
            }
        }
        if(sample is not {Provider:not null,Busy:true})return;
        var start=AiSignals.Create(sample.Provider,"start",Guid.NewGuid().ToString("N"))!;
        var turn=new Turn(start,sample.DocumentId,now);
        if(!send(start)){turn.Dispose();return;}
        active.Add(hwnd,turn);
        turn.Subscribe(sample.Control);
    }

    internal int Poll()
    {
        var windows=new HashSet<nint>();
        if(!EnumWindows((hwnd,_)=>{if(Browser(hwnd))windows.Add(hwnd);return true;},0))return 1400;
        foreach(var hwnd in active.Keys.Where(h=>!windows.Contains(h)).ToArray())Finish(hwnd,"stop");
        bool supported=false;
        foreach(var hwnd in windows)
        {
            if(!SimpleWeb.Enabled)break;
            var sample=Read(hwnd);
            supported|=sample?.Provider!=null;
            Observe(hwnd,sample,Environment.TickCount64);
        }
        return active.Count!=0?430:supported?720:1600;
    }
    public void Dispose()
    {
        foreach(var task in active.Values)task.Dispose();
        active.Clear();
    }

    internal static void Test()
    {
        static void Check(bool ok){if(!ok)throw new InvalidDataException("Web monitor test failed");}
        foreach(var other in new[]{"http://chatgpt.com","https://claude.ai.example/","https://claude.ai@other.com/",
            "https://other.com/?chatgpt.com","https://gemini.google.com:8080","file:///example.html","about:blank"})
            Check(Provider(other)==null);
        Check(Provider("https://chatgpt.com/")=="chatgpt-web" &&
            Provider("https://gemini.google.com/app")=="gemini-web" && Provider("https://claude.ai/chat")=="claude-web");
        var signals=new List<AiSignal>();
        using var app=new WebMonitor(s=>{signals.Add(s);return true;});
        var busy=new Sample("chatgpt-web","a",true);
        var idle=busy with {Busy=false};
        app.Observe(1,busy,0);
        app.Observe(1,busy,100);
        app.Observe(1,idle,200);
        app.Observe(1,busy,400);
        app.Observe(2,new("gemini-web","b",true),600);
        Check(signals.Count==2 && BrowserHost.Alive(signals[0].Key));
        app.Observe(1,idle,800);
        app.Observe(1,idle,1500);
        Check(signals.Count==3 && signals[2].Kind=="done" && signals[2].Key==signals[0].Key);
        app.Observe(2,null,1600);
        Check(signals.Count==3);
        app.Observe(2,busy,2000);
        Check(signals.Count==5 && signals[3].Kind=="stop" && signals[4].Kind=="start");
        app.active[2].Interrupted=true;
        app.Observe(2,idle,2100);
        app.Observe(2,idle,2900);
        Check(signals[5].Kind=="stop");
        app.Observe(1,busy,3000);
        app.Observe(1,null,20000);
        Check(signals[7].Kind=="stop" && app.active.Count==0);
    }
}
