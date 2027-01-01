using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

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
                Title = T("닷 펫 선택 · 투명 PNG (1536×1872 또는 1536×2288)",
                    "Choose a Dot pet · Transparent PNG (1536×1872 or 1536×2288)",
                    "Dot ペットを選択 · 透過 PNG（1536×1872 または 1536×2288）"),
                Filter = T("펫 스프라이트 시트","Pet sprite sheet","ペットのスプライトシート")+" (*.png)|*.png",
                CheckFileExists = true, RestoreDirectory = true, Multiselect = false,
                AddToRecent = false
            };
            if (dialog.ShowDialog() != DialogResult.OK) return false;
            return Import(LocalFolder(), dialog.FileName, ref active);
        }
        catch (Exception error) when (PetError(error))
        {
            string message = error is IOException or UnauthorizedAccessException
                ? T("펫을 불러오거나 저장하지 못했습니다. 파일과 사용자 앱 데이터 폴더의 접근 권한, 남은 저장 공간을 확인해 주세요.",
                    "Couldn’t open or save this pet. Check access to the file and app data folder, and make sure there’s enough free space.",
                    "ペットを読み込むか保存することができませんでした。ファイルとアプリデータフォルダーのアクセス権、空き容量を確認してください。")
                : T("닷에서 내보낸 투명 PNG 스프라이트 시트를 선택해 주세요.\n" +
                  "크기는 1536×1872 또는 1536×2288, 용량은 최대 20 MiB입니다.\n" +
                  "각 동작에 필요한 칸에는 배경이 투명한 캐릭터가 있어야 합니다.",
                  "Choose a transparent PNG sprite sheet exported from Dot.\nUse 1536×1872 or 1536×2288 pixels, up to 20 MiB.\nEach required frame needs a character on a transparent background.",
                  "Dot から書き出した透過 PNG スプライトシートを選んでください。\nサイズは 1536×1872 または 1536×2288、最大 20 MiB です。\n必要な各コマには背景が透明なキャラクターを配置してください。");
            MessageBox.Show(message, T("펫 선택","Choose a pet","ペットを選択"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    public static string PresetName(PetPreset preset) => preset switch
    {
        PetPreset.Cat => T("크림색 고양이","Cream kitten","クリーム色の子猫"),
        PetPreset.Rabbit => T("별핀 토끼","Star rabbit","星飾りのウサギ"),
        PetPreset.Robot => T("민트 로봇","Mint robot","ミントロボット"),
        PetPreset.RedPanda => T("레서판다","Red panda","レッサーパンダ"),
        _ => throw new InvalidDataException("Unknown character preset.")
    };

    // A colon cannot occur in a legacy pet label or Windows filename. Keep
    // the default marker and never infer a preset from a translated name.
    internal static string PresetId(PetPreset preset) => preset switch
    {
        PetPreset.Cat => "bundled",
        PetPreset.Rabbit => "preset:rabbit",
        PetPreset.Robot => "preset:robot",
        PetPreset.RedPanda => "preset:red-panda",
        _ => throw new InvalidDataException("Unknown character preset.")
    };

    internal static PetPreset? AlternatePreset(string marker) => marker switch
    {
        "preset:rabbit" => PetPreset.Rabbit,
        "preset:robot" => PetPreset.Robot,
        "preset:red-panda" => PetPreset.RedPanda,
        _ => null
    };

    public static bool SelectPreset(PetPreset preset,string? directory=null)
    {
        try
        {
            string folder=directory==null ? LocalFolder() : Path.Combine(directory,"pet");
            return Select(folder,preset,ref active);
        }
        catch (Exception error) when (PetError(error))
        {
            if(directory!=null)throw;
            MessageBox.Show(T("캐릭터를 저장하지 못했습니다. 앱 데이터 폴더의 접근 권한과 남은 공간을 확인해 주세요.",
                    "Couldn’t save the character. Check access to the app data folder and available space.",
                    "キャラクターを保存できませんでした。アプリデータフォルダーのアクセス権と空き容量を確認してください。"),
                T("캐릭터 선택","Choose a character","キャラクターを選択"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        if (lines.Length == 1 && AlternatePreset(lines[0]) is PetPreset preset)
            return BuiltIn(PresetName(preset),"local",preset);
        if ((lines.Length is 1 or 2) && lines[0] == "builtin")
            return BuiltIn(lines.Length == 2 ? SafeName(lines[1]) : "Buddy", "local");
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

    private static bool Select(string folder, PetPreset preset, ref Pet? current)
    {
        if (current?.Preset == preset && (preset!=PetPreset.Cat || current.Source=="builtin")) return false;
        var next = preset==PetPreset.Cat ? Bundled() : BuiltIn(PresetName(preset),"local",preset);
        try
        {
            Directory.CreateDirectory(folder);
            WriteAtomic(Path.Combine(folder, Selection), Encoding.UTF8.GetBytes(PresetId(preset)), replace: true);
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
            if (!Select(folder, PetPreset.Cat, ref current) || current?.Source!="builtin" ||
                ReadLocal(folder) != null || !File.Exists(source) || !File.Exists(manual) ||
                !File.Exists(Path.Combine(folder, "imports", selected.Key + ".png")))
                throw new InvalidDataException("Restore did not preserve the supplied pet.");
            Console.WriteLine("PASS local pet, invalid and duplicate rejection, persistent restore");
        }
        finally { current?.Dispose(); temp.Delete(recursive: true); }
    }
}
