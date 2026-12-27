using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace Codex_Buddy;

internal static partial class PetSprites
{
    private const string Selection = "selection.txt";

    private static string LocalFolder()
    {
        string root=ProfileTransfer.Root;
        if (!Path.IsPathFullyQualified(root)) throw new IOException("Missing local application data folder.");
        return Path.Combine(ProfileTransfer.ActiveDirectory(root), "pet");
    }

    // GDI+ can report corrupt images as ArgumentException or OutOfMemoryException.
    private static bool PetError(Exception error) => error is IOException or UnauthorizedAccessException
        or InvalidDataException or ArgumentException or ExternalException or OutOfMemoryException;

    public static bool Pick()
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "닷 펫 선택 · 투명 PNG (1536×1872 또는 1536×2288)",
                Filter = "펫 스프라이트 시트 (*.png)|*.png",
                CheckFileExists = true, RestoreDirectory = true, Multiselect = false,
                AddToRecent = false
            };
            if (dialog.ShowDialog() != DialogResult.OK) return false;
            return Import(LocalFolder(), dialog.FileName, ref active);
        }
        catch (Exception error) when (PetError(error))
        {
            string message = error is IOException or UnauthorizedAccessException
                ? "펫을 불러오거나 저장하지 못했습니다. 파일과 사용자 앱 데이터 폴더의 접근 권한, 남은 저장 공간을 확인해 주세요."
                : "닷에서 내보낸 투명 PNG 스프라이트 시트를 선택해 주세요.\n" +
                  "크기는 1536×1872 또는 1536×2288, 용량은 최대 20 MiB입니다.\n" +
                  "각 동작에 필요한 칸에는 배경이 투명한 캐릭터가 있어야 합니다.";
            MessageBox.Show(message, "펫 선택", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    public static bool Reset()
    {
        if (Source != "local") return false;
        try { return Restore(LocalFolder(), ref active); }
        catch (Exception error) when (PetError(error))
        {
            MessageBox.Show("기본 펫으로 변경하지 못했습니다. 앱 파일과 사용자 앱 데이터 폴더의 접근 권한을 확인해 주세요.",
                "기본 펫으로 복원", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private static Pet? ReadLocal(string folder)
    {
        string marker = Path.Combine(folder, Selection);
        if (!File.Exists(marker))
        {
            // Preserve compatibility with manually supplied assets.
            string png = Path.Combine(folder, "spritesheet.png");
            if (!File.Exists(png)) return null;
            string label = ReadName(() => File.OpenRead(Path.Combine(folder, "name.txt")));
            using var manual = File.OpenRead(png);
            return Decode(ReadPng(manual), label, "local");
        }
        if (new FileInfo(marker).Length > 256) throw new InvalidDataException("Invalid pet selection.");
        string[] lines = File.ReadAllLines(marker);
        if (lines.Length == 1 && lines[0] == "bundled") return null;
        if ((lines.Length is 1 or 2) && lines[0] == "builtin")
            return Robot(lines.Length == 2 ? SafeName(lines[1]) : "Buddy", "local");
        if (lines.Length != 2 || lines[0].Length != 64 || !Array.TrueForAll(lines[0].ToCharArray(), Uri.IsHexDigit))
            throw new InvalidDataException("Invalid pet selection.");
        string key = lines[0];
        using var file = File.OpenRead(Path.Combine(folder, "imports", key + ".png"));
        VerifyCopy(file, key);
        return Decode(ReadPng(file), SafeName(lines[1]), "local", key);
    }

    private static void VerifyCopy(Stream file, string key)
    {
        if (file.Length > MaxBytes || Convert.ToHexString(SHA256.HashData(file)) != key)
            throw new InvalidDataException("Pet copy does not match selection.");
        file.Position = 0;
    }

    private static bool Import(string folder, string fileName, ref Pet? current)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected a PNG file.");
        byte[] bytes;
        using (var file = File.OpenRead(fileName)) bytes = ReadPng(file);
        string key = Convert.ToHexString(SHA256.HashData(bytes));
        string label = SafeName(Path.GetFileNameWithoutExtension(fileName));
        if (current != null && current.Key == key && current.Name == label) return false;
        Swap(SaveImage(folder, bytes, key, label, replace: true), ref current);
        return true;
    }

    private static Pet SaveImage(string folder, byte[] bytes, string key, string label, bool replace)
    {
        var next = Decode(bytes, label, "local", key);
        try
        {
            // Store the exact bytes we validated. Never replace a user's source file.
            string imports = Path.Combine(folder, "imports");
            Directory.CreateDirectory(imports);
            string path = Path.Combine(imports, key + ".png");
            if (File.Exists(path))
            {
                using var copy = File.OpenRead(path);
                VerifyCopy(copy, key);
            }
            else WriteAtomic(path, bytes, replace: false);
            WriteAtomic(Path.Combine(folder, Selection), Encoding.UTF8.GetBytes(key + "\n" + label), replace);
        }
        catch { next.Dispose(); throw; }
        return next;
    }

    private static bool Restore(string folder, ref Pet? current)
    {
        if (current?.Source != "local") return false;
        var next = Bundled();
        try
        {
            Directory.CreateDirectory(folder);
            WriteAtomic(Path.Combine(folder, Selection), "bundled"u8, replace: true);
        }
        catch { next.Dispose(); throw; }
        Swap(next, ref current);
        return true;
    }

    private static void WriteAtomic(string path, ReadOnlySpan<byte> data, bool replace)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file) { file.Write(data); file.Flush(true); }
            File.Move(temporary, path, replace);
        }
        catch { File.Delete(temporary); throw; }
    }

    private static void Swap(Pet next, ref Pet? current)
    {
        var previous = current;
        current = next;
        previous?.Dispose();
    }

    // Exercise the disk and live-switch paths without opening a picker, consulting
    // the user's profile, or replacing the caller's in-memory pet.
    public static void Test()
    {
        var temp = Directory.CreateTempSubdirectory("Buddy_Picker_");
        Pet? current = null;
        try
        {
            string folder = Path.Combine(temp.FullName, "pet");
            string source = Path.Combine(temp.FullName, "Mint.png");
            string broken = Path.Combine(temp.FullName, "broken.png");
            using var sheet = Paint(CellW*8, CellH*9, g =>
            {
                foreach (var (row, delays) in Durations)
                for (int i = 0; i < delays.Length; i++)
                    g.FillEllipse(Brushes.Teal, CellW*i + 60, CellH*row + 72, 72, 72);
            });
            sheet.Save(source, ImageFormat.Png);
            using (var g = Graphics.FromImage(sheet)) g.Clear(Color.Transparent);
            sheet.Save(broken, ImageFormat.Png);
            Directory.CreateDirectory(folder);
            string manual = Path.Combine(folder, "spritesheet.png");
            File.Copy(source, manual);
            File.WriteAllText(Path.Combine(folder, "name.txt"), "Original");
            current = ReadLocal(folder);
            byte[] original = File.ReadAllBytes(source);
            if (current?.Name != "Original" || !original.AsSpan().SequenceEqual(current?.Png))
                throw new InvalidDataException("Manual pet did not retain the supplied PNG.");
            if (!Import(folder, source, ref current) || current == null || current.Source != "local" || current.Name != "Mint")
                throw new InvalidDataException("Valid pet did not activate.");
            var selected = current;
            bool rejected = false;
            try { Import(folder, broken, ref current); }
            catch (InvalidDataException) { rejected = true; }
            using var reopened = ReadLocal(folder);
            if (!rejected || !ReferenceEquals(current, selected) || reopened?.Key != selected.Key ||
                !original.AsSpan().SequenceEqual(selected.Png) || !original.AsSpan().SequenceEqual(reopened?.Png) ||
                selected.Frames[(7,0)].GetPixel(96,108).A != 255 || Import(folder, source, ref current))
                throw new InvalidDataException("Invalid or duplicate selection changed the active pet.");
            if (!Restore(folder, ref current) || current?.Source is not ("embedded" or "builtin") ||
                ReadLocal(folder) != null || !File.Exists(source) || !File.Exists(manual) ||
                !File.Exists(Path.Combine(folder, "imports", selected.Key + ".png")))
                throw new InvalidDataException("Restore did not preserve the supplied pet.");
            Console.WriteLine("PASS local pet, invalid and duplicate rejection, persistent restore");
        }
        finally { current?.Dispose(); temp.Delete(recursive: true); }
    }
}
