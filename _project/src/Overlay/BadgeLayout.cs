using System;
using System.Drawing;

namespace Codex_Buddy;

// The old 220 x 240 character canvas is the persistent coordinate system.
// The meter belongs to the passive character layer. Only Panel accepts input.
internal readonly record struct BadgeLayout(Size Canvas,Rectangle Character,Rectangle Panel,int Position,Rectangle Meter,Rectangle Damage)
{
    public Point HandlePoint=>new(Panel.Left+Panel.Width/2,Panel.Top+Panel.Height/2);
    public Point BodyPoint(int x,int y)=>new(Character.X+x*Character.Width/PetSprites.Width,
                                           Character.Y+y*Character.Height/PetSprites.Height);
    public static int HeightFor(int rows)=>rows==1?40:rows*36+16;
    public const int UsageHeight = 40;

    public const int DamageHeight=42;
    public static BadgeLayout Create(Size character,Face face,int position,int? damageRows=null)
    {
        int Y(int value)=>(int)Math.Round(value*character.Height/(double)PetSprites.Height);
        int height=Y(HeightFor(face.Rows));
        int w=character.Width,h=character.Height;
        int top=position==3 ? height+Y(7) : 0;
        int meterHeight=Y(face.UsageRows*UsageHeight);
        int damageHeight=meterHeight==0 ? 0 : Y(DamageHeight*(damageRows ?? face.DamageRows));
        int headroom=meterHeight==0 ? 0 : damageHeight+meterHeight+Y(4);
        var art=new Rectangle(position==1 ? w : 0,top+headroom,w,h);
        var damage=damageHeight==0 ? Rectangle.Empty : new Rectangle(art.X,top,w,damageHeight);
        var meter=meterHeight==0 ? Rectangle.Empty : new Rectangle(art.X,top+damageHeight,w,meterHeight);
        int canvasWidth=position is 1 or 2 ? 2*w : w;
        int canvasHeight=art.Bottom+(position==0 ? height-Y(40) : 0);
        int panelY=position switch
        {
            1 or 2=>art.Top+(Y(194)-height)/2,
            3=>Y(2),
            _=>art.Top+Y(194)
        };
        return new(new(canvasWidth,canvasHeight),art,new(position==2 ? w : 0,panelY,w,height),position,meter,damage);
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
