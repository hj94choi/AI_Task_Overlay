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
            int prefix="Codex_Buddy\0"u8.Length;
            int start=prefix+1+32;
            if(original[prefix]!=1 || restored.Options!=null)
                throw new InvalidDataException("V1 must leave display and Codex sound options unspecified");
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
            void Reject(byte[] bytes,string reason,bool updateDigest=false)
            {
                // Repair the checksum when testing the schema itself. A checksum
                // failure alone cannot establish that invalid fields were rejected.
                if(updateDigest)SHA256.HashData(bytes.AsSpan(start)).CopyTo(bytes,prefix+1);
                File.WriteAllBytes(file,bytes);
                try
                {
                    ProfileTransfer.Read(file);
                    throw new InvalidOperationException("Reader accepted "+reason);
                }
                catch(InvalidDataException) { }
            }
            Reject(original[..^1],"truncated V1");
            var damaged=(byte[])original.Clone();
            damaged[^1]^=1;
            Reject(damaged,"corrupted V1 payload");
            Reject([..original,0],"unexpected V1 trailing byte",true);
            damaged=(byte[])original.Clone();
            damaged[prefix]=2;
            Reject(damaged,"V2 without options");
            damaged[prefix]=1;
            int offset=start+2+BinaryPrimitives.ReadUInt16LittleEndian(damaged.AsSpan(start));
            BinaryPrimitives.WriteInt32LittleEndian(damaged.AsSpan(offset),int.MaxValue);
            Reject(damaged,"oversized image",true);
            ProfileTransfer.Export(file,cues,replace:true);
            if(!original.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                throw new InvalidDataException("Approved file replacement did not round-trip");

            byte[] RoundTrip(TransferOptions options,byte[] expected)
            {
                ProfileTransfer.Export(file,cues,replace:true,options:options);
                var bytes=File.ReadAllBytes(file);
                // Apart from the version and digest, V2 is exactly the V1 body plus
                // these four bytes. Screen coordinates belong to the destination.
                if(bytes.Length!=original.Length+4 || bytes[prefix]!=2 ||
                   !bytes.AsSpan(0,prefix).SequenceEqual("Codex_Buddy\0"u8) ||
                   !bytes.AsSpan(start,original.Length-start).SequenceEqual(original.AsSpan(start)) ||
                   !bytes.AsSpan(original.Length).SequenceEqual(expected) ||
                   !bytes.AsSpan(prefix+1,32).SequenceEqual(SHA256.HashData(bytes.AsSpan(start))))
                    throw new InvalidDataException("V2 wire layout, field order or digest mismatch");
                if(ProfileTransfer.Read(file).Options!=options)
                    throw new InvalidDataException("V2 options did not round-trip");
                return bytes;
            }
            RoundTrip(new TransferOptions(0,false,true,false),[0,0,1,0]);
            RoundTrip(new TransferOptions(3,true,false,true),[3,1,0,1]);
            RoundTrip(new TransferOptions(1,false,false,true),[1,0,0,1]);
            var versionTwo=RoundTrip(new TransferOptions(2,true,true,false),[2,1,1,0]);
            damaged=(byte[])versionTwo.Clone();
            damaged[prefix]=3;
            Reject(damaged,"unknown version 3");
            damaged[prefix]=1;
            Reject(damaged,"V2 payload mislabeled as V1");
            Reject(versionTwo[..^1],"truncated V2 options",true);
            Reject([..versionTwo,0],"unexpected V2 trailing byte",true);
            damaged=(byte[])versionTwo.Clone();
            damaged[^1]^=1;
            Reject(damaged,"valid sound toggle with a stale checksum");
            string[] fields=["size","pin","motion","Codex sound"];
            for(int i=0;i<fields.Length;i++)
            {
                damaged=(byte[])versionTwo.Clone();
                damaged[original.Length+i]=(byte)(i==0?4:2);
                Reject(damaged,"out-of-range "+fields[i],true);
                damaged[original.Length+i]=byte.MaxValue;
                Reject(damaged,"0xFF "+fields[i],true);
            }
            Console.WriteLine("PASS V1 compatibility, V2 four-field layout and round-trip, media, overwrite protection, invalid fields and checksums");
        }
        finally {temp.Delete(true);}
    }
}
