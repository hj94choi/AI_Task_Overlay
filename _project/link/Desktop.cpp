#include "Link.h"
#include <appmodel.h>
#include <tlhelp32.h>
#include <algorithm>
#include <vector>
#include <string_view>

namespace buddy {
namespace {
constexpr wchar_t Family[] = L"OpenAI.Codex_2p2nqsd0c76g0";
struct Candidate {
    DWORD id, parent;
    ULONGLONG started;
};

bool Eligible(DWORD session,DWORD wanted,const wchar_t* family,std::wstring_view path) {
    if (session!=wanted || _wcsicmp(family,Family)!=0) return false;
    for (std::wstring_view suffix : {L"\\app\\ChatGPT.exe",L"\\app\\Codex.exe"}) {
        if (path.size()>=suffix.size() &&
            _wcsnicmp(path.data()+path.size()-suffix.size(),suffix.data(),suffix.size())==0)
            return true;
    }
    return false;
}

bool Owns(const Candidate& root, const Candidate& child) {
    return root.id==child.parent && root.started<=child.started && root.id!=child.id;
}

DWORD Root(const std::vector<Candidate>& all) {
    // Codex Desktop is an Electron process tree. The root has children running
    // the same signed package executable. No window title or command line needed.
    for (const auto& item : all) {
        if (std::any_of(all.begin(),all.end(),[&](auto& p){return Owns(p,item);})) continue;
        if (std::any_of(all.begin(),all.end(),[&](auto& c){return Owns(item,c);})) return item.id;
    }
    return 0;
}
}

HANDLE FindCodex() {
    DWORD session=0;
    if(!ProcessIdToSessionId(GetCurrentProcessId(),&session)) return nullptr;
    HANDLE snapshot=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);
    if(snapshot==INVALID_HANDLE_VALUE) return nullptr;
    PROCESSENTRY32W row{};
    row.dwSize=sizeof row;
    std::vector<Candidate> apps;
    std::vector<HANDLE> handles;
    if(Process32FirstW(snapshot,&row)) do {
        if (_wcsicmp(row.szExeFile,L"ChatGPT.exe") && _wcsicmp(row.szExeFile,L"Codex.exe")) continue;
        DWORD sid=0;
        if(!ProcessIdToSessionId(row.th32ProcessID,&sid) || sid!=session) continue;
        HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|SYNCHRONIZE,FALSE,row.th32ProcessID);
        if(!process) continue;
        wchar_t family[PACKAGE_FAMILY_NAME_MAX_LENGTH+1]{}, image[1024]{};
        UINT32 capacity=ARRAYSIZE(family);
        DWORD length=ARRAYSIZE(image);
        FILETIME birth{},exited{},kernel{},user{};
        if(GetPackageFamilyName(process,&capacity,family)==ERROR_SUCCESS &&
           QueryFullProcessImageNameW(process,0,image,&length) &&
           Eligible(sid,session,family,image) && GetProcessTimes(process,&birth,&exited,&kernel,&user) &&
           WaitForSingleObject(process,0)==WAIT_TIMEOUT) {
            apps.push_back({row.th32ProcessID,row.th32ParentProcessID,
                            (ULONGLONG(birth.dwHighDateTime)<<32) | birth.dwLowDateTime});
            handles.push_back(process);
        } else CloseHandle(process);
    } while(Process32NextW(snapshot,&row));
    CloseHandle(snapshot);
    const auto id=Root(apps);
    HANDLE main=nullptr;
    for(size_t i=0;i<apps.size();i++) {
        if (apps[i].id==id) main=handles[i]; else CloseHandle(handles[i]);
    }
    return main;
}

bool DetectionTests() {
    constexpr auto app = L"C:\\WindowsApps\\OpenAI.Codex_123\\app\\ChatGPT.exe";
    return Eligible(1,1,Family,app) &&
           Eligible(2,2,Family,L"C:\\WindowsApps\\OpenAI.Codex_999\\app\\Codex.exe") &&
           !Eligible(1,2,Family,app) &&
           !Eligible(1,1,L"OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0",app) &&
           !Eligible(1,1,Family,L"C:\\WindowsApps\\OpenAI.Codex_123\\app\\resources\\codex.exe") &&
           Root({})==0 && Root({{8,1,10}})==0 &&
           Root({{12,8,12},{21,12,13},{8,1,10}})==8 &&
           Root({{12,8,12},{14,8,15}})==0 &&
           Root({{12,8,12},{8,1,25}})==0;
}
}
