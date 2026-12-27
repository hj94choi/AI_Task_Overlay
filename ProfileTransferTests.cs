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
        Check(actual.Name==expected.Name,"character name");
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

    public static void Run()
    {
        // Program --test starts on the bundled selection. Never persist that
        // selection in an archive: a private build may contain personal artwork.
        var initial=(PetSprites.Source,PetSprites.Name);
        Check(initial.Source is "builtin" or "embedded","expected a bundled starting pet");
        var temp=Directory.CreateTempSubdirectory("Buddy_Transfer_");
        try
        {
            string archive=Path.Combine(temp.FullName,"내 설정.buddy");
            var bundle=MakeArchive(temp.FullName,archive);
            byte[] original=File.ReadAllBytes(archive);
            File.Delete(archive);
            string target=temp.CreateSubdirectory("받는 PC").FullName;
            using(var empty=Reopen(target))
            using(var imported=ProfileTransfer.Import(target,true,bundle,empty))
                CheckLive(bundle,imported);

            using(var current=Reopen(target))
            {
                CheckLive(bundle,current);
                string before=Active(target);
                var robot=new TransferPet("Buddy",null);
                var bad=bundle with {
                    Pet=robot, Sounds=new TransferSounds(10,[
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
                        using var unexpected=ProfileTransfer.Import(target,true,bundle with {Pet=robot},current);
                        throw new InvalidOperationException("Locked selection marker was replaced.");
                    }
                    catch(Exception error) when(error is IOException or UnauthorizedAccessException) { }
                }
                Check(Active(target)==before,"failed commit changed the active profile");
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
                using(var next=ProfileTransfer.Import(target,true,replacement,surviving))
                    CheckLive(replacement,next);
                using var restarted=Reopen(target);
                CheckLive(replacement,restarted);
            }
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
