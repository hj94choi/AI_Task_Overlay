using System;
using System.Collections.Generic;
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
        if(args is ["--web-window",..])return 2;
        if(args is ["--web-watch"])return SimpleWeb.Watch();
        if(args.Length==1 && args[0] is "--web-enable" or "--web-check" or "--web-disable")
            return SimpleWeb.Command(args[0]);
        if(args.Length>0 && args[0].StartsWith("chrome-extension://",StringComparison.Ordinal))
            return BrowserHost.Run(args);
        if(args.Length==1 && args[0] is "--browser-enable" or "--browser-check" or "--browser-disable")
            return BrowserLink.Command(args[0]);
        if(args.Length>0 && args[0] is "--ai-event" or "--ai-hook")
            return AiSignals.Run(args);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        if(args is ["--browser-guide"])return BrowserGuide.Run();
        if(args is ["--controller"])return AiController.Run();
        try
        {
            if(args.Length>0 && args[0]=="--hit-backstop") return HitTest.Backstop(args);
            bool check=args.Length==1 && args[0]=="--check-startup";
            bool linked=args.Length==1 && args[0]=="--linked";
            bool external=args is ["--external"];
            if(args.Length!=0 && !check && !linked && !external) return Verify(args);
            UiLanguage.Load();
            using var mutex = new Mutex(true, Instance, out bool first);
            if (!first)
            {
                if (!linked && !external && EventWaitHandle.TryOpenExisting(Instance+"_Show",out var show))
                    using(show) show.Set();
                return 0;
            }
            using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Show");
            using var quit=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Exit");
            using var attached=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_Attached");
            using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Instance+"_Ready");
            ready.Reset();
            // Listen before decoding the sprite sheet. A short task may finish
            // before a cold-starting overlay receives its first paint message.
            var pending=new Queue<AiSignal>();
            Overlay? receiver=null;
            using var signals=new AiSignals(message=>
            {
                lock(pending)
                {
                    if(receiver!=null)receiver.PostSignal(message);
                    else if(pending.Count<512)pending.Enqueue(message);
                }
            });
            PetSprites.Load(allowOverride:true);
            using var overlay = new Overlay(SessionsFolder,external:external);
            if(check) WindowTest.CheckStartup(overlay);
            _ = overlay.Handle;
            overlay.Shown+=(_,_)=>{
                lock(pending)
                {
                    receiver=overlay;
                    while(pending.TryDequeue(out var message))overlay.PostSignal(message);
                }
                ready.Set();
            };
            overlay.FormClosed+=(_,_)=>ready.Reset();
            var closeListener = ThreadPool.RegisterWaitForSingleObject(quit,
                (_,_) => overlay.PostExit(),null,-1,false);
            var attachListener = ThreadPool.RegisterWaitForSingleObject(attached,
                (_,_) => overlay.PostAttach(),null,-1,false);
            var listener = ThreadPool.RegisterWaitForSingleObject(signal,
                (_,_) => overlay.PostRestore(),null,-1,false);
            try { Application.Run(overlay); return 0; }
            finally { listener.Unregister(null);closeListener.Unregister(null);attachListener.Unregister(null); }
        }
        catch (Exception ex)
        {
            if (args.Length>0) Console.Error.WriteLine(ex);
            else MessageBox.Show(UiLanguage.T("캐릭터를 열 수 없습니다.","Could not open the character.","キャラクターを開けません。")+"\n"+ex.Message,"AI Task Overlay");
            return 1;
        }
    }

    private static int Verify(string[] args)
    {
        if(args is ["--export-settings",var output])
        {
            PetSprites.Load(allowOverride:true);
            using var cues=new CharacterSounds(ProfileTransfer.ActiveDirectory(ProfileTransfer.Root),false);
            var display=OverlayOptions.Load(Path.Combine(ProfileTransfer.Root,"preferences.json"),strict:true);
            var native=new TaskSound(Path.Combine(CodexHome,"config.toml"));
            ProfileTransfer.Export(output,cues,options:display.Portable(native));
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
            case "--preset-preview": BadgePreview.Presets(args[1]);return 0;
            case "--motion-preview": BadgePreview.Motion(args[1]);return 0;
            case "--badge-preview": BadgePreview.Save(args[1]);return 0;
            case "--test":
                var allowed=new HashSet<string>(StringComparer.Ordinal) {
                    "Browser.manifest.json","Browser.detect.js","Browser.worker.js",
                    "Browser.status.html","Browser.status.js","Browser.status.css"
                };
                if(!allowed.SetEquals(typeof(Program).Assembly.GetManifestResourceNames()) ||
                    PetSprites.Source!="builtin" || PetSprites.ExportPet().Png!=null)
                    throw new InvalidDataException("Unexpected resources or custom pet in stock build.");
                Console.WriteLine("PASS built-in cat and exact resource inventory");
                Activity.Test();
                AiActivity.Test();
                AiSignals.Test();
                AiHooks.Test();
                UiLanguage.Test();
                ControllerSettingsTests.Run();
                BrowserLink.Test();
                BrowserHostTests.Run();
                SimpleWeb.Test();
                BadgePreview.Test();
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
            case "--guide-test" when args.Length==2: return GuideFrame.VerifyFrame(args[1]);
            default: return 2;
        }
    }
}
