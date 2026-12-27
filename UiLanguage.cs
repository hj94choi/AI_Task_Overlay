using System;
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
        string path=Path.Combine(root,FileName);
        try
        {
            if(!File.Exists(path))
            {
                // Remember a new installation's language before its first preferences save
                // would make it look like an older, Korean-only installation.
                if(!existing) TrySelect(root,Code);
                return;
            }
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || new FileInfo(path).Length>32)return;
            string selected=File.ReadAllText(path).Trim();
            if(Valid(selected))Code=selected;
        }
        catch(Exception e) when(FileError(e)) { }
    }

    // Called by the UI thread. Publish the new language only after the atomic rename succeeds.
    internal static bool TrySelect(string root,string code)
    {
        if(!Valid(code))return false;
        string path=Path.Combine(root,FileName);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool created=false;
        try
        {
            Directory.CreateDirectory(root);
            if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                output.Write(System.Text.Encoding.ASCII.GetBytes(code));
                output.Flush(true);
            }
            File.Move(temporary,path,true);
            created=false;
            Code=code;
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
            Load(root,"ja");
            Check(Code=="ko" && Face.Idle.Text=="대기 중");
            Check(TrySelect(root,"ja") && Face.Idle.Text=="待機中");
            Load(root,"en");
            Check(Code=="ja" && !TrySelect(root,"unsupported"));
            using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                Check(!TrySelect(root,"en") && Code=="ja");
            Check(File.ReadAllText(path)=="ja" && folder.GetFiles("*.tmp").Length==0);
            File.WriteAllText(path,"?");
            Load(root,"en");
            Check(Code=="ko");
            File.Delete(path);
            File.Delete(Path.Combine(root,"preferences.json"));
            Load(root,"ja");
            Check(Code=="ja");
            Console.WriteLine("PASS UI language defaults, migration, reload, invalid input and failed update");
        }
        finally {Code=previous;folder.Delete(true);}
    }
}
