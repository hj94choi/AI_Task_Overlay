using System;
using System.IO;
using System.Threading;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// Opt-in is separate from portable settings. A new PC must make its own choice.
// Codex_Buddy_Link starts the same process at sign-in only for this exact marker.
internal static class SimpleWeb
{
    private const string StopName=@"Local\Codex_Buddy_Web_Stop";
    private const string ReadyName=@"Local\Codex_Buddy_Web_Ready";
    private static string Setting=>Path.Combine(ProfileTransfer.Root,"web-enabled.txt");
    internal static bool Enabled=>Selected(Setting);
    internal static bool Running
    {
        get
        {
            if(!EventWaitHandle.TryOpenExisting(ReadyName,out var ready))return false;
            using(ready)return ready.WaitOne(0);
        }
    }

    private static bool Selected(string path)
    {
        try
        {
            if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            return stream.Length==1 && stream.ReadByte()=='1';
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }

    private static void Change(string file,bool on,Func<bool> start,Action stop)
    {
        bool active=Selected(file);
        if(!active && (File.Exists(file) || Directory.Exists(file)))throw new IOException(T(
            "기존 웹 설정 파일을 확인하세요.","Check the existing web settings file.","既存のウェブ設定を確認してください。"));
        if(!on)
        {
            if(active)File.Delete(file);
            stop();
            return;
        }
        if(!active)
        {
            string root=Path.GetDirectoryName(file)!;
            Directory.CreateDirectory(root);
            if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            using var stream=File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            stream.WriteByte((byte)'1');
        }
        try
        {
            if(!start())throw new IOException(T(
                "웹 연동을 시작할 수 없습니다.","Unable to start web detection.","ウェブ連携を開始できません。"));
        }
        catch
        {
            if(!active && Selected(file))File.Delete(file);
            throw;
        }
    }

    private static bool Wait(bool expected,int limit)
    {
        long until=Environment.TickCount64+limit;
        while(Running!=expected)
        {
            if(Environment.TickCount64>=until)return false;
            Thread.Sleep(50);
        }
        return true;
    }

    internal static void Set(bool on)
    {
        using var gate=new Mutex(false,@"Local\Codex_Buddy_Web_Setup");
        try {if(!gate.WaitOne(1800))throw new IOException();}
        catch(AbandonedMutexException){}
        try
        {
            Change(Setting,on,()=>Running || (AiSignals.LaunchWatcher() && Wait(true,5000)),()=>{
                if(EventWaitHandle.TryOpenExisting(StopName,out var stop))using(stop)stop.Set();
                Wait(false,1400);
            });
        }
        finally {gate.ReleaseMutex();}
    }

    internal static int Command(string cmd)
    {
        try
        {
            if(cmd!="--web-check")BrowserLink.SelectSimple(cmd=="--web-enable");
            bool enabled=Enabled,running=Running;
            Console.WriteLine($"selected={enabled} running={running}");
            return (cmd=="--web-disable" ? !enabled && !running : enabled && running)?0:1;
        }
        catch(Exception ex){Console.Error.WriteLine(ex.Message);return 2;}
    }

    internal static int Watch()
    {
        if(!Enabled)return 0;
        using var mutex=new Mutex(true,@"Local\Codex_Buddy_Web_Worker",out bool first);
        if(!first)return 0;
        using var stop=new EventWaitHandle(false,EventResetMode.AutoReset,StopName);
        using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,ReadyName);
        using var cancel=new CancellationTokenSource();
        var token=cancel.Token;
        // Keep desktop automation on a dedicated MTA thread in this separate
        // process. A stalled browser must not block the overlay, setup or exit.
        var worker=new Thread(()=>{
            try
            {
                using var monitor=new WebMonitor(AiSignals.SendBrowser);
                ready.Set();
                while(!token.IsCancellationRequested && Enabled)
                {
                    int delay=monitor.Poll();
                    if(token.WaitHandle.WaitOne(delay))break;
                }
            }
            catch(Exception){ /* Never log browser state. */ }
        }) {IsBackground=true};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        while(worker.IsAlive && !stop.WaitOne(650) && Enabled){}
        cancel.Cancel();
        bool finished=worker.Join(600);
        ready.Reset();
        return finished?0:1;
    }

    internal static void Test()
    {
        var dir=Directory.CreateTempSubdirectory("BuddySimpleWeb-");
        try
        {
            string path=Path.Combine(dir.FullName,"web-enabled.txt");
            int calls=0;
            bool Start(){calls++;return Selected(path);}
            static void Assert(bool ok){if(!ok)throw new InvalidDataException("Web opt-in test failed");}
            Assert(!Selected(path) && calls==0);
            try { Change(path,true,()=>false,()=>{});Assert(false); } catch(IOException){}
            Assert(!File.Exists(path));
            Change(path,true,Start,()=>{});
            Assert(Selected(path)&&calls==1);
            Change(path,false,Start,()=>calls++);
            Assert(!File.Exists(path)&&calls==2);
            File.WriteAllText(path,"other");
            try{Change(path,true,Start,()=>{});Assert(false);}catch(IOException){}
            Assert(!Selected(path)&&File.ReadAllText(path)=="other"&&calls==2);
            WebMonitor.Test();
            Console.WriteLine("PASS opt in/out, startup rollback, foreign settings, selected web tabs and stale task cleanup");
        }
        finally {dir.Delete(true);}
    }
}
