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
    private readonly Dictionary<AiSite,BrowserChoice> browsers=new();
    private readonly Dictionary<AiSite,SiteCheck> included=new();
    private readonly Dictionary<AiSite,Button> actions=new();
    private readonly Button openGroup;
    private readonly Label status;
    private readonly PreferenceRow theme=new(8),language=new(44);
    private static readonly string[] Languages={"ko","en","ja"};
    private bool refreshing;
    private static string OpenText=>T("로그인 / 열기","Sign in / Open","ログイン / 開く");

    private AiController(ControllerSettings settings,Action<AiSite,SiteBrowser> launch,bool test,PanelAppearance? preview=null)
        :base(()=>Title,test,478,false,preview)
    {
        this.settings=settings;
        this.launch=launch;
        theme.Choice.Name="Theme";
        language.Choice.Name="Language";
        content.Controls.Add(theme);
        content.Controls.Add(language);
        theme.SelectedOption+=i=>ChangePreference(appearance.Select((PanelTheme)i));
        language.SelectedOption+=i=>ChangePreference(appearance.Root!=null &&
            UiLanguage.TrySelect(appearance.Root,Languages[i]));
        Line(()=>T("구독 계정으로 사용하기","Use your subscription","契約中のアカウントを使う"),90,24,heading:true);
        Line(()=>T("평소 쓰는 브라우저를 선택하고 공식 사이트에서 로그인하세요. 이미 로그인했다면 바로 사용할 수 있습니다.",
            "Choose your usual browser and sign in on the official site. If signed in, you can start right away.",
            "いつものブラウザーを選び、公式サイトでログインしてください。ログイン済みならそのまま使えます。"),116,38,muted:true);
        int y=166;
        foreach(var site in Sites)
        {
            Line(()=>site.ToString(),y,19,true).Width=148;
            var host=Line(()=>new Uri(ControllerSettings.Url(site)).Host,y+19,18,muted:true);
            host.Width=148;
            var choice=new BrowserChoice {Name=site.ToString(),Bounds=new Rectangle(172,y+4,115,30)};
            choice.Items.AddRange(new object[]{"","Chrome","Edge"});
            browsers.Add(site,choice);
            content.Controls.Add(choice);
            var button=ActionButton(()=>OpenText,296,y+4,126,()=>OpenOne(site));
            actions.Add(site,button);
            y+=50;
        }
        Line(()=>T("함께 열 사이트","Open together","まとめて開くサイト"),326,24,heading:true);
        int x=22;
        foreach(var site in Sites)
        {
            var item=new SiteCheck {Text=site.ToString(),Bounds=new Rectangle(x,354,128,28)};
            content.Controls.Add(item);
            included.Add(site,item);
            x+=136;
        }
        openGroup=ActionButton(()=>T("선택한 사이트 모두 열기","Open selected sites","選択したサイトを開く"),22,394,400,OpenGroup);
        status=Line(()=>T("설정은 자동 저장되고 로그인은 브라우저가 관리합니다.",
            "Preferences save on this PC. Your browser manages sign-in.",
            "設定はこの PC に保存されます。ログインはブラウザーが管理します。"),432,36,muted:true);
        status.AccessibleRole=AccessibleRole.StatusBar;
        foreach(var site in Sites)
        {
            browsers[site].SelectedIndexChanged+=(_,_)=>SaveChoice(site);
            included[site].CheckedChanged+=(_,_)=>SaveChoice(site);
        }
        FinishLayout();
    }

    private void ChangePreference(bool saved)
    {
        RefreshPresentation(true);
        if(!saved)Report(T("저장하지 못해 기존 설정을 유지합니다. 폴더 권한을 확인하세요.",
            "Couldn't save. Previous settings kept. Check folder permissions.",
            "保存できないため前の設定を維持します。フォルダーの権限を確認してください。"),true);
    }

    protected override void FormatContent()
    {
        theme.Display(T("테마","Theme","テーマ"),
            new[]{T("시스템","System","システム"),T("다크","Dark","ダーク"),T("화이트","White","ホワイト")},
            (int)appearance.Mode,Colors);
        language.Display(T("언어","Language","言語"),new[]{"한국어","English","日本語"},
            Array.IndexOf(Languages,Code),Colors);
        refreshing=true;
        try
        {
            foreach(var site in Sites)
            {
                var choice=browsers[site];
                choice.Items[0]=T("기본 브라우저","Default","既定");
                choice.AccessibleName=site+" "+T("브라우저","Browser","ブラウザー");
                choice.Apply(Colors);
                included[site].Colors=Colors;
                actions[site].AccessibleName=site+" "+OpenText;
            }
        }
        finally {refreshing=false;}
        RefreshChoices();
    }

    private void RefreshChoices()
    {
        refreshing=true;
        try
        {
            foreach(var site in Sites)
            {
                bool current=site==settings.Current;
                StyleButton(actions[site],current);
                browsers[site].SelectedIndex=(int)settings.Browser(site);
                included[site].Checked=settings.Included(site);
            }
            openGroup.Enabled=Sites.Any(settings.Included);
        }
        finally {refreshing=false;}
    }

    private void Report(string text,bool error=false)
    {
        status.ForeColor=error?Colors.Error:Colors.Primary;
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
