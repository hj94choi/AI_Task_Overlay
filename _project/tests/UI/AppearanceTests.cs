using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Codex_Buddy;

internal sealed partial class AiController
{
    private object[] MeasureAppearance(Action<bool> setSystem,Func<bool> readSystem)
    {
        if(!Visible || !IsHandleCreated || appearance.Root==null || readSystem() ||
            theme.Selected!=(int)PanelTheme.System || appearance.Mode!=PanelTheme.System)
            throw new InvalidDataException("Expected a visible controller using System on a light test profile");
        var file=Path.Combine(appearance.Root,PanelAppearance.FileName);
        var handle=Handle;
        string instance=Guid.NewGuid().ToString("N");

        object Observe(string action)
        {
            Application.DoEvents();
            var mode=(PanelTheme)theme.Selected;
            string selected=mode switch {
                PanelTheme.White=>"light",PanelTheme.Dark=>"dark",PanelTheme.System=>"system",
                _=>throw new InvalidDataException("Missing theme selection after "+action)
            };
            if(!Visible || !IsHandleCreated || Handle!=handle || appearance.Mode!=mode ||
                theme.Controls.OfType<RadioButton>().Count(item=>item.Checked)!=1 ||
                File.ReadAllText(file)!=(mode==PanelTheme.White?"white":selected))
                throw new InvalidDataException($"Controller or saved theme changed unexpectedly after {action} ({selected})");
            var option=theme.OptionAt((int)mode);
            var box=RectangleToClient(option.RectangleToScreen(option.ClientRectangle));
            if(!option.CanSelect || !ClientRectangle.Contains(box))
                throw new InvalidDataException($"Unavailable theme option {selected} at {box}");

            // Sample the bare caption margin and the selected option below its
            // top border, clear of the label, check mark and keyboard cue.
            using var image=CaptureGuide();
            string Pixel(int x,int y)=>$"#{image.GetPixel(x,y).ToArgb()&0xffffff:X6}";
            return new {
                instance,@event=action,selected,system=readSystem()?"dark":"light",
                effective=Colors==PanelPalette.Dark?"dark":Colors==PanelPalette.Light?"light":
                    throw new InvalidDataException("Unknown displayed palette after "+action),
                surfaces=new {
                    window=Pixel(LogicalToDeviceUnits(10),LogicalToDeviceUnits(15)),
                    control=Pixel(box.Left+box.Width/2,box.Top+LogicalToDeviceUnits(3))
                }
            };
        }

        object Choose(PanelTheme mode)
        {
            theme.OptionAt((int)mode).PerformClick();
            return Observe("select");
        }
        object ChangeSystem(bool dark)
        {
            setSystem(dark);
            InvokeSettingChange();
            return Observe("system_change");
        }
        return new[]{
            Choose(PanelTheme.White),ChangeSystem(true),
            Choose(PanelTheme.Dark),ChangeSystem(false),
            Choose(PanelTheme.System),ChangeSystem(true),ChangeSystem(false)
        };
    }
}
