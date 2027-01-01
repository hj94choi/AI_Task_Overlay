using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

internal sealed class Overlay : Form
{
    private static readonly double[] Scales = [.53,.68,.88,1.12];
    internal static string[] Sizes => [T("작게","Small","小"),T("보통","Medium","中"),
        T("크게","Large","大"),T("아주 크게","Extra large","特大")];
    internal static string BadgePositionTitle=>T("상태 표시 위치","Status position","ステータスの位置");
    internal static string BadgePositionName(int position)=>position switch
    {
        1=>T("왼쪽","Left","左"),2=>T("오른쪽","Right","右"),
        3=>T("위","Above","上"),_=>T("아래","Below","下")
    };
    private Size characterSize;
    private BadgeLayout layout;
    internal BadgeLayout LayoutInfo=>layout;
    internal Rectangle CharacterBounds=>new(Location+(Size)layout.Character.Location,layout.Character.Size);
    internal Point BadgePoint=>layout.HandlePoint;
    private readonly string config;
    private string displayedLanguage=UiLanguage.Code;
    private readonly TaskSound sound;
    private CharacterSounds cues;
    private readonly ITransferDialogs transfers;
    private readonly Stopwatch animation = Stopwatch.StartNew();
    private readonly Timer clock = new();
    private readonly SessionMonitor monitor;
    private readonly AiActivity sources=new();
    private readonly Timer sourceClock=new() {Interval=1000};
    private bool externalOnly;
    private long closeAfter;
    private readonly bool independent;
    private readonly Activity status = new();
    private readonly bool test;
    private readonly ContextMenuStrip menu = new();
    private readonly MenuDismissal dismissal;
    private NotifyIcon? tray;
    private Point? down;
    private Point start;
    private bool moved,ready,soundChanged;
    private bool partialJump,canAnimate;
    private long damageUntil;
    private readonly Queue<DamageLine> waitingLosses=new();
    private readonly List<DamageLine> losses=new();
    private readonly ToolTip lossTip=new() { ShowAlways=true,UseAnimation=false,UseFading=false };
    private DamageLine? hoveredLoss;
    internal string? LossHint=>hoveredLoss?.Hint;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Point? TestLossPointer { get; set; }
    internal int LossPopups { get; private set; }
    private OverlayOptions options;
    private Bitmap? badge;
    private volatile bool closing;
    public Face Current { get; private set; } = Face.Checking;
    public int Row { get; private set; }
    public Bitmap? LastFrame { get; private set; }
    public bool MotionEnabled => !options.Still && (test || canAnimate);
    internal bool ReducedMotion => options.Still;
    public int PresentedFrames {get;private set;}
    public bool Passive => (GetWindowLong(Handle,ExStyle) & NoActivate) != 0;
    public bool TransparentClicks => (GetWindowLong(Artwork.Handle,ExStyle) & Transparent) != 0
        && (GetWindowLong(Handle,ExStyle)&Transparent)==0;
    public bool BothPinned => (GetWindowLong(Handle,ExStyle)&8)!=0 && (GetWindowLong(Artwork.Handle,ExStyle)&8)!=0;
    internal bool BothUnpinned => ((GetWindowLong(Handle,ExStyle)|GetWindowLong(Artwork.Handle,ExStyle))&8)==0;
    internal string Styles => $"badge={GetWindowLong(Handle,ExStyle):x}, sprite={GetWindowLong(Artwork.Handle,ExStyle):x}";
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int cx,int cy,uint flags);
    internal Form Artwork {get;} = new SpriteWindow();
    private const int ExStyle=-20, NoActivate=0x08000000, ToolWindow=0x80, Transparent=0x20, Layered=0x80000;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
    private static extern bool ReadPreference(uint action,uint parameter,out int value,uint flags);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    private struct Blend {public byte Op,Flags,Opacity,Alpha;}
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point position, ref Size size,
        IntPtr source, ref Point origin, int key, ref Blend blend, int flags);
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            p.ExStyle |= NoActivate | ToolWindow | Layered;
            return p;
        }
    }
    // WS_EX_TRANSPARENT on this separate layered window lets even fully opaque
    // artwork pass input to a different process. The owner only paints the pill.
    private sealed class SpriteWindow : Form
    {
        internal SpriteWindow()
        {
            ShowInTaskbar=false;
            FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;
        }
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var p=base.CreateParams;
                p.ExStyle|=Transparent|Layered|NoActivate|ToolWindow;
                return p;
            }
        }
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x21) {m.Result=(IntPtr)3;return;} // WM_MOUSEACTIVATE -> MA_NOACTIVATE
        if(m.Msg==0x1c && m.WParam==IntPtr.Zero) dismissal?.Dismiss(); // WM_ACTIVATEAPP
        base.WndProc(ref m);
    }

    public Overlay(string path,bool testing=false,ITransferDialogs? transferDialogs=null,bool external=false)
    {
        test=testing;
        externalOnly=external;
        independent=!testing && !Directory.Exists(path);
        closeAfter=Environment.TickCount64+30000;
        sourceClock.Tick+=(_,_)=>{
            RefreshLanguage();
            if(!test)CheckSources();
        };
        transfers=transferDialogs??new TransferDialogs(this);
        dismissal=new MenuDismissal(menu,testing);
        config=Path.Combine(test?path:ProfileTransfer.Root,"preferences.json");
        sound=new TaskSound(Path.Combine(test ? path : Program.CodexHome, "config.toml"));
        cues=new CharacterSounds(ProfileTransfer.ActiveDirectory(Path.GetDirectoryName(config)!),test);
        options=OverlayOptions.Load(config);
        ReadMotion();
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false; TopMost=options.AlwaysOnTop; Text=PetSprites.Name+" · AI Task Overlay";
        Artwork.TopMost=TopMost;
        AccessibleName=Text;
        ApplySize();
        Place(options.Right,options.Bottom);
        monitor=new SessionMonitor(path);
        monitor.Changed+=Receive;
        if(test)lossTip.Popup+=(_,_)=>LossPopups++;
        clock.Tick+=(_,_)=>Animate();
        menu.Opening+=BuildMenu;
        LocationChanged+=(_,_)=>AlignArtwork();
        SizeChanged+=(_,_)=>AlignArtwork();
        Shown+=(_,_)=>{
            sourceClock.Start();
            if(!test)
            {
                Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
                tray=new NotifyIcon {Icon=Icon,ContextMenuStrip=menu,Text=Text,Visible=true};
                tray.MouseClick+=(_,e)=> {if(e.Button==MouseButtons.Left) Restore();};
                SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
                SystemEvents.UserPreferenceChanged+=PreferencesChanged;
            }
            ApplySize();
            Place(options.Right,options.Bottom);
            ready=true;
            AlignArtwork();
            Artwork.Show(this);
            ApplyPin();
            Animate();
            monitor.Start();
        };
        MouseDown+=(_,e)=>{ if(e.Button==MouseButtons.Left) BeginDrag(e.Location,Cursor.Position); };
        MouseMove+=(_,e)=>{ if(e.Button==MouseButtons.Left) DragTo(Cursor.Position); };
        MouseUp+=(_,e)=>{
            if(e.Button==MouseButtons.Right) ShowMenuAt(e.Location);
            if(e.Button==MouseButtons.Left) FinishDrag();
        };
        MouseCaptureChanged+=(_,_)=>{if(!Capture)down=null;};
        DpiChanged+=(_,_)=>Post(()=>{ApplySize();Place(options.Right,options.Bottom);Animate();});
        VisibleChanged+=(_,_)=>{
            if(!ready || closing || Artwork.IsDisposed) return;
            if(Visible) {AlignArtwork(); Artwork.Show(this);ApplyPin();Animate();}
            else {ClearLosses();dismissal.Dismiss();clock.Stop(); Artwork.Hide();}
        };
        FormClosed+=(_,_)=>{
            closing=true;
            sourceClock.Stop();sourceClock.Dispose();
            clock.Stop();clock.Dispose();
            lossTip.Dispose();
            monitor.Changed-=Receive; monitor.Dispose();
            if(!test)
            {
                SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
                SystemEvents.UserPreferenceChanged-=PreferencesChanged;
            }
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            cues.Dispose();dismissal.Dispose();menu.Dispose();Artwork.Dispose();badge?.Dispose();LastFrame?.Dispose();
        };
    }

    internal void ShowMenuAt(Point local)
    {
        if(!Visible || !OnBadge(local))return;
        if(menu.Visible) {dismissal.Dismiss();return;}
        dismissal.Show(this,PointToScreen(local));
    }

    internal MenuDismissal Popup => dismissal;

    private void AlignArtwork()
    {
        if(ready && !closing && !Artwork.IsDisposed && Artwork.Bounds!=Bounds) Artwork.Bounds=Bounds;
    }
    internal bool OnBadge(Point point) => badge is not null && point.X>=0 && point.Y>=0 &&
        point.X<badge.Width && point.Y<badge.Height && badge.GetPixel(point.X,point.Y).A>0;
    internal void BeginDrag(Point local,Point screen)
    {
        if(!OnBadge(local))return;
        down=screen;start=CharacterBounds.Location;moved=false;
        if(!test)Capture=true;
    }
    internal void DragTo(Point screen)
    {
        if(down is not Point p)return;
        Size delta=new(screen.X-p.X,screen.Y-p.Y);
        if(!moved && Math.Abs(delta.Width)+Math.Abs(delta.Height)<4)return;
        moved=true;
        Location=start+delta-(Size)layout.Character.Location;
    }
    internal void FinishDrag()
    {
        if(!down.HasValue)return;
        down=null;
        if(!test)Capture=false;
        if(moved){Place(CharacterBounds.Right,CharacterBounds.Bottom);Save();}
        else Acknowledge();
    }

    private void Post(Action callback)
    {
        if (closing || !IsHandleCreated) return;
        try {BeginInvoke((Action)(()=>{if(!closing)callback();}));}
        catch(InvalidOperationException) when (closing || !IsHandleCreated) { }
    }
    internal void Receive(MonitorSnapshot sample) => Post(()=>
    {
        if(Visible)
        {
            foreach(var notice in sample.Notices)
            foreach(var line in DamageLine.Lines(sample.Allowance,notice))
                if(waitingLosses.Count<64) waitingLosses.Enqueue(line);
        }
        Observe(sources.Desktop(sample,externalOnly || independent));
    });

    internal void PostSignal(AiSignal incoming)=>Post(()=>ReceiveExternal(incoming));
    internal void ReceiveExternal(AiSignal incoming)
    {
        var sample=sources.Accept(incoming,Environment.TickCount64);
        if(sample==null)return;
        closeAfter=Environment.TickCount64+30000;
        if(!status.Available)cues.Observe(new MonitorSnapshot(0,0,0,true));
        Observe(sample);
    }

    private void CheckSources()
    {
        long now=Environment.TickCount64;
        if(sources.Expire(now) is { } expired)
        {
            Observe(expired);
            closeAfter=now+30000;
        }
        if(externalOnly && sources.ExternalCount==0 && now>=closeAfter && !menu.Visible && Enabled)
            Close();
    }

    private void Observe(MonitorSnapshot sample)
    {
        if(status.Running==0 && sample.Running>0 && sample.Completed+sample.Interrupted==0)
            sources.Acknowledge();
        cues.Observe(sample);
        if (sample.Completed + sample.Interrupted > 0 || sample.Running != status.Running || !sample.Available)
            partialJump=sample.Completed>0 && sample.Running>0 && sample.Available;
        status.Update(sample);
        RefreshStatus();
    }
    public void Acknowledge() {ClearLosses();partialJump=false;sources.Acknowledge();status.Acknowledge();RefreshStatus();}
    private void RefreshLanguage()
    {
        UiLanguage.RefreshFromDisk(Path.GetDirectoryName(config)!);
        // Another window in this process may already have refreshed the shared code.
        if(displayedLanguage!=UiLanguage.Code)RefreshStatus(restart:false);
    }

    private void RefreshStatus(bool restart=true)
    {
        displayedLanguage=UiLanguage.Code;
        Face next=sources.Describe(status.Display);
        if(restart && next != (Current with { Allowance=next.Allowance, TaskTokens=next.TaskTokens, Drop=next.Drop }))
            animation.Restart();
        Current=next;
        if(next.UsageRows==0 || next.Completed==0) ClearLosses();
        Text=PetSprites.Name+" · AI Task Overlay · "+Current.Text;
        AccessibleName=Text;
        AccessibleDescription=string.Join(" · ", UiLanguage.UsageDetails(Current));
        if(tray!=null)tray.Text=Text;
        Animate();
    }

    private void ClearLosses()
    {
        if(hoveredLoss!=null) lossTip.Hide(this);
        hoveredLoss=null;
        losses.Clear();
        waitingLosses.Clear();
    }

    // The sprite is click-through, so hit testing normally finds the window below
    // it. Never expose a title when the pointer is over a window above the sprite.
    internal bool LossIsVisible(Point screen)
    {
        const uint root=2, previous=3;
        IntPtr target=GetAncestor(WindowFromPoint(screen),root);
        if(target==IntPtr.Zero)return false;
        if(target==Artwork.Handle || target==Handle)return true;
        IntPtr above=Artwork.Handle;
        for(int i=0;i<512;i++)
        {
            above=GetWindow(above,previous);
            if(above==IntPtr.Zero)return true;
            if(above==target)return false;
        }
        return false;
    }

    // Poll only during the short notice. Neither the percentage nor its tooltip
    // needs to capture mouse input or activate the window behind the sprite.
    private void UpdateLosses()
    {
        if(losses.Count==0 && waitingLosses.Count==0)return;
        long now=Environment.TickCount64;
        bool Live(DamageLine line) =>
            Matches(Current.Allowance.Primary,line.Window) || Matches(Current.Allowance.Secondary,line.Window);
        static bool Matches(QuotaWindow? live,QuotaWindow before) =>
            live is { } current && current.Minutes==before.Minutes && current.Reset==before.Reset;
        DamageLine? hit=null;
        var area=layout.Damage;
        Point pointer=test ? TestLossPointer ?? new Point(-1,-1) : PointToClient(Cursor.Position);
        if(!menu.Visible && down==null && losses.Count>0 && area.Contains(pointer) &&
            (test || LossIsVisible(PointToScreen(pointer))))
        {
            float y=(pointer.Y-area.Top)*PetSprites.Height/(float)layout.Character.Height;
            int row=(int)y/BadgeLayout.DamageHeight;
            if(row<losses.Count && Live(losses[row]))
            {
                using var path=PetSprites.DamagePath(losses[row].Points);
                var bounds=path.GetBounds();
                bounds.Inflate(5,5);
                if(bounds.Contains((pointer.X-area.Left)*PetSprites.Width/(float)layout.Character.Width,
                        y-row*BadgeLayout.DamageHeight))hit=losses[row];
            }
        }
        if(!ReferenceEquals(hoveredLoss,hit))
        {
            if(hoveredLoss!=null) lossTip.Hide(this);
            hoveredLoss=hit;
            if(hit!=null) lossTip.Show(hit.Hint,this,pointer.X+12,pointer.Y+18);
        }
        if(hit!=null)damageUntil=Math.Max(damageUntil,now+500);
        if(now>=damageUntil) losses.Clear();
        else losses.RemoveAll(line=>!Live(line));
        // Keep each task separate, including completions delivered in the same read.
        while(hoveredLoss==null && losses.Count<3 && waitingLosses.Count>0)
        {
            if(losses.Count>0 && BadgeLayout.Create(characterSize,Current,options.BadgePosition,
                losses.Count+1).Canvas.Height>Screen.FromControl(this).WorkingArea.Height)break;
            var next=waitingLosses.Dequeue();
            if(!Live(next))continue;
            losses.Add(next);
            damageUntil=now+(losses.Count>1 || next.Estimated ? 4000 : 1500);
        }
    }

    private BadgeLayout CurrentLayout() =>
        BadgeLayout.Create(characterSize,Current,options.BadgePosition,losses.Count);

    private void Animate()
    {
        if(closing || !ready) return;
        clock.Stop();
        if(!Visible) return;
        long elapsed=animation.ElapsedMilliseconds;
        bool motion=MotionEnabled;
        bool jump=partialJump && elapsed<1680 && motion;
        var f=PetSprites.Frame(jump?Pose.Done:Current.Pose,elapsed,motion);
        UpdateLosses();
        var next=CurrentLayout();
        if(layout!=next)
        {
            if(down!=null)
            {
                var anchor=CharacterBounds.Location;
                layout=next;
                Bounds=new Rectangle(anchor-(Size)layout.Character.Location,layout.Canvas);
            }
            else Place(options.Right,options.Bottom);
        }
        var image=PetSprites.RenderSprite(layout,Current,f.row,f.col,status.Completed>0,losses);
        var label=PetSprites.RenderBadge(layout,Current,f.col);
        try
        {
            AlignArtwork();
            Present(Handle,label);
            Present(Artwork.Handle,image);
            // Keep the composite only for diagnostics and tests.
            if (test || CaptureFrame)
            {
                using var g=Graphics.FromImage(image);
                g.DrawImageUnscaled(label,0,0);
            }
        }
        catch { image.Dispose();label.Dispose();throw; }
        badge?.Dispose();
        badge=label;
        LastFrame?.Dispose();
        LastFrame=image; Row=f.row;
        PresentedFrames++;
        int delay=f.nextMs;
        // The damage number expires even when motion is disabled or a pose has stopped.
        if(!layout.Damage.IsEmpty)
        {
            int timeout=(int)Math.Clamp(damageUntil-Environment.TickCount64,1,80);
            delay=delay>0 ? Math.Min(delay,timeout) : timeout;
        }
        if(delay>0){clock.Interval=Math.Max(24,delay);clock.Start();}
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool CaptureFrame {get;set;}
    private void Present(IntPtr window,Bitmap bitmap)
    {
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
        if(dc==IntPtr.Zero)throw new Win32Exception();
        IntPtr image=IntPtr.Zero,original=IntPtr.Zero;
        try
        {
            image=bitmap.GetHbitmap(Color.FromArgb(0));
            original=SelectObject(dc,image);
            var pos=Location; var size=bitmap.Size; var origin=Point.Empty;
            var blend=new Blend{Opacity=(byte)(test? 2:255),Alpha=1};
            if(!UpdateLayeredWindow(window,IntPtr.Zero,ref pos,ref size,dc,ref origin,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            if(original!=IntPtr.Zero) SelectObject(dc,original);
            if(image!=IntPtr.Zero) DeleteObject(image);
            DeleteDC(dc);
        }
    }

    internal ContextMenuStrip MenuForTest()
    {
        if(!test)throw new InvalidOperationException();
        BuildMenu(null,new CancelEventArgs());
        return menu;
    }
    private void BuildMenu(object? sender, CancelEventArgs e)
    {
        // A menu can open between ticks. Keep its labels and check marks consistent.
        RefreshLanguage();
        while(menu.Items.Count>0)
        {
            var first=menu.Items[0];
            menu.Items.RemoveAt(0);
            first.Dispose();
        }
        ToolStripMenuItem Item(string text,Action action,bool check=false)
        {
            var item=new ToolStripMenuItem(text){Checked=check};
            item.Click+=(_,_)=>Post(action);
            menu.Items.Add(item);
            return item;
        }
        Item(PetSprites.Name+"  ·  "+Current.Text,Acknowledge).Enabled=false;
        foreach (string detail in UiLanguage.UsageDetails(Current))
            Item(detail,Acknowledge).Enabled=false;
        if(sources.ExternalCount>0 || status.Completed+status.Interrupted>0)
        {
            var breakdown=new ToolStripMenuItem(T("AI별 작업 상태","Status by AI","AI 別のタスク状況"));
            foreach(string entry in sources.Breakdown())breakdown.DropDownItems.Add(entry).Enabled=false;
            if(breakdown.HasDropDownItems)menu.Items.Add(breakdown);
            else breakdown.Dispose();
        }
        if(status.Completed+status.Interrupted>0) Item(T("알림 확인","Dismiss alerts","通知を消す"),Acknowledge);
        Item(AiController.MenuTitle,()=>AiController.Open(this));
        menu.Items.Add(new ToolStripSeparator());
        if(sound.HomeExists)try
        {
            bool audible=sound.Enabled;
            var audio=Item(CodexSounds,()=>SetSound(!audible),audible);
            if(soundChanged)Item(T("소리 변경 미반영 시 Codex 재시작","Restart Codex if sounds haven’t changed",
                "反映されない場合は Codex を再起動"),()=>{}).Enabled=false;
            audio.ToolTipText=T("작업 완료 · 승인 요청 · 질문의 소리만 변경합니다. 배너는 유지됩니다.\nCodex를 다시 시작해야 적용될 수 있습니다.",
                "Changes sounds for completed tasks, approval requests and questions. Banners stay on their current setting.\nYou may need to restart Codex.",
                "タスク完了、承認依頼、質問の通知音を変更します。バナーの設定は変わりません。\n反映には Codex の再起動が必要な場合があります。");
        }
        catch(Exception ex) when(TaskSound.IsSettingError(ex))
        {
            Item(CodexSounds+"  ·  "+T("설정 확인 필요","Check settings","設定を確認"),()=>{}).Enabled=false;
        }
        var sounds=new ToolStripMenuItem(PetSounds);
        cues.Populate(sounds);
        menu.Items.Add(sounds);
        Item(AlwaysOnTop,()=>SetPinned(!options.AlwaysOnTop),options.AlwaysOnTop);
        menu.Items.Add(new ToolStripSeparator());
        Item(T("캐릭터 바꾸기…","Change character…","キャラクターを変更…"),()=>{if(PetSprites.Pick())RefreshStatus();});
        if(PetSprites.Source=="local")Item(T("기본 캐릭터로 복원","Restore default character","既定のキャラクターに戻す"),
            ()=>{if(PetSprites.Reset())RefreshStatus();});
        var sizes=new ToolStripMenuItem(PetSize);
        var sizeNames=Sizes;
        for(int i=0;i<Scales.Length;i++)
        {
            int size=i;
            var item=new ToolStripMenuItem(sizeNames[i]){Checked=options.Size==i};
            item.Click+=(_,_)=>Post(()=>ChangeSize(size));
            sizes.DropDownItems.Add(item);
        }
        menu.Items.Add(sizes);
        var positions=new ToolStripMenuItem(BadgePositionTitle);
        foreach(int position in new[]{1,2,3,0})
        {
            var choice=new ToolStripMenuItem(BadgePositionName(position)){Checked=options.BadgePosition==position};
            choice.Click+=(_,_)=>Post(()=>{
                options=options with {BadgePosition=position};
                Place(options.Right,options.Bottom);
                Animate();
                Save();
            });
            positions.DropDownItems.Add(choice);
        }
        menu.Items.Add(positions);
        Item(ReduceMotion,()=>{options=options with{Still=!options.Still};Animate();Save();},options.Still);
        Item(T("오른쪽 아래로 이동","Move to bottom right","右下に移動"),()=>{Place(null,null);Save();});
        Item(Visible?T("숨기기","Hide","非表示"):T("다시 표시","Show","再表示"),()=>{if(Visible) Hide();else Restore();});
        menu.Items.Add(new ToolStripSeparator());
        var providers=new ToolStripMenuItem(T("AI 연결","AI connections","AI 連携"));
        AiHooks.Populate(providers,this);
        BrowserLink.Populate(providers,this,()=>{ if(sources.ClearWeb() is { } snapshot) Observe(snapshot); });
        menu.Items.Add(providers);
        var languages=new ToolStripMenuItem(T("언어","Language","言語"));
        foreach(var (code,name) in new[]{("ko","한국어"),("en","English"),("ja","日本語")})
        {
            var choice=new ToolStripMenuItem(name){Checked=UiLanguage.Code==code};
            choice.Click+=(_,_)=>Post(()=>SelectLanguage(code));
            languages.DropDownItems.Add(choice);
        }
        menu.Items.Add(languages);
        Item(ExportTitle+"…",()=>Transfer(false));
        Item(ImportTitle+"…",()=>Transfer(true));
        menu.Items.Add(new ToolStripSeparator());
        Item(T("종료","Exit","終了"), Close);
        MenuDismissal.Style(menu);
        e.Cancel=false;
    }

    private void SelectLanguage(string code)
    {
        if(UiLanguage.TrySelect(Path.GetDirectoryName(config)!,code))
            RefreshStatus(restart:false);
        else if(!test)
            MessageBox.Show(this,T("언어 설정을 저장하지 못했습니다. 폴더 쓰기 권한과 저장 공간을 확인해 주세요.",
                "Couldn’t save the language. Check write permissions and free space.",
                "言語設定を保存できませんでした。フォルダーの書き込み権限と空き容量を確認してください。"),
                "AI Task Overlay",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }

    private void Transfer(bool importing)
    {
        try
        {
            string? file=transfers.Choose(importing);
            if(file==null || closing)return;
            if(importing)
            {
                var bundle=ProfileTransfer.Read(file);
                if(!transfers.Confirm(bundle) || closing)return;
                var previous=cues;
                bool changed=bundle.Options!=null && sound.HomeExists && sound.Enabled!=bundle.Options.CodexSound;
                cues=ProfileTransfer.Import(Path.GetDirectoryName(config)!,test,bundle,previous);
                previous.Dispose();
                if(bundle.Options is { } selected)
                {
                    soundChanged|=changed;
                    bool resize=options.Size!=selected.Size;
                    bool repin=options.AlwaysOnTop!=selected.AlwaysOnTop;
                    options=options.Apply(selected) with {OfflineSound=sound.HomeExists?null:selected.CodexSound};
                    if(resize)ApplySize();
                    Place(options.Right,options.Bottom);
                    if(repin)ApplyPin();
                }
                RefreshStatus();
            }
            else ProfileTransfer.Export(file,cues,replace:true,options:options.Portable(sound));
        }
        catch(Exception error) when(TransferDialogs.CanReport(error))
        {
            transfers.Finish(importing,error);
            return;
        }
        transfers.Finish(importing,null);
    }

    public void PostRestore()=>Post(()=>{externalOnly=false;Restore();});
    public void PostAttach()=>Post(()=>externalOnly=false);
    public void PostExit()=>Post(()=>
    {
        if(sources.ExternalCount==0){Close();return;}
        externalOnly=true;
        Observe(sources.Desktop(new(0,0,0,true),true));
    });
    public void Restore()
    {
        if (closing) return;
        if(!Visible) Show();
        Place(options.Right,options.Bottom);
        Animate();
    }
    private void SetPinned(bool enabled)
    {
        options=options with {AlwaysOnTop=enabled};
        ApplyPin();
        Save();
    }
    private void ApplyPin()
    {
        bool enabled=options.AlwaysOnTop;
        TopMost=enabled;
        Artwork.TopMost=enabled;
        // Showing an owned window may change its native Z band. Reapply both handles
        // after Show without moving focus or involving a window outside this overlay.
        foreach(var h in new[]{Handle,Artwork.Handle})
            if(!SetWindowPos(h,(IntPtr)(enabled?-1:-2),0,0,0,0,0x213))
                throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private void SetSound(bool enabled)
    {
        try { sound.Set(enabled); soundChanged=true; }
        catch(Exception ex) when (TaskSound.IsSettingError(ex))
        {
            if(test)throw;
            MessageBox.Show(T("Codex 작업 알림 소리 설정을 저장하지 못했습니다. 설정 파일을 확인해 주세요.",
                            "Couldn’t save Codex task sounds. Check the configuration file.",
                            "Codex のタスク通知音を保存できませんでした。設定ファイルを確認してください。"),
                            PetSprites.Name+" · AI Task Overlay",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
    private void ApplySize()
    {
        double factor=Scales[options.Size]*DeviceDpi/96.0;
        characterSize=new Size((int)Math.Round(factor*PetSprites.Width),(int)Math.Round(factor*PetSprites.Height));
    }
    public void ChangeSize(int size)
    {
        options=options with {Size=size};
        ApplySize();Place(options.Right,options.Bottom);Animate();Save();
    }
    private void DisplaysChanged(object? sender,EventArgs e)=>Post(()=>{Place(options.Right,options.Bottom);Animate();});
    private void ReadMotion() => canAnimate=(!ReadPreference(0x1042,0,out int enabled,0) || enabled!=0)
        && !SystemInformation.HighContrast;
    private void PreferencesChanged(object sender,UserPreferenceChangedEventArgs e)=>Post(()=>{ReadMotion();Animate();});
    private void Place(int? right,int? bottom)
    {
        var screen=right.HasValue && bottom.HasValue
            ? Screen.FromPoint(new Point(right.Value-1,bottom.Value-1))
            : Screen.PrimaryScreen ?? Screen.AllScreens[0];
        var area=screen.WorkingArea;
        int x=Math.Clamp((right??area.Right-22)-characterSize.Width,area.Left,Math.Max(area.Left,area.Right-characterSize.Width));
        int y=Math.Clamp((bottom??area.Bottom-20)-characterSize.Height,area.Top,Math.Max(area.Top,area.Bottom-characterSize.Height));
        var anchor=new Point(x+characterSize.Width,y+characterSize.Height);
        options=options with {Right=anchor.X,Bottom=anchor.Y};
        layout=CurrentLayout();
        Bounds=layout.Place(area,anchor);
    }
    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config)!);
            options.Save(config);
        }
        catch(Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if(tray!=null) tray.Text=PetSprites.Name+" · "+T("설정을 저장하지 못했습니다","Couldn’t save settings","設定を保存できませんでした");
        }
    }
}
