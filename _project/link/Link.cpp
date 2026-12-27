#include "Link.h"
#include <utility>
#include <vector>

namespace buddy {
namespace {
constexpr wchar_t Ready[] = L"Local\\Codex_Buddy_Desktop_Ready";
constexpr wchar_t Exit[] = L"Local\\Codex_Buddy_Desktop_Exit";
constexpr wchar_t Instance[] = L"Local\\Codex_Buddy_Desktop";

struct Handle {
    HANDLE h;
    explicit Handle(HANDLE v = nullptr) : h(v) {}
    ~Handle() { if (h) CloseHandle(h); }
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
};

bool IsReady() {
    Handle ready(OpenEventW(SYNCHRONIZE, FALSE, Ready));
    if (!ready.h || WaitForSingleObject(ready.h, 0) != WAIT_OBJECT_0) return false;
    // A task from another AI may have opened Buddy before Codex started.
    Handle attached(OpenEventW(EVENT_MODIFY_STATE,FALSE,L"Local\\Codex_Buddy_Desktop_Attached"));
    if (attached.h) SetEvent(attached.h);
    return true;
}

// A normal second launch should restore a hidden pet. A background attach must
// preserve hide and click-through. Never pass a shell command or a user prompt.
bool Attach(HANDLE stop, const std::wstring& file) {
    if (IsReady()) return true;
    std::wstring command = L"\"" + file + L"\" --linked";
    auto folder = file.substr(0, file.find_last_of(L"\\/"));
    STARTUPINFOW startup{};
    startup.cb = sizeof startup;
    PROCESS_INFORMATION process{};
    if (!CreateProcessW(file.c_str(),command.data(),nullptr,nullptr,FALSE,
                        NORMAL_PRIORITY_CLASS,nullptr,folder.c_str(),&startup,&process)) return false;
    Handle child(process.hProcess), thread(process.hThread);
    HANDLE signals[] = {stop, child.h};
    const auto end = GetTickCount64()+15000;
    while (GetTickCount64()<end) {
        if (IsReady()) return true;
        const DWORD rc = WaitForMultipleObjects(2, signals, FALSE, 50);
        if (rc==WAIT_OBJECT_0 || rc==WAIT_FAILED) break;
        if (rc==WAIT_OBJECT_0+1) {
            // An explicit concurrent launch may have acquired the overlay mutex.
            Handle owner(OpenMutexW(SYNCHRONIZE,FALSE,Instance));
            if (!owner.h) break;
            if (WaitForSingleObject(stop,100)!=WAIT_TIMEOUT) break;
        }
    }
    return IsReady();
}

void EndOverlay(HANDLE stop) {
    // Also covers an explicit manual restart or a hidden overlay. Closing via
    // the UI message loop releases the tray icon and session watcher normally.
    Handle quit(OpenEventW(EVENT_MODIFY_STATE,FALSE,Exit));
    if (!quit.h || !SetEvent(quit.h)) return;
    const auto end = GetTickCount64()+6000;
    while (GetTickCount64()<end && WaitForSingleObject(stop,40)==WAIT_TIMEOUT) {
        Handle owner(OpenMutexW(SYNCHRONIZE,FALSE,Instance));
        if (!owner.h) break;
    }
}
}

bool StartWebIfEnabled(const std::wstring& local,const std::wstring& file,decltype(&CreateProcessW) launch) {
    const std::wstring folder=local+L"\\Codex_Buddy";
    const DWORD attrs=GetFileAttributesW(folder.c_str());
    if(attrs==INVALID_FILE_ATTRIBUTES || !(attrs&FILE_ATTRIBUTE_DIRECTORY) || (attrs&FILE_ATTRIBUTE_REPARSE_POINT))
        return false;
    const std::wstring path=folder+L"\\web-enabled.txt";
    {
        HANDLE raw=CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,
                               FILE_FLAG_OPEN_REPARSE_POINT,nullptr);
        if(raw==INVALID_HANDLE_VALUE) return false;
        Handle marker(raw);
        BY_HANDLE_FILE_INFORMATION info{};
        char flag=0;
        DWORD count=0;
        if(!GetFileInformationByHandle(raw,&info) || (info.dwFileAttributes&FILE_ATTRIBUTE_REPARSE_POINT) ||
           info.nFileSizeHigh || info.nFileSizeLow!=1 || !ReadFile(raw,&flag,1,&count,nullptr) ||
           count!=1 || flag!='1') return false;
    }
    // Independent of the overlay mutex, ready event and desktop lifetime.
    std::wstring command=L"\""+file+L"\" --web-watch";
    const auto working=file.substr(0,file.find_last_of(L"\\/"));
    STARTUPINFOW startup{};
    startup.cb=sizeof startup;
    startup.dwFlags=STARTF_USESHOWWINDOW;
    startup.wShowWindow=SW_HIDE;
    PROCESS_INFORMATION process{};
    if(!launch(file.c_str(),command.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,
               nullptr,working.c_str(),&startup,&process)) return false;
    Handle child(process.hProcess),thread(process.hThread);
    return true;
}

bool SignalStops(const wchar_t* link,const wchar_t* web) {
    // Either process may already be gone. Always try both signals.
    bool ok=true;
    for(const auto name : {link,web}) {
        Handle signal(OpenEventW(EVENT_MODIFY_STATE,FALSE,name));
        if(signal.h) {
            if(!SetEvent(signal.h)) ok=false;
        } else if(GetLastError()!=ERROR_FILE_NOT_FOUND) ok=false;
    }
    return ok;
}

int Watch(HANDLE stop,HANDLE (*findDesktop)(),const std::wstring& overlayPath,DWORD pollMs) {
    HANDLE found = nullptr;
    while (WaitForSingleObject(stop,0)==WAIT_TIMEOUT) {
        Handle desktop(found ? std::exchange(found,nullptr) : findDesktop());
        if (!desktop.h) {
            if (WaitForSingleObject(stop,pollMs)!=WAIT_TIMEOUT) break;
            continue;
        }
        HANDLE signals[] = {stop,desktop.h};
        if (WaitForMultipleObjects(2,signals,FALSE,0)!=WAIT_TIMEOUT) continue;
        // Start once per desktop lifetime. Closing the pet yourself is respected.
        for (int attempt=0;attempt<3;++attempt) {
            if (Attach(stop,overlayPath)) break;
            if (WaitForMultipleObjects(2,signals,FALSE,1000)!=WAIT_TIMEOUT) break;
        }
        const DWORD end = WaitForMultipleObjects(2,signals,FALSE,INFINITE);
        if (end==WAIT_OBJECT_0) return 0;
        if (end!=WAIT_OBJECT_0+1) return 4;
        // Only a signalled process handle means exit. Tray and minimize do not
        // release it. Recheck before closing in case a replacement is already up.
        if (WaitForSingleObject(stop,200)!=WAIT_TIMEOUT) break;
        found = findDesktop();
        if (!found) EndOverlay(stop);
    }
    if (found) CloseHandle(found);
    return 0;
}
}
