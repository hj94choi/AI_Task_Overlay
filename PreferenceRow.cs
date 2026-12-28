using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Codex_Buddy;

// Native radio groups retain Tab, arrow keys and screen reader semantics.
// A check mark also identifies the selection without relying on color.
internal sealed class PreferenceRow : Panel
{
    private readonly Label title=new(){TextAlign=ContentAlignment.MiddleLeft};
    private readonly Option[] options={new(),new(),new()};
    private bool updating;
    internal int Selected=>Array.FindIndex(options,item=>item.Checked);
    internal RadioButton OptionAt(int index)=>options[index];
    internal event Action<int>? SelectedOption;

    internal PreferenceRow(int y)
    {
        AccessibleRole=AccessibleRole.Grouping;
        Controls.Add(title);
        for(int i=0;i<options.Length;i++)
        {
            var option=options[i];
            option.TabIndex=i;
            option.CheckedChanged+=(_,_)=>{
                if(option.Checked && !updating)SelectedOption?.Invoke(option.TabIndex);
            };
            Controls.Add(option);
        }
        Bounds=new Rectangle(22,y,400,30);
    }

    internal void Display(string name,string[] labels,int selected,PanelPalette colors)
    {
        updating=true;
        try
        {
            title.Text=AccessibleName=name;
            title.ForeColor=colors.Muted;
            for(int i=0;i<options.Length;i++)
            {
                var item=options[i];
                item.Text=labels[i];
                item.Colors=colors;
                item.Checked=selected==i;
                item.Invalidate();
            }
        }
        finally {updating=false;}
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if(options==null || Width==0)return;
        int px(int n)=>(int)Math.Round(n*DeviceDpi/96d);
        bool wrap=Width<px(344);
        int left=wrap?0:px(87),top=wrap?px(26):0,gap=px(4);
        title.Bounds=new Rectangle(0,0,wrap?Width:left,wrap?top:Height);
        for(int i=0;i<3;i++)
        {
            int start=left+(Width-left+gap)*i/3;
            int end=left+(Width-left+gap)*(i+1)/3;
            options[i].Bounds=new Rectangle(start,top,Math.Max(1,end-gap-start),Math.Max(1,Height-top));
        }
    }

    private sealed class Option : RadioButton
    {
        internal PanelPalette Colors=PanelPalette.Light;
        private bool over;
        internal Option()
        {
            AutoSize=false;
            Cursor=Cursors.Hand;
            UseMnemonic=false;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            PanelSurface.Draw(g,this,Colors,over || (Focused && ShowFocusCues));
            var color=Checked?Colors.Primary:Colors.Ink;
            int px(int n)=>(int)Math.Round(n*DeviceDpi/96d);
            var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            int textWidth=TextRenderer.MeasureText(g,Text,Font,Size.Empty,flags).Width;
            int left=Math.Max(0,(Width-textWidth-(Checked?px(16):0))/2);
            if(Checked)
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using var pen=new Pen(color,1.6f*DeviceDpi/96f){StartCap=LineCap.Round,EndCap=LineCap.Round};
                int mid=Height/2;
                g.DrawLines(pen,new Point[]{new(left,mid),new(left+px(3),mid+px(3)),new(left+px(9),mid-px(4))});
                left+=px(16);
            }
            TextRenderer.DrawText(g,Text,Font,new Rectangle(left,0,Width-left,Height),color,
                flags|TextFormatFlags.VerticalCenter);
            if(Focused && ShowFocusCues)
            {
                using var pen=new Pen(color);
                g.DrawLine(pen,left,Height-px(6),left+textWidth,Height-px(6));
            }
        }
    }
}
