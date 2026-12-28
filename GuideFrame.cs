using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

internal abstract partial class GuideFrame : Form
{
    private enum Glyph { Minimize, Maximize, Restore, Close }
    private const int NcCalcSize=0x83, NcHitTest=0x84, NcMouseMove=0xa0, NcDown=0xa1, NcDouble=0xa3,
        NcLeave=0x2a2, GetMinMaxInfo=0x24, HtCaption=2, HtMaxButton=9;
    private const int Header=41, MarginX=22;
    private readonly CaptionButton minimize=new(), maximize=new(), dismiss=new();
    private readonly ToolTip tips=new();
    private readonly Panel viewport=new(){AutoScroll=true,TabIndex=0};
    protected readonly Panel content=new();
    private Font bold;
    private readonly Func<string> title;
    protected readonly PanelAppearance appearance;
    protected PanelPalette Colors {get; private set;}
    private string displayedLanguage;
    private PanelTheme displayedMode;
    private event Action? presentation;
    private readonly bool pin;
    private readonly int bodyHeight;
    protected Color Ink=>Colors.Ink;
    protected Color Accent=>Colors.Primary;
    protected Color Paper=>Colors.Control;
    private Rectangle[] original=Array.Empty<Rectangle>();
    private bool testing, pressingMax, wasMaximized;
    private int Px(int value)=>ScalePx(value,DeviceDpi);
    private static int ScalePx(int value,int dpi)=>(int)Math.Round(value*dpi/96d);
    protected override bool ShowWithoutActivation=>testing;

    // Retain native move, resize, system menu and snap commands. The entire
    // surface, including the caption, belongs to the client area.
    protected override CreateParams CreateParams
    {
        get
        {
            var cp=base.CreateParams;
            // WS_CAPTION also reserves an invisible resize frame when zoomed,
            // offsetting the custom controls past the monitor's work area.
            const int thickFrame=0x40000, sysMenu=0x80000, minBox=0x20000, maxBox=0x10000;
            cp.Style|=thickFrame|sysMenu|minBox|maxBox;
            return cp;
        }
    }

    private static Font InterfaceFont()=>new(T("Malgun Gothic","Segoe UI","Yu Gothic UI"),10f);
    protected GuideFrame(Func<string> title,bool test,int height,bool pin,PanelAppearance? preview)
    {
        testing=test;
        bodyHeight=height;
        this.pin=pin;
        this.title=title;
        appearance=preview??(test?new PanelAppearance(null,()=>false):new PanelAppearance(ProfileTransfer.Root));
        Colors=appearance.Palette;
        displayedMode=appearance.Mode;
        displayedLanguage=Code;
        Text="Codex Buddy   ·   "+title();
        ShowIcon=false;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        Font=InterfaceFont();
        BackColor=Colors.Window;
        ForeColor=Ink;
        bold=new Font(Font,FontStyle.Bold);
        TopMost=pin && !test;
        KeyPreview=true;
        KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape)Close();};
        DoubleBuffered=true;
        ResizeRedraw=true;
        viewport.Controls.Add(content);
        Controls.Add(viewport);
        void Add(CaptionButton button,int tab,Glyph glyph,string label,Action action)
        {
            button.TabIndex=tab;
            button.Click+=(_,_)=>action();
            button.Describe(glyph,label,tips);
            Controls.Add(button);
        }
        Add(minimize,1,Glyph.Minimize,T("최소화","Minimize","最小化"),()=>WindowState=FormWindowState.Minimized);
        Add(maximize,2,Glyph.Maximize,T("최대화","Maximize","最大化"),ToggleMaximize);
        Add(dismiss,3,Glyph.Close,T("닫기","Close","閉じる"),Close);
        Disposed+=(_,_)=>{tips.Dispose();bold.Dispose();Font.Dispose();};
    }

    protected Label Line(Func<string> text,int y,int height,bool strong=false,bool muted=false)
    {
        var label=new Label {Text=text(),UseMnemonic=false,Font=strong?bold:Font,
            Bounds=new Rectangle(22,y,400,height),TextAlign=ContentAlignment.MiddleLeft};
        presentation+=()=>{
            label.Text=text();
            label.Font=strong?bold:Font;
            label.ForeColor=muted?Colors.Muted:Ink;
        };
        content.Controls.Add(label);
        return label;
    }
    protected void StyleButton(Button button,bool primary)
    {
        button.BackColor=primary?Accent:Paper;
        button.ForeColor=primary?Color.White:Ink;
        button.FlatAppearance.MouseOverBackColor=primary?Colors.PrimaryHover:Colors.Hover;
        button.FlatAppearance.MouseDownBackColor=button.FlatAppearance.MouseOverBackColor;
    }

    protected Button ActionButton(Func<string> text,int x,int y,int width,int height,Action action,bool primary=false)
    {
        var button=new Button {Text=text(),Font=bold,UseMnemonic=false,
            Bounds=new Rectangle(x,y,width,height),FlatStyle=FlatStyle.Flat,
            BackColor=primary?Accent:Paper,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand};
        button.FlatAppearance.BorderSize=0;
        presentation+=()=>{button.Text=text();button.Font=bold;StyleButton(button,primary);};
        button.Click+=(_,_)=>action();
        content.Controls.Add(button);
        return button;
    }

    protected void BringBack()
    {
        if(WindowState==FormWindowState.Minimized)
            WindowState=wasMaximized?FormWindowState.Maximized:FormWindowState.Normal;
        Activate();
    }

    protected void FinishLayout()
    {
        original=content.Controls.Cast<Control>().Select(c=>c.Bounds).ToArray();
        RefreshPresentation(true);
        void Fit()
        {
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            Size=new Size(Math.Min(Px(444),area.Width),Math.Min(Px(bodyHeight+Header),area.Height));
            Location=new Point(Math.Max(area.Left,area.Right-Width-Px(20)),area.Top+(area.Height-Height)/2);
        }
        Fit();
        Load+=(_,_)=>{Fit();ArrangeFrame();};
        if(!testing)Shown+=(_,_)=>WatchPreferences();
        Resize+=(_,_)=>ArrangeFrame();
        DpiChanged+=(_,_)=>BeginInvoke(ArrangeFrame);
    }

    private void WatchPreferences()
    {
        Activated+=(_,_)=>ReloadPreferences();
        try
        {
            var watcher=new FileSystemWatcher(appearance.Root!,"*.txt"){
                NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite,SynchronizingObject=this};
            Disposed+=(_,_)=>watcher.Dispose();
            void Changed(object sender,FileSystemEventArgs e)
            {
                if(e.Name is PanelAppearance.FileName or "language.txt")ReloadPreferences();
            }
            watcher.Created+=Changed;
            watcher.Changed+=Changed;
            watcher.Renamed+=Changed;
            watcher.Deleted+=Changed;
            watcher.EnableRaisingEvents=true;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException)
        { /* Activation also reloads preferences when watching is unavailable. */ }
        ReloadPreferences();
    }

    internal void ReloadPreferences()
    {
        if(IsDisposed || Disposing || appearance.Root==null)return;
        appearance.Reload();
        UiLanguage.RefreshFromDisk(appearance.Root);
        RefreshPresentation();
    }

    protected abstract void FormatContent();
    protected void RefreshPresentation(bool force=false)
    {
        var palette=appearance.Palette;
        if(!force && displayedLanguage==Code && displayedMode==appearance.Mode && Colors==palette)return;
        SuspendLayout();
        content.SuspendLayout();
        Font? old=null,oldBold=null;
        if(displayedLanguage!=Code)
        {
            old=Font;
            oldBold=bold;
            Font=InterfaceFont();
            bold=new Font(Font,FontStyle.Bold);
        }
        displayedLanguage=Code;
        displayedMode=appearance.Mode;
        Colors=palette;
        BackColor=Colors.Window;
        ForeColor=Ink;
        Text="Codex Buddy   ·   "+title();
        minimize.Describe(Glyph.Minimize,T("최소화","Minimize","最小化"),tips);
        dismiss.Describe(Glyph.Close,T("닫기","Close","閉じる"),tips);
        presentation?.Invoke();
        FormatContent();
        content.ResumeLayout();
        ResumeLayout();
        if(IsHandleCreated)ArrangeFrame();
        Invalidate(true);
        oldBold?.Dispose();
        old?.Dispose();
    }

    private static Rectangle Target(int width,int index,int dpi)
    {
        int side=ScalePx(28,dpi);
        return new Rectangle(width-ScalePx(13+30*index,dpi)-side,ScalePx(7,dpi),side,side);
    }

    private void ArrangeFrame()
    {
        if(WindowState==FormWindowState.Minimized || IsDisposed)return;
        bool zoom=WindowState==FormWindowState.Maximized;
        wasMaximized=zoom;
        if(pin && !testing && TopMost==zoom)TopMost=!zoom;
        maximize.Describe(zoom?Glyph.Restore:Glyph.Maximize,
            zoom?T("이전 크기로 복원","Restore","元のサイズに戻す"):T("최대화","Maximize","最大化"),tips);
        dismiss.Bounds=Target(ClientSize.Width,0,DeviceDpi);
        maximize.Bounds=Target(ClientSize.Width,1,DeviceDpi);
        minimize.Bounds=Target(ClientSize.Width,2,DeviceDpi);
        int edge=zoom?0:Px(5),top=Px(Header);
        viewport.Bounds=new Rectangle(edge,top,Math.Max(1,ClientSize.Width-2*edge),Math.Max(1,ClientSize.Height-top-edge));
        LayoutContent(edge);
    }

    private void LayoutContent(int edge)
    {
        // Keep the header stationary. At snap widths stack paired actions,
        // allowing the instructions to scroll vertically without shrinking text.
        var scroll=viewport.AutoScrollPosition;
        viewport.SuspendLayout();
        content.SuspendLayout();
        int width=viewport.Width, height=Px(bodyHeight)-edge;
        bool narrow=width<Px(444)-2*edge;
        if(narrow || height>viewport.Height)width-=SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi);
        int usable=width;
        int x=Px(MarginX)-edge, available=width-2*x;
        int y=Px(10);
        for(int i=0;i<original.Length;i++)
        {
            var item=content.Controls[i];
            var rect=original[i];
            if(!narrow && available>=Px(400))
            {
                item.Bounds=new Rectangle(Px(rect.X)-edge,Px(rect.Y),Px(rect.Width),Px(rect.Height));
                continue;
            }
            int h=Px(rect.Height);
            if(item is PreferenceRow && available<Px(344))h+=Px(26);
            if(item is Label)
            {
                var measured=TextRenderer.MeasureText(item.Text,item.Font,new Size(Math.Max(1,available-item.Padding.Horizontal),int.MaxValue),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
                h=Math.Max(h,measured.Height+Px(10));
            }
            item.Bounds=new Rectangle(x,y,Math.Max(1,available),h);
            y+=h+Px(5);
        }
        if(y>Px(10))height=y+Px(10);
        else width=Px(444)-2*edge;
        content.Bounds=new Rectangle(Math.Max(0,(usable-width)/2)+scroll.X,
            Math.Max(0,(viewport.Height-height)/2)+scroll.Y,width,height);
        content.ResumeLayout();
        viewport.ResumeLayout();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var title=new Rectangle(Px(MarginX),0,Math.Max(0,minimize.Left-Px(MarginX+8)),Px(42));
        TextRenderer.DrawText(e.Graphics,Text,Font,title,Ink,
            TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    }

    private void ToggleMaximize()=>WindowState=WindowState==FormWindowState.Maximized
        ?FormWindowState.Normal:FormWindowState.Maximized;

    private int Hit(Point p)
    {
        if(WindowState!=FormWindowState.Maximized)
        {
            int edge=Px(5);
            bool left=p.X<edge,right=p.X>=ClientSize.Width-edge;
            if(p.Y<edge)return left?13:right?14:12; // HTTOPLEFT, HTTOPRIGHT, HTTOP
            if(p.Y>=ClientSize.Height-edge)return left?16:right?17:15;
            if(left || right)return left?10:11;
        }
        if(maximize.Bounds.Contains(p))return HtMaxButton;
        if(minimize.Bounds.Contains(p) || dismiss.Bounds.Contains(p))return 1;
        return p.Y<Px(Header)?HtCaption:1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Limits { public Point Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseTrack { public int Size,Flags; public IntPtr Window; public int Time; }
    [DllImport("user32.dll")] private static extern bool TrackMouseEvent(ref MouseTrack track);

    protected override void WndProc(ref Message m)
    {
        switch(m.Msg)
        {
            case 0x1a or 0x31a: // WM_SETTINGCHANGE / WM_THEMECHANGED
                base.WndProc(ref m);
                if(original.Length>0 && !Disposing && appearance.Mode==PanelTheme.System)RefreshPresentation();
                return;
            case NcCalcSize:
                m.Result=0;
                return;
            case GetMinMaxInfo:
                base.WndProc(ref m);
                var screen=Screen.FromHandle(m.HWnd);
                var work=screen.WorkingArea;
                var limits=Marshal.PtrToStructure<Limits>(m.LParam);
                limits.MaxPosition=new Point(work.Left-screen.Bounds.Left,work.Top-screen.Bounds.Top);
                limits.MaxSize=new Point(work.Width,work.Height);
                limits.MinTrack=new Point(Math.Min(work.Width,Px(300)),Math.Min(work.Height,Px(200)));
                Marshal.StructureToPtr(limits,m.LParam,false);
                return;
            case NcHitTest:
                m.Result=Hit(PointToClient(new Point(unchecked((int)m.LParam))));
                return;
            case NcDouble when m.WParam==HtCaption:
                ToggleMaximize();
                return;
            case NcMouseMove:
                if(m.WParam==HtMaxButton && !maximize.Hot)
                {
                    var track=new MouseTrack {Size=Marshal.SizeOf<MouseTrack>(),Flags=0x12,Window=Handle};
                    TrackMouseEvent(ref track); // TME_NONCLIENT | TME_LEAVE
                }
                maximize.Hot=m.WParam==HtMaxButton;
                break; // Windows handles the snap flyout on HTMAXBUTTON.
            case NcLeave:
                maximize.Hot=false;
                break;
            case NcDown or NcDouble when m.WParam==HtMaxButton:
                pressingMax=true;
                Capture=true;
                return;
            case 0x200: // WM_MOUSEMOVE, including an active caption press
                maximize.Hot=pressingMax && maximize.Bounds.Contains(new Point(unchecked((int)m.LParam)));
                break;
            case 0x202 when pressingMax: // WM_LBUTTONUP
                bool inside=maximize.Bounds.Contains(new Point(unchecked((int)m.LParam)));
                Capture=false;
                if(inside)maximize.PerformClick();
                return;
            case 0x215: // WM_CAPTURECHANGED
                pressingMax=false;
                maximize.Hot=false;
                break;
        }
        base.WndProc(ref m);
    }

    private sealed class CaptionButton : Button
    {
        private Glyph glyph;
        private bool hot;
        [System.ComponentModel.DefaultValue(false)]
        internal bool Hot { get=>hot; set {if(hot!=value){hot=value;Invalidate();}} }
        internal CaptionButton()
        {
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            Cursor=Cursors.Hand;
            AccessibleRole=AccessibleRole.PushButton;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        internal void Describe(Glyph kind,string label,ToolTip tips)
        {
            if(AccessibleName==label && glyph==kind)return;
            glyph=kind;
            AccessibleName=label;
            tips.SetToolTip(this,label);
            Invalidate();
        }
        protected override void WndProc(ref Message m)
        {
            // Let the parent expose a real HTMAXBUTTON to Windows while this
            // child remains reachable by Tab, keyboard and accessibility APIs.
            if(m.Msg==NcHitTest && glyph is Glyph.Maximize or Glyph.Restore){m.Result=-1;return;}
            base.WndProc(ref m);
        }
        protected override void OnMouseEnter(EventArgs e){Hot=true;base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){Hot=false;base.OnMouseLeave(e);}
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if(keyData!=Keys.Enter)return base.ProcessDialogKey(keyData);
            PerformClick();
            return true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            PaintIcon(e.Graphics,Size,DeviceDpi,glyph,Hot || (Focused && ShowFocusCues),BackColor.GetBrightness()<.5f);
        }
        internal static void PaintIcon(Graphics g,Size size,int dpi,Glyph glyph,bool active,bool dark=false)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.TranslateTransform(size.Width/2f,size.Height/2f);
            g.ScaleTransform(dpi/96f,dpi/96f);
            var color=dark?(active?Color.White:Color.FromArgb(160,160,165)):
                (active?Color.FromArgb(9,9,9):Color.FromArgb(96,96,104));
            using var line=new Pen(color,1.25f){
                StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            const float r=9f/2-1;
            switch(glyph)
            {
                case Glyph.Minimize:g.DrawLine(line,-r,0,r,0);break;
                case Glyph.Maximize:g.DrawRectangle(line,-r,-r,2*r,2*r);break;
                case Glyph.Restore:
                    g.DrawRectangle(line,-r,2-r,2*r-2,2*r-2);
                    g.DrawLines(line,new PointF[]{new(2-r,2-r),new(2-r,-r),new(r,-r),new(r,r-2),new(r-2,r-2)});
                    break;
                case Glyph.Close:
                    g.DrawLine(line,-r,-r,r,r);
                    g.DrawLine(line,r,-r,-r,r);
                    break;
            }
        }
    }
}
