using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Codex_Buddy;

// Exercise the same import, activation and restart paths used by the menu.
// Every profile is below the test directory. No player or file picker is used.
internal static class ProfileTransferTests
{
    private static void Check(bool condition,string what)
    {
        if(!condition) throw new InvalidDataException("Profile transfer: "+what);
    }

    private static void CheckPet(TransferPet expected,TransferPet actual)
    {
        Check(actual.Identifier==expected.Identifier && actual.Name==expected.Name,"character identity");
        Check(expected.Png==null ? actual.Png==null :
            actual.Png!=null && expected.Png.AsSpan().SequenceEqual(actual.Png),"character PNG");
    }

    private static void CheckSounds(TransferSounds expected,TransferSounds actual)
    {
        Check(actual.Volume==expected.Volume && actual.Clips.Length==3,"volume and cue count");
        for(int i=0;i<3;i++)
        {
            var wanted=expected.Clips[i];
            var clip=actual.Clips[i];
            Check(wanted==null ? clip==null :
                clip!=null && clip.Name==wanted.Name && wanted.Data.AsSpan().SequenceEqual(clip.Data),
                $"clip {i} name, content and assignment");
        }
    }

    private static void CheckLive(TransferBundle expected,CharacterSounds cues)
    {
        Check(PetSprites.Source=="local","stored selection unexpectedly fell back to the bundled pet");
        CheckPet(expected.Pet,PetSprites.ExportPet());
        CheckSounds(expected.Sounds,cues.ExportSounds());
        if(expected.Pet.Png!=null)
        {
            using var frame=PetSprites.RenderSprite(new Size(220,240),Face.Idle,0,0,false);
            Check(frame.GetPixel(110,106).ToArgb()==Color.Teal.ToArgb(),"rendered imported character");
        }
    }

    private static string Active(string root)
    {
        var path=Path.GetFullPath(ProfileTransfer.ActiveDirectory(root));
        Check(path.Equals(root,StringComparison.OrdinalIgnoreCase) ||
              path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),
              "active profile escaped its test root");
        return path;
    }

    // Discard the previous in-memory selection before each simulated launch, so
    // a missing file cannot be hidden by a pet left over from the source machine.
    private static CharacterSounds Reopen(string root)
    {
        string path=Active(root);
        PetSprites.Load(allowOverride:false,directory:path);
        PetSprites.Load(allowOverride:true,directory:path);
        return new CharacterSounds(path,true);
    }

    private static TransferBundle MakeArchive(string root,string package)
    {
        string raw=Directory.CreateDirectory(Path.Combine(root,"원본")).FullName;
        string png=Path.Combine(raw,"테스트 캐릭터.png");
        string begin=Path.Combine(raw,"작업 시작.wav");
        string end=Path.Combine(raw,"작업 완료.wav");
        using(var sheet=PetSprites.Paint(1536,1872,g=>{
            for(int row=0;row<9;row++)
                for(int col=0;col<8;col++)
                    g.FillEllipse(Brushes.Teal,192*col+60,208*row+72,72,72);
        })) sheet.Save(png,ImageFormat.Png);
        // PCM, one mono 16-bit sample at 8 kHz. Distinct data catches swapped cues.
        byte[] wav=Convert.FromHexString("524946462600000057415645666D74201000000001000100401F0000803E00000200100064617461020000000000");
        File.WriteAllBytes(begin,wav);
        wav[^2]=1;
        File.WriteAllBytes(end,wav);
        var pet=new TransferPet(Path.GetFileNameWithoutExtension(png),File.ReadAllBytes(png));
        var sounds=new TransferSounds(50,[
            new TransferClip(Path.GetFileName(begin),File.ReadAllBytes(begin)),
            new TransferClip(Path.GetFileName(end),File.ReadAllBytes(end)),null]);
        string source=Directory.CreateDirectory(Path.Combine(root,"보내는 PC")).FullName;
        using(var prepared=PetSprites.PreparePet(source,pet))
        using(var cues=CharacterSounds.PrepareSounds(source,true,sounds))
        {
            prepared.Activate();
            CheckSounds(sounds,cues.ExportSounds());
        }
        Directory.Delete(raw,true);
        using(var reopened=Reopen(source))
        {
            CheckLive(new TransferBundle(pet,sounds),reopened);
            ProfileTransfer.Export(package,reopened);
        }
        PetSprites.Load(allowOverride:false,directory:source);
        Directory.Delete(source,true);
        var bundle=ProfileTransfer.Read(package);
        CheckPet(pet,bundle.Pet);
        CheckSounds(sounds,bundle.Sounds);
        return bundle;
    }

    private static void CheckPresets(string root,string archive,TransferBundle custom)
    {
        using var previous=Reopen(root);
        using var cues=ProfileTransfer.Import(root,true,custom,previous);
        string source=Active(root);
        string pet=Path.Combine(source,"pet");
        Check(PetSprites.Preset==null,"imported PNG reported a preset");
        using(var locked=File.Open(Path.Combine(pet,"selection.txt"),FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            try
            {
                PetSprites.SelectPreset(PetPreset.Rabbit,source);
                throw new InvalidOperationException("Locked preset selection was overwritten.");
            }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException) { }
        }
        CheckLive(custom,cues);
        using(var reopened=Reopen(root))CheckLive(custom,reopened);
        Check(Directory.GetFiles(pet,"*.tmp").Length==0,"failed preset save left a temporary file");

        foreach(var preset in new[]{PetPreset.Rabbit,PetPreset.Robot,PetPreset.RedPanda,PetPreset.Cat})
        {
            string directory=Active(root);
            using var current=Reopen(root);
            Check(PetSprites.SelectPreset(preset,directory) && PetSprites.Preset==preset &&
                  !PetSprites.SelectPreset(preset,directory),"preset selection or duplicate switch");
            using var restarted=Reopen(root);
            Check(PetSprites.Preset==preset,"preset after restart");
            CheckSounds(custom.Sounds,restarted.ExportSounds());
            ProfileTransfer.Export(archive,restarted,replace:true,options:new TransferOptions(2,true,false,false,1));
            var saved=ProfileTransfer.Read(archive);
            Check(saved.Pet.Png==null && (saved.Pet.Alternate??PetPreset.Cat)==preset,"preset export");
            PetSprites.Load(allowOverride:false,directory:directory);
            using var imported=ProfileTransfer.Import(root,true,saved,restarted);
            CheckLive(saved,imported);
            using var loaded=Reopen(root);
            Check(PetSprites.Preset==preset,"preset after transfer and restart");
            CheckLive(saved,loaded);
        }
        string[] retained=Directory.GetFiles(Path.Combine(pet,"imports"),"*.png");
        Check(retained.Length==1 && File.ReadAllBytes(retained[0]).AsSpan().SequenceEqual(custom.Pet.Png),
            "switching presets removed the previous PNG");

        // A legacy label matching a translated preset name is still a label.
        using var before=Reopen(root);
        using var named=ProfileTransfer.Import(root,true,
            custom with {Pet=new TransferPet("Star rabbit",null)},before);
        using var legacy=Reopen(root);
        Check(PetSprites.Preset==PetPreset.Cat && PetSprites.Name=="Star rabbit","legacy built-in name");
        Console.WriteLine("PASS four presets, failed switch rollback, PNG retention, sound and selection transfer");
    }

    public static void Run()
    {
        // Start with the built-in cat. Use only the synthetic sheet from
        // MakeArchive for transfer checks so no user files are read.
        var initial=(PetSprites.Source,PetSprites.Name);
        Check(initial.Source=="builtin","expected a bundled starting pet");
        var temp=Directory.CreateTempSubdirectory("Buddy_Transfer_");
        try
        {
            string archive=Path.Combine(temp.FullName,"내 설정.buddy");
            var bundle=MakeArchive(temp.FullName,archive);
            byte[] original=File.ReadAllBytes(archive);
            File.Delete(archive);
            string target=temp.CreateSubdirectory("받는 PC").FullName;
            string prefs=Path.Combine(target,"preferences.json");
            string language=Path.Combine(target,"language.txt");
            File.WriteAllText(language,"ja");
            var local=new OverlayOptions(Right:821,Bottom:634) {BadgePosition=2};
            local.Save(prefs);
            var legacy=new TransferOptions(3,false,true,true);
            using(var empty=Reopen(target))
            using(var imported=ProfileTransfer.Import(target,true,bundle,empty))
                CheckLive(bundle,imported);
            Check(OverlayOptions.Load(prefs,true)==local,"V1 preserves all destination options");

            using(var current=Reopen(target))
            {
                CheckLive(bundle,current);
                string before=Active(target);
                var stock=new TransferPet("Buddy",null);
                var bad=bundle with {
                    Pet=stock, Sounds=new TransferSounds(10,[
                        null,bundle.Sounds.Clips[0],new TransferClip("오류.wav",new byte[44])]) };
                try
                {
                    using var unexpected=ProfileTransfer.Import(target,true,bad,current);
                    throw new InvalidOperationException("Corrupt replacement was accepted.");
                }
                catch(InvalidDataException) { }
                Check(Active(target)==before,"broken replacement changed the active profile");
                CheckLive(bundle,current);

                // Deny delete sharing on the pointer, mimicking a failed Windows
                // commit after both payloads have been written successfully.
                using(var locked=File.Open(Path.Combine(target,"active-profile.txt"),
                    FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    try
                    {
                        using var unexpected=ProfileTransfer.Import(target,true,
                            bundle with {Pet=stock,Options=legacy with {BadgePosition=1}},current);
                        throw new InvalidOperationException("Locked selection marker was replaced.");
                    }
                    catch(Exception error) when(error is IOException or UnauthorizedAccessException) { }
                }
                Check(Active(target)==before,"failed commit changed the active profile");
                Check(OverlayOptions.Load(prefs,true)==local,"failed commit changed the label side");
                CheckLive(bundle,current);
            }

            using(var surviving=Reopen(target))
            {
                CheckLive(bundle,surviving);
                ProfileTransfer.Export(archive,surviving);
                Check(original.AsSpan().SequenceEqual(File.ReadAllBytes(archive)),"re-exported archive bytes");
                var roundTrip=ProfileTransfer.Read(archive);
                CheckPet(bundle.Pet,roundTrip.Pet);
                CheckSounds(bundle.Sounds,roundTrip.Sounds);
                var replacement=roundTrip with {
                    Pet=new TransferPet("Buddy",null),
                    Sounds=new TransferSounds(0,[null,roundTrip.Sounds.Clips[1],roundTrip.Sounds.Clips[0]]) };
                ProfileTransfer.Export(archive,surviving,replace:true,options:legacy);
                var v2=ProfileTransfer.Read(archive);
                using(var next=ProfileTransfer.Import(target,true,v2,surviving))
                {
                    Check(OverlayOptions.Load(prefs,true)==(local with {Size=3,AlwaysOnTop=false,Still=true}),
                        "V2 restores other display options and preserves label side and coordinates");
                    var native=new TaskSound(Path.Combine(target,"config.toml"));
                    var source=new OverlayOptions(Right:1024,Bottom:768) {BadgePosition=1};
                    ProfileTransfer.Export(archive,next,replace:true,options:source.Portable(native));
                    var v3=ProfileTransfer.Read(archive);
                    using var applied=ProfileTransfer.Import(target,true,v3,next);
                    var loaded=OverlayOptions.Load(prefs,true);
                    Check(loaded==(local with {BadgePosition=1}) && File.ReadAllText(language)=="ja",
                        "V3 restores the label side and retains destination coordinates and language");
                    byte[] exported=File.ReadAllBytes(archive);
                    ProfileTransfer.Export(archive,applied,replace:true,options:loaded.Portable(native));
                    Check(exported.AsSpan().SequenceEqual(File.ReadAllBytes(archive)),
                        "coordinates excluded from V3 re-export");
                }
                using var active=Reopen(target);
                using(var next=ProfileTransfer.Import(target,true,replacement,active))
                    CheckLive(replacement,next);
                using var restarted=Reopen(target);
                CheckLive(replacement,restarted);
            }
            CheckPresets(target,archive,bundle);
        }
        finally
        {
            try { PetSprites.Load(allowOverride:false,directory:temp.FullName); }
            finally { temp.Delete(true); }
        }
        Check(initial==(PetSprites.Source,PetSprites.Name),"restore original bundled selection");
        Console.WriteLine("PASS isolated profile transfer, lost originals, cue bytes, restart, rejection and replacement");
    }
}
