using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Codex_Buddy;

// Original 192 x 208 artwork. Generate each cell once at startup.
internal static class BuddyArt
{
    private static readonly Color Ink = Color.FromArgb(33,38,62);
    private static readonly Color Shell = Color.FromArgb(255,251,232);
    private static readonly Color Shade = Color.FromArgb(195,220,218);
    private static readonly Color Mint = Color.FromArgb(108,238,196);
    private static readonly Color Teal = Color.FromArgb(38,172,159);
    private static readonly Color Gold = Color.FromArgb(255,194,73);
    private static readonly Color Coral = Color.FromArgb(255,132,116);

    private static Pen Line(Color c, float weight) => new(c, weight)
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    private static void Box(Graphics g, float x, float y, float w, float h, float r, Color color, float stroke = 0)
    {
        using var shape = new GraphicsPath();
        float d = 2*r;
        shape.AddArc(x,y,d,d,180,90);
        shape.AddArc(x+w-d,y,d,d,270,90);
        shape.AddArc(x+w-d,y+h-d,d,d,0,90);
        shape.AddArc(x,y+h-d,d,d,90,90);
        shape.CloseFigure();
        using var fill = new SolidBrush(color);
        g.FillPath(fill,shape);
        if (stroke > 0)
        {
            using var outline = Line(Ink,stroke);
            g.DrawPath(outline,shape);
        }
    }

    private static void Oval(Graphics g, float x, float y, float w, float h, Color color, float stroke = 0)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush,x,y,w,h);
        if (stroke > 0)
        {
            using var edge = Line(Ink,stroke);
            g.DrawEllipse(edge,x,y,w,h);
        }
    }

    public static Bitmap Draw(int row, int frame, int count) => PetSprites.Paint(192, 208, g =>
    {
        float phase = MathF.Tau * frame / count;
        float sway = MathF.Sin(phase);
        bool typing = row == 7, cheering = row == 4, stopped = row == 5;
        float rise = cheering ? 10 * (1 - MathF.Cos(phase)) : (typing ? 2 : 3) * sway;
        g.TranslateTransform(stopped ? 4 * MathF.Sin(2 * phase) : 0, -rise);

        // Cream chassis with a golden spring-mounted indicator.
        using var dark = Line(Ink,5);
        float lampX = 96 + sway * (typing ? 8 : 5);
        g.DrawLine(dark,96,55,lampX,35);
        Oval(g,lampX-10,24,20,20,stopped ? Coral : Gold,4);
        Oval(g,lampX-5,28,7,6,Shell);
        for (int side = -1; side <= 1; side += 2)
        {
            Box(g,82+side*24,159,28,19,9,Teal,4);
            Box(g,85+side*64,79,22,45,10,Teal,4);
            Box(g,90+side*68,86,12,22,6,Mint);
        }
        Box(g,58,120,76,49,19,Shell,5);
        Box(g,69,144,54,11,5,Shade);
        Box(g,33,49,126,96,34,Shade,5);
        Box(g,36,52,120,82,31,Shell);
        Box(g,43,63,106,69,25,Ink);
        Box(g,53,68,86,19,9,Color.FromArgb(54,62,89));

        // The face stays opaque even during a blink or jump.
        using var smile = Line(Mint,4);
        using var eyes = Line(stopped ? Gold : Mint,6);
        int gaze = typing ? 5 : row == 3 ? -3 : 0;
        for (int side = -1; side <= 1; side += 2)
        {
            int x = 96+side*23;
            if (cheering || row == 3)
                g.DrawArc(eyes,x-8,90,16,16,192,156);
            else if (stopped)
                g.DrawLine(eyes,x-6,94+side*3,x+6,94-side*3);
            else if (row == 0 && frame == 3)
                g.DrawLine(eyes,x-6,97,x+6,97);
            else
                Box(g,x-5,86+gaze,10,19,5,Mint);
            Oval(g,89+side*34,109,14,5,Coral);
        }
        if (row == 6)
        {
            for (int i=0; i<3; i++) Oval(g,86+8*i,111,5,5,frame%3 == i ? Gold : Shade);
        }
        else if (stopped) g.DrawArc(eyes,89,110,14,13,200,140);
        else g.DrawArc(smile,88,103,16,13,15,150);

        if (typing)
        {
            // Keep the keyboard planted while the hands alternate.
            Box(g,35,149+rise,122,30,10,Teal,5);
            Box(g,38,151+rise,116,20,8,Mint);
            for (int key=0; key<8; ++key)
                Box(g,45+13*key,156+rise,10,8,3,(key+frame)%6 == 0 ? Gold : Shell);
        }
        else Box(g,86,148,20,9,4,Gold,3);

        for (int side = -1; side <= 1; side += 2)
        {
            bool wave = row == 3 && side == 1;
            float x = typing ? 96 + side*32 : wave ? 169 : 96+side*(cheering ? 66 : 43);
            float y = typing ? 145+side*8*MathF.Cos(phase) :
                wave ? 94+12*sway : cheering ? 112-rise : 150+side*2*sway;
            if (cheering || wave) g.DrawLine(dark,96+side*48,132,x,y);
            Oval(g,x-12,y-11,24,22,Shell,4);
            Oval(g,x-7,y-6,9,5,Color.White);
        }
    });
}
