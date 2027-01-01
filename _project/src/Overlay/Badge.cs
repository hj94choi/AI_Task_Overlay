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
        float width=face.UsageRows > 0 ? 204 : 196;
        float left=PanelLeft(width,position);
        if (face.UsageRows > 0)
        {
            Panel(g,left,width,BadgeLayout.HeightFor(face),14);
            DrawUsage(g,face,left,width);
        }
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
            float w=face.UsageRows > 0 ? width : Math.Clamp(g.MeasureString(text,font).Width+50,116,216);
            float x=PanelLeft(w,position);
            if (face.UsageRows == 0) Panel(g,x,w,40,20);
            float symbolX = face.UsageRows == 0 ? x+21 : Math.Max(x+18,x+w/2-g.MeasureString(text,font).Width/2-5);
            Symbol(g,face.Pose,symbolX,20,col);
            g.DrawString(text,font,Brushes.White,new PointF(x+w/2+11,19),Center);
            return;
        }

        // Each state has an icon, a full localized label and a right-aligned
        // quantity. Keep both columns stable as tasks start and finish.
        if (face.UsageRows == 0) Panel(g,left,width,BadgeLayout.HeightFor(face.Rows),16);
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

    private static void DrawUsage(Graphics g, Face face, float left, float width)
    {
        using var font=Label(16);
        using var track=new SolidBrush(Color.FromArgb(74,78,104));
        using var quiet=new SolidBrush(Color.FromArgb(210,219,241));
        using var near=new StringFormat(Center){Alignment=StringAlignment.Near};
        using var far=new StringFormat(Center){Alignment=StringAlignment.Far};
        float y=BadgeLayout.HeightFor(face.Rows)+7;
        float start=left+62, end=left+width-58;
        void Reserve(QuotaWindow window)
        {
            start=Math.Max(start,left+12+g.MeasureString(UiLanguage.WindowLabel(window.Minutes),font).Width);
            end=Math.Min(end,left+width-12-g.MeasureString(UiLanguage.Percent(window.Remaining),font).Width);
        }
        if (face.Allowance.Primary is { } primary) Reserve(primary);
        if (face.Allowance.Secondary is { } secondary) Reserve(secondary);
        void Gauge(QuotaWindow window)
        {
            string period=UiLanguage.WindowLabel(window.Minutes);
            string value=UiLanguage.Percent(window.Remaining);
            g.DrawString(period,font,quiet,left+12,y,near);
            g.DrawString(value,font,Brushes.White,left+width-12,y,far);
            using var ink=new SolidBrush(window.Remaining <= 10 ? Color.FromArgb(255,140,140) :
                window.Remaining <= 25 ? Gold : Mint);
            float filled=(end-start)*(float)window.Remaining/100;
            g.FillRectangle(track,start,y-4,end-start,9);
            if (filled > 0) g.FillRectangle(ink,start,y-4,filled,9);
            using var divider=new Pen(Dark,1.5f);
            for (int i=1;i<5;i++)
            {
                float x=start+(end-start)*i/5;
                g.DrawLine(divider,x,y-4,x,y+5);
            }
            y+=BadgeLayout.UsageHeight;
        }
        if (face.Allowance.Primary is { } first) Gauge(first);
        if (face.Allowance.Secondary is { } second) Gauge(second);
        if (face.TaskTokens is long tokens)
        {
            string label=UiLanguage.Debit(tokens);
            if (g.MeasureString(label,font).Width > width-16)
                label="−"+tokens.ToString("0.##E+0",System.Globalization.CultureInfo.InvariantCulture)+
                    UiLanguage.T(" 토큰"," tokens"," トークン");
            using var ink=new SolidBrush(Gold);
            g.DrawString(label,font,ink,left+width/2,y,Center);
        }
    }
}
