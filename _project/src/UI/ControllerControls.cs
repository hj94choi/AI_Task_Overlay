using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Codex_Buddy;

// Use the native list, keyboard navigation and accessibility. Paint the closed
// field too: the default Win32 arrow and frame otherwise keep the OS light fill.
internal sealed class BrowserChoice : ComboBox
{
    internal PanelPalette Colors=PanelPalette.Light;
    private bool over;
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    internal BrowserChoice()
    {
        DrawMode=DrawMode.OwnerDrawFixed;
        DropDownStyle=ComboBoxStyle.DropDownList;
        FlatStyle=FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
        Cursor=Cursors.Hand;
        IntegralHeight=true;
    }
    internal void Apply(PanelPalette colors)
    {
        Colors=colors;
        BackColor=colors.Control;
        ForeColor=colors.Ink;
        ItemHeight=Math.Max(Font.Height+4,LogicalToDeviceUnits(24));
        Invalidate();
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if(e.Index<0 || e.Index>=Items.Count)return;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        using var brush=new SolidBrush(selected?Colors.Line:Colors.Control);
        e.Graphics.FillRectangle(brush,e.Bounds);
        TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,e.Bounds,selected?Colors.Primary:Colors.Ink,
            TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        var rect=ClientRectangle;
        PanelSurface.Draw(g,this,Colors,DroppedDown || (Focused && ShowFocusCues) || over);
        int px(int n)=>LogicalToDeviceUnits(n);
        int x=rect.Width-px(11),y=rect.Height/2;
        TextRenderer.DrawText(g,Text,Font,new Rectangle(px(7),0,Math.Max(1,x-px(14)),rect.Height),
            ForeColor,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
            TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var pen=new Pen(Colors.Muted,1.3f*DeviceDpi/96f){LineJoin=LineJoin.Round};
        g.DrawLines(pen,new Point[]{new(x-px(4),y-px(2)),new(x,y+px(2)),new(x+px(4),y-px(2))});
        if(Focused && ShowFocusCues)g.DrawLine(pen,px(5),rect.Height-3,x-px(7),rect.Height-3);
    }
}

internal sealed class SiteCheck : CheckBox
{
    internal PanelPalette Colors=PanelPalette.Light;
    internal SiteCheck()
    {
        Cursor=Cursors.Hand;
        FlatStyle=FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(Colors.Window);
        int px(int n)=>LogicalToDeviceUnits(n);
        int top=(Height-px(15))/2;
        using var fill=new SolidBrush(Checked?Colors.Primary:Colors.Control);
        g.FillRectangle(fill,0,top,px(15),px(15));
        using var border=new Pen(Checked?Colors.Primary:Colors.Muted);
        g.DrawRectangle(border,0,top,px(15)-1,px(15)-1);
        if(Checked)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using var pen=new Pen(Colors.Window,1.5f*DeviceDpi/96f){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawLines(pen,new Point[]{new(px(3),top+px(7)),new(px(6),top+px(10)),new(px(12),top+px(4))});
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(px(21),0,Width-px(21),Height),Colors.Ink,
            TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
        if(Focused && ShowFocusCues)
        {
            using var pen=new Pen(Colors.Primary);
            g.DrawLine(pen,px(21),Height-px(5),px(21)+TextRenderer.MeasureText(Text,Font).Width,Height-px(5));
        }
    }
}
