using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Codex_Buddy;

internal static class WindowTest
{
    public static void CheckStatusEdges()
    {
        foreach (var face in new[]{Face.Idle, new Face(Pose.Working,"작업 중"),
            new Face(Pose.Done,"완료"), new Face(Pose.Stopped,"중단"), Face.Checking})
        {
            var f=PetSprites.Frame(face.Pose,0,false);
            using var image=PetSprites.Render(new Size(PetSprites.Width,PetSprites.Height),face,f.row,f.col);
            int center=image.Width/2;
            // The flat edges transition directly between transparency and the dark fill.
            foreach(int y in new[]{192,193,194,195,196,232,233,234,235,236})
            {
                Color pixel=image.GetPixel(center,y);
                if(pixel.A>60 && Math.Max(pixel.R,Math.Max(pixel.G,pixel.B))>90)
                    throw new InvalidDataException($"Unexpected status border at {face.Text} y={y}");
            }
            if(image.GetPixel(center,196).A<245 || image.GetPixel(center,232).A<245)
                throw new InvalidDataException($"Missing status fill for {face.Text}");
        }
        Console.WriteLine("PASS borderless status fill in every state");
    }

    // Optional one-time local receipt from this app only. No desktop or chat capture.
    public static void CheckStartup(Overlay overlay)
    {
        overlay.CaptureFrame=true;
        overlay.Shown+=async (_,_)=>{
            try
            {
                for(int i=0;i<100 && overlay.Current==Face.Checking;i++) await Task.Delay(100);
                await Task.Delay(1300);
                if (overlay.IsDisposed || overlay.LastFrame is not Bitmap image) return;
                using (var stream=new FileStream("Buddy_Frame.png",FileMode.CreateNew,FileAccess.Write))
                    image.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
                using var report=new FileStream("Buddy_Status.json",FileMode.CreateNew,FileAccess.Write);
                JsonSerializer.Serialize(report,new{
                    visible=overlay.Visible,topmost=overlay.BothPinned,noActivation=overlay.Passive,pet=PetSprites.Source,
                    spritePasses=overlay.TransparentClicks,spriteAligned=overlay.Artwork.Visible && overlay.Artwork.Bounds==overlay.Bounds,
                    audioSelection=new TaskSound(Path.Combine(Program.CodexHome,"config.toml")).Diagnostic(),
                    withinWorkArea=Screen.FromControl(overlay).WorkingArea.Contains(overlay.Bounds),
                    animation=overlay.MotionEnabled,frames=overlay.PresentedFrames,
                    pose=overlay.Current.Pose.ToString(),label=overlay.Current.Text,
                    strip=overlay.Row, width=image.Width,height=image.Height,dpi=overlay.DeviceDpi
                });
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                Console.Error.WriteLine(ex.Message);
            }
            finally {overlay.CaptureFrame=false;}
        };
    }

    public static int Run()
    {
        int code=1;
        var temp=Directory.CreateTempSubdirectory("Buddy_UI_");
        var file=Path.Combine(temp.FullName,"rollout-fixture.jsonl");
        void Add(string type) => File.AppendAllText(file,JsonSerializer.Serialize(new{
            timestamp=DateTime.UtcNow, type="event_msg", payload=new{type,turn_id="synthetic"}})+"\n");
        File.WriteAllText(file,"{\"type\":\"session_meta\",\"payload\":{\"source\":\"vscode\",\"originator\":\"Codex Desktop\"}}\n");
        var second=Path.Combine(temp.FullName,"rollout-parallel.jsonl");
        var prefs=Path.Combine(temp.FullName,"preferences.json");
        var settings=Path.Combine(temp.FullName,"config.toml");
        const string original="[desktop]\nnotifications-turn-mode = 'always'\nnotifications-sound = 'classic'\nnotifications-questions-enabled = true\n";
        File.WriteAllText(settings,original);
        File.WriteAllText(prefs,"{\"Size\":1,\"Still\":false}");
        string package=Path.Combine(temp.FullName,"test.buddy");
        var dialogs=new TransferFileTests(package);
        using var overlay=new Overlay(temp.FullName,true,dialogs);
        void Check(bool ok,string label)
        {
            if(!ok) throw new InvalidDataException(label);
            Console.WriteLine("PASS "+label);
        }
        Bitmap Frame() => overlay.LastFrame ?? throw new InvalidDataException("No layered window frame");
        ToolStripMenuItem Choice(string name) => overlay.MenuForTest().Items.OfType<ToolStripMenuItem>()
            .Single(x=>x.Text==name);
        async Task Choose(string name)
        {
            var item=Choice(name);
            if(!item.Enabled) throw new InvalidDataException("Unexpected disabled item: "+name);
            item.PerformClick();
            await Task.Delay(100);
        }
        const string pin="항상 위에 표시", audio="Codex 작업 알림 소리", still="동작 줄이기";
        const string save="설정 내보내기…", load="설정 불러오기…";
        async Task Position(int position)
        {
            ToolStripMenuItem Pick()=>Choice("상태 표시 위치").DropDownItems.OfType<ToolStripMenuItem>()
                .Single(i=>i.Text==Overlay.BadgePositionName(position));
            Pick().PerformClick();
            await Task.Delay(100);
            var layout=overlay.LayoutInfo;
            Check(Pick().Checked && layout.Position==position && layout.Canvas==Frame().Size &&
                OverlayOptions.Load(prefs,true).BadgePosition==position && overlay.Artwork.Bounds==overlay.Bounds &&
                Screen.FromControl(overlay).WorkingArea.Contains(overlay.Bounds) &&
                overlay.OnBadge(overlay.BadgePoint) && !overlay.OnBadge(layout.BodyPoint(110,106)),
                "selected position saved with visible badge and passive artwork "+position);
        }
        async Task TestLanguages()
        {
            var bounds=overlay.Bounds;
            string language=Path.Combine(temp.FullName,"language.txt");
            string initial=File.ReadAllText(prefs);
            ToolStripMenuItem Language(string name)=>Choice(UiLanguage.Code switch {
                "ko"=>"언어", "ja"=>"言語", _=>"Language"
            }).DropDownItems
                .OfType<ToolStripMenuItem>().Single(item=>item.Text==name);
            async Task Switch(string name)
            {
                Language(name).PerformClick();
                await Task.Delay(100);
            }
            async Task WaitForLabel(string label)
            {
                // Wait for the actual overlay timer without opening a menu to trigger a refresh.
                for(int i=0;i<60 && overlay.Current.Text!=label;i++)await Task.Delay(50);
                Check(overlay.Current is {Pose:Pose.Working,Running:1} && overlay.Current.Text==label &&
                    overlay.Text.EndsWith(" · "+label,StringComparison.Ordinal) && overlay.AccessibleName==overlay.Text,
                    "language sync preserves the running task and updates the title and badge "+label);
            }
            Check(Language("한국어").Checked && Choice("AI 컨트롤러…").Enabled,"Korean test default and controller");
            await Switch("English");
            Check(overlay.Current is {Pose:Pose.Working,Text:"Working",Running:1} && Language("English").Checked &&
                !Choice("Codex · 7d 28% used · remaining 72%").Enabled && overlay.AccessibleDescription=="Codex · 7d 28% used · remaining 72%" &&
                Choice("AI controller…").Enabled && Choice("Always on top").Checked && Choice("Character sounds").DropDownItems[0].Text=="Task started  ·  None"
                && File.ReadAllText(language)=="en","live English status, menu and sound labels");
            using(var locked=File.Open(language,FileMode.Open,FileAccess.Read,FileShare.Read))
                await Switch("日本語");
            Check(overlay.Current.Text=="Working" && Language("English").Checked &&
                File.ReadAllText(language)=="en","language write failure leaves UI and file unchanged");
            await Switch("日本語");
            Check(overlay.Current is {Pose:Pose.Working,Text:"作業中",Running:1} && Language("日本語").Checked &&
                !Choice("Codex · 7日 28% 使用 · 残り 72%").Enabled && overlay.AccessibleDescription=="Codex · 7日 28% 使用 · 残り 72%" &&
                Choice("AI コントローラー…").Enabled && Choice("常に手前に表示").Checked && Choice("キャラクターのサイズ").DropDownItems[3].Text=="特大"
                && File.ReadAllText(language)=="ja","live Japanese status, menu and size labels");
            Check(UiLanguage.TryWritePreference(temp.FullName,"language.txt","en") && UiLanguage.Code=="ja",
                "simulate an external controller changing only the saved language");
            await WaitForLabel("Working");
            Check(Language("English").Checked && Choice("AI controller…").Enabled && Choice("Always on top").Checked,
                "external language selection refreshes menu labels and check marks");
            Check(UiLanguage.TrySelect(temp.FullName,"ja"),"simulate another window updating the shared language");
            await WaitForLabel("作業中");
            await Switch("한국어");
            Check(overlay.Current.Text=="작업 중" && Language("한국어").Checked &&
                overlay.Bounds==bounds && overlay.Artwork.Bounds==bounds && File.ReadAllText(prefs)==initial &&
                File.ReadAllText(settings)==original && File.ReadAllText(language)=="ko",
                "language switch preserves active task, placement, display and sound settings");
        }
        void TestDrag()
        {
            var before=overlay.Location;
            var body=overlay.LayoutInfo.BodyPoint(110,106);
            var pill=overlay.BadgePoint;
            var from=overlay.PointToScreen(pill);
            var to=new Point(from.X-23,from.Y-34);
            Check(!overlay.OnBadge(body) && overlay.OnBadge(pill),"only the badge accepts menu and drag");
            overlay.BeginDrag(body,from);overlay.DragTo(to);overlay.FinishDrag();
            Check(overlay.Location==before,"artwork cannot move overlay");
            overlay.BeginDrag(pill,from);overlay.DragTo(to);overlay.FinishDrag();
            Check(overlay.Location==new Point(before.X-23,before.Y-34) && overlay.Artwork.Bounds==overlay.Bounds,
                "drag on badge moves both layers together");
        }

        void TestMenu()
        {
            var badge=overlay.BadgePoint;
            var popup=overlay.Popup;
            overlay.ShowMenuAt(overlay.LayoutInfo.BodyPoint(110,106));
            Check(!popup.Visible,"artwork cannot open menu");
            overlay.ShowMenuAt(badge);
            Check(popup.Visible,"badge opens live menu");
            var sizes=popup.Strip.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="캐릭터 크기");
            sizes.ShowDropDown();
            if(!SystemInformation.HighContrast)
            {
                void CheckFill(ToolStrip strip,ToolStripItem item)
                {
                    item.Select();
                    using var sample=new Bitmap(item.Width,item.Height);
                    using var g=Graphics.FromImage(sample);
                    strip.Renderer.DrawMenuItemBackground(new ToolStripItemRenderEventArgs(g,item));
                    int expected=item.Pressed?0xdadae0:0xe6e6e8;
                    bool Filled(int x,int y)=>(sample.GetPixel(x,y).ToArgb()&0xffffff)==expected;
                    Check(Filled(0,0) && Filled(item.Width/2,item.Height/2)
                        && Filled(item.Width-1,item.Height-1),"menu selection uses a uniform fill");
                }
                CheckFill(popup.Strip,sizes);
                CheckFill(sizes.DropDown,sizes.DropDownItems[0]);
            }
            var nested=sizes.DropDown.Bounds;
            popup.CheckInput(new Point(nested.Left+6,nested.Top+8),true,false,false);
            Check(popup.Visible && sizes.DropDown.Visible,"submenu stays open for inside click");
            var outside=new Point(overlay.Left-500,overlay.Top-500);
            popup.CheckInput(outside,false,false,false);
            Check(popup.Visible,"pointer leaving alone keeps menu open");
            popup.CheckInput(outside,true,false,false);
            Check(!popup.Visible && !sizes.DropDown.Visible,"outside click dismisses full menu");
            overlay.ShowMenuAt(badge);
            bool opened=popup.Visible;
            popup.CheckInput(badge,false,true,false);
            Check(opened && !popup.Visible,"reopen and dismiss with Escape");
            overlay.ShowMenuAt(badge);
            opened=popup.Visible;
            popup.CheckInput(badge,false,false,true);
            Check(opened && !popup.Visible && !overlay.Capture,"foreground switch dismisses menu without retaining input");
        }

        // Sample the character area, excluding the status pill. Never retain or dispose the
        // overlay's frame across an await; it may be replaced on the next animation tick.
        int[] Sample()
        {
            var image=Frame();
            int[] pixels=new int[32*24];
            for(int y=0;y<24;y++)
                for(int x=0;x<32;x++)
                    pixels[y*32+x]=image.GetPixel(x*image.Width/32,y*image.Height/32).ToArgb();
            return pixels;
        }
        int[] LossPixels()
        {
            var image=Frame();
            var area=overlay.LayoutInfo.Damage;
            var pixels=new int[area.Width*area.Height];
            int i=0;
            for(int y=area.Top;y<area.Bottom;y++)
            for(int x=area.Left;x<area.Right;x++)
                pixels[i++]=image.GetPixel(x,y).ToArgb();
            return pixels;
        }
        async Task CheckMotion()
        {
            var first=Sample();
            for(int i=0;i<20;i++)
            {
                await Task.Delay(80);
                if(!first.AsSpan().SequenceEqual(Sample()))
                {
                    Check(overlay.Current.Pose==Pose.Working && overlay.Row==7,"distinct working frames");
                    return;
                }
            }
            throw new InvalidDataException("No movement in working frames");
        }
        async Task Wait(Pose pose,int row)
        {
            for(int i=0;i<150 && (overlay.Current.Pose!=pose || overlay.Row!=row || overlay.LastFrame==null);i++)
                await Task.Delay(50);
            Check(overlay.Current.Pose==pose && overlay.Row==row,$"{pose} / strip {row} / {overlay.Current.Text}");
            var image=Frame();
            int opaque=0,total=image.Width*image.Height;
            for(int y=0;y<image.Height;y++)
                for(int x=0;x<image.Width;x++)
                    if(image.GetPixel(x,y).A>200) opaque++;
            Check(image.GetPixel(0,0).A==0 && image.GetPixel(image.Width-1,image.Height-1).A==0 &&
                  opaque>total/8 && opaque<total*4/5,
                  $"transparent edges and rendered content: {opaque} of {total} pixels, {image.Size}");
        }
        async Task TestTransfer()
        {
            Point Anchor() => new(overlay.CharacterBounds.Right,overlay.CharacterBounds.Bottom);
            string Profile() => ProfileTransfer.ActiveDirectory(temp.FullName);
            async Task<byte[]> Export(int size,bool pinned,bool reduced,bool audible)
            {
                int completed=dialogs.Completed;
                await Choose(save);
                var options=ProfileTransfer.Read(package).Options;
                Check(dialogs.Completed==completed+1 && options is { } o && o.Size==size &&
                    o.AlwaysOnTop==pinned && o.Still==reduced && o.CodexSound==audible &&
                    o.BadgePosition==overlay.LayoutInfo.Position,
                    "menu export includes size, pin, motion, status position and native sound");
                return File.ReadAllBytes(package);
            }
            async Task Import(byte[] bytes,string? lockedPath=null)
            {
                File.WriteAllBytes(package,bytes);
                int completed=dialogs.Completed,failed=dialogs.Failures,confirmed=dialogs.Confirmations;
                string before=Profile();
                var preferences=File.ReadAllBytes(prefs);
                var config=File.ReadAllBytes(settings);
                // FileShare.Read allows the preflight read but denies replacement on Windows.
                using(var locked=lockedPath==null?null:File.Open(lockedPath,FileMode.Open,FileAccess.Read,FileShare.Read))
                    await Choose(load);
                Check(dialogs.Confirmations==confirmed+1,"import requires confirmation");
                if(lockedPath!=null)
                    Check(dialogs.Failures==failed+1 && dialogs.Completed==completed && Profile()==before &&
                        preferences.AsSpan().SequenceEqual(File.ReadAllBytes(prefs)) &&
                        config.AsSpan().SequenceEqual(File.ReadAllBytes(settings)),
                        "no partial commit with locked "+Path.GetFileName(lockedPath));
                else Check(dialogs.Completed==completed+1 && dialogs.Failures==failed && Profile()!=before,
                    "confirmed import publishes a new profile");
            }
            void Verify(Size size,Point anchor,bool pinned,bool reduced,bool audible)
            {
                Check(overlay.Size==size && Frame().Size==size && Anchor()==anchor &&
                    overlay.Artwork.Visible && overlay.Artwork.Bounds==overlay.Bounds && overlay.Current.Pose==Pose.Stopped,
                    "both layers retain destination anchor and task state at requested size");
                Check((pinned?overlay.BothPinned:overlay.BothUnpinned) && Choice(pin).Checked==pinned &&
                    Choice(still).Checked==reduced && overlay.ReducedMotion==reduced && overlay.MotionEnabled!=reduced,
                    "native pin on both layers and effective animation policy");
                string text=File.ReadAllText(settings);
                Check(Choice(audio).Checked==audible && new TaskSound(settings).SelectedName==(audible?"classic":"none") &&
                    text.Contains("notifications-turn-mode = 'always'") && text.Contains("notifications-questions-enabled = true") &&
                    (!audible || text==original),"preserve destination banners and local classic selection");
                using var reloaded=new Overlay(temp.FullName,true);
                // A newly constructed overlay has no live samples. Its saved character
                // size and anchor must survive without persisting the head bar.
                var initial=BadgeLayout.Create(overlay.CharacterBounds.Size,Face.Checking,overlay.LayoutInfo.Position);
                Check(reloaded.TopMost==pinned && reloaded.Artwork.TopMost==pinned &&
                    reloaded.ReducedMotion==reduced && reloaded.MotionEnabled!=reduced &&
                    reloaded.Current.UsageRows==0 && reloaded.Size==initial.Canvas &&
                    reloaded.CharacterBounds.Size==overlay.CharacterBounds.Size &&
                    reloaded.CharacterBounds.Right==anchor.X && reloaded.CharacterBounds.Bottom==anchor.Y &&
                    reloaded.LayoutInfo.Position==overlay.LayoutInfo.Position,
                    "reopen saved size, local anchor, pin and motion");
            }

            dialogs.Cancel=true;
            await Choose(save);
            Check(!File.Exists(package) && dialogs.Completed==0,"cancel picker without writing");
            dialogs.Cancel=false;
            Size large=overlay.Size;
            var exported=await Export(3,true,false,true);
            var source=Anchor();
            TestDrag();
            var moved=await Export(3,true,false,true);
            Check(Anchor()!=source && exported.AsSpan().SequenceEqual(moved),
                "changing only screen position leaves the archive byte-identical");
            await Choose(load);
            Check(dialogs.Confirmations==1 && dialogs.Completed==2 && Profile()==temp.FullName,
                "decline before replacement");
            File.WriteAllText(package,"broken");
            await Choose(load);
            Check(dialogs.Failures==1 && dialogs.Confirmations==1 && Profile()==temp.FullName,
                "bad file leaves active settings alone");

            await Choose(audio);
            await Export(3,true,false,false);
            overlay.ChangeSize(0);
            await Choose(pin);
            await Choose(still);
            await Position(1);
            Size small=overlay.Size;
            Point destination=Anchor();
            var quiet=await Export(0,false,true,false);
            dialogs.Approve=true;
            await Import(exported,settings);
            Verify(small,destination,false,true,false);
            await Import(exported);
            Verify(large,destination,true,false,true);
            Check(overlay.LayoutInfo.Position==0,"restore bottom status on import");
            TestDrag();
            destination=Anchor();
            await Import(quiet,Path.Combine(temp.FullName,"active-profile.txt"));
            Verify(large,destination,true,false,true);
            await Import(quiet);
            Verify(small,destination,false,true,false);
            Check(overlay.LayoutInfo.Position==1,"restore left status on import");

            // A legacy archive contains only the character and its audio mappings.
            using(var legacy=new CharacterSounds(Profile(),true))
                ProfileTransfer.Export(package,legacy,replace:true);
            Check(ProfileTransfer.Read(package).Options==null,"legacy archive has no display options");
            await Import(File.ReadAllBytes(package));
            Verify(small,destination,false,true,false);
            Check(overlay.LayoutInfo.Position==1,"legacy archive keeps local status position");
            await Position(0);
        }
        overlay.Shown+=async (_,_)=>{
            try
            {
                await Wait(Pose.Idle,0);
                Check(overlay.IsHandleCreated && overlay.Passive && overlay.BothPinned && overlay.Visible,
                      "visible topmost window, no activation "+overlay.Styles);
                Add("task_started");await Wait(Pose.Working,7);
                await CheckMotion();
                long reset=DateTimeOffset.UtcNow.ToUnixTimeSeconds()+3600;
                void Reading(int used,int total) => File.AppendAllText(file,JsonSerializer.Serialize(new{
                    timestamp=DateTime.UtcNow,type="event_msg", payload=new{
                        type="token_count", info=new{total_token_usage=new{total_tokens=total},last_token_usage=new{total_tokens=12345}},
                        rate_limits=new{limit_id="codex", primary=new{window_minutes=10080,used_percent=used,resets_at=reset}}
                    }})+"\n");
                Reading(28,12345);
                for(int i=0;i<120 && overlay.Current.UsageRows==0;i++)await Task.Delay(50);
                Check(overlay.Current is {UsageRows:1,TaskTokens:null,Allowance.Primary.Remaining:72} &&
                    overlay.AccessibleDescription=="Codex · 7일 28% 사용 · 잔여 72%" && !Choice("Codex · 7일 28% 사용 · 잔여 72%").Enabled,
                    "live Codex remaining allowance without a guessed task cost");
                await TestLanguages();
                await HitTest.Check(overlay);
                TestMenu();
                TestDrag();
                var cues=Choice("캐릭터 알림음");
                Check(cues.DropDownItems.OfType<ToolStripMenuItem>().Count(item=>item.Text?.EndsWith("없음")==true)==3,
                    "start, completion and interruption are initially silent");
                Check(Choice(pin).Checked && Choice(audio).Checked,"checked defaults with old preference format");
                await Choose(audio);
                Check(!Choice(audio).Checked && Choice(pin).Checked && new TaskSound(settings).SelectedName=="none"
                    && File.ReadAllText(settings).Contains("notifications-turn-mode = 'always'"),
                    "mute from menu preserves banners and pin state");
                await Choose(pin);
                Check(overlay.BothUnpinned && !overlay.TopMost && !overlay.Artwork.TopMost &&
                      !Choice(pin).Checked && !Choice(audio).Checked,"unpin independent of sound");
                overlay.Hide();
                Check(!overlay.Visible && !overlay.Artwork.Visible,"both layers hide");
                overlay.Restore();
                Check(overlay.BothUnpinned && !overlay.TopMost && !overlay.Artwork.TopMost && overlay.Artwork.Visible,"restore retains unpinned state");
                using(var reload=new Overlay(temp.FullName,true))
                    Check(!reload.TopMost && !reload.Artwork.TopMost,"unpin persisted through reload");
                await Choose(audio);
                Check(Choice(audio).Checked && !Choice(pin).Checked && File.ReadAllText(settings)==original,
                    "restores exact original sound and settings");
                await Choose(pin);
                Check(overlay.BothPinned && Choice(pin).Checked,"pin restored on both windows");
                File.WriteAllText(second,File.ReadLines(file).First()+"\n"+JsonSerializer.Serialize(new{
                    timestamp=DateTime.UtcNow,type="event_msg",payload=new{type="task_started",turn_id="other"}})+"\n");
                for(int i=0;i<120 && overlay.Current.Text!="작업 중 2";i++) await Task.Delay(50);
                Check(overlay.Current.Text=="작업 중 2","two simultaneous sessions");
                var portrait=overlay.CharacterBounds;
                File.AppendAllText(second,JsonSerializer.Serialize(new{
                    timestamp=DateTime.UtcNow,type="event_msg",payload=new{type="task_complete",turn_id="other"}})+"\n");
                await Wait(Pose.Working,4);
                Check(overlay.Current is {Mixed:true,Running:1,Completed:1,Text:"작업 중 1 · 완료 1"},
                    "partial completion notice");
                Check(overlay.OnBadge(overlay.BadgePoint) &&
                    overlay.TransparentClicks && overlay.BothPinned,"mixed badge remains interactive and sprite passive");
                await Position(1);
                Check(overlay.CharacterBounds.Size==portrait.Size,"side panel keeps the character size");
                await Wait(Pose.Working,7);
                await HitTest.Check(overlay);
                TestMenu();
                foreach(int position in new[]{2,3,0})await Position(position);
                overlay.BeginDrag(overlay.BadgePoint,overlay.PointToScreen(overlay.BadgePoint));
                overlay.FinishDrag();
                await Wait(Pose.Working,7);
                Check(!overlay.Current.Mixed && overlay.CharacterBounds==portrait,
                    "click clears notice and restores the original character anchor");
                Add("task_complete");await Wait(Pose.Done,4);
                Check(overlay.Current is {UsageRows:1,TaskTokens:12345} && overlay.LayoutInfo.Damage.IsEmpty &&
                      !Choice("Codex · 최근 완료 작업 −12,345 토큰").Enabled,
                      "raw token debit stays in the menu without taking a meter row");
                TestMenu();
                TestDrag();
                await HitTest.Check(overlay);
                overlay.ChangeSize(0);
                overlay.Acknowledge();await Wait(Pose.Idle,0);
                Check(overlay.Current is {UsageRows:1,TaskTokens:null},
                    "acknowledging clears the debit but preserves remaining allowance");
                Reading(28,12345);
                Add("task_started");await Wait(Pose.Working,7);
                // Expiry must work even when no character animation ticks are scheduled.
                await Choose(still);
                var anchor=overlay.CharacterBounds;
                var meter=overlay.RectangleToScreen(overlay.LayoutInfo.Meter);
                await HitTest.Check(overlay,async ()=>
                {
                    Reading(30,24690);
                    Add("task_complete");await Wait(Pose.Done,4);
                });
                const string change="Codex · 7일 작업 중 잔여 한도 변동 −2%p";
                Check(!overlay.MotionEnabled && !overlay.LayoutInfo.Damage.IsEmpty &&
                    overlay.CharacterBounds==anchor && overlay.RectangleToScreen(overlay.LayoutInfo.Meter)==meter &&
                    !Choice(change).Enabled,"loss appears without moving the character or bar");
                for(int i=0;i<60 && !overlay.LayoutInfo.Damage.IsEmpty;i++)await Task.Delay(50);
                Check(overlay.LayoutInfo.Damage.IsEmpty && overlay.CharacterBounds==anchor &&
                    overlay.RectangleToScreen(overlay.LayoutInfo.Meter)==meter &&
                    overlay.Current is {Pose:Pose.Done,UsageRows:1,Drop.Primary:2,Allowance.Primary.Remaining:70} &&
                    !Choice(change).Enabled,"loss expires independently of the persistent meter and menu details");
                await Choose(still);
                Check(overlay.LayoutInfo.Damage.IsEmpty,"redrawing a completed task does not replay the loss");
                overlay.Acknowledge();await Wait(Pose.Idle,0);
                Add("task_started");await Wait(Pose.Working,7);
                Reading(47,37035);
                Add("task_complete");await Wait(Pose.Done,4);
                Check(overlay.Current.Drop.Primary==17 && !overlay.LayoutInfo.Damage.IsEmpty,
                    "a subsequent task can show a fresh loss");
                var loss=LossPixels();
                int presented=overlay.PresentedFrames;
                await Task.Delay(350);
                Check(overlay.PresentedFrames>presented && loss.AsSpan().SequenceEqual(LossPixels()),
                    "loss text stays fixed while the character animates");
                var damage=overlay.LayoutInfo.Damage;
                overlay.TestLossPointer=new Point(damage.Left+damage.Width/2,damage.Top+damage.Height/2);
                await Task.Delay(1600);
                Check(overlay.LossHint?.Contains("작업 중 한도 변동")==true && overlay.LossPopups>0 &&
                    !overlay.LayoutInfo.Damage.IsEmpty && overlay.TransparentClicks,
                    "holding the pointer over a percentage keeps the passive tooltip visible");
                overlay.TestLossPointer=null;
                await Task.Delay(180);
                Check(overlay.LossHint==null,"moving off the loss hides its task title");
                overlay.Acknowledge();await Wait(Pose.Idle,0);
                Check(overlay.Current is {UsageRows:1,Drop.Primary:null,Allowance.Primary.Remaining:53} &&
                    overlay.LayoutInfo.Damage.IsEmpty,"immediate dismissal clears the loss without losing HP");
                overlay.Receive(new MonitorSnapshot(0,2,0,true,overlay.Current.Allowance)
                {
                    Notices=[new(new(5,null),"레이아웃 검토",true),new(new(12,null),"빌드 확인",true)]
                });
                for(int i=0;i<20 && overlay.LayoutInfo.Damage.IsEmpty;i++)await Task.Delay(50);
                var pair=overlay.LayoutInfo.Damage;
                Check(pair.Height>=2*damage.Height-1 && overlay.LossHint==null,
                    "simultaneous tasks have separate loss rows and no persistent titles");
                foreach(var (quarter,title) in new[]{(1,"레이아웃 검토"),(3,"빌드 확인")})
                {
                    int popups=overlay.LossPopups;
                    overlay.TestLossPointer=new Point(pair.Left+pair.Width/2,pair.Top+pair.Height*quarter/4);
                    for(int i=0;i<20 && overlay.LossPopups==popups;i++)await Task.Delay(50);
                    Check(overlay.LossPopups>popups &&
                        overlay.LossHint==title+"\n7일  ·  토큰 비중으로 추정" && overlay.TransparentClicks,
                        "each percentage displays its own title and token-share estimate on hover");
                }
                overlay.TestLossPointer=null;
                overlay.Acknowledge();await Wait(Pose.Idle,0);
                Check(overlay.LossHint==null && overlay.LayoutInfo.Damage.IsEmpty,"dismiss clears both titles");
                int small=Frame().Width;
                Check(overlay.TransparentClicks,"sprite passes through and badge interactive");
                overlay.Hide();Check(!overlay.Visible,"hide");
                overlay.Receive(new MonitorSnapshot(0,1,0,true,overlay.Current.Allowance)
                {
                    Notices=[new(new(2,null),"hidden session",true)]
                });
                for(int i=0;i<20 && overlay.Current.Completed==0;i++)await Task.Delay(50);
                Check(overlay.Current.Completed==1,"hidden window still receives completion status");
                overlay.Restore();Check(overlay.Visible && overlay.TransparentClicks,"restore and retain click-through");
                Check(overlay.LayoutInfo.Damage.IsEmpty && overlay.LossHint==null,
                    "restoring never replays hidden titles or loss numbers");
                overlay.Acknowledge();await Wait(Pose.Idle,0);
                overlay.ChangeSize(3);
                Add("task_started");await Wait(Pose.Working,7);
                Check(Frame().Width>small,"larger rendered frame after resize");
                Add("turn_aborted");await Wait(Pose.Stopped,5);
                await TestTransfer();
                TestMenu();
                overlay.Acknowledge();
                overlay.ReceiveExternal(new("claude","A","start"));
                Check(overlay.Current is {Pose:Pose.Working,Text:"Claude 작업 중",Provider:"Claude",Running:1,UsageRows:0},
                    "external AI starts on existing overlay");
                overlay.ReceiveExternal(new("gemini","B","start"));
                Check(overlay.Current.Text=="작업 중 2" &&
                      Choice("AI별 작업 상태").DropDownItems.Count==2,"visible provider breakdown");
                overlay.ReceiveExternal(new("gemini","B","done"));
                Check(overlay.Current.Text=="작업 중 1 · 완료 1","completed peer leaves ongoing work visible");
                overlay.PostExit();
                await Task.Delay(100);
                Check(overlay.Visible && overlay.Current.Pose==Pose.Working,"Codex exit preserves external work");
                overlay.Acknowledge();
                overlay.ReceiveExternal(new("claude","A","stop"));
                Check(overlay.Current is {Pose:Pose.Stopped,Text:"Claude 중단",Provider:"Claude",Interrupted:1},
                    "external interruption");
                overlay.Acknowledge();
                overlay.ReceiveExternal(new("ollama","C","start"));
                overlay.ReceiveExternal(new("ollama","C","done"));
                Check(overlay.Current is {Pose:Pose.Done,Text:"Ollama 완료",Provider:"Ollama",Completed:1},
                    "external completion on same character");
                code=0;
            }
            catch(Exception ex) {Console.Error.WriteLine(ex);}
            finally {overlay.Close();}
        };
        try {Application.Run(overlay);return code;}
        finally
        {
            File.Delete(file);
            File.Delete(second);
            File.Delete(settings);
            File.Delete(prefs);
            temp.Delete(true);
        }
    }
}
