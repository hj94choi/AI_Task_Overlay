using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;

namespace Codex_Buddy;

// Use real menu actions in the window test, replacing only the native pickers
// and confirmation boxes, never operating on an interactive user's desktop.
internal sealed class TransferFileTests(string path) : ITransferDialogs
{
    internal bool Approve;
    internal bool Cancel;
    internal int Confirmations,Completed,Failures;
    public string? Choose(bool importing) => Cancel?null:path;
    public bool Confirm(TransferBundle bundle)
    {
        Confirmations++;
        return Approve;
    }
    public void Finish(bool importing,Exception? error)
    {
        if(error==null)Completed++;
        else Failures++;
    }

    public static void Run()
    {
        var temp=Directory.CreateTempSubdirectory("Buddy_File_");
        try
        {
            var file=Path.Combine(temp.FullName,"settings.buddy");
            using var cues=new CharacterSounds(temp.FullName,true);
            ProfileTransfer.Export(file,cues);
            var original=File.ReadAllBytes(file);
            var restored=ProfileTransfer.Read(file);
            var pet=PetSprites.ExportPet();
            if(restored.Pet.Name!=pet.Name || !restored.Pet.Png.AsSpan().SequenceEqual(pet.Png))
                throw new InvalidDataException("Bundled pet export mismatch");
            try
            {
                ProfileTransfer.Export(file,cues);
                throw new InvalidOperationException("Overwrote a file without permission");
            }
            catch(IOException) { }
            if(!original.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                throw new InvalidDataException("Changed an existing export");
            void Reject(byte[] bytes)
            {
                File.WriteAllBytes(file,bytes);
                try
                {
                    ProfileTransfer.Read(file);
                    throw new InvalidOperationException("An invalid file passed the reader");
                }
                catch(InvalidDataException) { }
            }
            Reject(original[..^1]);
            var damaged=(byte[])original.Clone();
            damaged[^1]^=1;
            Reject(damaged);
            Reject([..original,0]);
            damaged=(byte[])original.Clone();
            int prefix="Codex_Buddy\0"u8.Length;
            damaged[prefix]=2;
            Reject(damaged);
            damaged[prefix]=1;
            int start=prefix+1+32;
            int offset=start+2+BinaryPrimitives.ReadUInt16LittleEndian(damaged.AsSpan(start));
            BinaryPrimitives.WriteInt32LittleEndian(damaged.AsSpan(offset),int.MaxValue);
            SHA256.HashData(damaged.AsSpan(start)).CopyTo(damaged,prefix+1);
            Reject(damaged);
            ProfileTransfer.Export(file,cues,replace:true);
            if(!original.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                throw new InvalidDataException("Approved file replacement did not round-trip");
            Console.WriteLine("PASS bundled media, overwrite protection, version, size and checksum checks");
        }
        finally {temp.Delete(true);}
    }
}
