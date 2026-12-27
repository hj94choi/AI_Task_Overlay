#include "Link.h"
#include <shlobj.h>
#include <cstdio>
#include <cwchar>

namespace {
constexpr wchar_t StopName[] = L"Local\\Codex_Buddy_Link_Stop";
constexpr wchar_t WebStopName[] = L"Local\\Codex_Buddy_Web_Stop";
constexpr wchar_t Unique[] = L"Local\\Codex_Buddy_Link_Instance";

void StartWeb(const std::wstring& file) {
    PWSTR local=nullptr;
    if(SUCCEEDED(SHGetKnownFolderPath(FOLDERID_LocalAppData,KF_FLAG_DONT_VERIFY,nullptr,&local)) && local)
        buddy::StartWebIfEnabled(local,file);
    CoTaskMemFree(local);
}

int Probe() {
    HANDLE host=buddy::FindCodex();
    HANDLE pet=OpenEventW(SYNCHRONIZE,FALSE,L"Local\\Codex_Buddy_Desktop_Ready");
    HANDLE monitor=OpenMutexW(SYNCHRONIZE,FALSE,Unique);
    const bool ready=pet && WaitForSingleObject(pet,0)==WAIT_OBJECT_0;
    char status[180]{};
    const int length=sprintf_s(status,"desktop_pid=%lu link=%d overlay_ready=%d detector_tests=%d\r\n",
        host?GetProcessId(host):0UL,monitor?1:0,ready?1:0,buddy::DetectionTests()?1:0);
    DWORD written=0;
    if(length>0) WriteFile(GetStdHandle(STD_OUTPUT_HANDLE),status,static_cast<DWORD>(length),&written,nullptr);
    if(host) CloseHandle(host);
    if(pet) CloseHandle(pet);
    if(monitor) CloseHandle(monitor);
    return host?0:1;
}
}

int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR args,int) {
    if(wcscmp(args,L"--status")==0) return Probe();
    if(wcscmp(args,L"--stop")==0) return buddy::SignalStops(StopName,WebStopName)?0:2;
    if(*args!=0) return 2;
    wchar_t path[32768]{};
    const DWORD n=GetModuleFileNameW(nullptr,path,ARRAYSIZE(path));
    if(!n || n>=ARRAYSIZE(path)) return 3;
    std::wstring file(path,n);
    file.resize(file.find_last_of(L'\\')+1);
    file+=L"Codex_Buddy.exe";
    if(GetFileAttributesW(file.c_str())==INVALID_FILE_ATTRIBUTES) return 3;
    HANDLE mutex=CreateMutexW(nullptr,TRUE,Unique);
    const DWORD error=GetLastError();
    if(!mutex) return 4;
    if(error==ERROR_ALREADY_EXISTS) {CloseHandle(mutex);return 0;}
    HANDLE stop=CreateEventW(nullptr,TRUE,FALSE,StopName);
    // Once per link lifetime, outside the Codex attach/replacement loop.
    if(stop && WaitForSingleObject(stop,0)==WAIT_TIMEOUT) StartWeb(file);
    const int result=stop?buddy::Watch(stop,buddy::FindCodex,file,1800):5;
    if(stop) CloseHandle(stop);
    ReleaseMutex(mutex);
    CloseHandle(mutex);
    return result;
}
