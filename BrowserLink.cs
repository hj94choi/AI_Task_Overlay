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
    private static string Host(string exe)=>JsonSerializer.Serialize(new {
        name=Name,description="Codex Buddy web chat status",path=exe,type="stdio",allowed_origins=new[]{Origin}
    });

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
        files.Add(Path.Combine(root,Name+".json"),Encoding.UTF8.GetBytes(Host(exe)));
        return files;
    }

    private static bool Same(string path,byte[] data)
    {
        if(!File.Exists(path))return false;
        Plain(path);
        return new FileInfo(path).Length==data.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(data);
    }

    private static void Stage(string root,string exe)
    {
        var package=Package(root,exe);
        string folder=Path.Combine(root,"Extension");
        Directory.CreateDirectory(root);
        Plain(root);
        Directory.CreateDirectory(folder);
        Plain(folder);
        // Never load unknown files or overwrite a user's modified unpacked copy.
        foreach(string entry in Directory.EnumerateFileSystemEntries(folder))
            if(!package.ContainsKey(entry))throw Conflict();
        foreach(var (path,data) in package)
            if(File.Exists(path) && !Same(path,data))throw Conflict();
        foreach(var (path,data) in package)
        {
            if(Same(path,data))continue;
            string tmp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(data);
                File.Move(tmp,path);
            }
            finally { if(File.Exists(tmp))File.Delete(tmp); }
        }
    }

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
        try { return Keys.All(Registered) && Same(Manifest,Encoding.UTF8.GetBytes(Host(Exe))); }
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
        using var gate=new System.Threading.Mutex(false,@"Local\Codex_Buddy_BrowserSetup");
        try { if(!gate.WaitOne(2000))throw Conflict(); }
        catch(System.Threading.AbandonedMutexException) {}
        try
        {
            var change=Keys.Where(key=>Registered(key)!=enable).ToArray();
            if(enable)
            {
                Directory.CreateDirectory(ProfileTransfer.Root);
                Plain(ProfileTransfer.Root);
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
            }
            catch
            {
                foreach(string key in changed)
                    if(Registered(key)==enable)SetRegistration(key,!enable);
                throw;
            }
        }
        finally {gate.ReleaseMutex();}
    }

    internal static int Command(string command)
    {
        try
        {
            if(command!="--browser-check")Configure(command=="--browser-enable");
            bool enabled=IsEnabled();
            if(enabled && !Package(Root,Exe).All(f=>Same(f.Key,f.Value)))throw Conflict();
            Console.WriteLine(enabled?"ready "+Folder:"disabled");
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
        bool simple=SimpleWeb.Enabled;
        Item(simple ? T("간편 연동 끄기","Turn off simple detection","かんたん連携をオフにする") :
            T("간편 연동 켜기…","Enable simple detection…","かんたん連携をオンにする…"),()=>{
            if(!simple && MessageBox.Show(owner,T(
                "확장 설치 없이 Chrome과 Edge 각 창의 선택된 탭에서 ChatGPT, Gemini, Claude를 감지할까요?\n\nWindows 접근성 기능으로 페이지 주소와 응답 중지 버튼을 확인합니다. 주소와 대화는 저장하지 않습니다. 켜져 있는 동안 확장 연결은 일시 중지됩니다.",
                "Detect ChatGPT, Gemini and Claude in the selected tab of each Chrome and Edge window?\n\nWindows accessibility checks the page address and stop button. No addresses or chats are saved. This pauses the optional extension.",
                "Chrome と Edge の各ウィンドウで選択中のタブから ChatGPT、Gemini、Claude を検出しますか？\n\nWindows のアクセシビリティ機能でアドレスと停止ボタンを確認します。アドレスと会話は保存しません。拡張機能の連携は一時停止します。"),
                Label,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            SimpleWeb.Set(!simple);
            disconnected();
        });
        if(simple)
        {
            if(!SimpleWeb.Running)Item(T("다시 연결","Reconnect","再接続"),()=>SimpleWeb.Set(true));
            web.DropDownItems.Add(new ToolStripMenuItem(T("끄면 확장 연동 가능","Turn off to use the extension","オフにすると拡張機能を使用できます")){Enabled=false});
            return;
        }
        web.DropDownItems.Add(new ToolStripSeparator());
        bool active=IsEnabled();
        Item(active?T("확장 폴더 및 설치 안내…","Extension folder and setup…","拡張機能フォルダーと設定…"):
            T("Chrome · Edge 연결…","Connect Chrome and Edge…","Chrome・Edge に接続…"),()=>{
            if(!active && MessageBox.Show(owner,T(
                "Chrome과 Edge의 로컬 연결을 이 Windows 사용자 계정에 등록할까요?\n\n확장을 직접 로드하면 ChatGPT, Gemini, Claude 웹사이트의 중지 버튼으로 응답 상태를 추정합니다. 대화 내용은 저장하지 않습니다.",
                "Register the local Chrome and Edge connection for this Windows user?\n\nAfter you load the extension, it estimates response status from stop buttons on ChatGPT, Gemini and Claude. It does not store chat content.",
                "この Windows ユーザーに Chrome と Edge のローカル接続を登録しますか？\n\n拡張機能を読み込むと、ChatGPT、Gemini、Claude の停止ボタンから応答状態を推定します。会話内容は保存しません。"),
                Label,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            Configure(true);
            string help=T(
                "브라우저의 확장 관리 페이지에서 개발자 모드를 켜고 ‘압축해제된 확장 프로그램을 로드합니다’를 선택하세요. 아래 폴더를 선택하고 채팅 탭을 새로고침하세요.",
                "Enable Developer mode on your extensions page, choose Load unpacked, select this folder, then refresh open chat tabs.",
                "拡張機能の管理画面でデベロッパーモードを有効にします。「パッケージ化されていない拡張機能を読み込む」で以下のフォルダーを選び、チャットを再読み込みしてください。");
            MessageBox.Show(owner,help+"\n\nchrome://extensions/   ·   edge://extensions/\n\n"+Folder,
                Label,MessageBoxButtons.OK,MessageBoxIcon.Information);
            Process.Start(new ProcessStartInfo(Folder){UseShellExecute=true});
        });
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
                manifest.GetProperty("version").GetString()!="0.6.0" ||
                manifest.GetProperty("permissions").EnumerateArray().Single().GetString()!="nativeMessaging")
                throw new InvalidDataException("Browser registration mismatch");
            string existing=Path.Combine(folder,"worker.js");
            File.WriteAllText(existing,"user edit");
            try {Stage(dir,Exe);throw new InvalidDataException("Conflict was ignored");}
            catch(IOException) when(File.ReadAllText(existing)=="user edit") {}
            Console.WriteLine("PASS browser package, fixed origin, limited permissions, repeat setup and foreign file protection");
        }
        finally { if(Directory.Exists(dir))Directory.Delete(dir,true); }
    }
}
