using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Codex_Buddy;

// Discover work only in the selected document. Revisit the original UIA
// document for known work without selecting tabs or operating the browser. The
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
        "Stop generating response","Stop generating answer","생성 중지","생성 중단","생성 중단하기","응답 중지","응답 중단",
        "응답 생성 중지","응답 생성 중단","스트리밍 중지","대답 중지","답변 중지","답변 생성 중지","답변 생성 중단",
        "生成を停止","生成を中止","応答を停止","応答を中止","回答を停止","回答を中止","回答の生成を停止","応答の生成を停止","ストリーミングを停止"
    };
    private static readonly Condition Button=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button);
    private static readonly Condition TabItem=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem);
    private static readonly Condition SelectedTab=new AndCondition(TabItem,
        new PropertyCondition(SelectionItemPattern.IsSelectedProperty,true));
    private static readonly TreeWalker DocumentWalker=new(Document);
    private static readonly Condition StopButton=new AndCondition(
        Button,
        new OrCondition(StopNames.Select(name=>(Condition)new PropertyCondition(
            AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase)).ToArray()));

    private static bool Browser(nint hwnd)
    {
        if(!IsWindowVisible(hwnd))return false;
        var cls=new StringBuilder(64);
        if(GetClassName(hwnd,cls,cls.Capacity)==0 || cls.ToString()!="Chrome_WidgetWin_1")return false;
        if(GetWindowThreadProcessId(hwnd,out uint pid)==0 || pid==0)return false;
        try
        {
            using var app=Process.GetProcessById((int)pid);
            return app.ProcessName is "chrome" or "msedge";
        }
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {return false;}
    }

    private readonly record struct Page(nint Window,string Id,string? Provider);
    private sealed record Sample(string? Provider,string DocumentId,bool Busy,AutomationElement? Control=null,
        AutomationElement? Source=null);

    // Stop at the first enclosing Document (a frame) or the original window.
    // A detached accessibility subtree is not evidence of a completed response.
    private static bool TopLevel(AutomationElement element,nint hwnd)
    {
        var walker=new TreeWalker(new OrCondition(Document,
            new PropertyCondition(AutomationElement.NativeWindowHandleProperty,unchecked((int)hwnd))));
        var parent=walker.GetParent(element);
        return parent!=null && parent.Current.ControlType!=ControlType.Document &&
            parent.Current.NativeWindowHandle==unchecked((int)hwnd);
    }

    private static string Id(AutomationElement element)=>string.Join(".",element.GetRuntimeId());
    private static string? Site(AutomationElement doc)=>
        Provider(doc.GetCurrentPropertyValue(ValuePattern.ValueProperty) as string);

    private static Sample? Inspect(nint hwnd,AutomationElement doc,Page? expected=null)
    {
        string id=Id(doc);
        string? provider=Site(doc);
        if(id.Length==0 || (expected is { } key && (key.Id!=id || key.Provider!=provider)))return null;
        if(provider==null)return new(null,id,false);
        if(doc.Current.ControlType!=ControlType.Document || !TopLevel(doc,hwnd))return null;

        var stop=doc.FindFirst(TreeScope.Descendants,StopButton);
        // Empty or inaccessible documents also return null for the stop button.
        // Require another control in the same document, never an embedded frame.
        var proof=stop??doc.FindFirst(TreeScope.Descendants,Button);
        if(proof==null)return null;
        var parent=DocumentWalker.GetParent(proof);
        if(parent==null || !Automation.Compare(parent,doc))return null;
        if(stop==null && (Id(doc)!=id || Site(doc)!=provider || !TopLevel(doc,hwnd)))return null;
        return new(provider,id,stop!=null,stop,doc);
    }

    // Skip child frames. Only the main document may authorize a window.
    private static Sample? Read(nint hwnd)
    {
        try
        {
            var window=AutomationElement.FromHandle(hwnd);
            var doc=window.FindFirst(TreeScope.Descendants,Document);
            return doc==null?null:Inspect(hwnd,doc);
        }
        catch(Exception ex) when(Transient(ex)){return null;}
    }

    private static bool Transient(Exception e)=>e is ElementNotAvailableException or InvalidOperationException
        or COMException or ArgumentException or UnauthorizedAccessException or TimeoutException
        or System.ComponentModel.Win32Exception or NotSupportedException;

    // Optional browser-chrome identity, never the tab title. Reject in-page tabs.
    private sealed record BrowserTab(AutomationElement Item,AutomationElement Strip,string Id);
    private static BrowserTab? CaptureTab(nint hwnd,AutomationElement? doc)
    {
        if(doc==null)return null;
        try
        {
            var window=AutomationElement.FromHandle(hwnd);
            var tab=window.FindFirst(TreeScope.Descendants,SelectedTab);
            if(tab==null || !TopLevel(tab,hwnd))return null;
            var strip=TreeWalker.ControlViewWalker.GetParent(tab);
            if(strip==null || strip.Current.ControlType!=ControlType.Tab)return null;
            var current=window.FindFirst(TreeScope.Descendants,Document);
            return current!=null && Automation.Compare(current,doc)?new(tab,strip,Id(tab)):null;
        }
        catch(Exception ex) when(Transient(ex)){return null;}
    }

    private sealed class Turn(AiSignal first,Page page,Sample sample) : IDisposable
    {
        internal readonly AiSignal First=first;
        internal readonly Page Page=page;
        internal readonly AutomationElement? Source=sample.Source;
        internal readonly BrowserTab? Tab=CaptureTab(page.Window,sample.Source);
        internal readonly EventWaitHandle Live=BrowserHost.Track(first.Key);
        internal long HiddenSince=-1, NextProbe, Absent=-1, LostTab=-1;
        internal volatile bool Interrupted;
        private AutomationElement? control;
        private void OnInvoke(object sender,AutomationEventArgs args)=>Interrupted=true;
        internal void Subscribe(AutomationElement? button)
        {
            if(button==null)return;
            try
            {
                if(control!=null && Automation.Compare(control,button))return;
                Unsubscribe();
                Automation.AddAutomationEventHandler(InvokePattern.InvokedEvent,button,TreeScope.Element,OnInvoke);
                control=button;
            }
            catch(Exception ex) when(Transient(ex)){}
        }
        private void Unsubscribe()
        {
            if(control!=null)
            {
                try {Automation.RemoveAutomationEventHandler(InvokePattern.InvokedEvent,control,OnInvoke);}
                catch(Exception ex) when(Transient(ex)){}
                control=null;
            }
        }
        public void Dispose(){Live.Dispose();Unsubscribe();}
    }

    private const int SettleMs=650, ProbeMs=1800, LostTabMs=3000, MaxHiddenMs=30*60*1000;
    private const int MaxTurns=64;
    private readonly Dictionary<Page,Turn> active=new();

    private void Finish(Page page,string kind)
    {
        if(!active.Remove(page,out var task))return;
        using(task)send(task.First with {Kind=kind});
    }

    private void Update(Turn task,Sample? sample,long now)
    {
        if(sample==null || sample.DocumentId!=task.Page.Id || sample.Provider!=task.First.Provider)
        {
            task.Absent=-1;
            return;
        }
        if(sample.Busy)
        {
            task.Absent=-1;
            if(task.HiddenSince<0)task.Subscribe(sample.Control);
        }
        else if(task.Absent<0)task.Absent=now;
        else if(now-task.Absent>=SettleMs)Finish(task.Page,task.Interrupted?"stop":"done");
    }

    private void Observe(nint hwnd,Sample? sample,long now)
    {
        var page=new Page(hwnd,sample?.DocumentId??"",sample?.Provider);
        foreach(var previous in active.Values)
        {
            if(previous.Page.Window!=hwnd || previous.HiddenSince>=0)continue;
            if(previous.Page==page)continue;
            previous.HiddenSince=now;
            previous.NextProbe=now+ProbeMs;
            previous.Absent=-1;
        }
        if(sample?.Provider==null || page.Id.Length==0)return;
        if(active.TryGetValue(page,out var task))
        {
            if(task.HiddenSince>=0)task.Absent=-1;
            task.HiddenSince=task.LostTab=-1;
            Update(task,sample,now);
            return;
        }
        if(!sample.Busy || active.Count>=MaxTurns)return;
        var start=AiSignals.Create(sample.Provider,"start",Guid.NewGuid().ToString("N"))!;
        var turn=new Turn(start,page,sample);
        if(!send(start)){turn.Dispose();return;}
        active.Add(page,turn);
        turn.Subscribe(sample.Control);
    }

    // A hidden Chrome accessibility provider can freeze or retain a stale tree.
    // Allow at most one background read, and never wait for it on the polling thread.
    private readonly record struct Evidence(Sample? Sample,bool Closed=false);
    private sealed record Probe(Turn Turn,long Since,long Started,Task<Evidence> Read);
    private Probe? pending;

    private static bool TabClosed(BrowserTab tab,nint hwnd)
    {
        try { _=tab.Item.Current.ControlType;return false; }
        catch(ElementNotAvailableException)
        {
            // The item disappeared, but the original browser strip must still
            // expose a selected sibling. A missing strip proves nothing.
            if(!TopLevel(tab.Strip,hwnd) || tab.Strip.FindFirst(TreeScope.Children,SelectedTab)==null)return false;
            return !tab.Strip.FindAll(TreeScope.Children,TabItem).Cast<AutomationElement>().Any(t=>Id(t)==tab.Id);
        }
    }

    private static Evidence InspectHidden(Turn task)
    {
        try
        {
            if(task.Tab!=null && TabClosed(task.Tab,task.Page.Window))return new(null,true);
            var doc=task.Source;
            return doc==null?default:new(Inspect(task.Page.Window,doc,task.Page));
        }
        catch(Exception ex) when(Transient(ex)){return default;}
    }

    private void Accept(Probe probe,Evidence evidence,long now)
    {
        var task=probe.Turn;
        if(task.HiddenSince!=probe.Since || task.HiddenSince<0 ||
            !active.TryGetValue(task.Page,out var current) || current!=task)return;
        if(now-probe.Started>5000)evidence=default;
        if(evidence.Closed)
        {
            task.Absent=-1;
            if(task.LostTab<0)task.LostTab=now;
            else if(now-task.LostTab>=LostTabMs)Finish(task.Page,"stop");
            return;
        }
        task.LostTab=-1;
        Update(task,evidence.Sample,now);
    }

    private void Maintain(HashSet<nint> windows,long now)
    {
        // Cached hidden buttons cannot renew a turn forever.
        foreach(var task in active.Values.Where(t=>!windows.Contains(t.Page.Window) ||
            t.HiddenSince>=0 && now-t.HiddenSince>=MaxHiddenMs).ToArray())Finish(task.Page,"stop");
        if(pending is not { Read.IsCompleted:true } probe)return;
        pending=null;
        Accept(probe,probe.Read.IsCompletedSuccessfully?probe.Read.Result:default,now);
        _=probe.Read.Exception;
    }

    private void ProbeNext(long now,Func<Turn,Task<Evidence>> read)
    {
        if(pending!=null)return;
        var task=active.Values.Where(t=>t.HiddenSince>=0 && t.NextProbe<=now).MinBy(t=>t.NextProbe);
        if(task==null)return;
        task.NextProbe=now+ProbeMs;
        pending=new(task,task.HiddenSince,now,read(task));
    }

    internal int Poll()
    {
        var windows=new HashSet<nint>();
        if(!EnumWindows((hwnd,_)=>{if(Browser(hwnd))windows.Add(hwnd);return true;},0))return 1400;
        bool supported=false;
        foreach(var hwnd in windows)
        {
            if(!SimpleWeb.Enabled)break;
            var sample=Read(hwnd);
            supported|=sample?.Provider!=null;
            Observe(hwnd,sample,Environment.TickCount64);
        }
        if(!SimpleWeb.Enabled)return 1600;
        Maintain(windows,Environment.TickCount64);
        ProbeNext(Environment.TickCount64,static task=>Task.Run(()=>InspectHidden(task)));
        return active.Values.Any(t=>t.HiddenSince<0)?430:supported || active.Count!=0?720:1600;
    }
    public void Dispose()
    {
        foreach(var task in active.Values)task.Dispose();
        active.Clear();
    }

    internal static void Test()
    {
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber] int line=0)
        {if(!ok)throw new InvalidDataException($"Web monitor test failed at line {line}");}
        Check(StopNames.Contains("생성 중단하기") && !StopNames.Contains("중단하기") &&
            !StopNames.Contains("음성 입력 중단하기"));
        foreach(var other in new[]{"http://chatgpt.com","https://claude.ai.example/","https://claude.ai@other.com/",
            "https://other.com/?chatgpt.com","https://gemini.google.com:8080","file:///example.html","about:blank"})
            Check(Provider(other)==null);
        Check(Provider("https://chatgpt.com/")=="chatgpt-web" &&
            Provider("https://gemini.google.com/app")=="gemini-web" && Provider("https://claude.ai/chat")=="claude-web");
        var signals=new List<AiSignal>();
        using var app=new WebMonitor(s=>{signals.Add(s);return true;});
        var busy=new Sample("chatgpt-web","synthetic-document-a",true);
        var otherTab=busy with {DocumentId="synthetic-document-b"};
        var idle=busy with {Busy=false};
        var windows=new HashSet<nint>{1,2};
        int reads=0;
        void ProbeAt(long time,Evidence evidence)
        {
            int before=reads;
            app.ProbeNext(time,_=>{reads++;return Task.FromResult(evidence);});
            Check(reads==before+1);
            app.Maintain(windows,time);
        }
        app.Observe(1,busy,0);
        app.Observe(1,busy,100);
        app.Observe(1,idle,200);
        app.Observe(1,busy,400);
        app.Observe(1,otherTab,600);
        app.Observe(2,new("gemini-web","c",true),800);
        Check(signals.Count==3 && signals.All(s=>s.Kind=="start" && BrowserHost.Alive(s.Key)));
        Check(signals.Select(s=>s.Key).Distinct().Count()==3 &&
            signals.All(s=>s.Key.Length==64 && s.Key.All(Uri.IsHexDigit)));

        // A stale hidden stop, inaccessible tree, foreign frame or different
        // document cannot confirm completion. Require two clean observations.
        app.ProbeNext(1500,_=>throw new InvalidOperationException("Early background probe"));
        ProbeAt(2500,new(busy));
        ProbeAt(4400,new(idle));
        ProbeAt(6300,default);
        ProbeAt(8200,new(idle));
        ProbeAt(10100,new(idle with {Provider="claude-web"}));
        ProbeAt(12000,new(idle));
        ProbeAt(13900,new(otherTab with {Busy=false}));
        ProbeAt(15800,new(idle));
        Check(signals.Count==3 && app.active.Count==3);
        ProbeAt(17700,new(idle));
        Check(signals.Count==4 && signals[3]==(signals[0] with {Kind="done"}) && !BrowserHost.Alive(signals[0].Key));

        // One blocked read cannot flood the pool or finish a reselected tab.
        app.Observe(1,busy,18000);
        var blocked=new TaskCompletionSource<Evidence>();
        app.ProbeNext(20000,_=>blocked.Task);
        app.ProbeNext(22000,_=>throw new InvalidOperationException("Concurrent background probes"));
        app.Observe(1,otherTab,22100);
        blocked.SetResult(new(otherTab with {Busy=false}));
        app.Maintain(windows,22200);
        Check(signals.Count==5 && signals[4].Kind=="start" && signals[4].Key!=signals[0].Key);
        var second=app.active.Values.Single(t=>t.First==signals[1]);
        Check(second.Absent<0);
        second.Interrupted=true;
        app.Observe(1,otherTab with {Busy=false},23000);
        app.Observe(1,otherTab with {Busy=false},23700);
        Check(signals[5]==(signals[1] with {Kind="stop"}));
        app.Observe(1,idle,24000);
        app.Observe(1,idle,24700);
        Check(signals[6]==(signals[4] with {Kind="done"}));

        app.Observe(2,new(null,"unrelated",false),25000);
        ProbeAt(27000,new(null,true));
        ProbeAt(29000,new(null,true));
        Check(signals.Count==7);
        ProbeAt(31000,new(null,true));
        Check(signals[7]==(signals[2] with {Kind="stop"}));
        app.Observe(1,busy,32000);
        app.Observe(1,otherTab,33000);
        app.Maintain([2],34000);
        Check(signals.Count==12 && signals.Skip(10).All(s=>s.Kind=="stop") && app.active.Count==0);
        app.Observe(1,busy,35000);
        app.Observe(1,null,36000);
        ProbeAt(38000,new(busy));
        app.Maintain(windows,36000+MaxHiddenMs);
        Check(signals.Count==14 && signals[^1].Kind=="stop" && app.active.Count==0);
        Check(signals.All(s=>!BrowserHost.Alive(s.Key)));
        string rejected="";
        using var failed=new WebMonitor(s=>{rejected=s.Key;return false;});
        failed.Observe(1,busy,0);
        Check(rejected.Length==64 && failed.active.Count==0 && !BrowserHost.Alive(rejected));
    }
}
