using System;
using System.Drawing;
using System.Windows.Forms;

namespace Codex_Buddy;

// Use the same native drop-down and keyboard behavior as the site selectors.
internal sealed class PreferenceRow : Panel
{
    private readonly Label title=new(){TextAlign=ContentAlignment.MiddleLeft};
    internal BrowserChoice Choice {get;}=new();
    internal int Selected=>Choice.SelectedIndex;
    internal event Action<int>? SelectedOption;
    private bool updating,browsing;
    private int displayed=-1;

    internal PreferenceRow(int y)
    {
        AccessibleRole=AccessibleRole.Grouping;
        Controls.Add(title);
        Controls.Add(Choice);
        // Arrow keys highlight items in an open list. Save only the final
        // selection after the native control has handled Enter or Escape.
        Choice.DropDown+=(_,_)=>browsing=true;
        Choice.DropDownClosed+=(_,_)=>{browsing=false;Commit();};
        Choice.SelectedIndexChanged+=(_,_)=>Commit();
        Bounds=new Rectangle(22,y,400,30);
    }

    private void Commit()
    {
        if(!updating && !browsing && Selected>=0 && Selected!=displayed)
            SelectedOption?.Invoke(Selected);
    }

    internal void Display(string name,string[] labels,int selected,PanelPalette colors)
    {
        updating=true;
        try
        {
            title.Text=AccessibleName=Choice.AccessibleName=name;
            title.ForeColor=colors.Muted;
            if(Choice.Items.Count==0)Choice.Items.AddRange(labels);
            else for(int i=0;i<labels.Length;i++)
                if(!Equals(Choice.Items[i],labels[i]))Choice.Items[i]=labels[i];
            displayed=selected;
            Choice.SelectedIndex=selected;
            Choice.Apply(colors);
        }
        finally {updating=false;}
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if(Choice==null || Width==0)return;
        int px(int n)=>(int)Math.Round(n*DeviceDpi/96d);
        bool wrap=Width<px(344);
        int left=wrap?0:px(87),top=wrap?px(26):0;
        title.Bounds=new Rectangle(0,0,wrap?Width:left,wrap?top:Height);
        Choice.Bounds=new Rectangle(left,top,Math.Max(1,Width-left),Math.Max(1,Height-top));
    }
}
