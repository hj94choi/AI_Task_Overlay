using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Codex_Buddy;

// A passive layered window does not normally become the foreground app. Let
// WinForms handle its usual menu input, but also cover an already-active app
// receiving the click, failed foreground activation, and nested drop-downs.
internal sealed class MenuDismissal : IDisposable
{
    private readonly ContextMenuStrip menu;
    private readonly Timer poll = new() { Interval=16 };
    private readonly bool testing;
    private IntPtr previous, owner;
    private MouseButtons last;
    private IntPtr foreground;

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    internal MenuDismissal(ContextMenuStrip menu,bool testing)
    {
        this.menu=menu;
        this.testing=testing;
        menu.AutoClose=true;
        menu.Opened+=(_,_)=>{
            last=Control.MouseButtons;
            foreground=GetForegroundWindow();
            if(!testing)poll.Start();
        };
        menu.Closed+=(_,_)=>{
            poll.Stop();
            if(previous!=IntPtr.Zero && GetForegroundWindow()==owner)
                SetForegroundWindow(previous);
            previous=owner=IntPtr.Zero;
        };
        poll.Tick+=(_,_)=>{
            var buttons=Control.MouseButtons;
            var active=GetForegroundWindow();
            bool switched=active!=IntPtr.Zero && active!=foreground &&
                          active!=owner && active!=menu.Handle;
            CheckInput(Cursor.Position,(buttons & ~last)!=MouseButtons.None,
                       GetAsyncKeyState((int)Keys.Escape)<0,switched);
            last=buttons;
        };
    }

    internal bool Visible => menu.Visible;
    internal ContextMenuStrip Strip => menu;
    internal void Show(Form host,Point screen)
    {
        if(!testing)
        {
            previous=GetForegroundWindow();
            owner=host.Handle;
            SetForegroundWindow(owner);
        }
        menu.Show(screen);
    }

    private static bool Inside(ToolStripDropDown strip,Point screen)
    {
        if(!strip.Visible) return false;
        if(strip.Bounds.Contains(screen)) return true;
        foreach(ToolStripItem item in strip.Items)
            if(item is ToolStripDropDownItem sub && sub.HasDropDownItems && Inside(sub.DropDown,screen))
                return true;
        return false;
    }

    internal void CheckInput(Point point,bool pressed,bool escape,bool switched)
    {
        if(escape || switched || (pressed && !Inside(menu,point)))Dismiss();
    }
    internal void Dismiss()
    {
        if(!menu.IsDisposed && menu.Visible)menu.Close(ToolStripDropDownCloseReason.AppClicked);
    }
    public void Dispose() {poll.Stop();Dismiss();poll.Dispose();}
}
