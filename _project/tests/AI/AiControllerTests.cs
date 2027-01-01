using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Codex_Buddy;

internal sealed partial class AiController
{
    internal static (Dictionary<string,object> menus,object[] trace) MeasureInteractions()
    {
        var folder=Directory.CreateTempSubdirectory("Overlay_Interactions_");
        try
        {
            bool dark=false;
            using var window=new AiController(ControllerSettings.Load(folder.FullName),
                (_,_)=>throw new InvalidOperationException("Unexpected browser launch during input checks"),
                true,new PanelAppearance(folder.FullName,()=>dark));
            window.Show();
            Application.DoEvents();
            var trace=window.MeasureAppearance(value=>dark=value,()=>dark);
            var menus=window.MeasureSelectors();
            return (menus,trace);
        }
        finally {folder.Delete(true);}
    }

    internal static void TestPreferences()
    {
        var folder=Directory.CreateTempSubdirectory("Buddy_Preferences_");
        string root=folder.FullName;
        bool dark=false;
        AiController Create()=>new(ControllerSettings.Load(root),(_,_)=>throw new InvalidOperationException(
            "Opening a site while changing preferences"),true,new PanelAppearance(root,()=>dark));
        static void Expect(bool ok,string reason)
        {
            if(!ok)throw new InvalidDataException("Controller preferences: "+reason);
        }
        static void SystemChange(GuideFrame window)
        {
            window.InvokeSettingChange();
        }
        try
        {
            var languageFile=Path.Combine(root,"language.txt");
            var themeFile=Path.Combine(root,PanelAppearance.FileName);
            var siteFile=Path.Combine(root,"controller.json");
            ControllerSettings.Load(root).Save(AiSite.Gemini,SiteBrowser.Edge,true);
            var before=File.ReadAllBytes(siteFile);
            using var window=Create();
            using var guide=new BrowserGuide(true,new PanelAppearance(root,()=>dark));
            window.Show();
            guide.Show();
            Application.DoEvents();
            var handle=window.Handle;
            var bounds=window.Bounds;
            Expect(window.theme.Selected==0 && window.language.Selected==0,"default System and existing language");
            Expect(window.theme.Visible && window.language.Visible && !window.theme.Bounds.IntersectsWith(window.language.Bounds)
                && window.theme.Bottom<=window.language.Top && window.content.Controls.OfType<PreferenceRow>().Count()==2,
                "missing or overlapping selectors");
            var pick=window.browsers[AiSite.Gemini];
            pick.DroppedDown=true;
            Expect(pick.DroppedDown,"browser list opens");
            pick.DroppedDown=false;
            var selector=window.theme.Choice;
            selector.Select();
            SendMessageW(selector.Handle,0x100,(int)Keys.Down,1);
            SendMessageW(selector.Handle,0x101,(int)Keys.Down,unchecked((int)0xc0000001));
            Expect(window.theme.Selected==1 && window.BackColor==PanelPalette.Dark.Window,"keyboard theme selection");
            window.theme.Choice.SelectedIndex=0;
            var modes=new[]{"system","dark","white"};
            foreach(int lang in new[]{1,2,0})
            {
                window.language.Choice.SelectedIndex=lang;
                string name=new[]{"AI 컨트롤러","AI controller","AI コントローラー"}[lang];
                string open=new[]{"로그인 / 열기","Sign in / Open","ログイン / 開く"}[lang];
                string label=new[]{"시스템","System","システム"}[lang];
                string guideName=new[]{"확장 프로그램 설치","Set up extension","拡張機能を設定"}[lang];
                foreach(int mode in new[]{1,2,0})
                {
                    window.theme.Choice.SelectedIndex=mode;
                    Expect(window.Handle==handle && window.Bounds==bounds && window.Text.EndsWith(name) &&
                        window.actions[AiSite.Claude].Text==open && window.theme.Choice.Items[0]?.ToString()==label &&
                        window.language.Selected==lang && window.theme.Selected==mode &&
                        window.language.Choice.CanSelect && window.theme.Choice.CanSelect &&
                        File.ReadAllText(languageFile)==Languages[lang] && File.ReadAllText(themeFile)==modes[mode],
                        $"live selection {name} {modes[mode]}");
                    foreach(bool system in new[]{true,false})
                    {
                        dark=system;
                        SystemChange(window);
                        guide.ReloadPreferences();
                        SystemChange(guide);
                        var palette=mode==1 || mode==0 && dark?PanelPalette.Dark:PanelPalette.Light;
                        Expect(window.BackColor==palette.Window && window.openGroup.ForeColor==palette.Ink &&
                            window.browsers.Values.All(c=>c.BackColor==palette.Control) &&
                            guide.BackColor==palette.Window && guide.Text.EndsWith(guideName) &&
                            File.ReadAllText(themeFile)==modes[mode],"system change or open guide");
                    }
                    UiLanguage.Preview(Languages[(lang+1)%3],()=>{
                        Expect(UiLanguage.RefreshFromDisk(root),"saved language");
                        using var reopened=Create();
                        Expect(reopened.theme.Selected==mode && reopened.language.Selected==lang &&
                            reopened.Text.EndsWith(name) && reopened.included[AiSite.Gemini].Checked &&
                            reopened.browsers[AiSite.Gemini].SelectedIndex==(int)SiteBrowser.Edge,"reopen");
                    });
                }
            }
            using(var locked=File.Open(themeFile,FileMode.Open,FileAccess.Read,FileShare.Read))
                window.theme.Choice.SelectedIndex=1;
            using(var locked=File.Open(languageFile,FileMode.Open,FileAccess.Read,FileShare.Read))
                window.language.Choice.SelectedIndex=1;
            Expect(window.theme.Selected==0 && window.language.Selected==0 && UiLanguage.Code=="ko" &&
                File.ReadAllText(themeFile)=="system" && File.ReadAllText(languageFile)=="ko" &&
                window.status.ForeColor==window.Colors.Error,"failed writes restore both choices");
            File.WriteAllText(themeFile,"unknown");
            Expect(new PanelAppearance(root,()=>true).Mode==PanelTheme.System,"invalid mode fallback");
            window.WatchTestPreferences();
            guide.WatchTestPreferences();
            Expect(UiLanguage.TryWritePreference(root,"language.txt","ja") &&
                UiLanguage.TryWritePreference(root,PanelAppearance.FileName,"dark"),"external preferences");
            var until=Environment.TickCount64+4000;
            while(Environment.TickCount64<until && (window.language.Selected!=2 || window.theme.Selected!=1 ||
                !guide.Text.EndsWith("拡張機能を設定") || guide.BackColor!=PanelPalette.Dark.Window))
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(20);
            }
            Expect(window.language.Selected==2 && window.theme.Selected==1 && guide.Text.EndsWith("拡張機能を設定") &&
                guide.BackColor==PanelPalette.Dark.Window && File.ReadAllBytes(siteFile).SequenceEqual(before),
                "external preferences or site drift");
            Console.WriteLine("PASS controller 9 theme/language combinations, live system changes, guide, restart, locked writes, site preferences");
        }
        finally {folder.Delete(true);}
    }

    // Open real test windows. Replace the final dispatch, so the fixture
    // cannot open a browser, reach a network service or touch a user profile.
    internal static void Test(Action<GuideFrame> inspect,PanelAppearance preview)
    {
        var root=Directory.CreateTempSubdirectory("Buddy_ControllerUI_");
        try
        {
            var calls=new List<(AiSite,SiteBrowser)>();
            bool fail=false;
            void Capture(AiSite site,SiteBrowser browser)
            {
                if(fail && site==AiSite.ChatGPT)throw new FileNotFoundException();
                calls.Add((site,browser));
            }
            AiController NewWindow()=>new(ControllerSettings.Load(root.FullName),Capture,true,preview);
            static void Expect(bool ok,string reason)
            {
                if(!ok)throw new InvalidDataException("AI controller: "+reason);
            }
            using(var first=NewWindow())
            {
                first.Show();
                Application.DoEvents();
                Expect(!first.openGroup.Enabled && calls.Count==0,"no automatic launches");
                foreach(var site in Sites)
                    Expect(first.actions[site].AccessibleName!.Contains(site.ToString()) &&
                        first.browsers[site].SelectedIndex==0,"browser and service controls");
                first.browsers[AiSite.Gemini].SelectedIndex=(int)SiteBrowser.Chrome;
                first.browsers[AiSite.Claude].SelectedIndex=(int)SiteBrowser.Edge;
                first.included[AiSite.ChatGPT].Checked=true;
                first.included[AiSite.Claude].Checked=true;
                first.actions[AiSite.Gemini].PerformClick();
                Expect(calls.SequenceEqual(new[]{(AiSite.Gemini,SiteBrowser.Chrome)}),"open Gemini only");
                first.Close();
            }
            calls.Clear();
            using(var second=NewWindow())
            {
                second.Show();
                Application.DoEvents();
                Expect(calls.Count==0 && second.settings.Current==AiSite.Gemini &&
                    second.actions[AiSite.Gemini].BackColor==second.Accent && second.openGroup.Enabled &&
                    second.browsers[AiSite.Claude].SelectedIndex==(int)SiteBrowser.Edge &&
                    second.included[AiSite.ChatGPT].Checked && !second.included[AiSite.Gemini].Checked &&
                    second.included[AiSite.Claude].Checked,"reopen saved selections");
                second.openGroup.PerformClick();
                Expect(calls.SequenceEqual(new[]{(AiSite.ChatGPT,SiteBrowser.Default),(AiSite.Claude,SiteBrowser.Edge)}),
                    "only checked sites, per-site browsers");
                calls.Clear();
                fail=true;
                second.openGroup.PerformClick();
                Expect(calls.SequenceEqual(new[]{(AiSite.Claude,SiteBrowser.Edge)}) &&
                    second.status.Text.Contains("ChatGPT"),"continue after missing browser");
                using var locked=File.Open(Path.Combine(root.FullName,"controller.json"),FileMode.Open,FileAccess.Read,FileShare.Read);
                second.included[AiSite.Claude].Checked=false;
                Expect(second.included[AiSite.Claude].Checked && second.settings.Included(AiSite.Claude) &&
                    calls.Count==1,"failed save restores UI");
                second.Close();
            }
            using var restored=NewWindow();
            inspect(restored);
        }
        finally {root.Delete(true);}
    }
}
