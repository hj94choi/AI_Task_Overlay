using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Text;

namespace Codex_Buddy;

internal static partial class PetSprites
{
    public const int Width = 220, Height = 240;
    private const int CellW = 192, CellH = 208;
    private static readonly Dictionary<int,int[]> Durations = new()
    {
        [0] = [280,110,110,140,140,320], [3] = [140,140,140,280],
        [4] = [140,140,140,140,280], [5] = [140,140,140,140,140,140,140,240],
        [6] = [150,150,150,150,150,260], [7] = [120,120,120,120,120,220]
    };

    private const int MaxBytes = 20 * 1024 * 1024;
    private sealed record Pet(Dictionary<(int,int),Bitmap> Frames, string Name, string Source,
        string? Key = null, byte[]? Png = null) : IDisposable
    {
        public void Dispose()
        {
            foreach (var cell in Frames.Values) cell.Dispose();
        }
    }
    private static Pet? active;
    private static Dictionary<(int,int),Bitmap> Images =>
        active?.Frames ?? throw new InvalidOperationException("Load a pet before drawing.");
    private static readonly Color Dark = Color.FromArgb(32,34,55), Mint = Color.FromArgb(118,244,191),
        Blue = Color.FromArgb(131,221,255), Gold = Color.FromArgb(255,208,121);
    private static readonly SolidBrush Shadow = new(Color.FromArgb(48,28,32,54));
    private static readonly StringFormat Center = new()
        { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center, FormatFlags=StringFormatFlags.NoWrap };
    public static string Name => active?.Name ?? "Buddy";
    public static string Source => active?.Source ?? "builtin";

    // Tests, icon generation and public preview builds never depend on a user's
    // profile. Only normal application startup opts in to the local override.
    public static void Load(bool allowOverride = false, string? directory = null)
    {
        if (active != null && directory == null) return;
        Pet? next = null;
        if (allowOverride)
        {
            // An explicit directory is an already resolved test profile.
            try { next = ReadLocal(directory == null ? LocalFolder() : Path.Combine(directory, "pet")); }
            catch (Exception error) when (PetError(error))
            {
                Console.Error.WriteLine("Could not read the optional sprite sheet. Using the bundled pet.");
            }
        }
        Swap(next ?? Bundled(), ref active);
    }

    private static Pet Bundled()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("spritesheet.png");
        if (stream != null)
        {
            string name = ReadName(() => assembly.GetManifestResourceStream("name.txt"));
            return Decode(ReadPng(stream), name, "embedded");
        }
        return Robot("Buddy", "builtin");
    }

    private static Pet Robot(string name, string source)
    {
        var pet = new Pet(new(), name, source);
        try
        {
            foreach (var (row, delays) in Durations)
            for (int col=0; col<delays.Length; col++)
                pet.Frames.Add((row,col), BuddyArt.Draw(row, col, delays.Length));
            return pet;
        }
        catch { pet.Dispose(); throw; }
    }

    private static string ReadName(Func<Stream?> open)
    {
        try
        {
            using var stream = open();
            if (stream == null || stream.Length is < 1 or > 256) return "Buddy";
            byte[] bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            return SafeName(new UTF8Encoding(false, true).GetString(bytes));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return "Buddy";
        }
    }

    private static string SafeName(string input)
    {
        string name = input.TrimStart('\uFEFF').Trim();
        if (name.Length is < 1 or > 24) return "Buddy";
        bool hasLetter = false;
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c)) hasLetter = true;
            else if (c is not (' ' or '-' or '_' or '.')) return "Buddy";
        }
        return hasLetter ? name : "Buddy";
    }

    private static byte[] ReadPng(Stream stream)
    {
        if (stream.Length is < 33 or > MaxBytes)
            throw new InvalidDataException("Sprite sheet must be a PNG up to 20 MiB.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static Pet Decode(byte[] bytes, string name, string source, string? key = null)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return new Pet(LoadAtlas(stream), name, source, key, bytes);
    }

    private static Dictionary<(int,int),Bitmap> LoadAtlas(Stream stream)
    {
        // Check the PNG signature and IHDR before asking GDI+ to allocate pixels.
        if (stream.Length is < 33 or > MaxBytes)
            throw new InvalidDataException("Sprite sheet must be a PNG up to 20 MiB.");
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        ReadOnlySpan<byte> signature = [137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82];
        int width = BinaryPrimitives.ReadInt32BigEndian(header[16..]);
        int height = BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        if (!header[..16].SequenceEqual(signature) || width != CellW * 8 ||
            (height != CellH * 9 && height != CellH * 11))
            throw new InvalidDataException("Expected a 1536 x 1872 or 1536 x 2288 PNG.");
        stream.Position = 0;
        using var image = Image.FromStream(stream, false, true);
        if (image is not Bitmap atlas || atlas.RawFormat.Guid != ImageFormat.Png.Guid ||
            atlas.Width != width || atlas.Height != height)
            throw new InvalidDataException("Invalid sprite sheet.");
        // Stage every required cell before switching, so a bad override cannot
        // leave partially populated frames mixed with the fallback animation.
        var frames = new Dictionary<(int,int),Bitmap>();
        try
        {
            foreach (var (row, delays) in Durations)
            for (int col = 0; col < delays.Length; col++)
            {
                var rect = new Rectangle(col * CellW, row * CellH, CellW, CellH);
                var cell = atlas.Clone(rect, PixelFormat.Format32bppPArgb);
                frames.Add((row,col), cell);
                if (!HasArtwork(cell))
                    throw new InvalidDataException($"Empty or opaque sprite at row {row}, column {col}.");
            }
        }
        catch
        {
            foreach (var cell in frames.Values) cell.Dispose();
            throw;
        }
        return frames;
    }

    private static bool HasArtwork(Bitmap cell)
    {
        bool clear = cell.GetPixel(0, 0).A == 0;
        bool visible = cell.GetPixel(96, 108).A >= 64;
        // Off-center designs may leave the exact midpoint empty.
        for (int y = 0; y < CellH && !(clear && visible); y += 4)
        for (int x = 0; x < CellW && !(clear && visible); x += 4)
        {
            byte alpha = cell.GetPixel(x, y).A;
            clear |= alpha == 0;
            visible |= alpha >= 64;
        }
        return clear && visible;
    }

    public static (int row,int col,int nextMs) Frame(Pose pose, long elapsedMs, bool motion)
    {
        int row = pose switch
        {
            Pose.Working => 7, Pose.Done => 4, Pose.Stopped => 5, Pose.Offline => 6, _ => 0
        };
        if (!motion) return (row, row == 4 ? 2 : row == 7 ? 1 : 0, 0);
        // Two jumps, then an occasional wave. The completion label stays until acknowledgement.
        if (pose == Pose.Done && elapsedMs >= 1680)
        {
            elapsedMs = (elapsedMs - 1680) % 5800;
            if (elapsedMs >= 700) return (0,0, (int)(5800-elapsedMs));
            row = 3;
        }
        if (pose == Pose.Idle)
        {
            elapsedMs %= 4700;
            if (elapsedMs >= 1100) return (0,0, (int)(4700-elapsedMs));
        }
        int[] delays = Durations[row];
        int period = 0;
        foreach (int delay in delays) period += delay;
        int at = (int)(elapsedMs % period);
        for (int i=0;i<delays.Length;i++)
        {
            if (at < delays[i]) return (row, i, delays[i]-at);
            at -= delays[i];
        }
        return (row,0,delays[0]);
    }


    private static Pen Ink(Color color,float w) => new(color,w)
        { StartCap=LineCap.Round, EndCap=LineCap.Round,LineJoin=LineJoin.Round };
    private static void Tick(Graphics g,float x,float y,float zoom,Color color)
    {
        using var pen=Ink(color,4.4f*zoom);
        g.DrawLines(pen,new PointF[]{new(x-7*zoom,y-.4f*zoom),new(x-1.6f*zoom,y+4.5f*zoom),new(x+7*zoom,y-5*zoom)});
    }
    private static void Star(Graphics g,int x,int y,int r)
    {
        using var fill=new SolidBrush(Gold);
        using var pen=Ink(Dark,1.8f);
        int k=r/4;
        Point[] points=[new(x,y-r),new(x+k,y-k),new(x+r-1,y),new(x+k,y+k),new(x,y+r),
            new(x-k,y+k),new(x-r+1,y),new(x-k,y-k)];
        g.FillPolygon(fill,points);g.DrawPolygon(pen,points);
    }
    private static Font Label(float size) =>
        new(UiLanguage.T("Malgun Gothic","Segoe UI","Yu Gothic UI"),size,FontStyle.Bold,GraphicsUnit.Pixel);

    public static Bitmap Paint(int w,int h,Action<Graphics> draw)
    {
        var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using (var g=Graphics.FromImage(image))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            draw(g);
        }
        return image;
    }
    public static Bitmap Render(Size size,Face face,int row,int col,bool completed=false) => Paint(size.Width,size.Height,g=>{
        g.ScaleTransform((float)size.Width/Width,(float)size.Height/Height);
        Draw(g,face,row,col,completed);
    });

    public static Bitmap RenderSprite(Size size, Face face,int row,int col,bool completed) =>
        Paint(size.Width,size.Height,g=>{
            g.ScaleTransform((float)size.Width/Width,(float)size.Height/Height);
            DrawSprite(g,face,row,col,completed);
        });
    public static Bitmap RenderBadge(Size size,Face face,int col) =>
        Paint(size.Width,size.Height,g=>{
            g.ScaleTransform((float)size.Width/Width,(float)size.Height/Height);
            DrawBadge(g,face,col);
        });

    private static void Draw(Graphics g,Face face,int row,int col,bool completed=false)
    {
        DrawSprite(g,face,row,col,completed);
        DrawBadge(g,face,col);
    }

    private static void DrawSprite(Graphics g,Face face,int row,int col,bool completed)
    {
        g.FillEllipse(Shadow,46,180,128,10);
        g.DrawImage(Images[(row,col)],14,-2,CellW,CellH);
        using var dark=new SolidBrush(Dark);
        if(face.Pose==Pose.Done || (completed && face.Pose==Pose.Working))
        {
            Star(g,24,60,12);Star(g,171,20,8);
            using var pen=Ink(Dark,3.5f);
            using var ok=new SolidBrush(Mint);
            g.FillEllipse(ok,167,33,40,40);g.DrawEllipse(pen,167,33,40,40);
            Tick(g,187,53,1.55f,Dark);
        }
    }

    private static void DrawBadge(Graphics g,Face face,int col)
    {
        using var dark=new SolidBrush(Dark);
        using var normal=Label(21);
        var measured=g.MeasureString(face.Text,normal).Width;
        // Keep letters tall enough at the smallest scale. Only condense the text
        // when a translated label or several counts would run into the icon.
        const float available=164;
        using var font=Label(Math.Clamp(21*available/measured,16,21));
        float length=g.MeasureString(face.Text,font).Width;
        float w=Math.Clamp(Math.Min(available,length)+50,116,216);
        float left=(Width-w)/2, x=left+22, mid=214;
        using var pill=new GraphicsPath();
        pill.AddArc(left,194,40,40,90,180);
        pill.AddArc(left+w-40,194,40,40,270,180);
        pill.CloseFigure();
        g.FillPath(dark,pill);
        switch(face.Pose)
        {
            case Pose.Done: Tick(g,x,mid,1.08f,Mint);break;
            case Pose.Working:
                using(var pen=Ink(Blue,4))
                for (int i=0;i<3;i++)
                {
                    float dy=2+5*(float)(.5+.5*Math.Sin(col*Math.PI/3+i*1.9));
                    g.DrawLine(pen,x-6+i*6,mid-dy,x-6+i*6,mid+dy);
                }
                break;
            case Pose.Idle:
                using(var pen=Ink(Color.Lavender,3)) g.DrawEllipse(pen,x-5.5f,mid-5.5f,11,11);
                break;
            default:
                using(var pen=Ink(Gold,4.5f)) g.DrawLine(pen,x,mid-7,x,mid+1);
                using(var fill=new SolidBrush(Gold)) g.FillEllipse(fill,x-2.5f,mid+4.5f,5,5);
                break;
        }
        var state=g.Save();
        g.TranslateTransform(121,mid-1);
        if(length>available)g.ScaleTransform(available/length,1);
        g.DrawString(face.Text,font,Brushes.White,PointF.Empty,Center);
        g.Restore(state);
    }

    public static void Preview(string file)
    {
        using var picture=Paint(1020,352, g=>
        {
            using var bg=new LinearGradientBrush(new Rectangle(0,0,1020,352),Color.FromArgb(239,248,255),Color.FromArgb(231,232,255),32);
            g.FillRectangle(bg,0,0,1020,352);
            using var heading=Label(24);
            using var ink=new SolidBrush(Dark);
            g.DrawString($"{Name}  ·  Codex Buddy",heading,ink,38,22);
            var faces = new[]{ Face.Idle, new Face(Pose.Working,UiLanguage.Working), new Face(Pose.Done,UiLanguage.Done),
                               new Face(Pose.Stopped,UiLanguage.Stopped) };
            int[] times=[0,150,340,300];
            for (int i=0;i<faces.Length;i++)
            {
                var f=Frame(faces[i].Pose,times[i],true);
                var save=g.Save();g.TranslateTransform(33+i*245,79);
                Draw(g,faces[i],f.row,f.col);g.Restore(save);
            }
        });
        if(picture.GetPixel(15,15).A!=255) throw new InvalidDataException("빈 미리보기입니다.");
        picture.Save(file,ImageFormat.Png);
    }

    public static void MakeIcon(string path)
    {
        int[] sizes = [16,24,32,48,64,128,256];
        using var file=new MemoryStream();
        using var ico=new BinaryWriter(file);
        ico.Write((short)0);ico.Write((short)1);ico.Write((short)sizes.Length);
        var frames = new List<byte[]>();
        int offset=6+16*sizes.Length;
        foreach (int size in sizes)
        {
            using var bitmap=Paint(size,size,g=>{
                float k=size/192f;g.ScaleTransform(k,k);
                using var dark=new SolidBrush(Dark);g.FillEllipse(dark,2,2,188,188);
                g.DrawImage(Images[(0,0)],10,-1,172,186);
            });
            if(bitmap.GetPixel(size/2,size/2).A<200) throw new InvalidDataException("빈 아이콘입니다.");
            using var stream=new MemoryStream();bitmap.Save(stream,ImageFormat.Png);
            var bytes=stream.ToArray();frames.Add(bytes);
            ico.Write((byte)size);ico.Write((byte)size);ico.Write((short)0);
            ico.Write((short)1);ico.Write((short)32);
            ico.Write(bytes.Length);ico.Write(offset);offset+=bytes.Length;
        }
        if (file.Position!=6+sizes.Length*16) throw new InvalidDataException("ICO directory length");
        foreach (var bytes in frames) ico.Write(bytes);
        using (var check=new Icon(new MemoryStream(file.ToArray()),32,32))
            if(check.Width!=32) throw new InvalidDataException("ICO decode failed");
        File.WriteAllBytes(path,file.ToArray());
    }
}
