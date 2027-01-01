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

    internal static void Save(string path)
    {
        const int width=1440,height=848;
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
            g.DrawString("AI Task Overlay   ·   상태 표시 위치",heading,dark,43,24);
            UiLanguage.Preview("ko",()=>
            {
                void Example(int side,int x,int center,Face face,long time)
                {
                    using var robot=PetSprites.RenderRobot(face,time,side);
                    g.DrawImageUnscaled(robot,x-robot.Width/2,center-robot.Height/2);
                    g.DrawString(Overlay.BadgePositionName(side),caption,muted,new PointF(x,462),centered);
                }
                Example(1,250,279,Sample(1,0,0) with {Allowance=Week},160);
                Example(3,600,276,Sample(0,1,0) with {Allowance=Week,TaskTokens=12345},340);
                Example(0,840,262,Sample(0,1,0) with {Allowance=Both,TaskTokens=876},640);
                Example(2,1190,279,Sample(4,0,2),430);
            });
            using var rule=new Pen(Color.FromArgb(201,213,228),1);
            g.DrawLine(rule,45,515,width-45,515);
            for(int i=0;i<Languages.Length;i++)
            {
                int x=272+i*448;
                UiLanguage.Preview(Languages[i],()=>
                {
                    using var language=new Font(UiLanguage.T("Malgun Gothic","Segoe UI","Yu Gothic UI"),
                        23,FontStyle.Bold,GraphicsUnit.Pixel);
                    g.DrawString(UiLanguage.T("한국어","English","日本語"),language,dark,new PointF(x,567),centered);
                    var face=Sample(12,102,3) with {Allowance=Both,TaskTokens=12345};
                    var layout=BadgeLayout.Create(new Size(220,240),face,0);
                    using var badge=PetSprites.RenderBadge(layout,face,1);
                    g.DrawImageUnscaled(badge,x-layout.HandlePoint.X,711-layout.HandlePoint.Y);
                });
            }
        });
        page.Save(path,ImageFormat.Png);
    }

    internal static void Test()
    {
        string previous=UiLanguage.Code;
        foreach(string code in Languages)
            UiLanguage.Preview(code,()=>
            {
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
        Console.WriteLine("PASS allowance fill, empty and full gauges, localized token cost and compact badge bounds");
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
        // At 224% the tallest above-character stack needs 979 px of headroom.
        // Exercise both clamped edges separately from the free anchor.
        var center=new Point(-820,1020);
        var placed=layout.Place(area,center);
        if(!positioned || art.Size!=size || placed.X+art.Right!=center.X || placed.Y+art.Bottom!=center.Y ||
            !area.Contains(layout.Place(area,new Point(area.Right,area.Bottom))) ||
            !area.Contains(layout.Place(area,area.Location)))
            throw new InvalidDataException($"Badge placement or character anchor changed: {side} {size} {panel} {placed}");

        // Inspect the real rendered rows. A colored icon and a bare count without
        // the localized label must not pass the multi-status checks.
        using var badge=PetSprites.RenderBadge(layout,face,1);
        int statusHeight=(int)Math.Round(BadgeLayout.HeightFor(face.Rows)*size.Height/240d);
        if (face.UsageRows > 0) InspectUsage(badge,layout,face);
        int colors=0,firstHeight=0;
        for(int row=0;row<face.Rows;row++)
        {
            int top=badge.Height,bottom=-1;
            bool words=false,count=false;
            int start=panel.Y+statusHeight*row/face.Rows;
            int end=panel.Y+statusHeight*(row+1)/face.Rows;
            // Exclude the bottom padding adjacent to the first usage label.
            if (face.UsageRows>0 && row==face.Rows-1) end-=(int)Math.Ceiling(size.Height*5/240d);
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

    // Sample the rendered badge independently of the gauge's drawing code.
    private static void InspectUsage(Bitmap badge, BadgeLayout layout, Face face)
    {
        var panel=layout.Panel;
        if (!new Rectangle(Point.Empty,badge.Size).Contains(panel))
            throw new InvalidDataException("Usage footer outside canvas");
        float scale=layout.Character.Height/240f;
        float center=panel.Left+panel.Width*(layout.Position switch {1=>116,2=>104,_=>110})/220f;
        int y=face.Rows==1 ? 47 : face.Rows*36+23;
        foreach (var value in new[]{face.Allowance.Primary,face.Allowance.Secondary})
        {
            if (value is not { } window) continue;
            int filled=0,track=0;
            for(int dx=-40;dx<44;dx++)
            {
                int x=(int)(center+dx*panel.Width/220f);
                var p=badge.GetPixel(x,panel.Top+(int)(y*scale));
                if(p.G>135 || p.R>160)filled++;
                else if(p.B>80)track++;
            }
            if(filled+track<53 || Math.Abs(100.0*filled/(filled+track)-(double)window.Remaining)>9)
                throw new InvalidDataException($"Usage fill {filled}/{track} for {window.Remaining}% at {scale}");
            if (!HasInk(-94,-48) || !HasInk(42,94)) throw new InvalidDataException("Missing window or percent");
            y+=22;
        }
        if(face.TaskTokens!=null && (!HasInk(-90,0) || !HasInk(0,90)))
            throw new InvalidDataException("Missing token debit or unit");

        bool HasInk(int left,int right)
        {
            for(int dy=-8;dy<=8;dy++)
            for(int dx=left;dx<right;dx++)
            {
                var p=badge.GetPixel((int)(center+dx*panel.Width/220f),panel.Top+(int)((y+dy)*scale));
                if(p.R>145 && p.G>136)return true;
            }
            return false;
        }
    }
}
