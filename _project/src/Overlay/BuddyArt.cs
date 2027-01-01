using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Codex_Buddy;

internal enum PetPreset { Cat, Rabbit, Robot, RedPanda }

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

    private static void Tail(Graphics g,float sway,bool panda)
    {
        var save=g.Save();
        Rotate(g,123,167,sway*9);
        if(panda)
        {
            g.TranslateTransform(0,-82);
            g.ScaleTransform(1,1.45f);
        }
        using var tail=new GraphicsPath();
        tail.AddBezier(111,161,152,167,139,121,166,130);
        tail.AddBezier(166,130,192,139,175,192,111,181);
        tail.CloseFigure();
        Fill(g,tail,panda?Cinnamon:Apricot);
        var clip=g.Save();
        g.SetClip(tail);
        using var band=new Pen(panda?Cocoa:Cream,panda?12:9);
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

    private static readonly Color Cocoa = Color.FromArgb(106,53,39);
    private static readonly Color Cinnamon = Color.FromArgb(237,126,64);
    private static readonly Color Lavender = Color.FromArgb(196,165,224);
    private static readonly Color Snow = Color.FromArgb(255,250,246);
    private static readonly Color Faceplate = Color.FromArgb(42,41,64);
    private static readonly Color Light = Color.FromArgb(116,249,218);

    private static void RabbitHead(Graphics g,float sway)
    {
        // One upright ear and one with a soft folded tip.
        var save=g.Save();
        Rotate(g,62,70,-26+6*sway);
        Oval(g,Snow,62,49,19,33,4);
        Oval(g,Blush,62,49,10,20);
        g.Restore(save);
        save=g.Save();
        Rotate(g,120,62,6*sway);
        using var ear=new GraphicsPath();
        ear.AddBezier(102,65,114,16,140,28,154,55);
        ear.AddBezier(154,55,166,78,138,91,129,61);
        ear.CloseFigure();
        Fill(g,ear,Snow,4);
        Oval(g,Blush,121,53,8,9);
        g.Restore(save);
        using var head=new GraphicsPath();
        head.AddBezier(90,54,134,54,163,93,150,121);
        head.AddBezier(150,121,138,150,41,150,29,121);
        head.AddBezier(29,121,14,91,53,54,90,54);
        Fill(g,head,Snow,4.5f);
        using var star=new GraphicsPath();
        var points=new PointF[10];
        for(int i=0;i<10;i++)
        {
            float t=MathF.Tau*i/10-MathF.PI/2, r=i%2==0?14:8;
            points[i]=new(48+MathF.Cos(t)*r,69+MathF.Sin(t)*r);
        }
        star.AddPolygon(points);
        Fill(g,star,Color.FromArgb(255,216,93),3.5f);
    }

    private static void Scarf(Graphics g,float sway)
    {
        var save=g.Save();
        Rotate(g,120,143,sway*8);
        using var tail=new GraphicsPath();
        tail.AddBezier(106,147,125,120,159,151,143,167);
        tail.AddLine(143,167,137,163);
        tail.AddBezier(137,163,136,185,118,156,106,147);
        Fill(g,tail,Lavender,4);
        g.Restore(save);
        using var band=new GraphicsPath();
        band.AddBezier(58,133,77,139,105,140,123,134);
        band.AddBezier(123,134,133,133,134,151,122,153);
        band.AddBezier(122,153,99,158,76,156,55,151);
        band.AddBezier(55,151,44,149,45,130,58,133);
        Fill(g,band,Lavender,4);
    }

    private static void PandaHead(Graphics g)
    {
        for(int side=-1;side<=1;side+=2)
        {
            var save=g.Save();
            float x=90+side*48;
            Rotate(g,x,62,side*35);
            Oval(g,Cream,x,62,23,30,4);
            Oval(g,Cocoa,x,63,13,19);
            g.Restore(save);
        }
        using var head=new GraphicsPath();
        head.AddBezier(90,44,130,44,143,66,161,84);
        head.AddBezier(161,84,174,98,157,93,162,100);
        head.AddBezier(162,100,175,118,153,110,156,118);
        head.AddBezier(156,118,138,150,42,150,24,118);
        head.AddBezier(24,118,27,110,5,118,18,100);
        head.AddBezier(18,100,23,93,6,98,19,84);
        head.AddBezier(19,84,37,66,50,44,90,44);
        Fill(g,head,Cinnamon,4.5f);
        using var mask=new GraphicsPath();
        mask.AddBezier(25,105,25,83,61,69,76,92);
        mask.AddBezier(76,92,83,99,97,99,104,92);
        mask.AddBezier(104,92,119,69,155,83,155,105);
        mask.AddBezier(155,105,151,150,29,150,25,105);
        Fill(g,mask,Cream);
        Oval(g,Cream,68,65,8,6);
        Oval(g,Cream,112,65,8,6);
    }

    private static void RobotHead(Graphics g,int row,int frame,float sway)
    {
        bool typing=row==7;
        using var edge=Edge(4.5f);
        float tip=90+8*sway;
        g.DrawLine(edge,90,53,tip,32);
        Oval(g,Mint,tip,32,10,10,4);
        using var shell=new GraphicsPath();
        shell.AddBezier(90,46,129,46,153,59,153,101);
        shell.AddBezier(153,101,153,137,135,140,90,140);
        shell.AddBezier(90,140,45,140,27,137,27,101);
        shell.AddBezier(27,101,27,59,51,46,90,46);
        Fill(g,shell,Cream,4.5f);
        using var screen=new GraphicsPath();
        screen.AddBezier(90,60,124,60,139,67,139,96);
        screen.AddBezier(139,96,139,124,128,125,90,125);
        screen.AddBezier(90,125,52,125,41,124,41,96);
        screen.AddBezier(41,96,41,60,56,60,90,60);
        Fill(g,screen,Faceplate);
        using var glint=new Pen(Snow,5){StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.DrawLine(glint,53,80,60,73);
        using var glow=new Pen(row==5?Blush:Light,6){StartCap=LineCap.Round,EndCap=LineCap.Round};
        foreach(int side in new[]{-1,1})
        {
            Oval(g,Apricot,90+side*64,96,11,21,4);
            int x=90+side*20-(typing?4:0);
            if(row is 3 or 4)g.DrawBezier(glow,x-9,97,x-6,84,x+6,84,x+9,97);
            else if(row==5)g.DrawLine(glow,x-7,95+side*4,x+7,95-side*4);
            else if(row==6 || (row==0 && frame==3))g.DrawLine(glow,x-6,96,x+6,96);
            else
            {
                Oval(g,Light,x,typing?99:95,7,12);
                if(typing)
                {
                    using var cover=new Pen(Faceplate,7);
                    g.DrawLine(cover,x+side*10,84,x-side*10,95);
                }
            }
        }
    }

    private static void CatHead(Graphics g,bool working,float sway)
    {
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
    }

    private static void Head(Graphics g,int row,int frame,float sway,PetPreset preset)
    {
        bool working=row==7, happy=row is 3 or 4, stopped=row==5;
        var save=g.Save();
        float turn=row switch { 0=>7+4*sway, 3=>-6, 4=>3*sway, 5=>-7+3*sway, 6=>-5, _=>-2 };
        g.TranslateTransform(stopped ? 3*sway : 0,working ? 2*sway : -2*sway);
        Rotate(g,90,120,turn);
        switch(preset)
        {
            case PetPreset.Robot:
                RobotHead(g,row,frame,sway);
                g.Restore(save);
                return;
            case PetPreset.Rabbit: RabbitHead(g,sway); break;
            case PetPreset.RedPanda: PandaHead(g); break;
            default: CatHead(g,working,sway); break;
        }
        using var edge=Edge(4.5f);
        using var thin=Edge(3.4f);
        for(int side=-1;side<=1;side+=2)
        {
            int x=90+side*25-(working ? 5 : 0),y=working ? 99 : 91;
            if(preset==PetPreset.Cat)
            {
                g.DrawLine(thin,90+side*61,95,90+side*76,93);
                g.DrawLine(thin,90+side*61,103,90+side*74,106);
            }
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

    private static void Paw(Graphics g,float x,float y,float angle,bool pads,Color fur)
    {
        var save=g.Save();
        Rotate(g,x,y,angle);
        Oval(g,fur,x,y,12,16,4);
        if(pads)
        {
            Oval(g,Blush,x,y,4.6f,3.8f);
            for(int i=-1;i<=1;i++)Oval(g,Pink,x+5*i,y-8+2*i*i,1.9f,2);
        }
        g.Restore(save);
    }

    private static void Laptop(Graphics g,float tap,Color fur)
    {
        using var baseBar=new GraphicsPath();
        baseBar.AddArc(119,172,12,12,-90,180);
        baseBar.AddLine(125,184,30,184);
        baseBar.AddLine(30,184,30,172);
        baseBar.CloseFigure();
        Fill(g,baseBar,Teal,4);
        Paw(g,120,158+7*tap,52,false,fur);
        Paw(g,96,158-7*tap,43,false,fur);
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

    public static Bitmap Draw(int row,int frame,int count,PetPreset preset=PetPreset.Cat) => PetSprites.Paint(192,208,g=>
    {
        float phase=MathF.Tau*frame/count, sway=MathF.Sin(phase);
        bool jump=row==4, typing=row==7;
        // Leave room for the rabbit ears and the spring-mounted antenna.
        float lift=preset switch { PetPreset.Rabbit=>6, PetPreset.Robot=>8, _=>11 };
        float rise=jump ? lift*(1-MathF.Cos(phase)) : 0;
        g.TranslateTransform(0,-rise);
        bool panda=preset==PetPreset.RedPanda, rabbit=preset==PetPreset.Rabbit;
        Color fur=panda ? Cocoa : rabbit ? Snow : Cream;
        if(panda || preset==PetPreset.Cat) Tail(g,sway,panda);
        if(rabbit) Oval(g,Snow,48,166,16,14,4);
        Oval(g,panda?Cinnamon:fur,90,153,46,30,4);
        if(jump)
        {
            Paw(g,72,168,-36,false,fur);
            Paw(g,107,175,31,false,fur);
        }
        else if(!typing)
        {
            Paw(g,78,169,-13,false,fur);
            Paw(g,102,169,13,false,fur);
        }
        Head(g,row,frame,sway,preset);
        if(preset==PetPreset.Cat)Bow(g);
        if(rabbit)Scarf(g,sway);
        if(preset==PetPreset.Robot)Oval(g,Mint,90,149,12,4);
        if(typing)Laptop(g,MathF.Cos(phase),fur);
        if(jump || row==3)
        {
            if(jump)Paw(g,41,140-rise*.62f,-45,preset!=PetPreset.Robot,fur);
            Paw(g,139,row==3 ? 126+7*sway : 140-rise*.62f,42+16*sway,preset!=PetPreset.Robot,fur);
        }
    });
}
