using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Codex_Buddy;

internal abstract partial class GuideFrame
{
    internal void InvokeSettingChange()=>SendMessageW(Handle,0x1a,0,0);
    internal static void SendSpaceForTest(Control control)
    {
        SendMessageW(control.Handle,0x100,(int)Keys.Space,0);
        SendMessageW(control.Handle,0x101,(int)Keys.Space,0);
    }
    internal void WatchTestPreferences()
    {
        Require(testing && appearance.Root!=null,"isolated preference watcher");
        WatchPreferences();
    }
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr window,int message,IntPtr w,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    private static extern IntPtr CreateDesktopW(string name,IntPtr device,IntPtr mode,int flags,int access,IntPtr security);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);

    private static void Require(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("Guide frame: "+message);
    }

    // Capture only the fixture HWND. Child-only renders would conceal an OS
    // frame, a missing header or a displaced button. Never copy desktop pixels.
    private Bitmap CaptureGuide()
    {
        Require(testing && !TopMost,"expected isolated test form");
        Refresh();
        var bitmap=new Bitmap(Width,Height,PixelFormat.Format24bppRgb);
        using var g=Graphics.FromImage(bitmap);
        var dc=g.GetHdc();
        // Request synchronous WM_PRINT of the full non-client and client
        // surface. A composited frame can still show the previous state.
        try { Require(PrintWindow(Handle,dc,0),"PrintWindow failed"); }
        finally { g.ReleaseHdc(dc); }
        return bitmap;
    }

    private bool HasGlyph(Bitmap image,CaptionButton button,Glyph shape)=>
        image.Size==Size && HasGlyph(image,button.Bounds,shape,DeviceDpi);

    private static bool HasGlyph(Bitmap image,Rectangle b,Glyph shape,int dpi)
    {
        int Px(int units)=>ScalePx(units,dpi);
        if(!new Rectangle(Point.Empty,image.Size).Contains(b))return false;
        bool dark=image.GetPixel(b.Left,b.Top).R<128;
        var ink=Rectangle.Empty;
        int cx=b.Left+b.Width/2,cy=b.Top+b.Height/2;
        for(int y=b.Top;y<b.Bottom;y++)
        for(int x=b.Left;x<b.Right;x++)
        {
            var color=image.GetPixel(x,y);
            if(dark ? color.R<28 && color.G<30 && color.B<35 :
                color.R>=246 && color.G>=246 && color.B>=246)continue;
            if(Math.Abs(color.R-color.G)>12 || Math.Abs(color.G-color.B)>12)return false;
            var pixel=new Rectangle(x,y,1,1);
            ink=ink.IsEmpty?pixel:Rectangle.Union(ink,pixel);
        }
        if(ink.Width<Px(7) || ink.Width>Px(11) || ink.Height>Px(11) ||
            Math.Abs(ink.Left+ink.Right-2*cx)>2 || Math.Abs(ink.Top+ink.Bottom-2*cy)>2)return false;
        bool Dark(int dx,int dy)
        {
            int x=cx+Px(dx),y=cy+Px(dy);
            return new[]{image.GetPixel(x,y),image.GetPixel(x-1,y),image.GetPixel(x,y-1),image.GetPixel(x-1,y-1)}
                .Any(c=>dark?c.R>57:c.R<215);
        }
        return shape switch {
            Glyph.Minimize=>ink.Height<=Px(3) && Dark(0,0),
            Glyph.Maximize=>!Dark(0,0) && Dark(0,-3) && Dark(0,3) && Dark(-3,0) && Dark(3,0) && Dark(-3,-3),
            Glyph.Restore=>!Dark(-3,-3) && Dark(3,-3) && Dark(-3,3) && Dark(0,-1),
            _=>Dark(0,0) && Dark(-3,-3) && Dark(3,3) && Dark(3,-3) && Dark(-3,3) && !Dark(0,-3)
        };
    }

    private void CheckFrame(string code,string path)
    {
        Show();
        Application.DoEvents();
        Require(Bounds==RectangleToScreen(ClientRectangle),"unexpected native frame");
        int buttons=this is BrowserGuide?6:4;
        Require(content.Controls.OfType<Button>().Count()==buttons && content.Top>=0 && viewport.Top==Px(41),"body layout");
        var expected=code switch {
            "ko"=>new[]{"최소화","최대화","이전 크기로 복원","닫기"},
            "ja"=>new[]{"最小化","最大化","元のサイズに戻す","閉じる"},
            _=>new[]{"Minimize","Maximize","Restore","Close"}
        };
        void NameOf(Button button,int index)=>Require(button.AccessibleName==expected[index] &&
            tips.GetToolTip(button)==expected[index] && button.TabStop && button.CanSelect,code+" "+expected[index]);
        NameOf(minimize,0); NameOf(maximize,1); NameOf(dismiss,3);
        void Positions()
        {
            Require(dismiss.Right==Width-Px(13) && dismiss.Top==Px(7) &&
                new[]{minimize,maximize,dismiss}.All(b=>b.Size==new Size(Px(28),Px(28)) && b.Top==dismiss.Top) &&
                Math.Abs(dismiss.Left-maximize.Right-Px(2))<=1 && Math.Abs(maximize.Left-minimize.Right-Px(2))<=1,
                $"caption geometry {Bounds}, {minimize.Bounds}, {maximize.Bounds}, {dismiss.Bounds}");
        }
        Positions();
        bool dark=Colors==PanelPalette.Dark;
        int Shade(Bitmap image,Rectangle b)=>Enumerable.Range(b.Top,b.Height)
            .Min(y=>Enumerable.Range(b.Left,b.Width).Min(x=>dark?255-image.GetPixel(x,y).R:(int)image.GetPixel(x,y).R));
        using(var normal=CaptureGuide())
        {
            var output=code=="ko"?path:Path.ChangeExtension(path,code+".png");
            normal.Save(output,ImageFormat.Png);
            Require(normal.GetPixel(Px(8),Px(16)).ToArgb()==Colors.Window.ToArgb(),"window palette mismatch");
            if(this is AiController)
            {
                var fields=content.Controls.OfType<BrowserChoice>().ToArray();
                Require(fields.Length==3,"browser selector count");
                foreach(var field in fields)
                {
                    var box=RectangleToClient(field.RectangleToScreen(field.ClientRectangle));
                    // Sample all corners, including the native arrow background.
                    foreach(int x in new[]{box.Left,box.Right-1})
                    foreach(int y in new[]{box.Top,box.Bottom-1})
                        Require(normal.GetPixel(x,y).ToArgb()==Colors.Control.ToArgb(),
                            $"browser selector frame at {x},{y} on {code} expected {Colors.Control} got {normal.GetPixel(x,y)}");
                }
            }
            Require(Shade(normal,new Rectangle(Px(22),0,Px(80),Px(41)))<125 &&
                Shade(normal,new Rectangle(Px(24),Px(50),Px(100),Px(32)))<125,"missing caption or instructions");
            Require(HasGlyph(normal,minimize,Glyph.Minimize),"minimize pixels");
            Require(HasGlyph(normal,maximize,Glyph.Maximize),"maximize pixels");
            Require(HasGlyph(normal,dismiss,Glyph.Close),"close pixels");
            SendMessageW(Handle,NcMouseMove,HtMaxButton,0);
            using(var hover=CaptureGuide())
            {
                int before=Shade(normal,maximize.Bounds),after=Shade(hover,maximize.Bounds);
                if(!HasGlyph(hover,maximize,Glyph.Maximize) || after>=before)
                {
                    hover.Save(Path.ChangeExtension(output,"hover.png"),ImageFormat.Png);
                    throw new InvalidDataException($"Guide hover must increase icon contrast only ({before} to {after})");
                }
            }
            SendMessageW(Handle,NcLeave,0,0);
            Require(!maximize.Hot,"pointer leave");
            using(var g=Graphics.FromImage(normal))
            using(var brush=new SolidBrush(Colors.Window))g.FillRectangle(brush,maximize.Bounds);
            Require(!HasGlyph(normal,maximize,Glyph.Maximize),"missing button escaped detection");
        }

        static IntPtr Pack(Point p)=>((p.Y&65535)<<16)|(p.X&65535);
        int NativeHit(Point p)=>(int)SendMessageW(Handle,NcHitTest,0,Pack(PointToScreen(p)));
        Point Center()=>new(maximize.Left+maximize.Width/2,maximize.Top+maximize.Height/2);
        Point title=new(Px(40),Px(18));
        Require(NativeHit(title)==HtCaption && NativeHit(new Point(1,1))==13 &&
            NativeHit(new Point(Width-1,Height-1))==17,"system drag/resize targets");
        var saved=Bounds;
        Bounds=new Rectangle(saved.Left-Px(16),saved.Top,Px(320),Px(340));
        Positions();
        Require(Left!=saved.Left && viewport.VerticalScroll.Visible && !viewport.HorizontalScroll.Visible &&
            content.Controls.Cast<Control>().All(c=>content.ClientRectangle.Contains(c.Bounds)),"narrow layout and movement");
        Bounds=saved;
        Require(NativeHit(Center())==HtMaxButton &&
            SendMessageW(maximize.Handle,NcHitTest,0,Pack(PointToScreen(Center())))==-1,"snap target");
        void ClickMax(Point release)
        {
            SendMessageW(Handle,NcDown,HtMaxButton,Pack(PointToScreen(Center())));
            SendMessageW(Handle,0x202,0,Pack(release));
        }
        ClickMax(title);
        Require(Bounds==saved && !Capture,"press cancellation");
        ClickMax(Center());
        Require(IsZoomed(Handle) && Bounds==Screen.FromControl(this).WorkingArea,$"maximize work area {Bounds}");
        Positions();
        NameOf(maximize,2);
        using(var zoomed=CaptureGuide())
            if(!HasGlyph(zoomed,maximize,Glyph.Restore))
            {
                zoomed.Save(Path.ChangeExtension(path,"restore.png"),ImageFormat.Png);
                throw new InvalidDataException($"Guide restore pixels {maximize.Bounds} on {zoomed.Size}");
            }
        var enter=Message.Create(maximize.Handle,0x100,(int)Keys.Enter,0);
        Require(maximize.PreProcessMessage(ref enter) && !IsZoomed(Handle) && Bounds==saved,"keyboard restore");
        NameOf(maximize,1);
        SendMessageW(Handle,NcDouble,HtCaption,Pack(PointToScreen(title)));
        Require(IsZoomed(Handle),"caption double click");
        ClickMax(Center());
        Require(Bounds==saved,"restore original position");
        Require(SelectNextControl(maximize,false,true,true,true) && ActiveControl==minimize,"reverse tab");
        SendSpaceForTest(minimize);
        Require(IsIconic(Handle),"minimize");
        SendMessageW(Handle,0x112,0xf120,0); // WM_SYSCOMMAND, SC_RESTORE
        Require(!IsIconic(Handle) && Bounds==saved,"restore minimized window");
        dismiss.PerformClick();
        Require(!IsHandleCreated,"close");
    }

    internal static int VerifyFrame(string path)
    {
        // ShowWithoutActivation only covers first display. A maximize/restore
        // sequence must not cover or activate over the user's current window.
        var desktop=CreateDesktopW("BuddyGuide_"+Guid.NewGuid().ToString("N"),0,0,0,0xc7,0);
        if(desktop==0)throw new System.ComponentModel.Win32Exception();
        try
        {
            Exception? failure=null;
            var thread=new Thread(()=>{
                try
                {
                    if(!SetThreadDesktop(desktop))throw new System.ComponentModel.Win32Exception();
                    // A hidden modal error dialog would otherwise stall the build.
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException,true);
                    CheckCaptions(path);
                }
                catch(Exception ex){failure=ex;}
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            return 0;
        }
        finally {CloseDesktop(desktop);}
    }

    private static void CheckCaptions(string path)
    {
        foreach(int dpi in new[]{96,120,144,192})
        foreach(var shape in Enum.GetValues<Glyph>())
        {
            var side=ScalePx(28,dpi);
            using var icon=new Bitmap(side,side);
            using(var g=Graphics.FromImage(icon))
            {
                g.Clear(Color.White);
                CaptionButton.PaintIcon(g,icon.Size,dpi,shape,false);
            }
            Require(HasGlyph(icon,new Rectangle(Point.Empty,icon.Size),shape,dpi),$"{shape} at {dpi} dpi");
        }
        foreach(int dpi in new[]{96,120,144,192})
        foreach(int width in new[]{320,444,1024})
        {
            var close=Target(width,0,dpi);
            Require(close.Right==width-ScalePx(13,dpi) && close.Size==new Size(ScalePx(28,dpi),ScalePx(28,dpi)) &&
                close.Top==ScalePx(7,dpi) && close.Left>Target(width,1,dpi).Right &&
                Target(width,1,dpi).Left>Target(width,2,dpi).Right,"DPI placement");
        }
        UiLanguage.Preview("ko",AiController.TestPreferences);
        foreach(string code in new[]{"ko","en","ja"})UiLanguage.Preview(code,()=>{
            foreach(var mode in new[]{PanelTheme.White,PanelTheme.Dark})
            {
                var preview=new PanelAppearance(null,()=>false);
                preview.Select(mode);
                var suffix=mode==PanelTheme.Dark?"dark.png":"png";
                using var guide=new BrowserGuide(true,preview);
                guide.CheckFrame(code,Path.ChangeExtension(path,suffix));
                Console.WriteLine($"PASS complete guide HWND {code} {mode} at {guide.DeviceDpi} dpi, caption pixels, hit tests, keyboard and window commands");
                AiController.Test(controller=>controller.CheckFrame(code,Path.ChangeExtension(path,"controller."+suffix)),preview);
                Console.WriteLine($"PASS complete controller HWND {code} {mode}, launch routing, saved settings and caption tests");
            }
        });
    }
}
