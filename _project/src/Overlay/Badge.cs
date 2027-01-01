using System;
using System.Drawing;

namespace Codex_Buddy;

internal static partial class PetSprites
{
    // Logical pixels in the same 220 x 240 canvas as the artwork. The only
    // scaling applied to the type is the user's character size and monitor DPI.
    private const float BadgeFont=21;

    private static float PanelLeft(float width,int position)=>position switch
    {
        1=>Width-2-width,2=>2,_=>(Width-width)/2
    };

    private static void Panel(Graphics g,float left,float width,float height,float radius)
    {
        using var dark=new SolidBrush(Dark);
        g.FillRoundedRectangle(dark,new RectangleF(left,0,width,height),new SizeF(radius,radius));
    }

    private static void Symbol(Graphics g,Pose pose,float x,float y,int col)
    {
        switch(pose)
        {
            case Pose.Working:
                using(var pen=Ink(Blue,4))
                for(int i=0;i<3;i++)
                {
                    float dy=2+2.5f*(float)(1+Math.Sin(col*Math.PI/3+i*1.9));
                    g.DrawLine(pen,x-6+i*6,y-dy,x-6+i*6,y+dy);
                }
                break;
            case Pose.Done:
                Tick(g,x,y,1,Mint);
                break;
            case Pose.Stopped:
                // A solid stop square is distinct from the offline exclamation mark.
                using(var fill=new SolidBrush(Gold))
                    g.FillRoundedRectangle(fill,new RectangleF(x-7,y-7,14,14),new SizeF(3,3));
                break;
            case Pose.Idle:
                using(var pen=Ink(Color.Lavender,3)) g.DrawEllipse(pen,x-5.5f,y-5.5f,11,11);
                break;
            default:
                using(var pen=Ink(Gold,4.5f)) g.DrawLine(pen,x,y-7,x,y+1);
                using(var fill=new SolidBrush(Gold)) g.FillEllipse(fill,x-2.5f,y+4.5f,5,5);
                break;
        }
    }

    private static void DrawBadge(Graphics g,Face face,int col,int position)
    {
        using var font=Label(BadgeFont);
        if(face.Rows==1)
        {
            string text=face.Text;
            if(g.MeasureString(text,font).Width>172)
            {
                // Preserve a readable state even for a long custom provider.
                // Its full name remains in the menu, tooltip and accessible name.
                text=face.Pose switch
                {
                    Pose.Working=>UiLanguage.Working,
                    Pose.Done=>UiLanguage.Done,
                    Pose.Stopped=>UiLanguage.Stopped,
                    _=>UiLanguage.T("연결 확인","Offline","接続確認")
                };
                int n=Math.Max(face.Running,Math.Max(face.Completed,face.Interrupted));
                if(n>1)text+=" "+Face.CountLabel(n);
            }
            float w=Math.Clamp(g.MeasureString(text,font).Width+50,116,216);
            float x=PanelLeft(w,position);
            Panel(g,x,w,40,20);
            Symbol(g,face.Pose,x+21,20,col);
            g.DrawString(text,font,Brushes.White,new PointF(x+w/2+11,19),Center);
            return;
        }

        // Each state has an icon, a full localized label and a right-aligned
        // quantity. Keep both columns stable as tasks start and finish.
        const float width=196;
        float left=PanelLeft(width,position);
        Panel(g,left,width,BadgeLayout.HeightFor(face.Rows),16);
        using var near=new StringFormat(Center){Alignment=StringAlignment.Near};
        using var far=new StringFormat(Center){Alignment=StringAlignment.Far};
        float y=26;
        if(face.Provider is { } name)
        {
            g.DrawString(name,font,Brushes.White,new PointF(left+width/2,y-1),Center);
            y+=36;
        }
        void Row(Pose pose,string label,int count)
        {
            if(count<=0)return;
            Symbol(g,pose,left+23,y,col);
            g.DrawString(label,font,Brushes.White,new PointF(left+39,y-1),near);
            g.DrawString(Face.CountLabel(count),font,Brushes.White,new PointF(left+width-12,y-1),far);
            y+=36;
        }
        Row(Pose.Working,UiLanguage.Working,face.Running);
        Row(Pose.Done,UiLanguage.Done,face.Completed);
        Row(Pose.Stopped,UiLanguage.Stopped,face.Interrupted);
    }

    // The interactive badge is independent of the head-up display. Paint this
    // on the same click-through bitmap as the character, including previews.
    private static void DrawUsage(Graphics g, BadgeLayout layout, Face face)
    {
        if (layout.Meter.IsEmpty) return;
        var state=g.Save();
        Transform(g,layout.Meter.Location,layout.Character.Size);
        using var font=Label(16);
        using var dark=new SolidBrush(Dark);
        using var empty=new SolidBrush(Color.FromArgb(73,78,101));
        using var heart=new SolidBrush(Color.FromArgb(255,107,123));
        using var lost=new SolidBrush(Gold);
        using var gloss=new SolidBrush(Color.FromArgb(85,255,255,255));
        using var near=new StringFormat(Center){Alignment=StringAlignment.Near};
        using var far=new StringFormat(Center){Alignment=StringAlignment.Far};
        using var metrics=StringFormat.GenericTypographic;
        using var divider=new Pen(Dark,1.3f);
        float y=0;
        void Gauge(QuotaWindow window, decimal? decrease)
        {
            g.FillRoundedRectangle(dark,new RectangleF(8,y,204,38),new SizeF(7,7));
            // A small pixel heart, with a notch and a stepped point.
            g.FillRectangle(heart,18,y+6,6,2);
            g.FillRectangle(heart,26,y+6,6,2);
            g.FillRectangle(heart,16,y+8,18,5);
            for (int i=0;i<4;i++)
                g.FillRectangle(heart,18+i*2,y+13+i*2,14-i*4,2);

            string period=UiLanguage.WindowLabel(window.Minutes);
            string used=UiLanguage.Used(window);
            string delta=decrease is > 0 ? UiLanguage.DropLabel(decrease.Value) : "";
            float WidthOf(string label)=>g.MeasureString(label,font,PointF.Empty,metrics).Width;
            float labelLeft=42+WidthOf(period);
            float labelRight=201-WidthOf(delta);
            // Prefer an abbreviated time unit to dropping the meaning of the percent.
            if (delta!="" && WidthOf(used)+8>labelRight-labelLeft)
            {
                period=UiLanguage.ShortWindow(window.Minutes);
                labelLeft=42+WidthOf(period);
                if (WidthOf(used)+8>labelRight-labelLeft) delta=""; // Full precision stays in the menu.
            }
            g.DrawString(period,font,Brushes.White,39,y+12,near);
            if (delta=="") g.DrawString(used,font,Brushes.White,204,y+12,far);
            else
            {
                g.DrawString(used,font,Brushes.White,(labelLeft+labelRight)/2,y+12,Center);
                g.DrawString(delta,font,lost,204,y+12,far);
            }

            // The filled portion is remaining HP. The label is the amount used.
            using var hp=new SolidBrush(window.Remaining <= 10 ? Color.FromArgb(255,101,114) :
                window.Remaining <= 25 ? Gold : Color.FromArgb(70,225,148));
            const float width=188;
            float filled=width*(float)window.Remaining/100;
            g.FillRectangle(empty,16,y+23,width,10);
            if (filled>0)
            {
                g.FillRectangle(hp,16,y+23,filled,10);
                g.FillRectangle(gloss,16,y+23,filled,2);
            }
            for (int i=1;i<10;i++)
            {
                float x=16+width*i/10;
                g.DrawLine(divider,x,y+23,x,y+33);
            }
            y+=BadgeLayout.UsageHeight;
        }
        if (face.Allowance.Primary is { } first) Gauge(first,face.Drop.Primary);
        if (face.Allowance.Secondary is { } second) Gauge(second,face.Drop.Secondary);
        g.Restore(state);
    }
}
