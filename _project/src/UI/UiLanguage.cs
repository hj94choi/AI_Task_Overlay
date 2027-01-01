using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Codex_Buddy;

// The UI language belongs to this Windows user, independently of portable pet settings.
internal static class UiLanguage
{
    public static string Code { get; private set; } = "ko";
    public static string T(string ko,string en,string ja) => Code switch
    {
        "ja" => ja, "en" => en, _ => ko
    };

    internal static string Working => T("작업 중","Working","作業中");
    internal static string Done => T("완료","Done","完了");
    internal static string Stopped => T("중단","Stopped","中断");
    internal static string WindowLabel(int minutes) => minutes switch
    {
        _ when minutes % 1440 == 0 => minutes / 1440 + T("일","d","日"),
        _ when minutes % 60 == 0 => minutes / 60 + T("시간","h","時間"),
        _ => minutes + T("분","m","分")
    };

    internal static string ShortWindow(int minutes) => minutes switch
    {
        _ when minutes % 1440 == 0 => minutes / 1440 + "d",
        _ when minutes % 60 == 0 => minutes / 60 + "h",
        _ => minutes + "m"
    };

    internal static string Percent(decimal value) => value switch
    {
        > 0 and < 0.1m => "<0.1%",
        > 99.9m and < 100 => ">99.9%",
        _ => value.ToString("0.#", CultureInfo.InvariantCulture) + "%"
    };

    internal static string Used(QuotaWindow window) =>
        Percent(100-window.Remaining) + T(" 사용"," used"," 使用");

    internal static string DropLabel(decimal points) =>
        (points < 0.01m ? "<0.01" : "−" + points.ToString("0.##",CultureInfo.InvariantCulture)) + T("%p"," pp","pt");

    internal static string Debit(long tokens) =>
        "−" + tokens.ToString("N0", CultureInfo.InvariantCulture) + T(" 토큰", tokens == 1 ? " token" : " tokens", " トークン");

    internal static IEnumerable<string> UsageDetails(Face face)
    {
        foreach (var (window,delta) in new[] { (face.Allowance.Primary,face.Drop.Primary),
                                              (face.Allowance.Secondary,face.Drop.Secondary) })
            if (window is { } w)
            {
                var period = $"Codex · {WindowLabel(w.Minutes)} ";
                yield return period + Used(w) + " · " + T("잔여", "remaining", "残り") + " " + Percent(w.Remaining);
                if (delta is > 0)
                    yield return period + T("작업 중 잔여 한도 변동","Balance change during task","作業中の残量変化") +
                        " " + DropLabel(delta.Value);
            }
        if (face.TaskTokens is long tokens)
            yield return "Codex · " + T("최근 완료 작업", "Last completed task", "直近の完了タスク") + " " + Debit(tokens);
    }
    internal static string AlwaysOnTop => T("항상 위에 표시","Always on top","常に手前に表示");
    internal static string ReduceMotion => T("동작 줄이기","Reduce motion","動きを減らす");
    internal static string PetSize => T("캐릭터 크기","Character size","キャラクターのサイズ");
    internal static string CodexSounds => T("Codex 작업 알림 소리","Codex task sounds","Codex のタスク通知音");
    internal static string PetSounds => T("캐릭터 알림음","Character sounds","キャラクターの通知音");
    internal static string None => T("없음","None","なし");
    internal static string ImportTitle => T("설정 불러오기","Import settings","設定を読み込む");
    internal static string ExportTitle => T("설정 내보내기","Export settings","設定を書き出す");

    private const string FileName="language.txt";
    private static bool Valid(string code)=>code is "ko" or "en" or "ja";
    private static bool FileError(Exception e)=>e is IOException or UnauthorizedAccessException or
        ArgumentException or NotSupportedException or System.Security.SecurityException;

    public static void Load()=>Load(ProfileTransfer.Root,CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    // Preview and regression renders run synchronously, without touching language.txt.
    internal static void Preview(string code,Action render)
    {
        if(!Valid(code))throw new ArgumentOutOfRangeException(nameof(code));
        string previous=Code;
        try {Code=code;render();}
        finally {Code=previous;}
    }

    private static void Load(string root,string system)
    {
        bool existing=File.Exists(Path.Combine(root,"preferences.json"));
        Code=existing?"ko":Valid(system)?system:"en";
        // Only seed a fresh install. A concurrent launch or explicit selection wins.
        if(!existing && !File.Exists(Path.Combine(root,FileName)) &&
            WritePreference(root,FileName,Code,overwrite:false))return;
        RefreshFromDisk(root);
    }

    internal static bool RefreshFromDisk(string root)
    {
        try
        {
            var file=new FileInfo(Path.Combine(root,FileName));
            if(!file.Exists || (file.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            // Let another window atomically replace this snapshot while we read it.
            using var input=file.Open(FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(input.Length is <2 or >32)return false;
            using var reader=new StreamReader(input);
            string selected=reader.ReadToEnd().Trim();
            if(!Valid(selected) || selected==Code)return false;
            Code=selected;
            return true;
        }
        catch(Exception e) when(FileError(e)) {return false;}
    }

    // Called by the UI thread. Publish the new language only after the atomic rename succeeds.
    internal static bool TrySelect(string root,string code)
    {
        if(!Valid(code) || !TryWritePreference(root,FileName,code))return false;
        Code=code;
        return true;
    }

    internal static bool TryWritePreference(string root,string fileName,string value)
        =>WritePreference(root,fileName,value,overwrite:true);

    private static bool WritePreference(string root,string fileName,string value,bool overwrite)
    {
        if(fileName is not (FileName or "appearance.txt"))return false;
        string path=Path.Combine(root,fileName);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool created=false;
        try
        {
            Directory.CreateDirectory(root);
            if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                output.Write(System.Text.Encoding.UTF8.GetBytes(value));
                output.Flush(true);
            }
            File.Move(temporary,path,overwrite);
            created=false;
            return true;
        }
        catch(Exception e) when(FileError(e)) {return false;}
        finally
        {
            if(created)
                try {File.Delete(temporary);}
                catch(Exception e) when(FileError(e)) { }
        }
    }

    public static void Test()
    {
        string previous=Code;
        var folder=Directory.CreateTempSubdirectory("Buddy_Language_");
        string root=folder.FullName, path=Path.Combine(root,FileName);
        static void Check(bool value)
        {
            if(!value)throw new InvalidDataException("Language selection or persistence failed");
        }
        try
        {
            Load(root,"de");
            Check(Code=="en" && Working=="Working");
            File.WriteAllText(Path.Combine(root,"preferences.json"),"{}");
            Load(root,"ko");
            Check(Code=="en");
            File.Delete(path);
            Check(!RefreshFromDisk(root) && Code=="en" && !File.Exists(path));
            Load(root,"ja");
            Check(Code=="ko" && Face.Idle.Text=="대기 중");
            Check(TrySelect(root,"ja") && Face.Idle.Text=="待機中");
            Load(root,"en");
            Check(Code=="ja" && !TrySelect(root,"unsupported"));
            using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                Check(!TrySelect(root,"en") && Code=="ja");
            Check(File.ReadAllText(path)=="ja" && folder.GetFiles("*.tmp").Length==0);
            Check(TryWritePreference(root,"appearance.txt","dark") && Code=="ja" &&
                File.ReadAllText(Path.Combine(root,"appearance.txt"))=="dark");
            Check(TryWritePreference(root,FileName,"en") && Code=="ja");
            using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
                Check(!RefreshFromDisk(root) && Code=="ja");
            Check(RefreshFromDisk(root) && Code=="en" && !RefreshFromDisk(root));
            File.WriteAllText(path,"ko"+new string(' ',31));
            Check(!RefreshFromDisk(root) && Code=="en" && new FileInfo(path).Length==33);
            File.WriteAllText(path,"?");
            Check(!RefreshFromDisk(root) && Code=="en" && File.ReadAllText(path)=="?");
            Load(root,"en");
            Check(Code=="ko");
            File.Delete(path);
            File.Delete(Path.Combine(root,"preferences.json"));
            Load(root,"ja");
            Check(Code=="ja");
            Console.WriteLine("PASS UI language defaults, migration, read-only sync, invalid input and failed update");
        }
        finally {Code=previous;folder.Delete(true);}
    }
}
