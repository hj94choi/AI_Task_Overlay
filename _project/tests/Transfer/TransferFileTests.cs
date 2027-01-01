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
                // The exact suffix excludes any local screen coordinates.
                int version=expected.Length==4?2:3;
                if(bytes.Length!=original.Length+expected.Length || bytes[prefix]!=version ||
                   !bytes.AsSpan(0,prefix).SequenceEqual("Codex_Buddy\0"u8) ||
                   !bytes.AsSpan(start,original.Length-start).SequenceEqual(original.AsSpan(start)) ||
                   !bytes.AsSpan(original.Length).SequenceEqual(expected) ||
                   !bytes.AsSpan(prefix+1,32).SequenceEqual(SHA256.HashData(bytes.AsSpan(start))))
                    throw new InvalidDataException($"V{version} wire layout, field order or digest mismatch");
                if(ProfileTransfer.Read(file).Options!=options)
                    throw new InvalidDataException($"V{version} options did not round-trip");
                return bytes;
            }
            RoundTrip(new TransferOptions(0,false,true,false),[0,0,1,0]);
            RoundTrip(new TransferOptions(3,true,false,true),[3,1,0,1]);
            RoundTrip(new TransferOptions(1,false,false,true),[1,0,0,1]);
            var versionTwo=RoundTrip(new TransferOptions(2,true,true,false),[2,1,1,0]);
            damaged=(byte[])versionTwo.Clone();
            damaged[prefix]=3;
            Reject(damaged,"V3 without a label side");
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
            var selected=new TransferOptions(2,true,true,false,3);
            for(int side=0;side<3;side++)
                RoundTrip(selected with {BadgePosition=side},[2,1,1,0,(byte)side]);
            var versionThree=RoundTrip(selected,[2,1,1,0,3]);
            foreach(int invalid in new[]{-1,4,256})
            {
                try
                {
                    ProfileTransfer.Export(file,cues,replace:true,options:selected with {BadgePosition=invalid});
                    throw new InvalidOperationException("Exported an invalid label side");
                }
                catch(InvalidDataException) { }
            }
            if(!versionThree.AsSpan().SequenceEqual(File.ReadAllBytes(file)))
                throw new InvalidDataException("Invalid label side replaced the previous export");
            damaged=(byte[])versionThree.Clone();
            damaged[prefix]=4;
            Reject(damaged,"unknown version 4");
            damaged[prefix]=2;
            Reject(damaged,"V3 payload mislabeled as V2");
            Reject(versionThree[..^1],"truncated V3",true);
            Reject([..versionThree,0],"unexpected V3 trailing byte",true);
            damaged=(byte[])versionThree.Clone();
            damaged[^1]^=1;
            Reject(damaged,"valid label side with a stale checksum");
            damaged[^1]=4;
            Reject(damaged,"out-of-range label side",true);
            damaged[^1]=byte.MaxValue;
            Reject(damaged,"0xFF label side",true);
            // Reserved stock identifiers are valid only for a known, image-free preset.
            byte[] withPreset=[..versionThree.AsSpan(0,start),12,0,.."preset:robot"u8,..versionThree.AsSpan(offset)];
            SHA256.HashData(withPreset.AsSpan(start)).CopyTo(withPreset,prefix+1);
            File.WriteAllBytes(file,withPreset);
            if(ProfileTransfer.Read(file).Pet.Alternate!=PetPreset.Robot)
                throw new InvalidDataException("Stable robot identifier rejected");
            damaged=(byte[])withPreset.Clone();
            damaged[start+2+11]=(byte)'x';
            Reject(damaged,"unknown preset",true);
            int image=start+2+12;
            damaged=[..withPreset.AsSpan(0,image),1,0,0,0,42,..withPreset.AsSpan(image+4)];
            Reject(damaged,"preset with image data",true);
            Console.WriteLine("PASS V1/V2 compatibility, V3 four label sides, exact layout, media, overwrite protection, invalid fields and checksums");
        }
        finally {temp.Delete(true);}
    }
}
