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
        const int width=1080,height=692;
        using var page=PetSprites.Paint(width,height,g=>
        {
            using var background=new LinearGradientBrush(new Rectangle(0,0,width,height),
                Color.FromArgb(243,250,254),Color.FromArgb(232,235,249),50);
            g.FillRectangle(background,0,0,width,height);
            using var dark=new SolidBrush(Color.FromArgb(32,34,55));
            using var muted=new SolidBrush(Color.FromArgb(68,80,108));
            using var heading=new Font("Malgun Gothic",29,FontStyle.Bold,GraphicsUnit.Pixel);
            using var caption=new Font("Malgun Gothic",18,FontStyle.Bold,GraphicsUnit.Pixel);
            using var centered=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            g.DrawString("Codex Buddy   ·   작업 상태",heading,dark,38,23);
            UiLanguage.Preview("ko",()=>
            {
                Face[] examples=[Sample(2,1,0),Sample(4,0,2),Sample(0,12,1),Sample(123,145,110)];
                string[] names=["진행 중 · 완료","진행 중 · 중단","완료 · 중단","세 상태 모두 100건 이상"];
                for(int i=0;i<examples.Length;i++)
                {
                    int x=150+i*260;
                    using var robot=PetSprites.RenderRobot(examples[i],i*160+130);
                    g.DrawImageUnscaled(robot,x-PetSprites.Width/2,79);
                    g.DrawString(names[i],caption,muted,new PointF(x,345),centered);
                }
            });
            using var rule=new Pen(Color.FromArgb(201,213,228),1);
            g.DrawLine(rule,40,389,width-40,389);
            for(int i=0;i<Languages.Length;i++)
            {
                int x=200+i*340;
                UiLanguage.Preview(Languages[i],()=>
                {
                    using var language=new Font(UiLanguage.T("Malgun Gothic","Segoe UI","Yu Gothic UI"),
                        21,FontStyle.Bold,GraphicsUnit.Pixel);
                    g.DrawString(UiLanguage.T("한국어","English","日本語"),language,dark,new PointF(x,431),centered);
                    Face[] examples=[Sample(1,0,0,true),Sample(0,12,0),Sample(0,0,3)];
                    for(int row=0;row<examples.Length;row++)
                    {
                        using var badge=PetSprites.RenderBadge(new Size(PetSprites.Width,PetSprites.Height),examples[row],1);
                        g.DrawImageUnscaled(badge,x-PetSprites.Width/2,493+row*64-214);
                    }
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
                foreach(double scale in new[]{.53,.68,.88,1,1.12,1.68,2.24})
                {
                    var size=new Size((int)Math.Round(PetSprites.Width*scale),(int)Math.Round(PetSprites.Height*scale));
                    int baseline=Inspect(size,Sample(99,99,0),3);
                    Inspect(size,Sample(1,0,2),5);
                    Inspect(size,Sample(0,2,1),6);
                    int maximum=Inspect(size,Sample(999,999,999),7);
                    if(Math.Abs(baseline-maximum)>1)
                        throw new InvalidDataException("Mixed counts changed digit height");
                    Inspect(size,Sample(1,0,0,true),1);
                    Inspect(size,Sample(0,0,101,true),4);
                    Inspect(size,Sample(0,8,0),2);
                }
            });
        if(previous!=UiLanguage.Code)throw new InvalidDataException("Badge tests changed UI language");
        Console.WriteLine("PASS badge rendering, three languages, status colors, fixed digit height and extreme counts");
    }

    // Inspect the actual transparent layer, not an estimate from the layout geometry.
    private static int Inspect(Size size,Face face,int expected)
    {
        using var badge=PetSprites.RenderBadge(size,face,1);
        int top=size.Height,bottom=-1,colors=0;
        for(int y=size.Height*190/PetSprites.Height;y<size.Height;y++)
        for(int x=0;x<size.Width;x++)
        {
            var p=badge.GetPixel(x,y);
            if(p.A<128)continue;
            if(p.R<166 && p.G>160 && p.B>210)colors|=1; // blue bars
            if(p.R<166 && p.G>193 && p.B<205)colors|=2; // mint tick
            if(p.R>192 && p.G>145 && p.B<160)colors|=4; // amber square
            if(p.R<176 || p.G<176 || p.B<176)continue;
            if(x<size.Width*.04 || x>size.Width*.96)
                throw new InvalidDataException("Badge text touches its edge");
            top=Math.Min(top,y);
            bottom=Math.Max(bottom,y);
        }
        int height=bottom-top+1;
        if(colors!=expected || height<size.Height*.038 || height>size.Height*.13)
            throw new InvalidDataException($"Badge {UiLanguage.Code} {size}, {face.Text}: colors {colors}/{expected}, height {height}");
        return height;
    }
}
