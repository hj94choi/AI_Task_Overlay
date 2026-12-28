using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// A separate owner process keeps the anonymous browser pipe open even if
// Codex closes or the user dismisses the companion window.
internal static class DedicatedBrowser
{
    private const string Prefix=@"Local\Codex_Buddy_Tabs_";
    private static readonly string[] Sites={"chatgpt","gemini","claude"};
    internal static bool Owns(int pid)
    {
        try
        {
            if(!EventWaitHandle.TryOpenExisting(Prefix+"PID_"+pid,out var handle))return false;
            handle.Dispose();
            return true;
        }
        catch(UnauthorizedAccessException){return false;}
    }
    private static string Title=>T("웹 AI 열기","Open web AI","ウェブ AI を開く");
    internal static void AddMenu(ContextMenuStrip menu,Form owner)
    {
        var open=new ToolStripMenuItem(Title);
        foreach(string engine in new[]{"edge","chrome"})
        {
            if(!BrowserProcess.Available(engine))continue;
            if(open.DropDownItems.Count!=0)open.DropDownItems.Add(new ToolStripSeparator());
            foreach(string site in Sites)
            {
                var entry=new ToolStripMenuItem(AiActivity.Label(site+"-tabs")+"  ·  "+(engine=="edge"?"Edge":"Chrome"));
                entry.Click+=(_,_)=>owner.BeginInvoke((Action)(()=>Launch(owner,engine,site)));
                open.DropDownItems.Add(entry);
            }
        }
        if(open.DropDownItems.Count>0)menu.Items.Add(open);
        else open.Dispose();
    }

    private static void Launch(Form owner,string engine,string site)
    {
        if(owner.IsDisposed)return;
        try
        {
            string exe=Environment.ProcessPath??throw new IOException();
            var start=new ProcessStartInfo(exe){UseShellExecute=false};
            if(string.Equals(Path.GetFileNameWithoutExtension(exe),"dotnet",StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(Path.GetFullPath(Environment.GetCommandLineArgs()[0]));
            start.ArgumentList.Add("--web-window");
            start.ArgumentList.Add(engine);
            start.ArgumentList.Add(site);
            using var child=Process.Start(start);
            if(child==null)throw new IOException();
        }
        catch(Exception){Error();}
    }
    private static void Error()=>MessageBox.Show(T(
        "전용 브라우저를 열거나 연결할 수 없습니다. 열려 있는 전용 창을 닫은 뒤 다시 시도하세요. 브라우저 정책에 따라 이 기능이 제한될 수 있습니다.",
        "Could not connect to the dedicated browser. Close existing Buddy browser windows and try again. Browser policy may restrict this feature.",
        "専用ブラウザーに接続できません。専用ウィンドウを閉じて再試行してください。ブラウザーのポリシーで制限されている場合があります。"),
        Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);

    internal static int Run(string engine,string site)
    {
        if(engine is not ("edge" or "chrome") || Array.IndexOf(Sites,site)<0)return 2;
        UiLanguage.Load();
        string name=Prefix+engine;
        try
        {
            using var gate=new Mutex(true,name,out bool first);
            if(!first)
            {
                for(int i=0;i<25;i++)
                {
                    if(EventWaitHandle.TryOpenExisting(name+"_"+site,out var request))
                    {
                        using(request)request.Set();
                        return 0;
                    }
                    Thread.Sleep(60);
                }
                throw new IOException();
            }
            using var chat=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_chatgpt");
            using var gemini=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_gemini");
            using var claude=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_claude");
            WaitHandle[] requests={chat,gemini,claude};
            using var browser=BrowserProcess.Start(engine,site);
            using var marker=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+"PID_"+browser.Pid);
            using var pipe=new BrowserPipe(browser.Reader,browser.Writer);
            bool connected=false,disconnected=false;
            try
            {
                using var tabs=new DedicatedTabs(pipe,AiSignals.SendBrowser);
                while(!browser.HasExited)
                {
                    try {tabs.Poll();connected=true;}
                    catch(TimeoutException) when(connected) { /* A frozen tab is not completion. */ }
                    int index=WaitHandle.WaitAny(requests,620);
                    if(index<requests.Length)
                    {
                        try {tabs.Open(Sites[index]);}
                        catch(Exception ex) when(ex is TimeoutException or InvalidOperationException)
                        {
                            // One failed request must not interrupt the other tabs.
                            new Thread(Error){IsBackground=true}.Start();
                        }
                    }
                }
            }
            catch(Exception)
            {
                // Chrome may shut down when the last pipe is closed. Never
                // drop it under an open window after a monitoring error.
                for(int i=0;i<12 && !browser.HasExited;i++)Thread.Sleep(150);
                if(!browser.HasExited)
                {
                    disconnected=true;
                    foreach(var request in requests)request.Dispose();
                    marker.Dispose();
                    Error();
                    while(!browser.HasExited)Thread.Sleep(1000);
                }
            }
            if(!connected && !disconnected)Error();
            return disconnected || !connected?1:0;
        }
        catch(Exception){Error();return 1;}
    }

    internal static void Test()
    {
        if(Run("unrecognized","claude")!=2 || Run("chrome","custom")!=2)
            throw new InvalidDataException("Unexpected browser destination");
        int pid=Environment.ProcessId;
        using(var marker=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+"PID_"+pid))
            if(!Owns(pid))throw new InvalidDataException("Browser ownership");
        DedicatedTabs.Test();
    }
}
