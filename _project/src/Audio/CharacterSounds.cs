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
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// The character has its own opt-in cues. No changes to Codex or the device mixer.
internal sealed class CharacterSounds : IDisposable
{
    private enum Cue { Start, Done, Stopped }
    internal static string CueLabel(int index) => (Cue)index switch
    {
        Cue.Start => T("작업 시작","Task started","タスク開始"),
        Cue.Done => T("작업 완료","Task completed","タスク完了"),
        Cue.Stopped => T("작업 중단","Task stopped","タスク中断"),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };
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
    private bool disposed,settingsLoaded;
    private Action<Cue,int>? testSink;

    public CharacterSounds(string directory,bool testing)
    {
        this.testing=testing;
        folder=Path.Combine(Path.GetFullPath(directory),"sounds");
        config=Path.Combine(folder,"settings.json");
        limit.Tick+=(_,_)=>Stop();
        try
        {
            if(!LocalFile(config,true)) return;
            if(!File.Exists(config)) { settingsLoaded=true;return; }
            if(new FileInfo(config).Length>16384) return;
            var saved=JsonSerializer.Deserialize<Settings>(File.ReadAllBytes(config));
            if(saved?.Clips is not {Length:3} || !Array.Exists(Levels,v=>v==saved.Volume)) return;
            foreach(var clip in saved.Clips)
                if(clip!=null && (clip.Extension is not (".mp3" or ".wav") ||
                    clip.Name is not {Length:>0 and <=255} || clip.Name!=Path.GetFileName(clip.Name))) return;
            settings=saved;
            settingsLoaded=true;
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
                if(size>file.Length-14) throw new InvalidDataException();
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
    private void Save(Settings next,bool replace=true)
    {
        EnsureFolder();
        string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                JsonSerializer.Serialize(stream,next);
            File.Move(temp,config,replace);
            settings=next;
            settingsLoaded=true;
            Stop();
        }
        finally { Remove(temp); }
    }

    // A transfer contains display names and assigned audio only. Never trust a
    // display name as a destination path, even after validating its extension.
    private static string ClipExtension(string? name)
    {
        if(name is not {Length:>4 and <=255} || name!=name.Trim() || name[0]=='.' ||
           name!=Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new InvalidDataException("Invalid sound name");
        foreach(char c in name)
            if(char.IsControl(c) || c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069')
                throw new InvalidDataException("Invalid sound name");
        string extension=Path.GetExtension(name).ToLowerInvariant();
        if(extension is not (".wav" or ".mp3")) throw new InvalidDataException("Invalid sound extension");
        string device=name[..name.IndexOf('.')].TrimEnd().ToUpperInvariant();
        if(device is "CON" or "NUL" or "AUX" or "PRN" or "CONIN$" or "CONOUT$" ||
           (device.Length==4 && device[..3] is ("COM" or "LPT") && "0123456789¹²³".Contains(device[3])))
            throw new InvalidDataException("Reserved sound name");
        return extension;
    }

    internal TransferSounds ExportSounds()
    {
        if(disposed || !settingsLoaded) throw new InvalidDataException("Unavailable sound settings");
        var result=new TransferClip?[3];
        for(int i=0;i<result.Length;i++)
        {
            if(settings.Clips[i] is not Clip clip) continue;
            string path=FileFor(clip);
            if(ClipExtension(clip.Name)!=clip.Extension || !LocalFile(path))
                throw new InvalidDataException("Missing or invalid sound");
            using var input=File.OpenRead(path);
            Validate(input,clip.Extension);
            input.Position=0;
            byte[] data=new byte[checked((int)input.Length)];
            input.ReadExactly(data);
            result[i]=new TransferClip(clip.Name,data);
        }
        return new TransferSounds(settings.Volume,result);
    }

    // The caller owns this new staging profile and activates it only after every
    // component succeeds. An existing sound directory must never be overwritten.
    internal static CharacterSounds PrepareSounds(string directory,bool testing,TransferSounds data)
    {
        if(data?.Clips is not {Length:3} || !Array.Exists(Levels,v=>v==data.Volume))
            throw new InvalidDataException("Invalid sound settings");
        var clips=new Clip?[3];
        for(int i=0;i<clips.Length;i++)
        {
            if(data.Clips[i] is not TransferClip item) continue;
            string extension=ClipExtension(item.Name);
            if(item.Data is null) throw new InvalidDataException("Missing sound data");
            using var input=new MemoryStream(item.Data,false);
            Validate(input,extension);
            clips[i]=new Clip(Guid.NewGuid(),extension,item.Name);
        }
        string destination=Path.Combine(Path.GetFullPath(directory),"sounds");
        if(!LocalFile(destination,true) || Directory.Exists(destination) || File.Exists(destination))
            throw new InvalidDataException("A fresh sound directory is required");
        var result=new CharacterSounds(directory,testing);
        try
        {
            result.EnsureFolder();
            for(int i=0;i<clips.Length;i++)
            {
                if(clips[i] is not Clip clip) continue;
                using var output=new FileStream(result.FileFor(clip),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                output.Write(data.Clips[i]!.Data);
            }
            result.Save(new Settings(data.Volume,clips),replace:false);
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    internal void ResumeFrom(CharacterSounds previous) => this.previous=previous.previous;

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
        MessageBox.Show(text,PetSounds,MessageBoxButtons.OK,MessageBoxIcon.Warning);
    private void Play(Cue cue,bool preview=false)
    {
        if(disposed || settings.Volume==0 || settings.Clips[(int)cue] is not Clip clip) return;
        string failed=T("재생할 수 없습니다. 다른 WAV 또는 MP3 파일을 선택해 주세요.",
            "Couldn’t play this sound. Choose another WAV or MP3 file.",
            "再生できません。別の WAV または MP3 ファイルを選んでください。");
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
            Title=CueLabel((int)cue)+T(" 알림음 선택 (최대 16 MiB)"," · Choose a sound (up to 16 MiB)",
                " · 通知音を選択（最大 16 MiB）"),
            Filter=T("알림음","Sounds","通知音")+" (*.wav, *.mp3)|*.wav;*.mp3", CheckFileExists=true,
            RestoreDirectory=true, AddToRecent=false, DereferenceLinks=false
        };
        if(picker.ShowDialog()==DialogResult.OK) Assign(cue,picker.FileName);
    }

    public void Populate(ToolStripMenuItem root)
    {
        root.DropDown.ShowItemToolTips=true;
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
                        Warn(T("저장할 수 없습니다. 로컬 WAV 또는 MP3 파일(최대 16 MiB)과 폴더 권한을 확인해 주세요.",
                            "Couldn’t save the sound. Check the local WAV or MP3 file (up to 16 MiB) and folder permissions.",
                            "保存できませんでした。ローカルの WAV または MP3 ファイル（最大 16 MiB）とフォルダーの権限を確認してください。"));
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
            var name=new StringInfo(clip?.Name ?? None);
            string label=name.LengthInTextElements>20 ? name.SubstringByTextElements(0,19)+"…" : name.String;
            // Only the menu label uses mnemonic escaping. The profile retains the original
            // filename, not its source path or the private name of the managed copy.
            var submenu=new ToolStripMenuItem(CueLabel((int)cue)+"  ·  "+label.Replace("&","&&")) {
                AutoToolTip=false,ToolTipText=clip?.Name??string.Empty,AccessibleDescription=clip?.Name
            };
            root.DropDownItems.Add(submenu);
            Add(submenu,T("파일 선택…","Choose file…","ファイルを選択…"),()=>Pick(cue));
            Add(submenu,T("미리 듣기","Preview","試聴"),()=>Play(cue,true),clip!=null && settings.Volume>0);
            Add(submenu,T("선택 해제","Clear selection","選択を解除"),()=>Assign(cue,null),clip!=null);
        }
        root.DropDownItems.Add(new ToolStripSeparator());
        string Level(int v)=>v==0?T("음소거","Mute","ミュート"):v+"%";
        var volume=new ToolStripMenuItem(T("음량","Volume","音量")+"  ·  "+Level(settings.Volume));
        root.DropDownItems.Add(volume);
        foreach(int v in Levels)
            Add(volume,Level(v),()=>Save(settings with {Volume=v}),check:settings.Volume==v);
        if(player!=null) Add(root,T("재생 중지","Stop playback","再生を停止"),Stop);
    }

    public void Dispose()
    {
        if(disposed) return;
        disposed=true;
        Stop();
        limit.Dispose();
    }

    private static void TestTransfer(string root,byte[] bytes)
    {
        static void Reject(Action action)
        {
            try { action(); }
            catch(InvalidDataException) { return; }
            throw new InvalidOperationException("Expected sound transfer rejection");
        }
        string empty=Path.Combine(root,"empty"),mapped=Path.Combine(root,"mapped");
        using(var muted=PrepareSounds(empty,true,new TransferSounds(0,[null,null,null])))
            muted.Observe(new(1,0,0,true));
        using var baseline=new CharacterSounds(empty,true);
        if(baseline.ExportSounds() is not {Volume:0,Clips:[null,null,null]})
            throw new InvalidDataException("Silent profile did not persist");
        baseline.Observe(new(1,0,0,true));
        const string label="완료 & 알림 long sound name 通知音.WAV";
        var data=new TransferSounds(50,[null,new TransferClip(label,bytes),null]);
        using var ready=PrepareSounds(mapped,true,data);
        int heard=0;
        ready.testSink=(cue,volume)=>heard+=cue==Cue.Done && volume==50 ? 1 : 100;
        ready.ResumeFrom(baseline);
        ready.Observe(new(1,0,0,true));
        ready.Observe(new(0,1,0,true));
        if(heard!=1) throw new InvalidDataException("Running gauge lost on sound profile swap");
        Reject(()=>PrepareSounds(mapped,true,data).Dispose());
        using var restored=new CharacterSounds(mapped,true);
        foreach(string code in new[]{"ko","en","ja"})UiLanguage.Preview(code,()=>{
            using var rootMenu=new ToolStripMenuItem(PetSounds);
            restored.Populate(rootMenu);
            var assigned=(ToolStripMenuItem)rootMenu.DropDownItems[1];
            var unassigned=(ToolStripMenuItem)rootMenu.DropDownItems[0];
            if(!rootMenu.DropDown.ShowItemToolTips || assigned.ToolTipText!=label ||
               assigned.AccessibleDescription!=label || assigned.Text is not string caption ||
               !caption.StartsWith(CueLabel(1)+"  ·  완료 && 알림",StringComparison.Ordinal) ||
               !caption.EndsWith("…",StringComparison.Ordinal) || !string.IsNullOrEmpty(unassigned.ToolTipText) ||
               unassigned.Text!=CueLabel(0)+"  ·  "+None ||
               unassigned.DropDownItems[1].Enabled || unassigned.DropDownItems[2].Enabled)
                throw new InvalidDataException("Sound menu filename, empty cue or disabled actions: "+code);
        });
        var copy=restored.ExportSounds();
        if(copy.Volume!=50 || copy.Clips[0]!=null || copy.Clips[2]!=null ||
           copy.Clips[1] is not {Name:label} item || !bytes.AsSpan().SequenceEqual(item.Data))
            throw new InvalidDataException("Sound data or display name changed");
        foreach(string name in new[]{"","../bad.wav","con.wav","x.wav:stream","x.mp3","x.wav "})
            Reject(()=>PrepareSounds(Path.Combine(root,"rejected"),true,
                new TransferSounds(25,[new TransferClip(name,bytes),null,null])).Dispose());
        Reject(()=>PrepareSounds(Path.Combine(root,"rejected"),true,
            new TransferSounds(25,[new TransferClip("bad.wav",new byte[44]),null,null])).Dispose());
        File.Delete(restored.FileFor(restored.settings.Clips[1]!));
        Reject(()=>restored.ExportSounds());
        Console.WriteLine("PASS sound profile transfer, mute, display names, rejected clips and resumed activity (silent sink)");
    }

    public static void Test()
    {
        var dir=Directory.CreateTempSubdirectory("Buddy_Sounds_");
        try
        {
            string wav=Path.Combine(dir.FullName,"test.wav");
            byte[] bytes=Convert.FromHexString("524946462600000057415645666D74201000000001000100401F0000803E00000200100064617461020000000000");
            TestTransfer(dir.FullName,bytes);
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
