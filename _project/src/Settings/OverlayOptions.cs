using System;
using System.IO;
using System.Text.Json;

namespace Codex_Buddy;

// Only the local record knows the monitor-relative placement of the overlay.
internal sealed record OverlayOptions(int Size=1,int? Right=null,int? Bottom=null,
    bool Still=false,bool AlwaysOnTop=true)
{
    // Keep a portable selection even on machines without a Codex home.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? OfflineSound {get;init;}
    // Keep the original bottom placement for preferences saved by older versions.
    public int BadgePosition {get;init;}
    internal TransferOptions Portable(TaskSound sound) =>
        new(Size,AlwaysOnTop,Still,sound.HomeExists?sound.Enabled:OfflineSound??true,BadgePosition);

    internal OverlayOptions Apply(TransferOptions value) => this with
    {
        Size=value.Size, Still=value.Still, AlwaysOnTop=value.AlwaysOnTop,
        BadgePosition=value.BadgePosition??BadgePosition
    };

    private static byte[]? Read(string path)
    {
        try
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || new FileInfo(path).Length>=4096)
                throw new IOException(UiLanguage.T("표시 설정 파일을 확인해 주세요.",
                    "Check the display settings file.","表示設定ファイルを確認してください。"));
            return File.ReadAllBytes(path);
        }
        catch(FileNotFoundException) {return null;}
        catch(DirectoryNotFoundException) {return null;}
    }

    private static OverlayOptions Decode(byte[]? bytes)
    {
        if(bytes==null)return new();
        try
        {
            var saved=JsonSerializer.Deserialize<OverlayOptions>(bytes)??throw new JsonException();
            return saved with { Size=Math.Clamp(saved.Size,0,3),
                BadgePosition=saved.BadgePosition is >=0 and <=3?saved.BadgePosition:0 };
        }
        catch(JsonException error) {throw new IOException(UiLanguage.T("표시 설정을 읽을 수 없습니다.",
            "Couldn’t read display settings.","表示設定を読み込めませんでした。"),error);}
    }

    internal static OverlayOptions Load(string path,bool strict=false)
    {
        try {return Decode(Read(path));}
        catch(Exception e) when(!strict && e is IOException or UnauthorizedAccessException) {return new();}
    }

    private static void Write(string path,byte[] bytes,bool replace)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                output.Write(bytes);
                output.Flush(true);
            }
            File.Move(temp,path,replace);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }

    internal void Save(string path) => Write(path,JsonSerializer.SerializeToUtf8Bytes(this),true);

    // Both the local preferences and Codex sound switch must be ready before the
    // profile marker changes. A failed commit restores the original file verbatim.
    internal static void WithTransfer(string root,bool testing,TransferOptions selected,Action commit)
    {
        string path=Path.Combine(root,"preferences.json");
        var native=new TaskSound(Path.Combine(testing?root:Program.CodexHome,"config.toml"));
        byte[]? before=Read(path);
        var saved=Decode(before);
        bool available=native.HomeExists;
        var updated=saved.Apply(selected) with {OfflineSound=available?null:selected.CodexSound};
        void ApplySound()
        {
            if(available)native.WithSelection(selected.CodexSound,commit);
            else commit();
        }
        if(updated==saved)
        {
            ApplySound();
            return;
        }
        byte[] replacement=JsonSerializer.SerializeToUtf8Bytes(updated);
        Write(path,replacement,before!=null);
        try {ApplySound();}
        catch
        {
            if(!replacement.AsSpan().SequenceEqual(Read(path)))
                throw new IOException(UiLanguage.T("표시 설정이 다른 곳에서 변경되었습니다. 현재 설정을 확인해 주세요.",
                    "Display settings changed elsewhere. Check your current settings.",
                    "表示設定が別の場所で変更されました。現在の設定を確認してください。"));
            if(before==null)File.Delete(path);
            else Write(path,before,true);
            throw;
        }
    }
}
