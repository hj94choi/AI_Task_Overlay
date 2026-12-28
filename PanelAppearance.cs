using System;
using System.Drawing;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Codex_Buddy;

internal enum PanelTheme { System, Dark, White }

internal sealed record PanelPalette(Color Window,Color Ink,Color Muted,Color Control,Color Hover,
    Color Primary,Color PrimaryHover,Color Highlight,Color Good,Color Error,Color Selected)
{
    private static Color C(int rgb)=>Color.FromArgb(unchecked((int)0xff000000)|rgb);
    internal static readonly PanelPalette Light=new(Color.White,C(0x1a2436),C(0x596375),C(0xf1f5fb),C(0xe5edf9),
        C(0x204da2),C(0x173f8c),C(0x204da2),C(0x0b6943),C(0x9e2a1e),C(0xe1ecff));
    internal static readonly PanelPalette Dark=new(C(0x111318),C(0xe5e7ef),C(0xaeb6c8),C(0x242833),C(0x343a49),
        C(0x555fc0),C(0x626ccc),C(0xb6bdff),C(0x80dfaf),C(0xff998f),C(0x333959));
}

// Keep the user's mode, not the OS color at the instant of selection.
internal sealed class PanelAppearance
{
    internal const string FileName="appearance.txt";
    private static readonly string[] Names={"system","dark","white"};
    private readonly Func<bool> systemDark;
    internal readonly string? Root;
    internal PanelTheme Mode {get; private set;}
    internal PanelPalette Palette=>Mode==PanelTheme.Dark || (Mode==PanelTheme.System && systemDark())
        ?PanelPalette.Dark:PanelPalette.Light;

    internal PanelAppearance(string? root,Func<bool>? system=null)
    {
        Root=root;
        systemDark=system??WindowsDark;
        Reload();
    }

    private static bool WindowsDark()
    {
        try
        {
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch(Exception e) when(e is IOException or SecurityException or UnauthorizedAccessException){return false;}
    }

    internal void Reload()
    {
        if(Root==null)return;
        var file=Path.Combine(Root,FileName);
        try
        {
            var info=new FileInfo(file);
            if(!info.Exists){Mode=PanelTheme.System;return;}
            if(info.Length>32 || (info.Attributes&FileAttributes.ReparsePoint)!=0)return;
            using var input=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            using var reader=new StreamReader(input);
            int index=Array.IndexOf(Names,reader.ReadToEnd().Trim());
            if(index>=0)Mode=(PanelTheme)index;
        }
        catch(Exception e) when(e is IOException or SecurityException or UnauthorizedAccessException){}
    }

    internal bool Select(PanelTheme theme)
    {
        if(!Enum.IsDefined(theme))return false;
        if(Root!=null && !UiLanguage.TryWritePreference(Root,FileName,Names[(int)theme]))return false;
        Mode=theme;
        return true;
    }
}
