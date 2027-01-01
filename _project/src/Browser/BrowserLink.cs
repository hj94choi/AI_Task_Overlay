using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Win32;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// Only the companion's user-scoped native host is registered. Browser
// profiles, extension preferences and enterprise policies are never edited.
internal static class BrowserLink
{
    internal const string Origin="chrome-extension://gdgbjnlanjoaakemigmlkjdilcmnepjj/";
    private const string Name="com.codex_buddy.web";
    private static readonly string[] Keys={
        @"Software\Google\Chrome\NativeMessagingHosts\"+Name,
        @"Software\Microsoft\Edge\NativeMessagingHosts\"+Name
    };
    private static readonly string[] Assets={"manifest.json","worker.js","detect.js","status.html","status.css","status.js"};
    private static string Root=>Path.Combine(ProfileTransfer.Root,"Browser");
    private static string Folder=>Path.Combine(Root,"Extension");
    private static string Manifest=>Path.Combine(Root,Name+".json");
    private static string Exe=>Environment.ProcessPath??throw new IOException();
    private static string Label=>T("웹 브라우저","Web browser","ウェブブラウザー");
    // Existing installations keep their native host ID, extension key and executable path.
    private const string Title="AI Task Overlay";
    private const string PreviousTitle="Task Pori";
    private const string LegacyTitle="Codex Buddy";
    private static byte[] Host(string exe,string title=Title)=>JsonSerializer.SerializeToUtf8Bytes(new {
        name=Name,description=title+" web chat status",path=exe,type="stdio",allowed_origins=new[]{Origin}
    });
    private static bool PreviousHost(string path,string exe)=>
        Same(path,Host(exe,PreviousTitle)) || Same(path,Host(exe,LegacyTitle));

    private static IOException Conflict()=>new(T(
        "다른 설치 파일이나 연결 설정이 있어 변경하지 않았습니다. 기존 폴더와 등록 경로를 확인해 주세요.",
        "A different setup already exists. Check the extension folder and native host registration.",
        "異なる設定が見つかりました。拡張機能のフォルダーと登録先を確認してください。"));
    private static void Plain(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw Conflict();
    }

    private static Dictionary<string,byte[]> Package(string root,string exe)
    {
        var files=new Dictionary<string,byte[]>();
        foreach(string name in Assets)
        {
            using var source=typeof(BrowserLink).Assembly.GetManifestResourceStream("Browser."+name)
                ??throw new InvalidDataException(name);
            using var data=new MemoryStream();
            source.CopyTo(data);
            files.Add(Path.Combine(root,"Extension",name),data.ToArray());
        }
        files.Add(Path.Combine(root,Name+".json"),Host(exe));
        return files;
    }

    private static bool Same(string path,byte[] data)
    {
        if(!File.Exists(path))return false;
        Plain(path);
        return new FileInfo(path).Length==data.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(data);
    }

    // Allow only exact published bytes for this filename. A partial upgrade may
    // contain a mix of 0.6.0, 0.9.0, 0.10.x, 0.11.0, 0.12.0, 0.13.x and the new package.
    private static bool Stock(string path,string exe,string? backup=null)
    {
        string name=Path.GetFileName(path);
        string source=backup??path;
        if(name==Name+".json")return PreviousHost(source,exe);
        if(!Assets.Contains(name) || new FileInfo(source).Length>65536)return false;
        Plain(source);
        string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(source)));
        return name switch
        {
            "manifest.json"=>hash is "B1B60DD85592B1BA2447B29B27E682B39E09AD2F8DF6E43FE814299BE499899E"
                                  or "5A2D02CBBE4EFD226D6D5D63D5E805FC0AC29BD5DFFCCF32431FEEF8C4F7F8BD"
                                  or "3464030265F2F73BDAD079CA5165AFC2BCB2B8B467080BC1E9A1CE23C6492041"
                                  or "7CA805A9E535972A37AB429D08B8D3BBFC590828B297B18234AAFD19FC0880CE"
                                  or "77C7332F9374C09F0A4641C7D23E8C72C16D62289FE537FBA9A2E58D608452FF"
                                  or "243F304B7E0BEAC94CDC442F0FB47A8F41C8380E0645608CCE3A48FA8A54D7AA"
                                  or "39529F41D64C7946A200CB7383138AAE515C8A4C4BC3F8D9B8EE98D66C22317C"
                                  or "ED04828E6EBFCC14D9F81FD19B6D0C811A6F448B13A4FF60E0E10D753B325B99"
                                  or "E8B4C927F69DFEEBF010EE428A41CA9DFB16C6AD8F363E998000A615CB2BCBE0",
            "status.js"=>hash is "6E95F09C1F9DBCF66C76FFBCD2B2E931213451CB2FF1E71EF58C4C65C5449CF8"
                              or "F45EE97250693750ADF69727671E63C528CED876928C3D638FDF63EE2F6D8019"
                              or "99548AA54C23581F59637B600CB338DF80A0003A61071862BBA0639D67294B06"
                              or "93254C50DF126A32E72910A1BE70ECD8454F5ED91EE2EC144AFA7C4A3B305042"
                              or "66D22665C3D5290A781593288EECAE2B40ABC61E9493437AF9CCB015AB0323DB",
            "worker.js"=>hash is "F15591F8E55E19E898A7DC9C38FDE6F3E8E0661783E83C523DD6263D0CF2D849"
                              or "B001D38EBABD1D0EB7534AF0A7D4332E9A189247935ED88E1C1C46F411E1AD86",
            "status.html"=>hash is "C9CEAB7A288FB1769D9635C12F10D93858C6F9C599B343164557837174BC74FE"
                                or "E19F3364DF214AEDD1E7284134CF575CE619929660FDCC3881FF0DBF9453E284"
                                or "B77C3E86F0A94474C9A24C91ECF4AB5F967631E9CB3D867A20E4B360FA092D1A"
                                or "34536638BD89E41D64F466E63F9597AC627AB9C4DE2D8B768CD35C6DDB46C883"
                                or "739D7DF095EB58989E18F87C3A742BE7230151B128BEBA1FE9B786B4CCB4D960",
            "status.css"=>hash is "F7E68DE76CC4EE4710477FD731BCE73E27E5E21F40547928F8275D4758AB32F5"
                               or "3CF4F965BE140901AACE2743D16085E2DA1CC4EF0D120B7EEF3E563233D9735D"
                               or "BA493B9E26F1FFB1F8B9F00F33B109B525E29F7B0C85806D7B356C68CB1EFB66"
                               or "D9ED241D0FDFDC3502EC783BD4B7DFDAE68B656F72E03BC2EAFA3CD47FEA6B39"
                               or "16FEDDDA972075642BB12804EB39C68D6227F1BDF86E045BCD3B8F27BEE9ACBC",
            "detect.js"=>hash=="B5331D1F0ABB69AEF678E0B79C6369FC356A7269A254F12A0E3037CC92602A2D",
            _=>false
        };
    }

    private static void Stage(string root,string exe)
    {
        var package=Package(root,exe);
        string folder=Path.Combine(root,"Extension");
        Directory.CreateDirectory(root);
        Plain(root);
        Directory.CreateDirectory(folder);
        Plain(folder);
        foreach(string entry in Directory.EnumerateFileSystemEntries(folder))
            if(!package.ContainsKey(entry) || !File.Exists(entry))throw Conflict();
        var changes=new List<(string path,byte[] data,bool replace)>();
        foreach(var (path,data) in package)
        {
            if(Same(path,data))continue;
            bool replace=File.Exists(path);
            if(Directory.Exists(path) || (replace && !Stock(path,exe)))throw Conflict();
            changes.Add((path,data,replace));
        }
        var written=new Stack<(string path,byte[] data,string? backup)>();
        try
        {
            foreach(var (path,data,replace) in changes)
            {
                string tmp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
                string? backup=replace?tmp+".bak":null;
                try
                {
                    using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(data);
                    if(replace)
                    {
                        if(!Stock(path,exe))throw Conflict();
                        File.Replace(tmp,path,backup);
                    }
                    else File.Move(tmp,path);
                    written.Push((path,data,backup));
                    // If another writer changed the file after the preflight,
                    // restore the actual bytes captured by File.Replace.
                    if(backup!=null && !Stock(path,exe,backup))throw Conflict();
                }
                finally { if(File.Exists(tmp))File.Delete(tmp); }
            }
            if(package.Any(f=>!Same(f.Key,f.Value)))throw Conflict();
        }
        catch
        {
            foreach(var (path,data,backup) in written)
            {
                if(!Same(path,data))continue;
                if(backup==null)File.Delete(path);
                else File.Replace(backup,path,null);
            }
            throw;
        }
        foreach(var entry in written)if(entry.backup!=null)File.Delete(entry.backup);
    }

    // An existing accessibility watcher stays available until a verified
    // extension sends its first valid native message. Do not count both.
    private static string SwitchFile=>Path.Combine(Root,"extension-pending.txt");
    // Stable handoff token shared with older native hosts, not a display label.
    private static readonly byte[] Request=Encoding.UTF8.GetBytes(LegacyTitle+" extension v1");
    internal static bool Pending
    {
        get { try {return Same(SwitchFile,Request);}catch{return false;} }
    }
    private static void CheckSwitch(string path)
    {
        if(Directory.Exists(path) || (File.Exists(path) && !Same(path,Request)))throw Conflict();
    }
    private static void RequestSwitch(string path,bool on)
    {
        CheckSwitch(path);
        if(!on)
        {
            if(File.Exists(path))File.Delete(path);
        }
        else if(!File.Exists(path))
        {
            using var file=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            file.Write(Request);
        }
    }
    private static void Exclusive(Action action)
    {
        using var gate=new System.Threading.Mutex(false,@"Local\Codex_Buddy_BrowserSetup");
        try {if(!gate.WaitOne(4500))throw Conflict();}
        catch(System.Threading.AbandonedMutexException){}
        try {action();}
        finally {gate.ReleaseMutex();}
    }
    internal static void SelectSimple(bool on)
    {
        Exclusive(()=>{
            if(Pending)RequestSwitch(SwitchFile,false);
            SimpleWeb.Set(on);
        });
    }
    internal static bool Confirm()
    {
        try
        {
            Exclusive(()=>{
                if(!IsEnabled())throw Conflict();
                if(SimpleWeb.Enabled)
                {
                    if(!Pending)throw Conflict();
                    SimpleWeb.Set(false);
                }
                if(Pending)RequestSwitch(SwitchFile,false);
            });
            BrowserGuide.Signal();
            return true;
        }
        catch{return false;}
    }
    internal static string ExtensionFolder=>Folder;
    internal static bool Prepared()=>IsEnabled() && Package(Root,Exe).All(f=>Same(f.Key,f.Value)) &&
        Directory.EnumerateFileSystemEntries(Folder).Count()==Assets.Length;

    // Return false only for a missing key. Foreign or ambiguous values are a conflict.
    private static bool Registered(string path)
    {
        using var key=Registry.CurrentUser.OpenSubKey(path);
        if(key==null)return false;
        if(key.ValueCount!=1 || key.SubKeyCount!=0 || key.GetValue("") is not string value ||
            key.GetValueKind("")!=RegistryValueKind.String ||
            !string.Equals(value,Manifest,StringComparison.OrdinalIgnoreCase))throw Conflict();
        return true;
    }

    internal static bool IsEnabled()
    {
        try { return Keys.All(Registered) && (Same(Manifest,Host(Exe)) || PreviousHost(Manifest,Exe)); }
        catch { return false; }
    }

    private static void SetRegistration(string path,bool enable)
    {
        if(enable)
        {
            using var key=Registry.CurrentUser.CreateSubKey(path,true);
            if(key.ValueCount!=0 || key.SubKeyCount!=0)throw Conflict();
            key.SetValue("",Manifest,RegistryValueKind.String);
        }
        else if(Registered(path))Registry.CurrentUser.DeleteSubKey(path);
    }

    private static void Configure(bool enable)
    {
        if(!string.Equals(Path.GetFileName(Exe),"Codex_Buddy.exe",StringComparison.OrdinalIgnoreCase))
            throw Conflict();
        Exclusive(()=>
        {
            var change=Keys.Where(key=>Registered(key)!=enable).ToArray();
            if(enable)
            {
                Directory.CreateDirectory(ProfileTransfer.Root);
                Plain(ProfileTransfer.Root);
                CheckSwitch(SwitchFile);
                Stage(Root,Exe);
            }
            var changed=new Stack<string>();
            try
            {
                foreach(string key in change)
                {
                    SetRegistration(key,enable);
                    changed.Push(key);
                }
                if(enable?!IsEnabled():Keys.Any(Registered))throw Conflict();
                if(enable || Pending)RequestSwitch(SwitchFile,enable && SimpleWeb.Enabled);
            }
            catch
            {
                foreach(string key in changed)
                    if(Registered(key)==enable)SetRegistration(key,!enable);
                throw;
            }
        });
    }

    internal static int Command(string command)
    {
        try
        {
            if(command!="--browser-check")Configure(command=="--browser-enable");
            bool enabled=IsEnabled();
            if(enabled && !Prepared())throw Conflict();
            Console.WriteLine(enabled?"prepared "+Folder+" pending="+Pending:"disabled");
            return enabled==(command!="--browser-disable")?0:1;
        }
        catch(Exception ex){Console.Error.WriteLine(ex.Message);return 2;}
    }

    internal static void Populate(ToolStripMenuItem providers,Form owner,Action disconnected)
    {
        var web=new ToolStripMenuItem(Label);
        providers.DropDownItems.Add(new ToolStripSeparator());
        providers.DropDownItems.Add(web);
        void Item(string text,Action action)
        {
            var item=new ToolStripMenuItem(text);
            item.Click+=(_,_)=>owner.BeginInvoke((Action)(()=>{
                if(owner.IsDisposed)return;
                try { action(); }
                catch(Exception ex){ MessageBox.Show(owner,ex.Message,Label,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            }));
            web.DropDownItems.Add(item);
        }
        Item(T("확장 프로그램 설치…","Set up extension…","拡張機能を設定…"),()=>{
            Configure(true);
            BrowserGuide.Open();
        });
        bool active=IsEnabled();
        bool simple=SimpleWeb.Enabled;
        if(active)
        {
            web.DropDownItems.Add(new ToolStripMenuItem(Pending ?
                T("확장 연결 대기 · 간편 연동 중","Awaiting extension · Simple detection on","接続待ち · かんたん連携中"):
                simple ? T("확장 일시 중지","Extension paused","拡張機能は一時停止中"):
                T("PC 연결 준비됨","Desktop host ready","PC の準備完了")){Enabled=false});
            Item(T("확장 폴더 열기","Open extension folder","拡張機能フォルダーを開く"),
                ()=>Process.Start(new ProcessStartInfo(Folder){UseShellExecute=true}));
        }
        web.DropDownItems.Add(new ToolStripSeparator());
        Item(simple ? T("간편 연동 끄기","Turn off simple detection","かんたん連携をオフにする") :
            T("간편 연동 켜기…","Enable simple detection…","かんたん連携をオンにする…"),()=>{
            if(!simple && MessageBox.Show(owner,T(
                "확장 설치 없이 Chrome과 Edge 각 창의 선택된 탭에서 ChatGPT, Gemini, Claude를 감지할까요?\n\nWindows 접근성 기능으로 페이지 주소와 응답 중지 버튼을 확인합니다. 주소와 대화는 저장하지 않습니다. 켜져 있는 동안 확장 연결은 일시 중지됩니다.",
                "Detect ChatGPT, Gemini and Claude in the selected tab of each Chrome and Edge window?\n\nWindows accessibility checks the page address and stop button. No addresses or chats are saved. This pauses the extension.",
                "Chrome と Edge の各ウィンドウで選択中のタブから ChatGPT、Gemini、Claude を検出しますか？\n\nWindows のアクセシビリティ機能でアドレスと停止ボタンを確認します。アドレスと会話は保存しません。拡張機能の連携は一時停止します。"),
                Label,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            SelectSimple(!simple);
            disconnected();
        });
        if(simple && !SimpleWeb.Running)Item(T("다시 연결","Reconnect","再接続"),()=>SimpleWeb.Set(true));
        if(active || Keys.Any(HasEntry))Item(T("로컬 연결 해제…","Disconnect local host…","ローカル接続を解除…"),()=>{
            if(MessageBox.Show(owner,T(
                "Chrome과 Edge 연결을 해제할까요? 브라우저에서 확장 프로그램도 직접 삭제해 주세요.",
                "Disconnect Chrome and Edge? Remove the extension in your browsers as well.",
                "Chrome と Edge の接続を解除しますか？ブラウザー側でも拡張機能を削除してください。"),
                Label,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            Configure(false);
            disconnected();
        });
    }

    private static bool HasEntry(string key)
    {
        try {return Registered(key);}catch{return false;}
    }

    private static void TestUpgrade(string dir,string folder)
    {
        var current=Package(dir,Exe);
        string manifest=Path.Combine(folder,"manifest.json");
        string script=Path.Combine(folder,"status.js");
        string extra=Path.Combine(folder,"unexpected.txt");
        string native=Path.Combine(dir,Name+".json");
        // Model a partial upgrade. The historical manifest and host
        // retain the old titles. The current popup stays in place.
        byte[] Legacy(string version,string title=LegacyTitle)=>Encoding.UTF8.GetBytes(
            Encoding.UTF8.GetString(current[manifest]).Replace("0.13.2",version).Replace(Title,title));
        void Reject()
        {
            var before=Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories)
                .ToDictionary(path=>path,File.ReadAllBytes);
            try {Stage(dir,Exe);throw new InvalidDataException("Unsafe extension upgrade");}
            catch(IOException) {}
            if(before.Any(f=>!Same(f.Key,f.Value)) ||
                Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories).Count()!=before.Count)
                throw new InvalidDataException("Rejected extension upgrade changed files");
        }
        File.WriteAllBytes(manifest,Legacy("0.9.1")); // No such published extension.
        Reject();
        File.WriteAllBytes(manifest,Legacy("0.9.0"));
        File.WriteAllBytes(script,Legacy("0.6.0")); // Recognized bytes, wrong name.
        Reject();
        File.WriteAllBytes(script,current[script]);
        File.AppendAllText(script," ");
        Reject();
        File.WriteAllBytes(script,current[script]);
        File.WriteAllText(extra,"user file");
        Reject();
        File.Delete(extra);
        File.WriteAllBytes(manifest,Legacy("0.11.0")); // Wrong product for that version.
        Reject();
        File.WriteAllBytes(manifest,Legacy("0.13.1",Title));
        File.AppendAllText(manifest," ");
        Reject();
        foreach(string version in new[]{"0.13.1","0.13.0","0.12.0","0.11.0","0.10.2","0.6.0","0.9.0","0.10.0","0.10.1"})
        {
            string title=version switch { "0.13.1" or "0.13.0" or "0.12.0"=>Title, "0.11.0"=>PreviousTitle, _=>LegacyTitle };
            File.WriteAllBytes(manifest,Legacy(version,title));
            if(version=="0.13.0")
            {
                string detector=Path.Combine(folder,"detect.js");
                byte[] prior=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(current[detector])
                    .Replace("'생성 중단하기', ",""));
                File.WriteAllBytes(detector,prior);
                if(!Stock(detector,Exe))throw new InvalidDataException("Unexpected 0.13.0 detector fixture");
                File.AppendAllText(detector," ");
                Reject();
                File.WriteAllBytes(detector,prior);
            }
            if(version is "0.11.0" or "0.10.2")
            {
                File.WriteAllBytes(native,Host(Exe+".foreign",title));
                Reject();
                File.WriteAllBytes(native,Host(Exe,title));
                File.AppendAllText(native," ");
                Reject();
                File.WriteAllBytes(native,Host(Exe,title));
                if(version=="0.11.0")
                {
                    foreach(string path in current.Keys)
                    {
                        // Stage skips identical assets. Do not add development hashes to
                        // the stock list just to simulate a historical package.
                        bool unchanged=Path.GetFileName(path) is "status.html" or "status.css" or "status.js" or "detect.js";
                        if(!(unchanged?Same(path,current[path]):Stock(path,Exe)))
                            throw new InvalidDataException("Unexpected upgrade resource: "+Path.GetFileName(path));
                        byte[] original=File.ReadAllBytes(path);
                        File.AppendAllText(path," ");
                        Reject();
                        File.WriteAllBytes(path,original);
                    }
                }
                // Lock the final file to exercise rollback of the extension and host together.
                using(var locked=File.Open(native,FileMode.Open,FileAccess.Read,FileShare.Read))Reject();
            }
            using(var locked=File.Open(manifest,FileMode.Open,FileAccess.Read,FileShare.Read))Reject();
            Stage(dir,Exe);
            if(current.Any(f=>!Same(f.Key,f.Value)))throw new InvalidDataException("Incomplete extension upgrade");
        }
    }

    internal static void Test()
    {
        string dir=Path.Combine(Path.GetTempPath(),"BuddyWeb_"+Guid.NewGuid().ToString("N"));
        try
        {
            Stage(dir,Exe);
            Stage(dir,Exe);
            string folder=Path.Combine(dir,"Extension");
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder,"manifest.json")));
            var manifest=doc.RootElement;
            byte[] hash=SHA256.HashData(Convert.FromBase64String(manifest.GetProperty("key").GetString()!));
            string id=new string(hash.Take(16).SelectMany(b=>new[]{(char)('a'+(b>>4)),(char)('a'+(b&15))}).ToArray());
            using var host=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,Name+".json")));
            if(Origin!="chrome-extension://"+id+"/" ||
                host.RootElement.GetProperty("allowed_origins").EnumerateArray().Single().GetString()!=Origin ||
                host.RootElement.GetProperty("description").GetString()!="AI Task Overlay web chat status" ||
                manifest.GetProperty("name").GetString()!="AI Task Overlay" ||
                manifest.GetProperty("version").GetString()!="0.13.2" ||
                manifest.GetProperty("permissions").EnumerateArray().Single().GetString()!="nativeMessaging")
                throw new InvalidDataException("Browser registration mismatch");
            TestUpgrade(dir,folder);
            string marker=Path.Combine(dir,"handoff.txt");
            File.WriteAllBytes(marker,"Codex Buddy extension v1"u8.ToArray());
            RequestSwitch(marker,true);
            RequestSwitch(marker,true);
            if(!Same(marker,Request))throw new InvalidDataException("pending switch");
            RequestSwitch(marker,false);
            if(File.Exists(marker))throw new InvalidDataException("unexpected switch");
            RequestSwitch(marker,true);
            if(!Same(marker,Request))throw new InvalidDataException("new switch");
            RequestSwitch(marker,false);
            File.WriteAllText(marker,"unknown");
            try {RequestSwitch(marker,true);throw new InvalidDataException("unknown marker");}
            catch(IOException) when(File.ReadAllText(marker)=="unknown"){}
            BrowserGuide.Test();
            string existing=Path.Combine(folder,"worker.js");
            File.WriteAllText(existing,"user edit");
            try {Stage(dir,Exe);throw new InvalidDataException("Conflict was ignored");}
            catch(IOException) when(File.ReadAllText(existing)=="user edit") {}
            Console.WriteLine("PASS browser package, fixed origin, limited permissions, repeat setup, mixed upgrades and foreign file protection");
        }
        finally { if(Directory.Exists(dir))Directory.Delete(dir,true); }
    }
}
