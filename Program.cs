using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Codex_Buddy;

internal static class Program
{
    private const string Instance = @"Local\Codex_Buddy_Desktop";
    public static string CodexHome
    {
        get
        {
            string? home = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (string.IsNullOrWhiteSpace(home) || !Path.IsPathFullyQualified(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
            return home;
        }
    }
    public static string SessionsFolder => Path.Combine(CodexHome,"sessions");

    [STAThread]
    public static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        try
        {
            if(args.Length>0 && args[0]=="--hit-backstop") return HitTest.Backstop(args);
            bool check=args.Length==1 && args[0]=="--check-startup";
            bool linked=args.Length==1 && args[0]=="--linked";
            if(args.Length!=0 && !check && !linked) return Verify(args);
            using var mutex = new Mutex(true, Instance, out bool first);
            if (!first)
            {
                if (!linked && EventWaitHandle.TryOpenExisting(Instance+"_Show",out var show))
                    using(show) show.Set();
                return 0;
            }
            using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Show");
            using var quit=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Exit");
            using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Instance+"_Ready");
            ready.Reset();
            PetSprites.Load(allowOverride:true);
            using var overlay = new Overlay(SessionsFolder);
            if(check) WindowTest.CheckStartup(overlay);
            _ = overlay.Handle;
            overlay.Shown+=(_,_)=>ready.Set();
            overlay.FormClosed+=(_,_)=>ready.Reset();
            var closeListener = ThreadPool.RegisterWaitForSingleObject(quit,
                (_,_) => overlay.PostExit(),null,-1,true);
            var listener = ThreadPool.RegisterWaitForSingleObject(signal,
                (_,_) => overlay.PostRestore(),null,-1,false);
            try { Application.Run(overlay); return 0; }
            finally { listener.Unregister(null);closeListener.Unregister(null); }
        }
        catch (Exception ex)
        {
            if (args.Length>0) Console.Error.WriteLine(ex);
            else MessageBox.Show("캐릭터를 열 수 없습니다.\n"+ex.Message,"Codex Buddy");
            return 1;
        }
    }

    private static int Verify(string[] args)
    {
        if(args is ["--export-settings",var output])
        {
            PetSprites.Load(allowOverride:true);
            using var cues=new CharacterSounds(ProfileTransfer.ActiveDirectory(ProfileTransfer.Root),false);
            ProfileTransfer.Export(output,cues);
            Console.WriteLine("Settings exported.");
            return 0;
        }
        PetSprites.Load();
        switch(args[0])
        {
            case "--sound-check":
                string selected=new TaskSound(Path.Combine(CodexHome,"config.toml")).Diagnostic();
                Console.WriteLine("Task sound selection = "+selected);
                return selected=="unsupported"?1:0;
            case "--icon": PetSprites.MakeIcon(args[1]); return 0;
            case "--preview": PetSprites.Preview(args[1]);return 0;
            case "--test":
                Activity.Test();
                TaskSound.Test();
                CharacterSounds.Test();
                PetSprites.Test();
                ProfileTransferTests.Run();
                TransferFileTests.Run();
                WindowTest.CheckStatusEdges();
                foreach(var pose in Enum.GetValues<Pose>())
                {
                    for(int i=0;i<8000;i+=41)
                    {
                        var f=PetSprites.Frame(pose,i,true);
                        if(f.nextMs<=0) throw new InvalidDataException("frame cadence");
                    }
                    if(PetSprites.Frame(pose,400,false).nextMs!=0) throw new InvalidDataException("reduced motion");
                }
                MonitorTests.Run();
                Console.WriteLine("PASS: status transitions, atlas frames, moving and still playback, session monitoring");
                return 0;
            case "--observe":
                using (var ready = new ManualResetEventSlim())
                using (var tracker = new SessionMonitor(SessionsFolder))
                {
                    var timer=Stopwatch.StartNew();
                    tracker.Changed += sample =>
                    {
                        Console.WriteLine($"{timer.ElapsedMilliseconds} ms | {sample}");
                        ready.Set();
                    };
                    tracker.Start();
                    if(!ready.Wait(15000)) return 4;
                }
                return 0;
            case "--window-test": return WindowTest.Run();
            default: return 2;
        }
    }
}
