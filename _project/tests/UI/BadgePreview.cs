using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Codex_Buddy;

// Synthetic counts only. Never consult the installed artwork, conversations or user settings.
internal static class BadgePreview
{
    private static readonly string[] Languages=["ko","en","ja"];
    private static readonly Allowance Week=new(new(10080,72,0),null);
    private static readonly Allowance Both=new(new(300,23,0),new(10080,72,0));
    private static Face Sample(int running,int completed,int interrupted,bool web=false)
    {
        var status=new Activity();
        status.Update(new(running,completed,interrupted,true));
        if(!web)return status.Display;
        var ai=new AiActivity();
        ai.Accept(new("chatgpt-web","preview","start"),0);
        return ai.Describe(status.Display);
    }

    // Keep A–D stable in every language. Never load the local sprite sheet.
    internal static void Presets(string path)
    {
        PetSprites.TestBuiltInFrames();
        using var sheet=PetSprites.Paint(960,244,g=>
        {
            g.Clear(Color.FromArgb(241,248,247));
            using var ink=new SolidBrush(Color.FromArgb(32,34,55));
            using var font=new Font("Segoe UI",24,FontStyle.Bold,GraphicsUnit.Pixel);
            using var centered=new StringFormat { Alignment=StringAlignment.Center };
            foreach(var preset in Enum.GetValues<PetPreset>())
            {
                int x=120+(int)preset*240;
                using var sprite=BuddyArt.Draw(0,0,6,preset);
                g.DrawImageUnscaled(sprite,x-96,7);
                g.DrawString(((char)('A'+(int)preset)).ToString(),font,ink,x,198,centered);
            }
        });
        sheet.Save(path,ImageFormat.Png);
    }

    // One vertical strip for encoding, sampled at 10 fps across a full idle cycle.
    // This uses the same frame clock, art and labels as the live overlay.
    internal static void Motion(string path)
    {
        const int frames=47, width=960, height=268;
        UiLanguage.Preview("en",()=>
        {
            Face[] states=[Face.Idle,Sample(1,0,0),Sample(0,1,0),Sample(0,0,1)];
            using var sheet=PetSprites.Paint(width,height*frames,g=>
            {
                g.Clear(Color.FromArgb(241,248,247));
                for(int i=0;i<frames;i++)
                for(int j=0;j<states.Length;j++)
                {
                    using var art=PetSprites.RenderBuiltIn(states[j],100*i,0);
                    g.DrawImageUnscaled(art,10+j*240,10+i*height);
                }
            });
            sheet.Save(path,ImageFormat.Png);
        });
    }

    internal static void Save(string path)
    {
        const int width=1440,height=1040;
        using var page=PetSprites.Paint(width,height,g=>
        {
            using var background=new LinearGradientBrush(new Rectangle(0,0,width,height),
                Color.FromArgb(245,251,255),Color.FromArgb(232,235,249),50);
            g.FillRectangle(background,0,0,width,height);
            using var dark=new SolidBrush(Color.FromArgb(32,34,55));
            using var muted=new SolidBrush(Color.FromArgb(68,80,108));
            using var heading=new Font("Malgun Gothic",30,FontStyle.Bold,GraphicsUnit.Pixel);
            using var caption=new Font("Malgun Gothic",21,FontStyle.Bold,GraphicsUnit.Pixel);
            using var centered=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            g.DrawString("AI Task Overlay   ·   사용량 체력바",heading,dark,43,24);
            UiLanguage.Preview("ko",()=>
            {
                void Example(int side,int x,int center,Face face,long time)
                {
                    using var sprite=PetSprites.RenderBuiltIn(face,time,side);
                    g.DrawImageUnscaled(sprite,x-sprite.Width/2,center-sprite.Height/2);
                    g.DrawString(Overlay.BadgePositionName(side),caption,muted,new PointF(x,513),centered);
                }
                Example(1,250,279,Sample(1,0,0) with {Allowance=Week},160);
                Example(3,600,289,Sample(0,1,0) with {Allowance=new(new(300,83,0),null)},340);
                Example(0,840,285,Sample(0,1,0) with {Allowance=Both},640);
                Example(2,1190,279,Sample(4,0,2) with {Allowance=new(new(10080,8,0),null)},430);
            });
            using var rule=new Pen(Color.FromArgb(201,213,228),1);
            g.DrawLine(rule,45,556,width-45,556);
            for(int i=0;i<Languages.Length;i++)
            {
                int x=272+i*448;
                UiLanguage.Preview(Languages[i],()=>
                {
                    using var language=new Font(UiLanguage.T("Malgun Gothic","Segoe UI","Yu Gothic UI"),
                        23,FontStyle.Bold,GraphicsUnit.Pixel);
                    g.DrawString(UiLanguage.T("한국어","English","日本語"),language,dark,new PointF(x,602),centered);
                    var face=Sample(0,1,0) with {Allowance=new(new(300,83,0),null)};
                    using var sprite=PetSprites.RenderBuiltIn(face,340,0);
                    g.DrawImageUnscaled(sprite,x-sprite.Width/2,646);
                });
            }
        });
        page.Save(path,ImageFormat.Png);
    }

    internal static void Test()
    {
        PetSprites.TestBuiltInFrames();
        string previous=UiLanguage.Code;
        foreach(string code in Languages)
            UiLanguage.Preview(code,()=>
            {
                if(UiLanguage.Percent(83)!="83%" || UiLanguage.Percent(100)!="100%" ||
                   UiLanguage.Percent(0)!="0%")
                    throw new InvalidDataException("HP glyphs must show numeric percentages without labels");
                string expected=code switch
                {
                    "ko"=>"작업 중 2 · 완료 1 · 중단 99+",
                    "ja"=>"作業中 2 · 完了 1 · 中断 99+",
                    _=>"Working 2 · Done 1 · Stopped 99+"
                };
                if(Sample(2,1,100).Text!=expected || Face.CountLabel(12)!="12" || Face.CountLabel(99)!="99")
                    throw new InvalidDataException("Localized status requires a plain numeric column: "+code);
                foreach(double scale in new[]{.53,.68,.88,1,1.12,1.68,2.24})
                foreach(int side in new[]{0,1,2,3})
                {
                    var size=new Size((int)Math.Round(PetSprites.Width*scale),(int)Math.Round(PetSprites.Height*scale));
                    int baseline=Inspect(size,Sample(99,99,0),side,3);
                    Inspect(size,Sample(1,0,2),side,5);
                    Inspect(size,Sample(0,2,1),side,6);
                    int maximum=Inspect(size,Sample(999,999,999),side,7);
                    if(Math.Abs(baseline-maximum)>2)
                        throw new InvalidDataException("Mixed counts changed character height");
                    Inspect(size,Sample(1,0,0,true),side,1);
                    Inspect(size,Sample(0,0,101,true),side,4);
                    Inspect(size,Sample(0,8,0),side,2);
                    Inspect(size,Sample(1,0,0) with {Allowance=Week},side,1);
                    Inspect(size,Sample(0,1,0) with {TaskTokens=12345},side,2);
                    Inspect(size,Sample(2,1,1) with {Allowance=Both,TaskTokens=12345},side,7);
                    Inspect(size,Sample(0,1,0) with {
                        Allowance=new(new(300,0,0),new(10080,100,0)),TaskTokens=long.MaxValue},side,2);
                }
            });
        if(previous!=UiLanguage.Code)throw new InvalidDataException("Badge tests changed UI language");
        Console.WriteLine("PASS labeled status rows, four positions, three languages, screen edges and fixed type size");
        Console.WriteLine("PASS remaining HP, compact meter placement, percentage labels and passive artwork");
    }

    private static int Inspect(Size size,Face face,int side,int expected)
    {
        var layout=BadgeLayout.Create(size,face,side);
        Rectangle panel=layout.Panel,art=layout.Character;
        bool positioned=side switch
        {
            1=>panel.Right<=art.Left,2=>panel.Left>=art.Right,
            3=>panel.Bottom<=art.Top,_=>panel.Top>=layout.BodyPoint(0,193).Y
        };
        var area=new Rectangle(-2000,0,2000,1600);
        // Exercise both clamped edges separately from the free anchor.
        // Center the entire stack, including any status panel below the character.
        var center=new Point(-820,art.Bottom+(area.Height-layout.Canvas.Height)/2);
        var placed=layout.Place(area,center);
        if(!positioned || art.Size!=size || placed.X+art.Right!=center.X || placed.Y+art.Bottom!=center.Y ||
            !area.Contains(layout.Place(area,new Point(area.Right,area.Bottom))) ||
            !area.Contains(layout.Place(area,area.Location)))
            throw new InvalidDataException($"Badge placement or character anchor changed: {side} {size} {panel} {placed}");

        // Inspect the real rendered rows. A colored icon and a bare count without
        // the localized label must not pass the multi-status checks.
        using var badge=PetSprites.RenderBadge(layout,face,1);
        int statusHeight=(int)Math.Round((face.Rows==1 ? 40 : face.Rows*36+16)*size.Height/240d);
        if(panel.Height!=statusHeight || layout.Meter.IsEmpty!=(face.UsageRows==0))
            throw new InvalidDataException("Usage must not resize the status panel or create an empty bar");
        if (face.UsageRows > 0) InspectUsage(badge,layout,face);
        int colors=0,firstHeight=0;
        for(int row=0;row<face.Rows;row++)
        {
            int top=badge.Height,bottom=-1;
            bool words=false,count=false;
            int start=panel.Y+statusHeight*row/face.Rows;
            int end=panel.Y+statusHeight*(row+1)/face.Rows;
            for(int y=start;y<end;y++)
            for(int x=panel.Left;x<panel.Right;x++)
            {
                var p=badge.GetPixel(x,y);
                if(p.A<128)continue;
                if(p.R<166 && p.G>160 && p.B>210)colors|=1;
                if(p.R<166 && p.G>193 && p.B<205)colors|=2;
                if(p.R>192 && p.G>145 && p.B<160)colors|=4;
                if(p.R<176 || p.G<176 || p.B<176)continue;
                float local=(x-panel.Left)*220f/panel.Width;
                if(local<6 || local>214)throw new InvalidDataException("Badge text touches its edge");
                words|=local is >40 and <115;
                count|=local>155;
                top=Math.Min(top,y);
                bottom=Math.Max(bottom,y);
            }
            int height=bottom-top+1;
            if((face.Mixed && (!words || !count)) || height<size.Height*.038 || height>size.Height*.13)
                throw new InvalidDataException($"Badge {UiLanguage.Code} {side} {size}, {face.Text} row {row}, height {height}");
            if(row==0)firstHeight=height;
        }
        if(colors!=expected || badge.GetPixel(layout.HandlePoint.X,layout.HandlePoint.Y).A<245)
            throw new InvalidDataException($"Status symbols or drag target, colors {colors}/{expected}");
        return firstHeight;
    }

    private static void InspectUsage(Bitmap badge, BadgeLayout layout, Face face)
    {
        var art=layout.Character;
        var meter=layout.Meter;
        if (meter.X!=art.X || meter.Width!=art.Width || meter.Bottom>art.Top ||
            meter.IntersectsWith(layout.Panel) || !new Rectangle(Point.Empty,layout.Canvas).Contains(meter))
            throw new InvalidDataException("HP bar must sit directly above the character, clear of the status panel");
        using var sprite=PetSprites.RenderSprite(layout,face,0,0,false);
        int Scale(int y)=>(int)Math.Round(y*art.Height/240d);
        int top=layout.Position==3 ? layout.Panel.Height+Scale(7) : 0;
        if(meter.Top!=top || meter.Height!=Scale(40*face.UsageRows) || art.Top!=meter.Bottom+Scale(4))
            throw new InvalidDataException("Only the remaining allowance rows should occupy the space above the character");
        int row=0;
        foreach(var window in new[]{face.Allowance.Primary,face.Allowance.Secondary})
        {
            if (window is not { } w) continue;
            Color Pixel(int x,int y) => sprite.GetPixel(meter.Left+x*art.Width/220,
                meter.Top+(row*40+y)*art.Height/240);
            int filled=0;
            for(int x=18;x<202;x++)
            {
                var p=Pixel(x,28);
                if (p.A<225) throw new InvalidDataException("HP track missing from sprite");
                if (p.G>127 || p.R>153) filled++;
            }
            // Allow for the dark separators, accounting for their coverage at each scale.
            if (Math.Abs(filled/1.72-(double)w.Remaining)>10 ||
                badge.GetPixel(meter.Left+meter.Width/2,meter.Top+meter.Height/2).A!=0)
                throw new InvalidDataException($"Wrong HP fill or interactive meter: {filled} for {w.Remaining}% at {art.Size}");
            bool heart=false, percent=false, change=false;
            for(int y=4;y<21;y++)
            for(int x=14;x<205;x++)
            {
                var p=Pixel(x,y);
                heart|=x<35 && p.R>190 && p.G<155;
                percent|=x>80 && p.R>145 && p.G>145 && p.B>145;
                change|=x>135 && p.R>160 && p.G>132 && p.B<150;
            }
            if(!heart || !percent || change)
                throw new InvalidDataException($"Missing heart or incorrect percent label at {art.Size} {UiLanguage.Code}, {heart}/{percent}/{change}");
            row++;
        }
    }
}

internal static partial class PetSprites
{
    internal static void TestBuiltInFrames()
    {
        foreach(var preset in Enum.GetValues<PetPreset>())
        {
            using var pet=BuiltIn(PresetName(preset),"builtin",preset);
            CheckFrames(pet);
        }
        Console.WriteLine("PASS four presets, sprite bounds, task motion and reduced motion");
    }

    private static void CheckFrames(Pet pet)
    {
        // Inspect the cached cells before shadows, status marks or labels can hide blank artwork.
        foreach(var (key,cell) in pet.Frames)
        {
            if(cell.Width!=192 || cell.Height!=208)
                throw new InvalidDataException($"Wrong built-in sprite dimensions at {key}");
            int visible=0;
            for(int y=0;y<cell.Height;y++)
            for(int x=0;x<cell.Width;x++)
            {
                byte alpha=cell.GetPixel(x,y).A;
                if(alpha!=0 && (x==0 || y==0 || x==cell.Width-1 || y==cell.Height-1))
                    throw new InvalidDataException($"{pet.Preset} sprite {key} touches the edge at {x}, {y}");
                if(alpha>=128) visible++;
            }
            if(visible<cell.Width*cell.Height/10)
                throw new InvalidDataException($"Missing built-in artwork at {key}");
        }
        foreach(var pose in Enum.GetValues<Pose>())
        {
            var still=Frame(pose,0,false);
            if(still.nextMs!=0 || still!=Frame(pose,300,false) || still!=Frame(pose,2000,false) ||
               !pet.Frames.ContainsKey((still.row,still.col)))
                throw new InvalidDataException($"Invalid reduced-motion frame for {pose}");
        }
        Bitmap At(Pose pose,int ms)
        {
            var frame=Frame(pose,ms,true);
            return pet.Frames[(frame.row,frame.col)];
        }
        static void RequireChange(Bitmap a,Bitmap b,string state)
        {
            int changed=0;
            for(int y=0;y<a.Height;y++)
            for(int x=0;x<a.Width;x++)
                if(a.GetPixel(x,y)!=b.GetPixel(x,y) && ++changed>=100) return;
            throw new InvalidDataException($"Indistinguishable built-in frames for {state}");
        }
        foreach(var pose in new[]{Pose.Working,Pose.Done})
            RequireChange(At(pose,0),At(pose,300),pose.ToString());
        RequireChange(At(Pose.Working,0),At(Pose.Done,0),"Working and Done");
    }
}
