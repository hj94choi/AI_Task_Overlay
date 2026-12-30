using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Codex_Buddy;

internal sealed partial class AiController
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ListRect
    {
        public int Left,Top,Right,Bottom;
        public readonly Rectangle Bounds=>Rectangle.FromLTRB(Left,Top,Right,Bottom);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ChoiceInfo
    {
        public int Size;
        public ListRect Field,Button;
        public uint State;
        public IntPtr Combo,Edit,List;
    }
    [DllImport("user32.dll")] private static extern bool GetComboBoxInfo(IntPtr combo,ref ChoiceInfo info);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window,out ListRect rect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window,out ListRect rect);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr window,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr window,int msg,IntPtr w,out ListRect rect);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern IntPtr SendMessageW(IntPtr window,int msg,IntPtr w,StringBuilder text);

    // Messages go only to the fixture's own combo box on the isolated test desktop.
    private Dictionary<string,object> MeasureBrowsers()
    {
        var results=new Dictionary<string,object>();
        foreach(var site in Sites)
        {
            var choice=browsers[site];
            void Check(bool ok,string issue)
            {
                if(!ok)throw new InvalidDataException($"{site} browser selector: {issue}");
            }
            int Px(int n)=>(int)Math.Round(n*choice.DeviceDpi/96d);
            string Id(string label)=>label switch {
                "기본 브라우저"=>SiteBrowser.Default.ToString(),
                "Chrome"=>SiteBrowser.Chrome.ToString(),
                "Edge"=>SiteBrowser.Edge.ToString(),
                _=>throw new InvalidDataException($"{site}: unexpected browser label {label}")
            };
            Check(Visible && choice.Visible && choice.Enabled && choice.Focus(),"visible, enabled and focused");
            var info=new ChoiceInfo {Size=Marshal.SizeOf<ChoiceInfo>()};
            Check(GetComboBoxInfo(choice.Handle,ref info) && info.List!=0,"missing native list");
            var list=info.List;
            bool Open()=>choice.DroppedDown && IsWindowVisible(list);
            bool Closed()=>Visible && !choice.DroppedDown && !IsWindowVisible(list);
            void Key(Keys key)
            {
                SendMessageW(choice.Handle,0x100,(int)key,1);
                Check(Visible && !choice.IsDisposed,$"{key} closed controller");
                SendMessageW(choice.Handle,0x101,(int)key,unchecked((int)0xc0000001));
                Application.DoEvents();
            }
            int cx=choice.ClientSize.Width-Px(11),cy=choice.ClientSize.Height/2;
            bool Click(int x)
            {
                Check(Closed(),"expected closed field before click");
                int point=(cy<<16)|x;
                SendMessageW(choice.Handle,0x201,1,point);
                SendMessageW(choice.Handle,0x202,0,point);
                Application.DoEvents();
                return Open();
            }
            bool Ink(Bitmap frame,int x,int y)
            {
                var point=PointToClient(choice.PointToScreen(new Point(x,y)));
                var pixel=frame.GetPixel(point.X,point.Y);
                return Math.Abs(pixel.G-choice.BackColor.G)>40;
            }
            bool Arrow()
            {
                using var frame=CaptureGuide();
                bool Mark(int dx,int dy)
                {
                    int x=cx+Px(dx),y=cy+Px(dy);
                    return Ink(frame,x,y) || Ink(frame,x-1,y) || Ink(frame,x,y-1) || Ink(frame,x-1,y-1);
                }
                return Mark(-3,-1) && Mark(0,2) && Mark(3,-1) && !Mark(0,-2);
            }
            const int GetCount=0x18b,GetTextLength=0x18a,GetText=0x189,GetItemRect=0x198,GetSelection=0x188;
            (string[] labels,bool fits) InspectPopup()
            {
                int count=(int)SendMessageW(list,GetCount,0,0);
                Check(count==choice.Items.Count && count==3,$"native option count {count}");
                Check(GetWindowRect(list,out var popup),"popup bounds");
                Check(GetClientRect(list,out var client),"popup client bounds");
                bool fits=Screen.FromControl(choice).WorkingArea.Contains(popup.Bounds);
                var labels=new string[count];
                for(int i=0;i<count;i++)
                {
                    int length=(int)SendMessageW(list,GetTextLength,i,0);
                    Check(length>0 && length<128,$"option {i} length {length}");
                    var text=new StringBuilder(length+1);
                    Check((int)SendMessageW(list,GetText,i,text)==length,$"option {i} text");
                    labels[i]=Id(text.ToString());
                    Check((int)SendMessageW(list,GetItemRect,i,out var row)!=-1,$"option {i} bounds");
                    var size=TextRenderer.MeasureText(text.ToString(),choice.Font);
                    fits&=client.Bounds.Contains(row.Bounds) && row.Bounds.Width>=size.Width &&
                        row.Bounds.Height>=size.Height;
                }
                Check(fits && labels.SequenceEqual(Enum.GetNames<SiteBrowser>()),
                    $"popup {popup.Bounds}, client {client.Bounds}, order {string.Join(",",labels)}");
                return (labels,fits);
            }
            var before=Id(choice.Text);
            bool arrow_visible=Arrow(),arrow_open=Click(cx);
            Check(arrow_visible && arrow_open,$"arrow rendered={arrow_visible}, opened={arrow_open}");
            var arrowItems=InspectPopup();
            Key(Keys.Escape);
            bool field_open=Click(choice.ClientSize.Width/2);
            Check(field_open,"field did not open list");
            var fieldItems=InspectPopup();
            Key(Keys.Escape);
            Check(Closed(),"field did not dismiss");
            Key(Keys.F4);
            bool keyboard_open=Open();
            Check(keyboard_open,"F4 did not open list");

            var (items,keyboardFits)=InspectPopup();
            bool popup_unclipped=arrowItems.fits && fieldItems.fits && keyboardFits;
            Check(arrowItems.labels.SequenceEqual(items) && fieldItems.labels.SequenceEqual(items),
                "browser list changed across opening methods");
            string Current()=>items[(int)SendMessageW(list,GetSelection,0,0)];
            Check(before==SiteBrowser.Default.ToString() && Current()==before,"initial browser");
            Key(Keys.Down);
            string chosen=Current();
            Key(Keys.Enter);
            bool closed=Closed();
            string selected=((SiteBrowser)choice.SelectedIndex).ToString(),displayed=Id(choice.Text);
            Check(closed && chosen==SiteBrowser.Chrome.ToString() && selected==chosen &&
                displayed==chosen && settings.Browser(site).ToString()==chosen,"selection or saved browser");
            using(var frame=CaptureGuide())
            {
                // Confirm the selected text occupies the field, independently of the arrow and border.
                int width=TextRenderer.MeasureText(choice.Text,choice.Font,Size.Empty,TextFormatFlags.NoPadding).Width;
                bool HasInk(int x)=>Enumerable.Range(cy-Px(7),Px(14)).Any(y=>Ink(frame,x,y));
                var ink=Enumerable.Range(Px(5),cx-Px(12)).Where(HasInk).ToArray();
                Check(ink.Length>0 && Math.Abs(ink[^1]-ink[0]+1-width)<=Px(5),"rendered browser label");
            }
            Key(Keys.F4);
            Check(Open(),"reopen");
            string reopened=Current();
            Key(Keys.Escape);
            bool escape_closed=Closed();
            string after_escape=Id(choice.Text);
            Check(escape_closed && reopened==chosen && after_escape==chosen,"reopen or Escape");
            results.Add(site.ToString(),new {arrow_visible,arrow_open,field_open,keyboard_open,popup_unclipped,
                items,before,chosen,selected,displayed,closed,reopened,after_escape,escape_closed});
        }
        var last=browsers[Sites[^1]];
        SendMessageW(last.Handle,0x100,(int)Keys.Escape,1);
        if(Visible || IsHandleCreated)throw new InvalidDataException("Escape with no list must close the controller");
        return results;
    }
}
