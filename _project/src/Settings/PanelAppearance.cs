using System;
using System.Drawing;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Codex_Buddy;

internal enum PanelTheme { System, Dark, White }

internal sealed record PanelPalette(Color Window,Color Ink,Color Muted,Color Control,Color Line,
    Color Hover,Color Pressed,Color Primary,Color Disabled,Color Good,Color Error)
{
    private static Color C(int rgb)=>Color.FromArgb(unchecked((int)0xff000000)|rgb);
    internal static readonly PanelPalette Light=new(C(0xf5f5f6),C(0x242428),C(0x606068),Color.White,C(0xd0d0d4),
        C(0xe6e6e8),C(0xdadae0),C(0x090909),C(0x73737a),C(0x0b6943),C(0x9e2a1e));
    internal static readonly PanelPalette Dark=new(C(0x18191b),C(0xeeeeee),C(0xa0a0a5),C(0x292b2f),C(0x393b40),
        C(0x404248),C(0x505259),Color.White,C(0x85858a),C(0x80dfaf),C(0xff998f));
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
