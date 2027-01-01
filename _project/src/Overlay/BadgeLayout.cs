using System;
using System.Drawing;

namespace Codex_Buddy;

// The old 220 x 240 character canvas is the persistent coordinate system.
// Only the visible window grows into the space required by the status panel.
internal readonly record struct BadgeLayout(Size Canvas,Rectangle Character,Rectangle Panel,int Position)
{
    public Point HandlePoint=>new(Panel.Left+Panel.Width/2,Panel.Top+Panel.Height/2);
    public Point BodyPoint(int x,int y)=>new(Character.X+x*Character.Width/PetSprites.Width,
                                           Character.Y+y*Character.Height/PetSprites.Height);
    public static int HeightFor(int rows)=>rows==1?40:rows*36+16;
    public const int UsageHeight = 22;
    public static int HeightFor(Face face) => HeightFor(face.Rows) + face.UsageRows * UsageHeight;

    public static BadgeLayout Create(Size character,Face face,int position)
    {
        int Y(int value)=>(int)Math.Round(value*character.Height/(double)PetSprites.Height);
        int height=Y(HeightFor(face));
        int w=character.Width,h=character.Height;
        int center=(Y(194)-height)/2;
        return position switch
        {
            1=>new(new(w*2,h),new(w,0,w,h),new(0,center,w,height),1),
            2=>new(new(w*2,h),new(0,0,w,h),new(w,center,w,height),2),
            3=>new(new(w,h+height+Y(7)),new(0,height+Y(7),w,h),new(0,Y(2),w,height),3),
            _=>new(new(w,h+height-Y(40)),new(0,0,w,h),new(0,Y(194),w,height),0)
        };
    }

    // Clamp only the live rectangle. A temporary third row must never become
    // the user's saved character position when the notice is dismissed.
    public Rectangle Place(Rectangle area,Point anchor)
    {
        int x=anchor.X-Character.Right,y=anchor.Y-Character.Bottom;
        x=Math.Clamp(x,area.Left,Math.Max(area.Left,area.Right-Canvas.Width));
        y=Math.Clamp(y,area.Top,Math.Max(area.Top,area.Bottom-Canvas.Height));
        return new Rectangle(new Point(x,y),Canvas);
    }
}
