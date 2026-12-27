#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shlobj.h>
#include <wrl/client.h>
#include <cstring>
#include <cwchar>
#include <string>
#include <vector>

namespace {
using std::wstring;
using Microsoft::WRL::ComPtr;
constexpr wchar_t Title[]=L"Codex Buddy";
constexpr wchar_t Conflict[]=L"같은 이름의 폴더나 파일이 이미 있고 설치본과 다릅니다.\n기존 파일을 그대로 두었습니다. 먼저 기존 버전과 시작프로그램을 확인해 주세요.";
constexpr wchar_t BadPath[]=L"사용자 폴더를 확인할 수 없습니다. 로컬 디스크의 일반 폴더가 필요합니다.";
constexpr wchar_t FileError[]=L"파일을 저장하거나 확인하지 못했습니다. 디스크 공간과 폴더 권한을 확인해 주세요.";
constexpr wchar_t LinkError[]=L"시작프로그램 바로 가기를 만들거나 확인하지 못했습니다.";
constexpr wchar_t StartError[]=L"연결 도우미를 실행하지 못했습니다. Windows의 실행 허용 여부를 확인해 주세요.";

void Require(bool ok,const wchar_t* message) { if(!ok) throw message; }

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
        SUCCEEDED(link->SetDescription(L"Start and close Codex Buddy with Codex Desktop")) &&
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
void Launch(const wstring& exe,const wstring& dir,bool visible=false) {
    STARTUPINFOW startup{};
    startup.cb=sizeof(startup);
    startup.dwFlags=STARTF_USESHOWWINDOW;
    startup.wShowWindow=visible ? SW_SHOWNOACTIVATE : SW_HIDE;
    PROCESS_INFORMATION info{};
    wstring args=L"\""+exe+L"\"";
    Require(CreateProcessW(exe.c_str(),args.data(),nullptr,nullptr,FALSE,0,nullptr,
        dir.c_str(),&startup,&info)!=FALSE,StartError);
    CloseHandle(info.hThread);
    File process{info.hProcess};
    if(WaitForSingleObject(info.hProcess,400)==WAIT_OBJECT_0) {
        DWORD result=1;
        Require(GetExitCodeProcess(info.hProcess,&result)!=FALSE && !result,StartError);
    }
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
};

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
    } catch(...) { RemoveDirectoryW(dir.c_str()); throw; }
    Require(RemoveDirectoryW(dir.c_str())!=FALSE,FileError);
    return 0;
}
}

int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR args,int) {
    const bool test=wcscmp(args,L"--self-test")==0;
    if(*args && !test) return 2;
    if(!test && MessageBoxW(nullptr,
        L"현재 사용자에게 Codex Buddy를 설치할까요?\n\n"
        L"관리자 권한이나 인터넷 연결은 필요하지 않습니다. 로그인할 때 연결 도우미가 실행되도록 시작프로그램에 등록합니다.\n\n"
        L"Codex는 자동 감지합니다. 다른 AI는 설치 후 상태 표시의 ‘AI 연결’ 메뉴에서 선택할 수 있습니다.",
        Title,MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2)!=IDYES) return 0;
    if(FAILED(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED))) return 3;
    int result=1;
    try {
        if(test) result=SelfTest();
        else {
            Install setup(ReadKnownDirectory(FOLDERID_LocalAppData),ReadKnownDirectory(FOLDERID_Startup));
            setup.Prepare();
            Launch(setup.helper,setup.app);
            setup.keep=true;
            if(MessageBoxW(nullptr,L"설치가 완료되었습니다. 지금 캐릭터를 열까요?\n\n"
                L"상태 표시를 우클릭하면 ‘AI 연결’과 ‘설정 불러오기’가 있습니다.\n"
                L"Codex 데스크톱 앱은 실행할 때 자동으로 연결됩니다.",
                Title,MB_YESNO|MB_ICONINFORMATION)==IDYES) Launch(setup.pet,setup.app,true);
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
