using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Codex_Buddy;

internal static partial class PetSprites
{
    // Logical pixels in the same 220 x 240 canvas as the artwork. The only
    // scaling applied to the type is the user's character size and monitor DPI.
    private const float BadgeFont=21, BadgeMid=214, MaxBadgeWidth=216;

    private static void Pill(Graphics g,float width)
    {
        float left=(Width-width)/2;
        using var path=new GraphicsPath();
        path.AddArc(left,194,40,40,90,180);
        path.AddArc(left+width-40,194,40,40,270,180);
        path.CloseFigure();
        using var dark=new SolidBrush(Dark);
        g.FillPath(dark,path);
    }

    private static void Symbol(Graphics g,Pose pose,float x,int col)
    {
        const float y=BadgeMid;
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

    private static string SingleLabel(Graphics g,Font font,Face face)
    {
        bool Fits(string value)=>g.MeasureString(value,font).Width<=MaxBadgeWidth-44;
        if(Fits(face.Text))return face.Text;
        string shortState=face.Pose switch
        {
            Pose.Working=>UiLanguage.T("진행","Busy","実行中"),
            Pose.Done=>UiLanguage.Done,
            Pose.Stopped=>UiLanguage.T("중단","Stop","中断"),
            _=>UiLanguage.T("연결 확인","Offline","接続確認")
        };
        int count=Math.Max(face.Running,Math.Max(face.Completed,face.Interrupted));
        string number=count>1?" "+Face.Number(count):"";
        if(face.Provider is { } name)
        {
            string compact=name+" "+shortState+number;
            if(Fits(compact))return compact;
            // Keep the provider and exact count. The icon still conveys the state.
            if(Fits(name+number))return name+number;
        }
        return shortState+number;
    }

    private static void DrawBadge(Graphics g,Face face,int col)
    {
        if(!face.Mixed)
        {
            using var label=Label(BadgeFont);
            string text=SingleLabel(g,label,face);
            float width=Math.Clamp(g.MeasureString(text,label).Width+50,116,MaxBadgeWidth);
            Pill(g,width);
            Symbol(g,face.Pose,(Width-width)/2+21,col);
            g.DrawString(text,label,Brushes.White,new PointF(121,BadgeMid-1),Center);
            return;
        }

        // The digits have the same metrics in every language. Reserve space for
        // two full-size digits plus a small raised '+' when a count exceeds 99.
        using var digits=new Font("Segoe UI",BadgeFont,FontStyle.Bold,GraphicsUnit.Pixel);
        static int NumberWidth(int n)=>n<10?14:26;
        static int GroupWidth(int n)=>n<=0?0:23+NumberWidth(n)+(n>99?11:0);
        int sum=GroupWidth(face.Running)+GroupWidth(face.Completed)+GroupWidth(face.Interrupted);
        int gaps=face.Running>0 && face.Completed>0 && face.Interrupted>0?2:1;
        float gap=Math.Min(21,(MaxBadgeWidth-22-sum)/gaps);
        float content=sum+gaps*gap;
        Pill(g,Math.Min(MaxBadgeWidth,content+30));
        float left=(Width-content)/2;
        void Group(Pose pose,int count)
        {
            if(count<=0)return;
            Symbol(g,pose,left+9,col);
            float right=left+23+NumberWidth(count);
            g.DrawString(Face.Number(Math.Min(99,count)),digits,Brushes.White,
                new PointF(right-NumberWidth(count)/2f,BadgeMid-1),Center);
            if(count>99)
            {
                using var plus=Ink(Color.White,2.3f);
                g.DrawLine(plus,right+1,BadgeMid-3,right+9,BadgeMid-3);
                g.DrawLine(plus,right+5,BadgeMid-7,right+5,BadgeMid+1);
            }
            left+=GroupWidth(count)+gap;
        }
        Group(Pose.Working,face.Running);
        Group(Pose.Done,face.Completed);
        Group(Pose.Stopped,face.Interrupted);
    }
}
