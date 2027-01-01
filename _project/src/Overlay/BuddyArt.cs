using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Codex_Buddy;

// Draw the bundled companion once per atlas cell. The paws, ears and tail have
// their own pivots so the laptop and the resting feet stay planted.
internal static class BuddyArt
{
    private static readonly Color Ink = Color.FromArgb(60,32,28);
    private static readonly Color Cream = Color.FromArgb(255,246,226);
    private static readonly Color Apricot = Color.FromArgb(246,171,105);
    private static readonly Color Blush = Color.FromArgb(255,179,151);
    private static readonly Color Pink = Color.FromArgb(248,139,132);
    private static readonly Color Mint = Color.FromArgb(125,202,180);
    private static readonly Color Teal = Color.FromArgb(80,161,151);

    private static Pen Edge(float width) => new(Ink,width)
        { StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round };

    private static void Fill(Graphics g,GraphicsPath shape,Color color,float width=0)
    {
        using var brush=new SolidBrush(color);
        g.FillPath(brush,shape);
        if(width<=0)return;
        using var pen=Edge(width);
        g.DrawPath(pen,shape);
    }

    private static void Oval(Graphics g,Color color,float x,float y,float rx,float ry,float width=0)
    {
        using var path=new GraphicsPath();
        path.AddEllipse(x-rx,y-ry,2*rx,2*ry);
        Fill(g,path,color,width);
    }

    private static void Rotate(Graphics g,float x,float y,float degrees)
    {
        g.TranslateTransform(x,y);
        g.RotateTransform(degrees);
        g.TranslateTransform(-x,-y);
    }

    private static void Tail(Graphics g,float sway)
    {
        var save=g.Save();
        Rotate(g,123,167,sway*9);
        using var tail=new GraphicsPath();
        tail.AddBezier(111,161,152,167,139,121,166,130);
        tail.AddBezier(166,130,192,139,175,192,111,181);
        tail.CloseFigure();
        Fill(g,tail,Apricot);
        var clip=g.Save();
        g.SetClip(tail);
        using var band=new Pen(Cream,9);
        g.DrawBezier(band,138,142,150,144,165,155,163,177);
        g.DrawBezier(band,125,152,138,158,145,174,143,187);
        g.Restore(clip);
        using var edge=Edge(4);
        g.DrawPath(edge,tail);
        g.Restore(save);
    }

    private static void Bow(Graphics g)
    {
        using var ribbon=new GraphicsPath();
        ribbon.AddBezier(90,141,66,121,62,158,78,152);
        ribbon.AddBezier(78,152,84,150,87,148,90,147);
        ribbon.AddBezier(90,147,114,167,118,131,102,136);
        ribbon.AddBezier(102,136,96,138,93,140,90,141);
        ribbon.CloseFigure();
        Fill(g,ribbon,Mint,3.6f);
        Oval(g,Teal,90,144,5.5f,5.5f,3);
    }

    private static void Head(Graphics g,int row,int frame,float sway)
    {
        bool working=row==7, happy=row is 3 or 4, stopped=row==5;
        var save=g.Save();
        float turn=row switch { 0=>7+4*sway, 3=>-6, 4=>3*sway, 5=>-7+3*sway, 6=>-5, _=>-2 };
        g.TranslateTransform(stopped ? 3*sway : 0,working ? 2*sway : -2*sway);
        Rotate(g,90,120,turn);
        float ear=35-(working ? 1 : 3)*sway;
        using var head=new GraphicsPath();
        head.AddBezier(26,77,24,60,29,ear-2,38,ear);
        head.AddBezier(38,ear,46,ear,58,42,66,48);
        head.AddBezier(66,48,80,43,100,43,114,48);
        head.AddBezier(114,48,126,38,139,31,145,35);
        head.AddBezier(145,35,153,39,157,64,154,78);
        head.AddBezier(154,78,177,128,130,141,90,141);
        head.AddBezier(90,141,48,141,3,127,26,77);
        head.CloseFigure();
        Fill(g,head,Cream);
        var clip=g.Save();
        g.SetClip(head);
        using var patch=new GraphicsPath();
        patch.AddBezier(99,37,107,66,123,81,164,80);
        patch.AddLine(164,80,164,20);
        patch.AddLine(164,20,99,20);
        patch.CloseFigure();
        Fill(g,patch,Apricot);
        g.Restore(clip);
        using var edge=Edge(4.5f);
        g.DrawPath(edge,head);
        using var ears=new GraphicsPath();
        ears.AddBezier(35,66,35,45,39,40,55,53);
        ears.AddBezier(55,53,47,56,42,59,35,66);
        ears.StartFigure();
        ears.AddBezier(125,53,141,40,146,45,145,66);
        ears.AddBezier(145,66,137,59,133,57,125,53);
        Fill(g,ears,Pink);
        using var thin=Edge(3.4f);
        for(int side=-1;side<=1;side+=2)
        {
            int x=90+side*25-(working ? 5 : 0),y=working ? 99 : 91;
            g.DrawLine(thin,90+side*61,95,90+side*76,93);
            g.DrawLine(thin,90+side*61,103,90+side*74,106);
            Oval(g,Blush,90+side*41,107,10,8);
            if(happy)
                g.DrawBezier(edge,x-12,y+4,x-9,y-9,x+7,y-10,x+12,y+4);
            else if(stopped)
                g.DrawLine(edge,x-8,94+side*4,x+8,94-side*4);
            else if((row==0 && frame==3)||row==6)
                g.DrawBezier(thin,x-8,y,x-6,y+5,x+6,y+5,x+8,y);
            else
            {
                Oval(g,Ink,x,y,9.5f,12.5f);
                Oval(g,Color.White,x-3,y-6,3.5f,4);
                if(working)g.DrawLine(thin,x+side*6,78,x-side*3,85);
            }
        }
        if(happy)
        {
            using var smile=new GraphicsPath();
            smile.AddBezier(81,98,85,101,92,101,99,98);
            smile.AddBezier(99,98,101,125,79,125,81,98);
            Fill(g,smile,Pink,3);
        }
        else if(stopped)g.DrawBezier(thin,84,111,87,104,93,104,96,111);
        else if(working)Oval(g,Ink,85,108,4,3);
        else Oval(g,Pink,90,102,3.8f,5,2.8f);
        g.Restore(save);
    }

    private static void Paw(Graphics g,float x,float y,float angle,bool pads)
    {
        var save=g.Save();
        Rotate(g,x,y,angle);
        Oval(g,Cream,x,y,12,16,4);
        if(pads)
        {
            Oval(g,Blush,x,y,4.6f,3.8f);
            for(int i=-1;i<=1;i++)Oval(g,Pink,x+5*i,y-8+2*i*i,1.9f,2);
        }
        g.Restore(save);
    }

    private static void Laptop(Graphics g,float tap)
    {
        using var baseBar=new GraphicsPath();
        baseBar.AddArc(119,172,12,12,-90,180);
        baseBar.AddLine(125,184,30,184);
        baseBar.AddLine(30,184,30,172);
        baseBar.CloseFigure();
        Fill(g,baseBar,Teal,4);
        Paw(g,120,158+7*tap,52,false);
        Paw(g,96,158-7*tap,43,false);
        using var lid=new GraphicsPath();
        lid.AddBezier(11,136,10,130,12,128,17,128);
        lid.AddLine(17,128,76,128);
        lid.AddBezier(76,128,82,128,83,130,84,135);
        lid.AddLine(84,135,96,184);
        lid.AddLine(96,184,29,184);
        lid.AddBezier(29,184,25,184,24,182,23,179);
        lid.CloseFigure();
        Fill(g,lid,Mint,4);
        using var star=new GraphicsPath();
        star.AddBezier(52,144,56,154,56,154,66,156);
        star.AddBezier(66,156,56,159,56,159,55,169);
        star.AddBezier(55,169,50,159,50,159,40,157);
        star.AddBezier(40,157,50,154,50,154,52,144);
        Fill(g,star,Cream);
    }

    public static Bitmap Draw(int row,int frame,int count) => PetSprites.Paint(192,208,g=>
    {
        float phase=MathF.Tau*frame/count, sway=MathF.Sin(phase);
        bool jump=row==4, typing=row==7;
        float rise=jump ? 11*(1-MathF.Cos(phase)) : 0;
        g.TranslateTransform(0,-rise);
        Tail(g,sway);
        Oval(g,Cream,90,153,46,30,4);
        if(jump)
        {
            Paw(g,72,168,-36,false);
            Paw(g,107,175,31,false);
        }
        else if(!typing)
        {
            Paw(g,78,169,-13,false);
            Paw(g,102,169,13,false);
        }
        Head(g,row,frame,sway);
        Bow(g);
        if(typing)Laptop(g,MathF.Cos(phase));
        if(jump || row==3)
        {
            if(jump)Paw(g,41,140-rise*.62f,-45,true);
            Paw(g,139,row==3 ? 126+7*sway : 140-rise*.62f,42+16*sway,true);
        }
    });
}
