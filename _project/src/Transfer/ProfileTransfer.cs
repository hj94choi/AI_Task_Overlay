using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Codex_Buddy;

// Keep the V1–V3 layout. The image-free name slot can carry an alternate
// preset ID. The default and all legacy display names retain their exact bytes.
internal sealed record TransferPet(string Identifier, byte[]? Png)
{
    public PetPreset? Alternate => PetSprites.AlternatePreset(Identifier);
    public string Name => Alternate is PetPreset preset ? PetSprites.PresetName(preset) : Identifier;
}
internal sealed record TransferClip(string Name, byte[] Data);
internal sealed record TransferSounds(int Volume, TransferClip?[] Clips);
// Deliberately a separate allowlist from the local preferences (no coordinates).
internal sealed record TransferOptions(int Size,bool AlwaysOnTop,bool Still,bool CodexSound,int? BadgePosition=null);
internal sealed record TransferBundle(TransferPet Pet,TransferSounds Sounds,TransferOptions? Options=null);

internal static class ProfileTransfer
{
    // V2 adds four display/sound bytes to V1 media. V3 appends the label side
    // (below, left, right, above). Absent fields keep the receiving PC's values.
    private static ReadOnlySpan<byte> Magic => "Codex_Buddy\0"u8;
    private static int HeaderLength => Magic.Length+1;
    private static readonly UTF8Encoding Utf8 = new(false,true);
    private const int MiB=1024*1024, DigestSize=32;
    private const string Marker="active-profile.txt";

    internal static string Root => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Codex_Buddy");

    private static InvalidDataException Invalid() => new(UiLanguage.T("설정 파일이 손상되었거나 지원하지 않는 형식입니다.",
        "The settings file is damaged or unsupported.","設定ファイルが破損しているか、対応していない形式です。"));

    private static bool Plain(string path) =>
        (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;

    internal static string ActiveDirectory(string root)
    {
        string marker=Path.Combine(root,Marker);
        try
        {
            if(!File.Exists(marker) || !Plain(marker) || new FileInfo(marker).Length!=32)return root;
            string id=File.ReadAllText(marker,Utf8);
            if(!Guid.TryParseExact(id,"N",out _))return root;
            string profiles=Path.Combine(root,"profiles");
            string path=Path.Combine(profiles,id);
            if(Directory.Exists(path) && Plain(profiles) && Plain(path))return path;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or DecoderFallbackException) { }
        return root;
    }

    internal static void Export(string path,CharacterSounds cues,bool replace=false,TransferOptions? options=null)
    {
        if(options is { Size: <0 or >3 } or { BadgePosition: <0 or >3 })throw Invalid();
        path=Path.GetFullPath(path);
        if(!string.Equals(Path.GetExtension(path),".buddy",StringComparison.OrdinalIgnoreCase))throw Invalid();
        var pet=PetSprites.ExportPet();
        var sound=cues.ExportSounds();
        string temp=Path.Combine(Path.GetDirectoryName(path)!,"."+Guid.NewGuid().ToString("N")+".tmp");
        bool pending=false;
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            {
                pending=true;
                using var writer=new BinaryWriter(file,Utf8,leaveOpen:true);
                void Name(string label)
                {
                    byte[] bytes=Utf8.GetBytes(label);
                    if(bytes.Length is <1 or >1024)throw Invalid();
                    writer.Write((ushort)bytes.Length);
                    writer.Write(bytes);
                }
                writer.Write(Magic);
                writer.Write((byte)(options==null?1:options.BadgePosition==null?2:3));
                file.Position+=DigestSize;
                Name(pet.Identifier);
                writer.Write(pet.Png?.Length??0);
                if(pet.Png!=null)writer.Write(pet.Png);
                writer.Write((byte)sound.Volume);
                foreach(var clip in sound.Clips)
                {
                    writer.Write(clip?.Data.Length??0);
                    if(clip==null)continue;
                    Name(clip.Name);
                    writer.Write(clip.Data);
                }
                if(options!=null)
                {
                    writer.Write((byte)options.Size);
                    writer.Write(options.AlwaysOnTop);
                    writer.Write(options.Still);
                    writer.Write(options.CodexSound);
                    if(options.BadgePosition is int side)writer.Write((byte)side);
                }
                writer.Flush();
                file.Position=HeaderLength+DigestSize;
                byte[] checksum=SHA256.HashData(file);
                file.Position=HeaderLength;
                file.Write(checksum);
                file.Flush(true);
            }
            File.Move(temp,path,replace);
            pending=false;
        }
        finally
        {
            if(pending)File.Delete(temp);
        }
    }

    internal static TransferBundle Read(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var reader=new BinaryReader(stream,Utf8);
        byte[] Bytes(int length,int limit)
        {
            if(length<=0 || length>limit || length>stream.Length-stream.Position)throw Invalid();
            byte[] bytes=new byte[length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        string Name(int limit,bool allowPreset=false)
        {
            string s=Utf8.GetString(Bytes(reader.ReadUInt16(),1024));
            if(allowPreset && PetSprites.AlternatePreset(s)!=null)return s;
            if(s.Length>limit || string.IsNullOrWhiteSpace(s) || s.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw Invalid();
            return s;
        }
        try
        {
            if(stream.Length>69*MiB || !Bytes(Magic.Length,64).AsSpan().SequenceEqual(Magic))throw Invalid();
            int version=reader.ReadByte();
            if(version is not (1 or 2 or 3))throw Invalid();
            var expected=Bytes(DigestSize,DigestSize);
            if(!SHA256.HashData(stream).AsSpan().SequenceEqual(expected))throw Invalid();
            stream.Position=HeaderLength+DigestSize;
            string name=Name(24,allowPreset:true);
            int imageLength=reader.ReadInt32();
            if(imageLength!=0 && PetSprites.AlternatePreset(name)!=null)throw Invalid();
            var pet=new TransferPet(name,imageLength==0?null:Bytes(imageLength,20*MiB));
            int volume=reader.ReadByte();
            if(volume is not (0 or 10 or 25 or 50 or 75 or 100))throw Invalid();
            var clips=new TransferClip?[3];
            for(int i=0;i<clips.Length;i++)
            {
                int length=reader.ReadInt32();
                if(length!=0)clips[i]=new TransferClip(Name(255),Bytes(length,16*MiB));
            }
            TransferOptions? options=null;
            if(version>=2)
            {
                int Index()
                {
                    int value=reader.ReadByte();
                    return value<=3?value:throw Invalid();
                }
                bool Flag()=>reader.ReadByte() switch {0=>false,1=>true,_=>throw Invalid()};
                options=new TransferOptions(Index(),Flag(),Flag(),Flag(),version==3?Index():null);
            }
            if(stream.Position!=stream.Length)throw Invalid();
            return new TransferBundle(pet,new TransferSounds(volume,clips),options);
        }
        catch(Exception e) when(e is EndOfStreamException or DecoderFallbackException) {throw Invalid();}
    }

    // Stage a complete selection before publishing a single pointer.
    // A failed disk write or interrupted import never pairs a new pet with old cues.
    internal static CharacterSounds Import(string root,bool testing,TransferBundle bundle,CharacterSounds previous)
    {
        string parent=Path.Combine(root,"profiles");
        Directory.CreateDirectory(parent);
        if(!Plain(parent))throw Invalid();
        string id=Guid.NewGuid().ToString("N");
        string directory=Path.Combine(parent,id);
        string marker=Path.Combine(root,Marker), pending=Path.Combine(parent,id+".tmp");
        CharacterSounds? next=null;
        bool committed=false;
        Directory.CreateDirectory(directory);
        try
        {
            using var pet=PetSprites.PreparePet(directory,bundle.Pet);
            next=CharacterSounds.PrepareSounds(directory,testing,bundle.Sounds);
            next.ResumeFrom(previous);
            using(var file=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                file.Write(Utf8.GetBytes(id));
                file.Flush(true);
            }
            if(File.Exists(marker) && !Plain(marker))throw Invalid();
            void Commit()=>File.Move(pending,marker,true);
            if(bundle.Options is { } options)
                OverlayOptions.WithTransfer(root,testing,options,Commit);
            else Commit();
            committed=true;
            pet.Activate();
            return next;
        }
        finally
        {
            if(!committed)
            {
                next?.Dispose();
                try {File.Delete(pending);Directory.Delete(directory,true);}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
