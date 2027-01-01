using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Codex_Buddy;

internal static partial class PetSprites
{
    // Capture the loaded bytes, even if a manually supplied file was later moved.
    // Callers own their copy and cannot mutate the active or staged image.
    public static TransferPet ExportPet()
    {
        var pet = active ?? throw new InvalidOperationException("Load a pet before export.");
        string id = pet.Preset is PetPreset p && p!=PetPreset.Cat ? PresetId(p) : pet.Name;
        return new TransferPet(id, pet.Png == null ? null : (byte[])pet.Png.Clone());
    }

    public static PreparedPet PreparePet(string directory, TransferPet data) => new(directory, data);

    internal sealed class PreparedPet : IDisposable
    {
        private Pet? pending;

        internal PreparedPet(string directory, TransferPet data)
        {
            if (!Path.IsPathFullyQualified(directory))
                throw new ArgumentException("Expected an absolute staging directory.", nameof(directory));
            string folder = Path.Combine(directory, "pet");
            if (Directory.Exists(folder) || File.Exists(folder))
                throw new IOException("The staging pet directory must be new.");
            if (data == null || string.IsNullOrWhiteSpace(data.Identifier) ||
                (data.Alternate!=null ? data.Png!=null : SafeName(data.Name)!=data.Name))
                throw new InvalidDataException("Invalid pet name.");

            if (data.Png != null)
            {
                if (data.Png.Length is < 33 or > MaxBytes)
                    throw new InvalidDataException("Invalid sprite sheet size.");
                var bytes = (byte[])data.Png.Clone();
                string key = Convert.ToHexString(SHA256.HashData(bytes));
                pending = SaveImage(folder, bytes, key, data.Name, replace: false);
                return;
            }

            // Keep the built-in selection and its local display name in older transfers.
            var stock = BuiltIn(data.Name, "local", data.Alternate ?? PetPreset.Cat);
            try
            {
                Directory.CreateDirectory(folder);
                string marker = data.Alternate!=null ? data.Identifier :
                    data.Name == "Buddy" ? "builtin" : "builtin\n" + data.Name;
                WriteAtomic(Path.Combine(folder, Selection), Encoding.UTF8.GetBytes(marker), replace: false);
                pending = stock;
            }
            catch { stock.Dispose(); throw; }
        }

        // The caller commits the complete profile first. The UI-thread handoff
        // requires no path resolution, file operations or decoding.
        public void Activate()
        {
            if (pending is not Pet next) return;
            pending = null;
            Swap(next, ref active);
        }

        public void Dispose()
        {
            pending?.Dispose();
            pending = null;
        }
    }
}
