using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// The service owns authentication. We only dispatch a fixed public HTTPS
// destination to a browser chosen by the user, never an account or token.
internal sealed partial class AiController : GuideFrame
{
    private static string Title=>T("AI 컨트롤러","AI controller","AI コントローラー");
    internal static string MenuTitle=>Title+"…";
    private static readonly AiSite[] Sites=Enum.GetValues<AiSite>();
    private readonly ControllerSettings settings;
    private readonly Action<AiSite,SiteBrowser> launch;
    private readonly Dictionary<AiSite,ComboBox> browsers=new();
    private readonly Dictionary<AiSite,CheckBox> included=new();
    private readonly Dictionary<AiSite,Button> actions=new();
    private readonly Button openGroup;
    private readonly Label status;
    private bool refreshing;

    private AiController(ControllerSettings settings,Action<AiSite,SiteBrowser> launch,bool test)
        :base(Title,test,488,false)
    {
        this.settings=settings;
        this.launch=launch;
        Line(T("구독 계정으로 사용하기","Use your subscription","契約中のアカウントを使う"),8,34,true);
        Line(T("평소 쓰는 브라우저를 선택하고 공식 사이트에서 로그인하세요. 이미 로그인했다면 바로 사용할 수 있습니다.",
            "Choose your usual browser and sign in on the official site. If signed in, you can start right away.",
            "いつものブラウザーを選び、公式サイトでログインしてください。ログイン済みならそのまま使えます。"),44,52).ForeColor=Color.DimGray;
        string open=T("로그인 / 열기","Sign in / Open","ログイン / 開く");
        string browserName=T("브라우저","Browser","ブラウザー");
        int y=106;
        foreach(var site in Sites)
        {
            Line(site.ToString(),y,23,true).Width=148;
            var host=Line(new Uri(ControllerSettings.Url(site)).Host,y+23,24);
            host.Width=148;
            host.ForeColor=Color.DimGray;
            var choice=new ComboBox {
                Bounds=new Rectangle(176,y+10,110,32),DropDownStyle=ComboBoxStyle.DropDownList,
                FlatStyle=FlatStyle.Flat,BackColor=Paper,ForeColor=Ink,AccessibleName=site+" "+browserName
            };
            choice.Items.AddRange(new object[]{T("기본 브라우저","Default","既定"),"Chrome","Edge"});
            browsers.Add(site,choice);
            content.Controls.Add(choice);
            var button=ActionButton(open,296,y+3,126,40,()=>OpenOne(site));
            button.AccessibleName=site+" "+open;
            actions.Add(site,button);
            y+=62;
        }
        Line(T("함께 열 사이트","Open together","まとめて開くサイト"),300,30,true);
        int x=22;
        foreach(var site in Sites)
        {
            var item=new CheckBox {Text=site.ToString(),Bounds=new Rectangle(x,333,128,32),Cursor=Cursors.Hand};
            content.Controls.Add(item);
            included.Add(site,item);
            x+=136;
        }
        openGroup=ActionButton(T("선택한 사이트 모두 열기","Open selected sites","選択したサイトを開く"),22,378,400,42,OpenGroup);
        status=Line(T("설정은 자동 저장되고 로그인은 브라우저가 관리합니다.",
            "Preferences save on this PC. Your browser manages sign-in.",
            "設定はこの PC に保存されます。ログインはブラウザーが管理します。"),427,48);
        status.AccessibleRole=AccessibleRole.StatusBar;
        status.ForeColor=Color.DimGray;
        RefreshChoices();
        foreach(var site in Sites)
        {
            browsers[site].SelectedIndexChanged+=(_,_)=>SaveChoice(site);
            included[site].CheckedChanged+=(_,_)=>SaveChoice(site);
        }
        FinishLayout();
    }

    private void RefreshChoices()
    {
        refreshing=true;
        try
        {
            foreach(var site in Sites)
            {
                bool current=site==settings.Current;
                actions[site].BackColor=current?Accent:Paper;
                actions[site].ForeColor=current?Color.White:Ink;
                browsers[site].SelectedIndex=(int)settings.Browser(site);
                included[site].Checked=settings.Included(site);
            }
            openGroup.Enabled=Sites.Any(settings.Included);
        }
        finally {refreshing=false;}
    }

    private void Report(string text,bool error=false)
    {
        status.ForeColor=error?Color.FromArgb(158,42,30):Accent;
        status.Text=text;
    }

    private bool SaveChoice(AiSite site)
    {
        if(refreshing)return false;
        try
        {
            settings.Save(site,(SiteBrowser)browsers[site].SelectedIndex,included[site].Checked);
            Report(T("설정을 저장했습니다.","Preferences saved.","設定を保存しました。"));
            return true;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Report(T("저장하지 못해 이전 설정을 유지합니다. 폴더 권한을 확인하세요.",
                "Couldn't save. Previous settings kept. Check folder permissions.",
                "保存できないため前の設定を維持します。フォルダーの権限を確認してください。"),true);
            return false;
        }
        finally {RefreshChoices();}
    }

    private void OpenOne(AiSite site)
    {
        if(!SaveChoice(site))return;
        OpenSites(new[]{site});
    }

    private void OpenGroup()=>OpenSites(Sites.Where(settings.Included));

    private void OpenSites(IEnumerable<AiSite> selection)
    {
        var failed=new List<AiSite>();
        foreach(var site in selection)
        {
            try { launch(site,settings.Browser(site)); }
            catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or
                IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                failed.Add(site);
            }
        }
        if(failed.Count>0)
            Report(string.Join(", ",failed)+T(" 열기 실패. 선택한 브라우저를 확인하세요.",
                " could not open. Check the selected browser."," を開けませんでした。ブラウザーの選択を確認してください。"),true);
        else Report(T("브라우저에서 사이트를 열었습니다.","Opened in your browser.","ブラウザーで開きました。"));
    }

    internal static bool Open(IWin32Window owner)
    {
        try
        {
            var exe=Environment.ProcessPath??throw new InvalidOperationException();
            var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
            if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(Path.GetFullPath(Environment.GetCommandLineArgs()[0]));
            start.ArgumentList.Add("--controller");
            using var process=Process.Start(start);
            return process!=null;
        }
        catch(Exception e){MessageBox.Show(owner,e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}
    }

    internal static int Run()
    {
        try
        {
            using var again=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Codex_Buddy_Controller",out bool first);
            if(!first){again.Set();return 0;}
            UiLanguage.Load();
            using var window=new AiController(ControllerSettings.Load(),(site,browser)=>{
                using var opened=Process.Start(ControllerSettings.LaunchInfo(site,browser));
            },false);
            using var signal=new System.Windows.Forms.Timer {Interval=300};
            signal.Tick+=(_,_)=>{if(again.WaitOne(0))window.BringBack();};
            signal.Start();
            Application.Run(window);
            return 0;
        }
        catch(Exception e){MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
