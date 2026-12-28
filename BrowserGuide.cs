using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

// All browser-side actions are user initiated. Only fixed, local settings
// pages can be opened, using the normal browser, with no profile switches.
internal sealed class BrowserGuide : Form
{
    private const string Receipt=@"Local\Codex_Buddy_Extension_Check";
    private readonly EventWaitHandle? receipt;
    private readonly System.Windows.Forms.Timer timer=new(){Interval=300};
    private readonly Label status;
    private readonly Button drag;
    private Point? origin;
    private static string Title=>T("확장 프로그램 설치","Set up extension","拡張機能を設定");
    private static readonly Color Ink=Color.FromArgb(26,36,54);
    private static readonly Color Accent=Color.FromArgb(32,77,162);
    private static readonly Color Paper=Color.FromArgb(241,245,251);

    internal static void Signal()
    {
        try
        {
            if(EventWaitHandle.TryOpenExisting(Receipt,out var signal))using(signal)signal.Set();
        }
        catch(UnauthorizedAccessException){}
    }

    private static string Page(bool edge)=>edge?"edge://extensions/":"chrome://extensions/";
    private void CopyAddress(bool edge)
    {
        try
        {
            Clipboard.SetText(Page(edge));
            status.ForeColor=Accent;
            status.Text=(edge?"Edge":"Chrome")+T(" 주소 복사 완료 · 새 탭에서 Ctrl+V를 누르고 Enter를 누르세요.",
                " URL copied. In a new tab, press Ctrl+V, then Enter.",
                " の URL をコピーしました。新しいタブで Ctrl+V、Enter の順に押してください。");
        }
        catch(Exception e){MessageBox.Show(this,Page(edge)+"\n"+e.Message,Title);}
    }

    private static DataObject FolderData(string folder)
    {
        var data=new DataObject();
        data.SetData(DataFormats.FileDrop,new[]{folder});
        return data;
    }

    private static void CheckFiles()
    {
        if(!BrowserLink.Prepared())throw new IOException(T(
            "확장 파일과 PC 연결을 다시 준비하세요. 상태 표시를 우클릭하고 AI 연결 → 웹 브라우저에서 확장 프로그램 설치를 선택하세요.",
            "Right-click the status and choose AI connections → Web browser → Set up extension to prepare the files again.",
            "ステータスを右クリックし、AI 連携 → ウェブブラウザー → 拡張機能を設定から再度準備してください。"));
    }

    private void GiveFolder(bool copy)
    {
        try
        {
            CheckFiles();
            if(copy)
            {
                Clipboard.SetText(BrowserLink.ExtensionFolder);
                status.Text=T("경로를 복사했습니다. 폴더 선택 창에 붙여 넣으세요.",
                    "Path copied. Paste it in the folder picker.",
                    "パスをコピーしました。フォルダー選択画面に貼り付けてください。");
                status.ForeColor=Accent;
            }
            else
            {
                drag.DoDragDrop(FolderData(BrowserLink.ExtensionFolder),DragDropEffects.Copy|DragDropEffects.Link);
            }
        }
        catch(Exception e){MessageBox.Show(this,e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }

    private void CheckSignal()
    {
        if(receipt?.WaitOne(0)!=true)return;
        status.ForeColor=Color.FromArgb(11,105,67);
        status.Text=T("확장 연결 확인됨. 기존 채팅 탭은 작업이 끝난 뒤 새로고침하세요.",
            "Extension connected. Refresh existing chats after current work finishes.",
            "拡張機能の接続を確認しました。作業終了後に既存のチャットを再読み込みしてください。");
    }

    private BrowserGuide(bool test=false)
    {
        Text="Codex Buddy   ·   "+Title;
        ShowIcon=false;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        MinimizeBox=true;
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font(T("Malgun Gothic","Segoe UI","Yu Gothic UI"),10f);
        BackColor=Color.White;
        ForeColor=Ink;
        AutoScroll=true;
        ClientSize=new Size(444,526);
        TopMost=!test;
        var bold=new Font(Font,FontStyle.Bold);
        Label Line(string text,int y,int height,bool strong=false)
        {
            var label=new Label {Text=text,UseMnemonic=false,Font=strong?bold:Font,
                Bounds=new Rectangle(22,y,400,height),TextAlign=ContentAlignment.MiddleLeft};
            Controls.Add(label);
            return label;
        }
        Button ActionButton(string text,int x,int y,int width,int height,Action action,bool primary=false)
        {
            var button=new Button {Text=text,Font=bold,UseMnemonic=false,
                Bounds=new Rectangle(x,y,width,height),FlatStyle=FlatStyle.Flat,
                BackColor=primary?Accent:Paper,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand};
            button.FlatAppearance.BorderSize=0;
            button.Click+=(_,_)=>action();
            Controls.Add(button);
            return button;
        }
        Line(T("1   관리 주소를 복사해 새 탭에 붙여 넣기","1   Copy the address and paste it into a new tab","1   管理 URL をコピーして新しいタブに貼り付ける"),10,34,true);
        ActionButton(T("Chrome 주소 복사","Copy Chrome URL","Chrome の URL をコピー"),22,48,194,40,()=>CopyAddress(false));
        ActionButton(T("Edge 주소 복사","Copy Edge URL","Edge の URL をコピー"),228,48,194,40,()=>CopyAddress(true));
        Line(T("브라우저에서   Ctrl+T   →   Ctrl+V   →   Enter","In your browser    Ctrl+T   →   Ctrl+V   →   Enter",
            "ブラウザーで   Ctrl+T   →   Ctrl+V   →   Enter"),90,30).ForeColor=Color.DimGray;
        Line(T("2   확장 관리 화면에서 개발자 모드 켜기",
            "2   Turn on Developer mode on the extensions page",
            "2   拡張機能の画面で開発者モードをオンにする"),122,44,true);
        Line(T("3   아래 폴더를 확장 관리 화면으로 끌어 놓기",
            "3   Drag this folder onto the extensions page",
            "3   下のフォルダーを拡張機能の画面にドラッグ"),166,43,true);
        drag=ActionButton(T("↗   Codex Buddy 확장 폴더","↗   Codex Buddy extension folder",
            "↗   Codex Buddy 拡張機能フォルダー"),22,212,400,48,()=>GiveFolder(true),true);
        drag.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left)origin=e.Location;};
        drag.MouseMove+=(_,e)=>{
            if(origin is not Point from || e.Button!=MouseButtons.Left ||
                Math.Abs(e.X-from.X)+Math.Abs(e.Y-from.Y)<SystemInformation.DragSize.Width)return;
            origin=null;
            drag.Capture=false;
            GiveFolder(false);
        };
        drag.MouseUp+=(_,_)=>origin=null;
        Line(T("끌어 놓기가 안 되면 경로를 복사하고 ‘압축해제된 확장 프로그램 로드’에서 붙여 넣으세요.",
            "If dragging is unavailable, copy the path, choose Load unpacked and paste it in the folder picker.",
            "ドラッグできない場合はパスをコピーし、「パッケージ化されていない拡張機能を読み込む」で貼り付けます。"),264,68);
        ActionButton(T("경로 복사","Copy path","パスをコピー"),22,334,150,34,()=>GiveFolder(true));
        ActionButton(T("폴더 열기","Open folder","フォルダーを開く"),182,334,155,34,()=>{
            try {CheckFiles();Process.Start(new ProcessStartInfo(BrowserLink.ExtensionFolder){UseShellExecute=true});}
            catch(Exception e){MessageBox.Show(this,e.Message,Title);}
        });
        Line(T("이미 설치했다면 확장 프로그램에서 ‘다시 확인’을 누르세요.",
            "Already installed? Open the extension and click Check again.",
            "インストール済みの場合は、拡張機能で「再確認」を押してください。"),374,49);
        status=Line(T("PC 준비 완료 · 브라우저 연결 대기 중","Desktop ready · Waiting for the extension",
            "PC の準備完了 · 拡張機能の接続待ち"),430,82,true);
        status.BackColor=Paper;
        status.ForeColor=Accent;
        status.Padding=new Padding(10,0,10,0);
        status.AccessibleRole=AccessibleRole.StatusBar;
        if(!test)
        {
            receipt=new EventWaitHandle(false,EventResetMode.AutoReset,Receipt);
            timer.Tick+=(_,_)=>CheckSignal();
            timer.Start();
        }
        Shown+=(_,_)=>{
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            MaximumSize=area.Size;
            Location=new Point(Math.Max(area.Left,area.Right-Width-20),area.Top+Math.Max(0,(area.Height-Height)/2));
        };
        KeyPreview=true;
        KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape)Close();};
        FormClosed+=(_,_)=>{timer.Stop();};
        Disposed+=(_,_)=>{timer.Dispose();receipt?.Dispose();bold.Dispose();};
    }

    internal static void Open()
    {
        CheckFiles();
        var form=Application.OpenForms.OfType<BrowserGuide>().FirstOrDefault();
        if(form==null)new BrowserGuide().Show();
        else {form.WindowState=FormWindowState.Normal;form.Activate();}
    }
    internal static int Run()
    {
        try
        {
            UiLanguage.Load();
            CheckFiles();
            using var guide=new BrowserGuide();
            Application.Run(guide);
            return 0;
        }
        catch(Exception e){MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
    internal static void Test()
    {
        foreach(var code in new[]{"ko","en","ja"})UiLanguage.Preview(code,()=>{
            using var form=new BrowserGuide(true);
            if(form.Controls.OfType<Button>().Count()!=5 || form.status.Text.Length<6 ||
                form.receipt!=null || form.TopMost)throw new InvalidDataException("Extension guide layout");
        });
        if(Page(false)!="chrome://extensions/" || Page(true)!="edge://extensions/")
            throw new InvalidDataException("Unexpected extensions address");
        if(FolderData("fixture").GetData(DataFormats.FileDrop) is not string[] data ||
            data.Length!=1 || data[0]!="fixture")throw new InvalidDataException("Folder drag");
        Console.WriteLine("PASS localized extension guide, single directory drop and fixed settings URLs");
    }
}
