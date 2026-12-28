using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Codex_Buddy;

internal sealed partial class AiController
{
    // Open real test windows. Replace the final dispatch, so the fixture
    // cannot open a browser, reach a network service or touch a user profile.
    internal static void Test(Action<GuideFrame> inspect)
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
            AiController NewWindow()=>new(ControllerSettings.Load(root.FullName),Capture,true);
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
                    second.actions[AiSite.Gemini].BackColor==Accent && second.openGroup.Enabled &&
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
