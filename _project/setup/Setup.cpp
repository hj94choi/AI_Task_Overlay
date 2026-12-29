#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <commctrl.h>
#include <shlobj.h>
#include <wrl/client.h>
#include <cstring>
#include <cwchar>
#include <string>
#include <vector>

namespace {
using std::wstring;
using Microsoft::WRL::ComPtr;
constexpr wchar_t Title[]=L"AI Task Overlay";

// Setup follows the current user's Windows display language independently of
// the application's saved preference. The installer does not change either.
enum class Language { English, Korean, Japanese };
constexpr Language SelectLanguage(LANGID id) noexcept {
    switch(PRIMARYLANGID(id)) {
        case LANG_KOREAN: return Language::Korean;
        case LANG_JAPANESE: return Language::Japanese;
        default: return Language::English;
    }
}
static_assert(SelectLanguage(MAKELANGID(LANG_KOREAN,SUBLANG_DEFAULT))==Language::Korean);
static_assert(SelectLanguage(MAKELANGID(LANG_JAPANESE,SUBLANG_DEFAULT))==Language::Japanese);
static_assert(SelectLanguage(MAKELANGID(LANG_ENGLISH,SUBLANG_DEFAULT))==Language::English);
static_assert(SelectLanguage(MAKELANGID(LANG_FRENCH,SUBLANG_DEFAULT))==Language::English);

const wchar_t* InstallerText(const wchar_t* en,const wchar_t* ko,const wchar_t* ja) noexcept {
    static const auto language=SelectLanguage(GetUserDefaultUILanguage());
    return language==Language::Korean ? ko : language==Language::Japanese ? ja : en;
}
const wchar_t* const ConfirmInstall=InstallerText(
    L"Install AI Task Overlay for this Windows account?",
    L"현재 Windows 사용자 계정에 AI Task Overlay를 설치할까요?",
    L"現在の Windows ユーザーに AI Task Overlay をインストールしますか？");
const wchar_t* const InstallDetails=InstallerText(
    L"Setup works offline without administrator privileges. It adds a startup shortcut so the connection helper runs when you sign in.\n\n"
    L"Codex connects automatically. Right-click the status label to connect other AI tools or change the language.\n\n"
    L"The extension tracks responses in ChatGPT, Gemini and Claude using your existing browser sign-in. "
    L"Selecting the option below prepares the extension folder and registers a local helper for this account. "
    L"Follow the guide to load and allow the extension in Chrome or Edge. Leave unchecked to keep your current settings.",
    L"관리자 권한이나 인터넷 연결은 필요하지 않습니다. 로그인할 때 연결 도우미가 실행되도록 시작프로그램에 바로 가기를 추가합니다.\n\n"
    L"Codex는 자동으로 감지합니다. 설치 후 상태 표시를 우클릭하면 다른 AI를 연결하거나 언어를 바꿀 수 있습니다.\n\n"
    L"확장 프로그램은 브라우저의 기존 로그인 상태를 유지하면서 ChatGPT, Gemini, Claude의 응답 상태를 감지합니다. "
    L"아래 항목을 선택하면 확장 폴더를 준비하고 현재 계정에 연결 도우미를 등록합니다. "
    L"설치 후 안내에 따라 Chrome이나 Edge에서 직접 확장 프로그램을 불러오고 권한을 허용해 주세요. 선택하지 않으면 기존 설정을 유지합니다.",
    L"管理者権限やインターネット接続は不要です。サインイン時に連携ヘルパーを起動するため、スタートアップにショートカットを追加します。\n\n"
    L"Codex は自動で検出されます。ステータス表示を右クリックすると、他の AI との連携や言語の変更ができます。\n\n"
    L"拡張機能はブラウザーのログイン状態を維持したまま、ChatGPT、Gemini、Claude の応答状況を検出します。"
    L"下の項目を選ぶと、拡張機能のフォルダーを準備し、現在のユーザーに連携ヘルパーを登録します。"
    L"インストール後の案内に従って Chrome または Edge で拡張機能を読み込み、権限を許可してください。選択しない場合は現在の設定を維持します。");
const wchar_t* const BrowserOption=InstallerText(
    L"Browser integration (Chrome or Edge extension)",
    L"웹 브라우저 연동 (Chrome · Edge 확장 프로그램)",
    L"ウェブブラウザー連携（Chrome・Edge 拡張機能）");
const wchar_t* const InstallComplete=InstallerText(
    L"AI Task Overlay is installed. Show the character now?\n\n"
    L"To change the display language, right-click the status label and select “언어 / Language / 言語”. You can also connect other AI tools or import settings from this menu.\n\n"
    L"AI Task Overlay connects automatically when you open Codex Desktop.",
    L"설치가 완료되었습니다. 지금 캐릭터를 열까요?\n\n"
    L"표시 언어를 바꾸려면 상태 표시를 우클릭하고 ‘언어 / Language / 言語’를 선택하세요. 같은 메뉴에서 다른 AI를 연결하거나 설정을 불러올 수 있습니다.\n\n"
    L"Codex 데스크톱 앱을 열면 자동으로 연결됩니다.",
    L"インストールが完了しました。今すぐキャラクターを表示しますか？\n\n"
    L"表示言語を変更するには、ステータス表示を右クリックし、「언어 / Language / 言語」を選択します。同じメニューから他の AI との連携や設定の読み込みもできます。\n\n"
    L"Codex デスクトップアプリを開くと自動で連携します。");
const wchar_t* const BrowserPrepared=InstallerText(
    L"AI Task Overlay is installed. The extension folder is ready.\n\n"
    L"After this prompt, follow the guide to load and allow the extension in Chrome or Edge.\n\nShow the character now?",
    L"설치를 완료하고 확장 프로그램 폴더를 준비했습니다.\n\n"
    L"이 창을 닫은 뒤 안내에 따라 Chrome이나 Edge에서 확장 프로그램을 불러오고 권한을 허용해 주세요.\n\n지금 캐릭터를 열까요?",
    L"インストールが完了し、拡張機能のフォルダーを準備しました。\n\n"
    L"この画面の後に表示される案内に従って、Chrome または Edge で拡張機能を読み込み、権限を許可してください。\n\n今すぐキャラクターを表示しますか？");
const wchar_t* const BrowserWarning=InstallerText(
    L"AI Task Overlay is installed, but setup could not confirm that the extension is ready to load.\n\n"
    L"To try again, right-click the status label and select “AI connections → Web browser”.\n\nShow the character now?",
    L"설치는 완료했지만 확장 프로그램을 불러올 준비가 되었는지 확인하지 못했습니다.\n\n"
    L"상태 표시를 우클릭하고 ‘AI 연결 → 웹 브라우저’에서 다시 시도하세요.\n\n지금 캐릭터를 열까요?",
    L"インストールは完了しましたが、拡張機能を読み込む準備ができたか確認できませんでした。\n\n"
    L"ステータス表示を右クリックし、「AI 連携 → ウェブブラウザー」から再度お試しください。\n\n今すぐキャラクターを表示しますか？");
const wchar_t* const GuideError=InstallerText(
    L"Setup could not open the extension guide. Right-click the status label and select “AI connections → Web browser” to open it.",
    L"확장 프로그램 설치 안내를 열지 못했습니다. 상태 표시를 우클릭하고 ‘AI 연결 → 웹 브라우저’에서 안내를 열어 주세요.",
    L"拡張機能の設定ガイドを開けませんでした。ステータス表示を右クリックし、「AI 連携 → ウェブブラウザー」から開いてください。");
const wchar_t* const Conflict=InstallerText(
    L"A file or folder with the same name differs from this installation. Setup left it unchanged.\nCheck the existing version and its startup shortcut.",
    L"같은 이름의 파일이나 폴더가 설치본과 달라 기존 항목을 그대로 두었습니다.\n기존 버전과 시작프로그램 바로 가기를 확인해 주세요.",
    L"同じ名前のファイルまたはフォルダーの内容が異なるため、既存の項目は変更していません。\n既存のバージョンとスタートアップのショートカットを確認してください。");
const wchar_t* const BadPath=InstallerText(
    L"Setup could not access the user folder. Use a regular folder on a local drive.",
    L"사용자 폴더를 확인할 수 없습니다. 로컬 드라이브의 일반 폴더가 필요합니다.",
    L"ユーザーフォルダーを確認できません。ローカルドライブ上の通常のフォルダーが必要です。");
const wchar_t* const FileError=InstallerText(
    L"Setup could not save or verify the files. Check available disk space and folder permissions.",
    L"파일을 저장하거나 확인하지 못했습니다. 디스크 여유 공간과 폴더 권한을 확인해 주세요.",
    L"ファイルを保存または確認できませんでした。ディスクの空き容量とフォルダーのアクセス権を確認してください。");
const wchar_t* const LinkError=InstallerText(
    L"Setup could not create or verify the startup shortcut.",
    L"시작프로그램 바로 가기를 만들거나 확인하지 못했습니다.",
    L"スタートアップのショートカットを作成または確認できませんでした。");
const wchar_t* const StartError=InstallerText(
    L"Setup could not start the connection helper. Check whether Windows allows it to run.",
    L"연결 도우미를 실행하지 못했습니다. Windows에서 실행을 허용하는지 확인해 주세요.",
    L"連携ヘルパーを起動できませんでした。Windows で実行が許可されているか確認してください。");
const wchar_t* const ShowError=InstallerText(
    L"AI Task Overlay is installed, but the character could not start. Check whether Windows allows AI Task Overlay to run.",
    L"설치는 완료했지만 캐릭터를 열지 못했습니다. Windows에서 AI Task Overlay 실행을 허용하는지 확인해 주세요.",
    L"インストールは完了しましたが、キャラクターを表示できませんでした。Windows で AI Task Overlay の実行が許可されているか確認してください。");
const wchar_t* const InitError=InstallerText(
    L"Setup could not initialize Windows components. Close the installer and try again.",
    L"설치에 필요한 Windows 구성 요소를 초기화하지 못했습니다. 설치 프로그램을 닫고 다시 실행해 주세요.",
    L"インストールに必要な Windows コンポーネントを初期化できませんでした。インストーラーを閉じて、もう一度実行してください。");
const wchar_t* const ShortcutDescription=InstallerText(
    L"Start and close AI Task Overlay with Codex Desktop",
    L"Codex 데스크톱과 함께 AI Task Overlay 시작 및 종료",
    L"Codex デスクトップアプリに合わせて AI Task Overlay を起動・終了");

void Require(bool ok,const wchar_t* message) { if(!ok) throw message; }

// --test-install-dialog returns this result without installing or launching anything.
enum class Choice { InstallOnly=0, Cancel=2, Error=3, InstallWithWeb=10 };
constexpr Choice Decision(HRESULT hr,int button,BOOL checked) noexcept {
    if(hr!=S_OK) return Choice::Error;
    if(button!=IDYES) return Choice::Cancel;
    return checked ? Choice::InstallWithWeb : Choice::InstallOnly;
}
static_assert(Decision(S_OK,IDYES,FALSE)==Choice::InstallOnly);
static_assert(Decision(S_OK,IDYES,TRUE)==Choice::InstallWithWeb);
static_assert(Decision(S_OK,IDCANCEL,TRUE)==Choice::Cancel);
static_assert(Decision(E_FAIL,IDYES,TRUE)==Choice::Error);

Choice AskToInstall() {
    const INITCOMMONCONTROLSEX controls{sizeof(INITCOMMONCONTROLSEX),ICC_STANDARD_CLASSES};
    if(!InitCommonControlsEx(&controls)) return Choice::Error;
    const TASKDIALOG_BUTTON buttons[]={
        {IDYES,InstallerText(L"Install",L"설치",L"インストール")},
        {IDCANCEL,InstallerText(L"Cancel",L"취소",L"キャンセル")}
    };
    TASKDIALOGCONFIG dialog{};
    dialog.cbSize=sizeof(dialog);
    dialog.dwFlags=TDF_ALLOW_DIALOG_CANCELLATION;
    dialog.pszWindowTitle=Title;
    dialog.pszMainInstruction=ConfirmInstall;
    dialog.pszContent=InstallDetails;
    dialog.pszVerificationText=BrowserOption;
    dialog.pButtons=buttons;
    dialog.cButtons=ARRAYSIZE(buttons);
    dialog.nDefaultButton=IDCANCEL;
    dialog.cxWidth=300;
    int button=IDCANCEL;
    BOOL checked=FALSE;
    const auto hr=TaskDialogIndirect(&dialog,&button,nullptr,&checked);
    return Decision(hr,button,checked);
}

struct File {
    HANDLE h;
    ~File() { if(h!=INVALID_HANDLE_VALUE) CloseHandle(h); }
};
struct Payload {
    const BYTE* ptr;
    DWORD size;
};
Payload Resource(WORD id) {
    HRSRC resource=FindResourceW(nullptr,MAKEINTRESOURCEW(id),RT_RCDATA);
    Require(resource!=nullptr,FileError);
    const DWORD bytes=SizeofResource(nullptr,resource);
    HGLOBAL loaded=LoadResource(nullptr,resource);
    Require(loaded!=nullptr && bytes>2,FileError);
    const auto data=static_cast<const BYTE*>(LockResource(loaded));
    Require(data && data[0]=='M' && data[1]=='Z',FileError);
    return {data,bytes};
}
wstring ReadKnownDirectory(REFKNOWNFOLDERID id) {
    PWSTR name=nullptr;
    HRESULT hr=SHGetKnownFolderPath(id,KF_FLAG_DONT_VERIFY,nullptr,&name);
    wstring result=name?name:L"";
    CoTaskMemFree(name);
    Require(SUCCEEDED(hr) && !result.empty(),BadPath);
    return result;
}
wstring Unique() {
    GUID guid{};
    wchar_t name[42]{};
    Require(SUCCEEDED(CoCreateGuid(&guid)) && StringFromGUID2(guid,name,42)>0,FileError);
    return name;
}
bool Exists(const wstring& name,bool directory) {
    DWORD flags=GetFileAttributesW(name.c_str());
    if(flags==INVALID_FILE_ATTRIBUTES) {
        const DWORD e=GetLastError();
        Require(e==ERROR_FILE_NOT_FOUND || e==ERROR_PATH_NOT_FOUND,BadPath);
        return false;
    }
    Require(!(flags&FILE_ATTRIBUTE_REPARSE_POINT) &&
        ((flags&FILE_ATTRIBUTE_DIRECTORY)!=0)==directory,Conflict);
    return true;
}
void CheckParent(const wstring& path) {
    Require(path.size()>3 && path[1]==L':' && path[2]==L'\\' &&
        GetDriveTypeW(path.substr(0,3).c_str())==DRIVE_FIXED,BadPath);
    for(size_t i=3;i<path.size();) {
        size_t end=path.find(L'\\',i);
        const auto component=path.substr(i,end-i);
        Require(component!=L"." && component!=L".." && !component.empty() &&
            Exists(path.substr(0,end),true),BadPath);
        if(end==wstring::npos) break;
        i=end+1;
    }
}

void Extract(const wstring& dest,Payload source,bool& created) {
    File output{CreateFileW(dest.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr)};
    Require(output.h!=INVALID_HANDLE_VALUE,FileError);
    created=true;
    DWORD n=0;
    Require(WriteFile(output.h,source.ptr,source.size,&n,nullptr)!=FALSE &&
        n==source.size && FlushFileBuffers(output.h)!=FALSE,FileError);
}
bool SameBytes(const wstring& path,Payload source) {
    if(!Exists(path,false)) return false;
    File input{CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,
        FILE_FLAG_SEQUENTIAL_SCAN|FILE_FLAG_OPEN_REPARSE_POINT,nullptr)};
    LARGE_INTEGER length{};
    if(input.h==INVALID_HANDLE_VALUE || !GetFileSizeEx(input.h,&length) ||
       length.QuadPart!=static_cast<LONGLONG>(source.size)) return false;
    std::vector<BYTE> buffer(65536);
    for(DWORD pos=0;pos<source.size;) {
        const DWORD left=source.size-pos;
        const DWORD request=left>65536U?65536U:left;
        DWORD n=0;
        if(!ReadFile(input.h,buffer.data(),request,&n,nullptr) || n!=request ||
            std::memcmp(buffer.data(),source.ptr+pos,n)!=0) return false;
        pos+=n;
    }
    return true;
}

ComPtr<IShellLinkW> NewLink() {
    ComPtr<IShellLinkW> link;
    Require(SUCCEEDED(CoCreateInstance(CLSID_ShellLink,nullptr,CLSCTX_INPROC_SERVER,
        IID_PPV_ARGS(link.GetAddressOf()))),LinkError);
    return link;
}
void WriteLink(const wstring& name,const wstring& exe,const wstring& work) {
    auto link=NewLink();
    ComPtr<IPersistFile> file;
    Require(SUCCEEDED(link->SetPath(exe.c_str())) &&
        SUCCEEDED(link->SetWorkingDirectory(work.c_str())) &&
        SUCCEEDED(link->SetDescription(ShortcutDescription)) &&
        SUCCEEDED(link->SetIconLocation(exe.c_str(),0)) &&
        SUCCEEDED(link.As(&file)) && SUCCEEDED(file->Save(name.c_str(),TRUE)),LinkError);
}
bool Matches(const wstring& name,const wstring& exe,const wstring& work) {
    if(!Exists(name,false)) return false;
    auto link=NewLink();
    ComPtr<IPersistFile> file;
    constexpr int cap=32768;
    std::vector<wchar_t> buf(cap);
    return SUCCEEDED(link.As(&file)) && SUCCEEDED(file->Load(name.c_str(),STGM_READ)) &&
        link->GetPath(buf.data(),cap,nullptr,SLGP_RAWPATH)==S_OK && !_wcsicmp(buf.data(),exe.c_str()) &&
        SUCCEEDED(link->GetWorkingDirectory(buf.data(),cap)) && !_wcsicmp(buf.data(),work.c_str()) &&
        SUCCEEDED(link->GetArguments(buf.data(),cap)) && !buf[0];
}
enum class Action { StartHelper, ShowPet, PrepareBrowser, ShowGuide };
wstring CommandLine(const wstring& exe,Action action) {
    wstring args=L"\""+exe+L"\"";
    if(action==Action::PrepareBrowser) args+=L" --browser-enable";
    if(action==Action::ShowGuide) args+=L" --browser-guide";
    return args;
}
constexpr WORD ShowMode(Action action) noexcept {
    return action==Action::ShowGuide ? SW_SHOWNORMAL : action==Action::ShowPet ? SW_SHOWNOACTIVATE : SW_HIDE;
}
constexpr DWORD LaunchWait(Action action) noexcept {
    return action==Action::PrepareBrowser ? 15000U : action==Action::ShowGuide ? 0U : 400U;
}
constexpr bool LaunchSucceeded(Action action,DWORD wait,DWORD exitCode) noexcept {
    if(wait==WAIT_TIMEOUT) return action!=Action::PrepareBrowser;
    return wait==WAIT_OBJECT_0 && exitCode==0;
}
static_assert(LaunchSucceeded(Action::PrepareBrowser,WAIT_OBJECT_0,0));
static_assert(!LaunchSucceeded(Action::PrepareBrowser,WAIT_OBJECT_0,1));
static_assert(!LaunchSucceeded(Action::PrepareBrowser,WAIT_TIMEOUT,0));
static_assert(!LaunchSucceeded(Action::PrepareBrowser,WAIT_FAILED,0));
static_assert(ShowMode(Action::ShowGuide)==SW_SHOWNORMAL && LaunchWait(Action::ShowGuide)==0);
static_assert(LaunchSucceeded(Action::ShowGuide,WAIT_TIMEOUT,1));
static_assert(!LaunchSucceeded(Action::ShowGuide,WAIT_OBJECT_0,1));
static_assert(LaunchSucceeded(Action::StartHelper,WAIT_TIMEOUT,1));
static_assert(LaunchSucceeded(Action::ShowPet,WAIT_TIMEOUT,1));

bool Launch(const wstring& exe,const wstring& dir,Action action) {
    STARTUPINFOW startup{};
    startup.cb=sizeof(startup);
    startup.dwFlags=STARTF_USESHOWWINDOW;
    startup.wShowWindow=ShowMode(action);
    PROCESS_INFORMATION info{};
    auto args=CommandLine(exe,action);
    if(!CreateProcessW(exe.c_str(),args.data(),nullptr,nullptr,FALSE,0,nullptr,
        dir.c_str(),&startup,&info)) return false;
    CloseHandle(info.hThread);
    File process{info.hProcess};
    const DWORD wait=WaitForSingleObject(process.h,LaunchWait(action));
    DWORD exitCode=1;
    if(wait==WAIT_OBJECT_0 && !GetExitCodeProcess(process.h,&exitCode)) return false;
    return LaunchSucceeded(action,wait,exitCode);
}

// A transaction owns only paths successfully created by this invocation. Never
// replace an existing file and never clean up someone else's directory contents.
struct Install {
    const wstring programs,startup,app,pet,helper,shortcut,stage;
    const Payload petData=Resource(101),helperData=Resource(102);
    bool madePrograms=false,madeStartup=false,madeApp=false,madePet=false,
         madeHelper=false,madeShortcut=false,madeStage=false,keep=false;
    Install(const wstring& local,const wstring& start) :
        programs(local+L"\\Programs"),startup(start),app(programs+L"\\Codex_Buddy"),
        pet(app+L"\\Codex_Buddy.exe"),helper(app+L"\\Codex_Buddy_Link.exe"),
        shortcut(startup+L"\\Codex_Buddy_Link.lnk"),stage(app+L"\\"+Unique()+L".lnk") {}
    ~Install() {
        if(keep) return;
        if(madeShortcut) DeleteFileW(shortcut.c_str());
        if(madeStage) DeleteFileW(stage.c_str());
        if(madeHelper) DeleteFileW(helper.c_str());
        if(madePet) DeleteFileW(pet.c_str());
        if(madeApp) RemoveDirectoryW(app.c_str());
        if(madeStartup) RemoveDirectoryW(startup.c_str());
        if(madePrograms) RemoveDirectoryW(programs.c_str());
    }
    static void Make(const wstring& dir,bool& flag) {
        Require(CreateDirectoryW(dir.c_str(),nullptr)!=FALSE,BadPath);
        flag=true;
    }
    bool Identical() const {
        return SameBytes(pet,petData) && SameBytes(helper,helperData) && Matches(shortcut,helper,app);
    }
    void Prepare() {
        CheckParent(programs.substr(0,programs.find_last_of(L'\\')));
        CheckParent(startup.substr(0,startup.find_last_of(L'\\')));
        const bool existingPrograms=Exists(programs,true),existingStartup=Exists(startup,true);
        if(Exists(app,true) || Exists(shortcut,false)) {
            Require(Identical(),Conflict);
            return;
        }
        if(!existingPrograms) Make(programs,madePrograms);
        if(!existingStartup) Make(startup,madeStartup);
        Make(app,madeApp);
        Extract(pet,petData,madePet);
        Extract(helper,helperData,madeHelper);
        Require(SameBytes(pet,petData) && SameBytes(helper,helperData),FileError);
        Require(!Exists(stage,false),Conflict);
        madeStage=true;
        WriteLink(stage,helper,app);
        Require(MoveFileW(stage.c_str(),shortcut.c_str())!=FALSE,LinkError);
        madeStage=false;
        madeShortcut=true;
        Require(Matches(shortcut,helper,app),LinkError);
    }
    template<class Runner,class Prompt,class Warning>
    void Finish(bool web,Runner run,Prompt ask,Warning warn) {
        Require(run(helper,app,Action::StartHelper),StartError);
        // Optional configuration cannot roll back a successful installation.
        keep=true;
        auto optional=[&](Action action) {
            try { return run(pet,app,action); }
            catch(...) { return false; }
        };
        const bool ready=web && optional(Action::PrepareBrowser);
        const bool show=ask(!web ? InstallComplete : ready ? BrowserPrepared : BrowserWarning,web && !ready);
        if(show && !optional(Action::ShowPet)) warn(ShowError);
        // The guide owns its own window. Start once after the final prompt,
        // even if the user chose not to show the character.
        if(ready && !optional(Action::ShowGuide)) warn(GuideError);
    }
};

void CheckOptions(Install& setup) {
    Require(CommandLine(setup.pet,Action::PrepareBrowser)==L"\""+setup.pet+L"\" --browser-enable" &&
        CommandLine(setup.pet,Action::ShowGuide)==L"\""+setup.pet+L"\" --browser-guide" &&
        CommandLine(setup.helper,Action::StartHelper)==L"\""+setup.helper+L"\"" &&
        CommandLine(setup.pet,Action::ShowPet)==L"\""+setup.pet+L"\"",FileError);
    // Only the second, non-owning transaction is exercised. Never run the real app.
    auto simulate=[&](bool web,bool prepared,bool show,bool shown,bool guideStarted) {
        setup.keep=false;
        int prompts=0,showErrors=0,guideErrors=0;
        bool valid=true;
        std::vector<Action> actual,expected{Action::StartHelper};
        if(web) expected.push_back(Action::PrepareBrowser);
        if(show) expected.push_back(Action::ShowPet);
        if(web && prepared) expected.push_back(Action::ShowGuide);
        setup.Finish(web,[&](const wstring& exe,const wstring& dir,Action action) {
            actual.push_back(action);
            const bool helper=action==Action::StartHelper;
            valid=valid && dir==setup.app && exe==(helper ? setup.helper : setup.pet) &&
                setup.keep!=helper && prompts==((helper || action==Action::PrepareBrowser) ? 0 : 1);
            switch(action) {
                case Action::StartHelper:return true;
                case Action::PrepareBrowser:return prepared;
                case Action::ShowPet:return shown;
                case Action::ShowGuide:return guideStarted;
            }
            return false;
        },[&](const wchar_t* message,bool warning) {
            ++prompts;
            valid=valid && message==(!web ? InstallComplete : prepared ? BrowserPrepared : BrowserWarning)
                && warning==(web && !prepared);
            return show;
        },[&](const wchar_t* message) {
            if(message==ShowError) ++showErrors;
            else if(message==GuideError) ++guideErrors;
            else valid=false;
        });
        Require(valid && setup.keep && prompts==1 && actual==expected &&
            showErrors==(show && !shown ? 1 : 0) &&
            guideErrors==(web && prepared && !guideStarted ? 1 : 0),FileError);
    };
    for(bool show : {false,true}) {
        simulate(false,false,show,true,true);
        simulate(true,true,show,true,true);
        simulate(true,false,show,true,true);
    }
    simulate(true,true,true,false,true);
    simulate(true,true,true,true,false);
}

int SelfTest() {
    wchar_t temp[MAX_PATH+1]{};
    DWORD n=GetTempPathW(MAX_PATH+1,temp);
    Require(n && n<=MAX_PATH,FileError);
    const wstring dir=wstring(temp)+L"Codex_Buddy_"+Unique();
    Require(CreateDirectoryW(dir.c_str(),nullptr)!=FALSE,FileError);
    try {
        Install first(dir,dir+L"\\Startup");
        first.Prepare();
        Require(first.madeApp && first.madePet && first.madeHelper && first.madeShortcut,FileError);
        Install again(dir,dir+L"\\Startup");
        again.Prepare();
        Require(!again.madeApp && !again.madeShortcut,Conflict);
        CheckOptions(again);
    } catch(...) { RemoveDirectoryW(dir.c_str()); throw; }
    Require(RemoveDirectoryW(dir.c_str())!=FALSE,FileError);
    return 0;
}
}

int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR args,int) {
    const bool test=wcscmp(args,L"--self-test")==0;
    const bool probe=wcscmp(args,L"--test-install-dialog")==0;
    if(*args && !test && !probe) return 2;
    if(FAILED(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED))) {
        if(!test && !probe) MessageBoxW(nullptr,InitError,Title,MB_OK|MB_ICONERROR);
        return 3;
    }
    const Choice choice=test ? Choice::InstallOnly : AskToInstall();
    if(probe || choice==Choice::Cancel || choice==Choice::Error) {
        if(!probe && choice==Choice::Error) MessageBoxW(nullptr,InitError,Title,MB_OK|MB_ICONERROR);
        CoUninitialize();
        return !probe && choice==Choice::Cancel ? 0 : static_cast<int>(choice);
    }
    int result=1;
    try {
        if(test) result=SelfTest();
        else {
            Install setup(ReadKnownDirectory(FOLDERID_LocalAppData),ReadKnownDirectory(FOLDERID_Startup));
            setup.Prepare();
            setup.Finish(choice==Choice::InstallWithWeb,Launch,[](const wchar_t* message,bool warning) {
                return MessageBoxW(nullptr,message,Title,
                    MB_YESNO|(warning ? MB_ICONWARNING : MB_ICONINFORMATION))==IDYES;
            },[](const wchar_t* message) {
                MessageBoxW(nullptr,message,Title,MB_OK|MB_ICONWARNING);
            });
            result=0;
        }
    } catch(const wchar_t* message) {
        if(!test) MessageBoxW(nullptr,message,Title,MB_OK|MB_ICONERROR);
        else result=message==BadPath?11:message==FileError?12:message==LinkError?13:message==Conflict?14:15;
    } catch(...) {
        if(!test) MessageBoxW(nullptr,FileError,Title,MB_OK|MB_ICONERROR);
    }
    CoUninitialize();
    return result;
}
