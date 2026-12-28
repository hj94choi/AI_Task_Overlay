using System;
using System.IO;
using System.Linq;

namespace Codex_Buddy;

internal static class ControllerSettingsTests
{
    private static void Check(bool ok,string reason)
    {
        if(!ok)throw new InvalidDataException("Controller settings: "+reason);
    }

    private static void Reject<T>(Action action) where T:Exception
    {
        try {action();}
        catch(T) {return;}
        throw new InvalidOperationException("Expected "+typeof(T).Name);
    }

    internal static void Run()
    {
        var temp=Directory.CreateTempSubdirectory("Buddy_Controller_");
        try
        {
            string root=Path.Combine(temp.FullName,"Settings"),file=Path.Combine(root,"controller.json");
            static bool Defaults(ControllerSettings settings)=>settings.Current==AiSite.ChatGPT &&
                Enum.GetValues<AiSite>().All(s=>!settings.Included(s) && settings.Browser(s)==SiteBrowser.Default);
            var settings=ControllerSettings.Load(root);
            Check(Defaults(settings) && !Directory.Exists(root),"read-only first use");
            settings.Save(AiSite.ChatGPT,SiteBrowser.Chrome,true);
            settings.Save(AiSite.Gemini,SiteBrowser.Edge,true);
            settings.Save(AiSite.Claude,SiteBrowser.Default,true);
            settings.Save(AiSite.Gemini,SiteBrowser.Edge,false);
            settings=ControllerSettings.Load(root);
            Check(settings.Current==AiSite.Gemini && !settings.Included(AiSite.Gemini) &&
                settings.Included(AiSite.ChatGPT) && settings.Included(AiSite.Claude) &&
                settings.Browser(AiSite.ChatGPT)==SiteBrowser.Chrome &&
                settings.Browser(AiSite.Gemini)==SiteBrowser.Edge &&
                settings.Browser(AiSite.Claude)==SiteBrowser.Default,"independent choices after restart");

            var before=File.ReadAllBytes(file);
            using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                try
                {
                    settings.Save(AiSite.ChatGPT,SiteBrowser.Default,false);
                    throw new InvalidOperationException("Replaced a locked preferences file");
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
            }
            Reject<ArgumentOutOfRangeException>(()=>settings.Save((AiSite)99,SiteBrowser.Default,true));
            Reject<ArgumentOutOfRangeException>(()=>settings.Save(AiSite.Gemini,(SiteBrowser)99,true));
            Check(settings.Current==AiSite.Gemini && settings.Browser(AiSite.ChatGPT)==SiteBrowser.Chrome &&
                settings.Included(AiSite.ChatGPT) && before.AsSpan().SequenceEqual(File.ReadAllBytes(file)) &&
                Directory.GetFiles(root).Length==1,"failed write changed a choice, file or directory");

            string json=File.ReadAllText(file);
            Check(!json.Contains("://") && !json.Contains(".exe"),"stored a launch target");
            foreach(string invalid in new[]{json[..^1],json.Replace("\"Edge\"","\"Other\""),
                json.Replace("\"Current\":\"Gemini\"","\"Current\":99"),
                json[..^1]+",\"Url\":\"https://example.invalid/\"}",new string(' ',4097)+json})
            {
                File.WriteAllText(file,invalid);
                Check(Defaults(ControllerSettings.Load(root)) && File.ReadAllText(file)==invalid,
                    "invalid file accepted or modified");
            }
            CheckTargets(temp.CreateSubdirectory("Browsers with spaces").FullName);
        }
        finally {temp.Delete(true);}
        Console.WriteLine("PASS controller persistence, rejected data, atomic save failure and fixed launch targets");
    }

    private static void CheckTargets(string root)
    {
        Reject<ArgumentOutOfRangeException>(()=>ControllerSettings.Url((AiSite)99));
        Reject<ArgumentOutOfRangeException>(()=>ControllerSettings.Resolve(AiSite.ChatGPT,(SiteBrowser)99,[root]));
        foreach(var (browser,relative) in new[]{
            (SiteBrowser.Chrome,@"Google\Chrome\Application\chrome.exe"),
            (SiteBrowser.Edge,@"Microsoft\Edge\Application\msedge.exe")})
        {
            Reject<FileNotFoundException>(()=>ControllerSettings.Resolve(AiSite.ChatGPT,browser,[root]));
            string exe=Path.Combine(root,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
            File.WriteAllBytes(exe,[]);
            foreach(var (site,url) in new[]{(AiSite.ChatGPT,"https://chatgpt.com/"),
                (AiSite.Gemini,"https://gemini.google.com/app"),(AiSite.Claude,"https://claude.ai/new")})
            {
                var system=ControllerSettings.LaunchInfo(site,SiteBrowser.Default);
                Check(system.UseShellExecute && system.FileName==url && system.Arguments=="" &&
                    system.ArgumentList.Count==0,"default browser must receive only the official URL");
                var named=ControllerSettings.Resolve(site,browser,[root]);
                Check(!named.UseShellExecute && named.FileName==exe && Path.IsPathFullyQualified(named.FileName) &&
                    named.Arguments=="" && named.ArgumentList.Count==1 && named.ArgumentList[0]==url,
                    "selected browser executable or arguments");
            }
        }
    }
}
