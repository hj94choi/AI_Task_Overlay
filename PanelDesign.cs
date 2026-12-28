using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Codex_Buddy;

// One type scale for both desktop panels. The system UI family and Windows
// glyph fallback stay the same when a label changes language.
internal sealed class PanelFonts : IDisposable
{
    internal readonly Font Body, Small, Emphasis, Heading;

    internal PanelFonts()
    {
        using var system=SystemFonts.MessageBoxFont;
        string family=(system??Control.DefaultFont).Name;
        string medium=family+" Semibold";
        using var face=new Font(medium,9f);
        bool available=face.Name.Equals(medium,StringComparison.OrdinalIgnoreCase);
        Font Make(int logicalPixels,bool strong=false)=>new(strong && available?medium:family,
            logicalPixels*72f/96f,strong && !available?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);
        Body=Make(12);
        Small=Make(11);
        Emphasis=Make(12,true);
        Heading=Make(15,true);
    }

    public void Dispose()
    {
        Body.Dispose();
        Small.Dispose();
        Emphasis.Dispose();
        Heading.Dispose();
    }
}

internal static class PanelSurface
{
    // Keep the outer size fixed when the active button's line gets thicker.
    internal static void Draw(Graphics g,Control control,PanelPalette colors,bool hot,bool primary=false,bool pressed=false)=>
        Paint(g,control.ClientSize,control.DeviceDpi,colors,hot,primary,pressed);

    internal static void Paint(Graphics g,Size size,int dpi,PanelPalette colors,bool hot,bool primary,bool pressed)
    {
        g.Clear(colors.Window);
        float scale=dpi/96f;
        // Snap the stroke to device pixels so fractional scaling does not blur the straight edges.
        float stroke=MathF.Round((primary && hot?2:1)*scale,MidpointRounding.AwayFromZero);
        float diameter=12*scale-stroke;
        float x=stroke/2,y=stroke/2,w=size.Width-stroke,h=size.Height-stroke;
        if(w<diameter || h<diameter)return;
        using var shape=new GraphicsPath();
        shape.AddArc(x,y,diameter,diameter,180,90);
        shape.AddArc(x+w-diameter,y,diameter,diameter,270,90);
        shape.AddArc(x+w-diameter,y+h-diameter,diameter,diameter,0,90);
        shape.AddArc(x,y+h-diameter,diameter,diameter,90,90);
        shape.CloseFigure();
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using var fill=new SolidBrush(primary?colors.Primary:pressed?colors.Line:colors.Control);
        using var edge=new Pen(hot?colors.Muted:primary?colors.Primary:colors.Line,stroke);
        g.FillPath(fill,shape);
        g.DrawPath(edge,shape);
        g.Restore(state);
    }
}

// Retain Button input, accessibility, dialog keys and drag events.
internal sealed class PanelAction : Button
{
    private PanelPalette colors=PanelPalette.Light;
    private bool primary,over,pressed;
    internal PanelAction()
    {
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        UseMnemonic=false;
        Cursor=Cursors.Hand;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    internal void Apply(PanelPalette palette,bool important,PanelFonts fonts)
    {
        colors=palette;
        primary=important;
        Font=primary?fonts.Emphasis:fonts.Body;
        BackColor=primary?colors.Primary:colors.Control;
        ForeColor=primary?colors.Window:colors.Ink;
        Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){pressed=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseCaptureChanged(EventArgs e){pressed=false;Invalidate();base.OnMouseCaptureChanged(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        bool focus=Focused && ShowFocusCues;
        bool down=pressed && over;
        PanelSurface.Draw(e.Graphics,this,colors,Enabled && (over || focus),Enabled && primary,down);
        var rect=ClientRectangle;
        rect.Inflate(-LogicalToDeviceUnits(6),0);
        if(down)rect.Offset(0,LogicalToDeviceUnits(1));
        TextRenderer.DrawText(e.Graphics,Text,Font,rect,Enabled?ForeColor:colors.Disabled,
            TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
            TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
    }
}
