using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

internal enum AiSite { ChatGPT, Gemini, Claude }
internal enum SiteBrowser { Default, Chrome, Edge }

// Local preferences contain only selections. Neither addresses nor executable
// paths come from the settings file.
internal sealed class ControllerSettings
{
    private sealed record Choice(SiteBrowser Browser,bool Included);
    private sealed record Settings(AiSite Current,Choice ChatGPT,Choice Gemini,Choice Claude);
    private static readonly Choice Empty=new(SiteBrowser.Default,false);
    private static readonly JsonSerializerOptions Json=new()
    {
        MaxDepth=3, RespectRequiredConstructorParameters=true, RespectNullableAnnotations=true,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter<AiSite>(allowIntegerValues:false),
                    new JsonStringEnumConverter<SiteBrowser>(allowIntegerValues:false)}
    };
    private Settings saved=new(AiSite.ChatGPT,Empty,Empty,Empty);
    private readonly string directory,path;

    private ControllerSettings(string root)
    {
        directory=Path.GetFullPath(root);
        path=Path.Combine(directory,"controller.json");
    }

    private static void CheckPath(string name)
    {
        if((File.GetAttributes(name)&FileAttributes.ReparsePoint)!=0)
            throw new IOException(T("설정 저장 위치를 확인해 주세요.","Check the settings folder.",
                "設定の保存先を確認してください。"));
    }

    internal static ControllerSettings Load(string? directory=null)
    {
        var result=new ControllerSettings(directory??ProfileTransfer.Root);
        try
        {
            CheckPath(result.directory);
            CheckPath(result.path);
            using var file=File.Open(result.path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(file.Length<=4096 && JsonSerializer.Deserialize<Settings>(file,Json) is
                {ChatGPT:not null,Gemini:not null,Claude:not null} data &&
                Enum.IsDefined(data.Current) && Enum.IsDefined(data.ChatGPT.Browser) &&
                Enum.IsDefined(data.Gemini.Browser) && Enum.IsDefined(data.Claude.Browser))result.saved=data;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) { }
        return result;
    }

    internal AiSite Current=>saved.Current;
    private Choice Selection(AiSite site)=>site switch {
        AiSite.ChatGPT=>saved.ChatGPT, AiSite.Gemini=>saved.Gemini, AiSite.Claude=>saved.Claude,
        _=>throw new ArgumentOutOfRangeException(nameof(site))
    };
    internal SiteBrowser Browser(AiSite site)=>Selection(site).Browser;
    internal bool Included(AiSite site)=>Selection(site).Included;

    internal void Save(AiSite site,SiteBrowser browser,bool included)
    {
        if(!Enum.IsDefined(browser))throw new ArgumentOutOfRangeException(nameof(browser));
        var choice=new Choice(browser,included);
        var next=site switch {
            AiSite.ChatGPT=>saved with {Current=site,ChatGPT=choice},
            AiSite.Gemini=>saved with {Current=site,Gemini=choice},
            AiSite.Claude=>saved with {Current=site,Claude=choice},
            _=>throw new ArgumentOutOfRangeException(nameof(site))
        };
        Directory.CreateDirectory(directory);
        CheckPath(directory);
        bool exists=File.Exists(path);
        if(exists)CheckPath(path);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool pending=false;
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                pending=true;
                JsonSerializer.Serialize(output,next,Json);
                output.Flush(true);
            }
            File.Move(temp,path,exists);
            pending=false;
            saved=next;
        }
        finally {if(pending)File.Delete(temp);}
    }

    internal static string Url(AiSite site)=>site switch {
        AiSite.ChatGPT=>"https://chatgpt.com/",
        AiSite.Gemini=>"https://gemini.google.com/app",
        AiSite.Claude=>"https://claude.ai/new",
        _=>throw new ArgumentOutOfRangeException(nameof(site))
    };

    private static IEnumerable<string> InstallRoots()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    internal static ProcessStartInfo LaunchInfo(AiSite site,SiteBrowser browser)=>Resolve(site,browser,InstallRoots());

    // Supply isolated installation roots in tests. Never search PATH or the working directory.
    internal static ProcessStartInfo Resolve(AiSite site,SiteBrowser browser,IEnumerable<string> roots)
    {
        string url=Url(site);
        if(browser==SiteBrowser.Default)return new(url){UseShellExecute=true};
        string application=browser switch {
            SiteBrowser.Chrome=>@"Google\Chrome\Application\chrome.exe",
            SiteBrowser.Edge=>@"Microsoft\Edge\Application\msedge.exe",
            _=>throw new ArgumentOutOfRangeException(nameof(browser))
        };
        foreach(string root in roots)
        {
            if(!Path.IsPathFullyQualified(root))continue;
            string exe=Path.Combine(root,application);
            if(File.Exists(exe))return new(exe){UseShellExecute=false,ArgumentList={url}};
        }
        throw new FileNotFoundException(T(
            $"{browser} 설치를 확인하거나 다른 브라우저를 선택하세요.",
            $"Check that {browser} is installed or select another browser.",
            $"{browser} がインストールされているか確認するか、別のブラウザーを選んでください。"));
    }
}
