using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using MediaPlayer = System.Windows.Media.MediaPlayer;

namespace Codex_Buddy;

// The character has its own opt-in cues. No changes to Codex or the device mixer.
internal sealed class CharacterSounds : IDisposable
{
    private enum Cue { Start, Done, Stopped }
    private static readonly string[] Labels = ["작업 시작","작업 완료","작업 중단"];
    private static readonly int[] Levels = [0,10,25,50,75,100];
    private sealed record Clip(Guid Id, string Extension, string Name);
    private sealed record Settings(int Volume, Clip?[] Clips);
    private const int MaxBytes=16*1024*1024;
    private readonly string folder, config;
    private readonly bool testing;
    private readonly System.Windows.Forms.Timer limit=new() { Interval=10000 };
    private Settings settings=new(25,new Clip?[3]);
    private MediaPlayer? player;
    private int? previous;
    private bool disposed;
    private Action<Cue,int>? testSink;

    public CharacterSounds(string directory,bool testing)
    {
        this.testing=testing;
        folder=Path.Combine(Path.GetFullPath(directory),"sounds");
        config=Path.Combine(folder,"settings.json");
        limit.Tick+=(_,_)=>Stop();
        try
        {
            if(!LocalFile(config) || new FileInfo(config).Length>16384) return;
            var saved=JsonSerializer.Deserialize<Settings>(File.ReadAllBytes(config));
            if(saved?.Clips is not {Length:3} || !Array.Exists(Levels,v=>v==saved.Volume)) return;
            foreach(var clip in saved.Clips)
                if(clip!=null && (clip.Extension is not (".mp3" or ".wav") ||
                    clip.Name is not {Length:>0 and <=255} || clip.Name!=Path.GetFileName(clip.Name))) return;
            settings=saved;
        }
        catch(Exception ex) when(Expected(ex)) { }
    }

    private static bool Expected(Exception e) => e is IOException or InvalidDataException or ArgumentException or
        UnauthorizedAccessException or JsonException or InvalidOperationException or NotSupportedException or
        FormatException or DllNotFoundException or COMException;

    // A local copy keeps a mapping intact if the original is moved. Neither file paths
    // nor URLs from the settings file are passed to the media decoder.
    private string FileFor(Clip clip)=>Path.Combine(folder,$"clip-{clip.Id:N}{clip.Extension}");
    private static bool LocalFile(string path,bool allowMissing=false)
    {
        if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal) ||
           new DriveInfo(Path.GetPathRoot(path)!).DriveType is not (DriveType.Fixed or DriveType.Removable)) return false;
        // Check ancestors before opening a file so a junction cannot redirect the read.
        string current=Path.GetPathRoot(path)!;
        foreach(string name in path[current.Length..].Split(Path.DirectorySeparatorChar))
        {
            current=Path.Combine(current,name);
            try { if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0) return false; }
            catch(FileNotFoundException) { return allowMissing; }
            catch(DirectoryNotFoundException) { return allowMissing; }
        }
        return true;
    }

    private void EnsureFolder()
    {
        if(!LocalFile(folder,true)) throw new InvalidDataException();
        Directory.CreateDirectory(folder);
    }

    private static void Validate(Stream file,string extension)
    {
        if(file.Length is < 12 or > MaxBytes) throw new InvalidDataException();
        Span<byte> header=stackalloc byte[12];
        file.ReadExactly(header);
        if(extension==".wav" && header[..4].SequenceEqual("RIFF"u8) && header[8..].SequenceEqual("WAVE"u8))
        {
            bool format=false;
            while(file.Position+8<=file.Length)
            {
                file.ReadExactly(header[..8]);
                uint length=BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
                if(length>file.Length-file.Position) throw new InvalidDataException();
                if(header[..4].SequenceEqual("fmt "u8) && length>=16) format=true;
                if(format && header[..4].SequenceEqual("data"u8) && length>0) return;
                file.Position+=length+(length&1);
            }
            throw new InvalidDataException();
        }
        if(extension==".mp3")
        {
            // Skip an ID3v2 tag before checking the first MPEG Layer III sync word.
            if(header[..3].SequenceEqual("ID3"u8))
            {
                int size=0;
                foreach(byte b in header[6..10])
                {
                    if(b>=128) throw new InvalidDataException();
                    size=(size<<7)+b;
                }
                file.Position=10+size;
                file.ReadExactly(header[..4]);
            }
            if(header[0]==255 && (header[1]&0xe6)==0xe2 && (header[2]&0x0c)!=0x0c) return;
        }
        throw new InvalidDataException();
    }

    private static void Remove(string path)
    {
        try { File.Delete(path); } catch(Exception e) when(Expected(e)) { }
    }
    private void Save(Settings next)
    {
        EnsureFolder();
        string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                JsonSerializer.Serialize(stream,next);
            File.Move(temp,config,true);
            settings=next;
            Stop();
        }
        finally { Remove(temp); }
    }

    private void Assign(Cue cue,string? path)
    {
        int index=(int)cue;
        var old=settings.Clips[index];
        Clip? replacement=null;
        string? pending=null;
        try
        {
            if(path!=null)
            {
                if(!LocalFile(path)) throw new InvalidDataException();
                string extension=Path.GetExtension(path).ToLowerInvariant();
                using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                Validate(input,extension);
                input.Position=0;
                replacement=new Clip(Guid.NewGuid(),extension,Path.GetFileName(path));
                EnsureFolder();
                using var output=new FileStream(FileFor(replacement),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                pending=output.Name;
                input.CopyTo(output);
            }
            var clips=(Clip?[])settings.Clips.Clone();
            clips[index]=replacement;
            Save(settings with {Clips=clips});
            pending=null;
            if(old!=null && !Array.Exists(clips,c=>c?.Id==old.Id)) Remove(FileFor(old));
        }
        finally { if(pending!=null) Remove(pending); }
    }

    public void Observe(MonitorSnapshot sample)
    {
        // Running is a gauge. Terminal counts are fresh deltas from the monitor.
        // Do not announce old work on launch or reconnection, or queue a noisy burst.
        var before=previous;
        previous=sample.Available ? sample.Running : null;
        if(disposed || !sample.Available || before==null) return;
        if(sample.Interrupted>0 && settings.Clips[(int)Cue.Stopped]!=null) Play(Cue.Stopped);
        else if(sample.Completed>0) Play(Cue.Done);
        else if(sample.Running>before.Value) Play(Cue.Start);
    }

    private void Stop()
    {
        limit.Stop();
        var old=player;
        player=null;
        try { old?.Close(); } catch(Exception e) when(Expected(e)) { }
    }

    private static void Warn(string text) =>
        MessageBox.Show(text,"캐릭터 알림음",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    private void Play(Cue cue,bool preview=false)
    {
        if(disposed || settings.Volume==0 || settings.Clips[(int)cue] is not Clip clip) return;
        const string failed="재생할 수 없습니다. 다른 WAV 또는 MP3 파일을 선택해 주세요.";
        try
        {
            string file=FileFor(clip);
            if(!LocalFile(file)) throw new InvalidDataException();
            using(var input=File.OpenRead(file)) Validate(input,clip.Extension);
            if(testing) { testSink?.Invoke(cue,settings.Volume);return; }
            Stop();
            var current=player=new MediaPlayer { Volume=settings.Volume/100.0 };
            current.MediaEnded+=(_,_)=>{ if(player==current) Stop(); };
            current.MediaFailed+=(_,_)=>{
                if(player!=current) return;
                Stop();
                if(preview) Warn(failed);
            };
            current.Open(new Uri(file));
            if(player!=current) return;
            limit.Start();
            current.Play();
        }
        catch(Exception ex) when(Expected(ex))
        {
            Stop();
            if(preview) Warn(failed);
        }
    }

    private void Pick(Cue cue)
    {
        using var picker=new OpenFileDialog {
            Title=Labels[(int)cue]+" 알림음 선택 (최대 16 MB)",
            Filter="알림음 (*.wav, *.mp3)|*.wav;*.mp3", CheckFileExists=true,
            RestoreDirectory=true, AddToRecent=false, DereferenceLinks=false
        };
        if(picker.ShowDialog()==DialogResult.OK) Assign(cue,picker.FileName);
    }

    public void Populate(ToolStripMenuItem root)
    {
        // Let WinForms finish dismissing the nested menus before opening a dialog.
        void Add(ToolStripMenuItem parent,string text,Action action,bool enabled=true,bool check=false)
        {
            var item=new ToolStripMenuItem(text) { Enabled=enabled,Checked=check };
            item.Click+=(_,_)=>{
                void Run(object? state)
                {
                    if(disposed) return;
                    try { action(); }
                    catch(Exception ex) when(Expected(ex))
                    {
                        Warn("저장할 수 없습니다. 로컬 WAV 또는 MP3 파일(최대 16 MB)과 폴더 권한을 확인해 주세요.");
                    }
                }
                if(SynchronizationContext.Current is { } context) context.Post(Run,null);
                else Run(null);
            };
            parent.DropDownItems.Add(item);
        }
        foreach(var cue in Enum.GetValues<Cue>())
        {
            var clip=settings.Clips[(int)cue];
            var name=new StringInfo(clip?.Name ?? "없음");
            string label=name.LengthInTextElements>20 ? name.SubstringByTextElements(0,19)+"…" : name.String;
            var submenu=new ToolStripMenuItem(Labels[(int)cue]+"  ·  "+label.Replace("&","&&"));
            root.DropDownItems.Add(submenu);
            Add(submenu,"파일 선택…",()=>Pick(cue));
            Add(submenu,"미리 듣기",()=>Play(cue,true),clip!=null && settings.Volume>0);
            Add(submenu,"선택 해제",()=>Assign(cue,null),clip!=null);
        }
        root.DropDownItems.Add(new ToolStripSeparator());
        string Level(int v)=>v==0?"음소거":v+"%";
        var volume=new ToolStripMenuItem("음량  ·  "+Level(settings.Volume));
        root.DropDownItems.Add(volume);
        foreach(int v in Levels)
            Add(volume,Level(v),()=>Save(settings with {Volume=v}),check:settings.Volume==v);
        if(player!=null) Add(root,"재생 중지",Stop);
    }

    public void Dispose()
    {
        if(disposed) return;
        disposed=true;
        Stop();
        limit.Dispose();
    }

    public static void Test()
    {
        var dir=Directory.CreateTempSubdirectory("Buddy_Sounds_");
        try
        {
            string wav=Path.Combine(dir.FullName,"test.wav");
            byte[] bytes=Convert.FromHexString("524946462600000057415645666D74201000000001000100401F0000803E00000200100064617461020000000000");
            File.WriteAllBytes(wav,bytes);
            var hits=new List<Cue>();
            void Record(Cue cue,int volume)
            {
                if(volume!=25) throw new InvalidDataException("Cue volume");
                hits.Add(cue);
            }
            using(var fresh=new CharacterSounds(dir.FullName,true) {testSink=Record})
            {
                fresh.Observe(new(0,0,0,true));fresh.Observe(new(1,0,0,true));fresh.Observe(new(0,1,0,true));
                if(hits.Count!=0) throw new InvalidDataException("Expected silent defaults");
                foreach(var cue in Enum.GetValues<Cue>()) fresh.Assign(cue,wav);
                File.WriteAllText(wav,"invalid audio file");
                try { fresh.Assign(Cue.Start,wav);throw new InvalidOperationException("Rejected clip expected"); }
                catch(InvalidDataException) { }
                File.Delete(wav);
            }
            using var cues=new CharacterSounds(dir.FullName,true) {testSink=Record};
            cues.Observe(new(1,0,0,true));cues.Observe(new(2,0,0,true));cues.Observe(new(2,0,0,true));
            cues.Observe(new(1,1,0,true));cues.Observe(new(0,0,1,true));
            cues.Observe(new(0,0,0,false));cues.Observe(new(1,0,0,true));cues.Observe(new(0,2,0,true));
            cues.Assign(Cue.Done,null);cues.Observe(new(0,1,0,true));
            cues.Save(cues.settings with {Volume=0});cues.Observe(new(1,0,0,true));
            if(string.Join(",",hits)!="Start,Done,Stopped,Done") throw new InvalidDataException("Cue routing");
            Console.WriteLine("PASS opt-in character cues, persisted imports, mute, clear and partial completion (silent sink)");
        }
        finally { dir.Delete(true); }
    }
}
