using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Codex_Buddy;

internal abstract partial class GuideFrame
{
    private void CheckPanelDesign(Bitmap frame,string language)
    {
        bool controller=this is AiController,dark=appearance.Mode==PanelTheme.Dark;
        string context=$"{GetType().Name} {language} {appearance.Mode} {DeviceDpi} dpi";
        void Check(bool ok,string reason)=>Require(ok,$"{context}: {reason}");
        void Palette(Color value,int rgb,string role)=>Check((value.ToArgb()&0xffffff)==rgb,
            $"{role} expected #{rgb:X6}, got {value}");
        Palette(Colors.Window,dark?0x18191b:0xf5f5f6,"window");
        Palette(Colors.Control,dark?0x292b2f:0xffffff,"surface");
        Palette(Colors.Line,dark?0x393b40:0xd0d0d4,"line");
        Palette(Colors.Primary,dark?0xffffff:0x090909,"active");
        Palette(Colors.Hover,dark?0x404248:0xe6e6e8,"hover");
        Palette(Colors.Pressed,dark?0x505259:0xdadae0,"pressed");
        Palette(Colors.Ink,dark?0xeeeeee:0x242428,"ink");
        Palette(Colors.Muted,dark?0xa0a0a5:0x606068,"muted");

        using var system=SystemFonts.MessageBoxFont;
        string body=(system??Control.DefaultFont).Name;
        using var probe=new Font(body+" Semibold",9f);
        bool semibold=probe.Name.Equals(body+" Semibold",StringComparison.OrdinalIgnoreCase);
        bool Matches(Font font,int pixels,bool strong)=>
            font.Name==(strong && semibold?probe.Name:body) &&
            font.Style==(strong && !semibold?FontStyle.Bold:FontStyle.Regular) &&
            font.Unit==GraphicsUnit.Point && Math.Abs(font.SizeInPoints-pixels*.75f)<.02f;
        using(var larger=new Font(body,10f))
        using(var bold=new Font(body,9f,FontStyle.Bold))
            Check(!Matches(larger,12,false) && !Matches(bold,12,false),"ordinary button accepted 10pt or bold");
        void TypeFace(Control item,int pixels,bool strong=false)
        {
            var font=item.Font;
            string family=strong && semibold?probe.Name:body;
            var style=strong && !semibold?FontStyle.Bold:FontStyle.Regular;
            Check(item.Visible && !string.IsNullOrWhiteSpace(item.Text),$"missing {item.GetType().Name} at {item.Bounds}");
            Check(Matches(font,pixels,strong),
                $"{item.Text}: expected {family} {style} {pixels}px, got {font.Name} {font.Style} {font.Size}{font.Unit}");
        }

        // Check each label's role rather than trusting whichever font was assigned.
        var labels=content.Controls.OfType<Label>().ToArray();
        Check(labels.Length==(controller?10:7),$"body labels: {labels.Length}");
        for(int i=0;i<labels.Length;i++)
        {
            bool heading=controller?i is 0 or 8:i is 0 or 2 or 3;
            bool muted=controller?i is 1 or 3 or 5 or 7 or 9:i==1;
            bool emphasis=controller?i is 2 or 4 or 6:i==6;
            TypeFace(labels[i],heading?15:muted?11:12,heading || emphasis);
            if(labels[i].AccessibleRole!=AccessibleRole.StatusBar)
                Check(labels[i].ForeColor.ToArgb()==(muted?Colors.Muted:Colors.Ink).ToArgb(),
                    $"unexpected label ink on {labels[i].Text}");
        }

        Rectangle Position(Control item)=>RectangleToClient(item.RectangleToScreen(item.ClientRectangle));
        var visible=Position(viewport);
        void Inspect(Control item,bool primary=false,bool negative=false)
        {
            TypeFace(item,12,primary);
            if(item is not BrowserChoice)
                Check(item.Height==Px(30),$"{item.Text}: expected 30px height, got {item.Bounds}");
            var face=primary?Colors.Primary:Colors.Control;
            var edge=primary?Colors.Primary:Colors.Line;
            if(item is Button)
                Check(item.BackColor.ToArgb()==face.ToArgb() && item.ForeColor.ToArgb()==
                    (primary?Colors.Window:Colors.Ink).ToArgb(),$"{item.Text}: incorrect action fill or text color");
            var box=Position(item);
            var scroll=viewport.AutoScrollPosition;
            bool clipped=!visible.Contains(box);
            if(clipped)viewport.ScrollControlIntoView(item);
            try
            {
                // A short display at high DPI may need a second complete HWND capture.
                using var extra=clipped?CaptureGuide():null;
                box=Position(item);
                Check(visible.Contains(box) && box.Width>=Px(32) && box.Height>=Px(20),
                    $"{item.Text}: clipped or missing control {box} in {visible}");
                string? Error(Bitmap sample)=>SurfaceError(sample,box,Colors.Window,face,edge,DeviceDpi);
                var image=extra??frame;
                var error=Error(image);
                Check(error==null,$"{item.Text} {box}: {error}");
                if(!negative)return;
                // Damage a copy only. A square corner, erased line or missing
                // control must each fail the same probe used on the actual HWND.
                using var changed=(Bitmap)image.Clone();
                changed.SetPixel(box.Left,box.Top,edge);
                Check(Error(changed)!=null,"square corner escaped detection");
                changed.SetPixel(box.Left,box.Top,Colors.Window);
                changed.SetPixel(box.Left+box.Width/2,box.Top,face);
                Check(Error(changed)!=null,"missing top edge escaped detection");
                using(var g=Graphics.FromImage(changed))
                using(var brush=new SolidBrush(Colors.Window))g.FillRectangle(brush,box);
                Check(Error(changed)!=null,"missing action escaped detection");
            }
            finally {if(clipped)viewport.AutoScrollPosition=new Point(-scroll.X,-scroll.Y);}
        }

        // The guide highlights its folder action. The controller fixture last chose Gemini.
        var actions=content.Controls.OfType<Button>().ToArray();
        for(int i=0;i<actions.Length;i++)Inspect(actions[i],i==(controller?1:2),i==0);
        if(!controller)return;
        var fields=content.Controls.OfType<BrowserChoice>().ToArray();
        var rows=content.Controls.OfType<PreferenceRow>().ToArray();
        Check(fields.Length==3 && rows.Length==2,$"expected 3 browser and 2 preference selectors, found {fields.Length}, {rows.Length}");
        foreach(var field in fields)Inspect(field);
        foreach(var row in rows)
        {
            var field=row.Choice;
            var label=row.Controls.OfType<Label>().Single();
            TypeFace(label,12);
            Check(field.Items.Count==3 && field.SelectedIndex>=0 && field.AccessibleName==label.Text &&
                field.DropDownStyle==ComboBoxStyle.DropDownList && !field.Bounds.IntersectsWith(label.Bounds) &&
                row.Height==Px(30)+(row.Width<Px(344)?Px(26):0),$"{row.AccessibleName}: selector row {row.Bounds}");
            Inspect(field);
        }
    }

    private static void CheckPanelScaling()
    {
        foreach(int dpi in new[]{96,120,144,192})
        foreach(var colors in new[]{PanelPalette.Light,PanelPalette.Dark})
        {
            using var sample=new Bitmap(ScalePx(120,dpi),ScalePx(30,dpi));
            using var g=Graphics.FromImage(sample);
            foreach(bool hot in new[]{false,true})
            foreach(bool pressed in new[]{false,true})
            foreach(bool primary in new[]{false,true})
            {
                PanelSurface.Paint(g,sample.Size,dpi,colors,hot,primary,pressed);
                Color face=primary
                    ? pressed?colors.Muted:hot?colors.Ink:colors.Primary
                    : pressed?colors.Pressed:hot?colors.Hover:colors.Control;
                var error=SurfaceError(sample,new Rectangle(Point.Empty,sample.Size),colors.Window,
                    face,primary?face:colors.Line,dpi,false);
                Require(error==null,$"button at {dpi} dpi, primary={primary}, hover={hot}, pressed={pressed}: {error}");
                Require(sample.GetPixel(sample.Width/2,sample.Height/2).ToArgb()==face.ToArgb(),
                    $"incorrect interaction fill at {dpi} dpi");
            }
        }
        Console.WriteLine("PASS control geometry, hover and press at 96, 120, 144 and 192 simulated dpi");
    }

    private static string? SurfaceError(Bitmap image,Rectangle box,Color window,Color face,Color edge,int dpi,bool text=true)
    {
        int Px(int n)=>ScalePx(n,dpi);
        static int Delta(Color a,Color b)=>Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
        double scale=dpi/96d,radius=6*scale;
        // Where a 6px quarter-circle crosses the first row of pixel centers.
        // Allow antialiasing at the crossing, but require bare window corners.
        double crossing=radius-Math.Sqrt(radius-.25);
        foreach(int dx in new[]{1,-1})
        foreach(int dy in new[]{1,-1})
        {
            int x=dx==1?box.Left:box.Right-1,y=dy==1?box.Top:box.Bottom-1;
            if(Delta(image.GetPixel(x,y),window)>2)return $"square corner at {x},{y}";
            int i=0;
            while(i<Px(8) && Delta(image.GetPixel(x+dx*i,y),window)<Delta(edge,window)*.25)i++;
            if(Math.Abs(i+.5-crossing)>1.1)return $"expected 6px corner at {x},{y}, edge starts at {i}";
        }
        foreach(int side in new[]{0,1,2,3})
        {
            Color Pixel(int inset)=>side switch {
                0=>image.GetPixel(box.Left+box.Width/2,box.Top+inset),
                1=>image.GetPixel(box.Left+box.Width/2,box.Bottom-1-inset),
                2=>image.GetPixel(box.Left+inset,box.Top+box.Height/2),
                _=>image.GetPixel(box.Right-1-inset,box.Top+box.Height/2)
            };
            if(Delta(Pixel(0),edge)>6 || Delta(Pixel((int)Math.Ceiling(scale)),face)>4)
                return $"side {side}: expected 1px {edge} over {face}, got {Pixel(0)} / {Pixel((int)Math.Ceiling(scale))}";
        }
        if(!text)return null;
        for(int y=box.Top+Px(5);y<box.Bottom-Px(5);y++)
        for(int x=box.Left+Px(6);x<box.Right-Px(18);x++)
            if(Delta(image.GetPixel(x,y),face)>80)return null;
        return "missing text";
    }
}
