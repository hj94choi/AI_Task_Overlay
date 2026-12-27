#include "Link.h"
#include <tlhelp32.h>
#include <atomic>
#include <cstdio>
#include <cwchar>
#include <stdexcept>
#include <utility>

namespace {
constexpr wchar_t mutexName[] = L"Local\\Codex_Buddy_Desktop";
constexpr wchar_t readyName[] = L"Local\\Codex_Buddy_Desktop_Ready";
constexpr wchar_t exitName[] = L"Local\\Codex_Buddy_Desktop_Exit";
constexpr DWORD pollMs = 40;

struct Handle {
    HANDLE value;
    explicit Handle(HANDLE h = nullptr) : value(h == INVALID_HANDLE_VALUE ? nullptr : h) {}
    ~Handle() { if (value) CloseHandle(value); }
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
    Handle(Handle&& h) noexcept : value(std::exchange(h.value, nullptr)) {}
};

void require(bool ok, const char* reason) {
    if (!ok) throw std::runtime_error(reason);
}

// Slot zero means no host. Each subsequent slot is a distinct host lifetime.
Handle host[5];
Handle stop;
std::atomic<unsigned> current{0}, observed[5]{{0}, {0}, {0}, {0}, {0}};
std::atomic<bool> duplicateError{false};
DWORD session = 0;
std::wstring overlay;
ULONGLONG deadline = 0;

unsigned webLaunches=0;
BOOL WINAPI captureLaunch(LPCWSTR file,LPWSTR command,LPSECURITY_ATTRIBUTES,LPSECURITY_ATTRIBUTES,
                          BOOL inherit,DWORD flags,LPVOID,LPCWSTR folder,LPSTARTUPINFOW startup,
                          LPPROCESS_INFORMATION) {
    ++webLaunches;
    require(file && overlay==file && command && L"\""+overlay+L"\" --web-watch"==command,
            "wrong web executable or arguments");
    require(folder && overlay.substr(0,overlay.find_last_of(L'\\'))==folder && !inherit &&
            (flags&CREATE_NO_WINDOW) && (startup->dwFlags&STARTF_USESHOWWINDOW) && startup->wShowWindow==SW_HIDE,
            "web watcher must start hidden with its own working directory");
    return TRUE; // Never launch a real watcher or open a browser in this mode.
}

int webTest() {
    std::wstring module(32768,L'\0');
    const DWORD length=GetModuleFileNameW(nullptr,module.data(),static_cast<DWORD>(module.size()));
    require(length && length<module.size(),"test executable location");
    module.resize(length);
    const auto suffix=std::to_wstring(GetCurrentProcessId())+L"-"+std::to_wstring(GetTickCount64());
    const auto root=module.substr(0,module.find_last_of(L'\\'))+L"\\Web test "+suffix;
    const auto folder=root+L"\\Codex_Buddy";
    const auto marker=folder+L"\\web-enabled.txt";
    overlay=folder+L"\\Codex_Buddy.exe";
    require(CreateDirectoryW(root.c_str(),nullptr)!=FALSE,"fresh test profile");
    require(CreateDirectoryW(folder.c_str(),nullptr)!=FALSE,"fresh test settings folder");
    require(!buddy::StartWebIfEnabled(root,overlay,captureLaunch),"web must default to off");
    for(const auto& data : {std::string(),std::string("0"),std::string("1\n"),std::string("1\0",2),
                            std::string("\xef\xbb\xbf" "1"),std::string("1")}) {
        {
            Handle output(CreateFileW(marker.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr));
            const DWORD size=static_cast<DWORD>(data.size());
            DWORD written=0;
            require(output.value && WriteFile(output.value,data.data(),size,&written,nullptr) && written==size,
                    "writing synthetic marker");
        }
        const bool launched=buddy::StartWebIfEnabled(root,overlay,captureLaunch);
        require(DeleteFileW(marker.c_str())!=FALSE,"marker handle leaked");
        require(launched==(data=="1"),"only an exact one-byte opt-in is valid");
    }
    require(webLaunches==1,"unexpected web launch count");
    require(RemoveDirectoryW(folder.c_str()) && RemoveDirectoryW(root.c_str()),"cleaning test profile");

    // Distinct fixture names, never the real link, desktop or watcher events.
    const auto link=L"Local\\BuddyFixtureLink_"+suffix, web=L"Local\\BuddyFixtureWeb_"+suffix;
    require(buddy::SignalStops(link.c_str(),web.c_str()),"absent helpers");
    Handle watcher(CreateEventW(nullptr,FALSE,FALSE,web.c_str()));
    require(watcher.value && GetLastError()!=ERROR_ALREADY_EXISTS,"fresh web test event");
    require(buddy::SignalStops(link.c_str(),web.c_str()) &&
            WaitForSingleObject(watcher.value,0)==WAIT_OBJECT_0 && WaitForSingleObject(watcher.value,0)==WAIT_TIMEOUT,
            "web stop with no link and automatic reset");
    Handle helper(CreateEventW(nullptr,TRUE,FALSE,link.c_str()));
    require(helper.value && GetLastError()!=ERROR_ALREADY_EXISTS,"fresh link test event");
    require(buddy::SignalStops(link.c_str(),web.c_str()) && WaitForSingleObject(helper.value,0)==WAIT_OBJECT_0 &&
            WaitForSingleObject(watcher.value,0)==WAIT_OBJECT_0,"stop both helpers");
    std::puts("PASS web opt-in, hidden launch arguments and independent stop signals (synthetic)");
    return 0;
}

HANDLE findDesktop() {
    const auto index = current.load();
    HANDLE copy = nullptr;
    if (index && !DuplicateHandle(GetCurrentProcess(), host[index].value, GetCurrentProcess(),
                                 &copy, SYNCHRONIZE, FALSE, 0))
        duplicateError = true;
    ++observed[index];
    return copy;
}

DWORD WINAPI runWatch(void*) {
    return static_cast<DWORD>(buddy::Watch(stop.value, findDesktop, overlay, pollMs));
}

template<class Predicate>
void until(Predicate condition, DWORD limit, const char* failure) {
    const auto end = GetTickCount64() + limit;
    while (!condition()) {
        const auto now = GetTickCount64();
        require(now < end && now < deadline, failure);
        Sleep(20);
    }
}

void changeHost(unsigned next) {
    const unsigned old = current.exchange(next);
    if (old) require(SetEvent(host[old].value) != FALSE, "signaling simulated host exit");
}

bool overlayExists() {
    Handle mutex(OpenMutexW(SYNCHRONIZE, FALSE, mutexName));
    if (mutex.value) return true;
    require(GetLastError() == ERROR_FILE_NOT_FOUND, "cannot safely check desktop mutex");
    return false;
}

// Never use an executable name alone to authorize sending an exit signal.
// Reject foreign instances in this session, including a second one mid-test.
Handle stagedChild() {
    Handle list(CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0));
    require(list.value != nullptr, "process list unavailable");
    PROCESSENTRY32W item{};
    item.dwSize = sizeof(item);
    require(Process32FirstW(list.value, &item) != FALSE, "empty process snapshot");
    Handle result;
    do {
        if (_wcsicmp(item.szExeFile, L"Codex_Buddy.exe") != 0) continue;
        DWORD ownerSession = 0;
        if (!ProcessIdToSessionId(item.th32ProcessID, &ownerSession)) {
            require(GetLastError() == ERROR_INVALID_PARAMETER, "cannot identify overlay session");
            continue; // already exited
        }
        if (ownerSession != session) continue;
        require(item.th32ParentProcessID == GetCurrentProcessId(),
                "another overlay is present; leave it untouched");
        Handle process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, item.th32ProcessID));
        if (!process.value && GetLastError() == ERROR_INVALID_PARAMETER) continue;
        require(process.value != nullptr, "cannot inspect staged process");
        if (WaitForSingleObject(process.value, 0) == WAIT_OBJECT_0) continue;
        std::wstring path(32768, L'\0');
        DWORD length = static_cast<DWORD>(path.size());
        require(QueryFullProcessImageNameW(process.value, 0, path.data(), &length) != FALSE &&
                _wcsicmp(path.c_str(), overlay.c_str()) == 0, "wrong staged image path");
        require(!result.value, "duplicate overlay process");
        result.value = std::exchange(process.value, nullptr);
    } while (Process32NextW(list.value, &item));
    require(GetLastError() == ERROR_NO_MORE_FILES, "incomplete process list");
    return result;
}

bool ready() {
    Handle event(OpenEventW(SYNCHRONIZE, FALSE, readyName));
    return event.value && WaitForSingleObject(event.value, 0) == WAIT_OBJECT_0;
}

Handle launch(unsigned index) {
    require(!overlayExists() && !stagedChild().value, "expected an empty desktop before launch");
    changeHost(index);
    Handle child;
    until([&] {
        if (!child.value) {
            auto found = stagedChild();
            child.value = std::exchange(found.value, nullptr);
        }
        if (!child.value) return false;
        require(WaitForSingleObject(child.value, 0) == WAIT_TIMEOUT, "overlay exited before Shown");
        return overlayExists() && ready();
    }, 6500, "no verified ready overlay");
    require(observed[index] > 0 && !duplicateError, "fake host not observed");
    return child;
}

void requestExit(const Handle& child) {
    Handle signal(OpenEventW(EVENT_MODIFY_STATE, FALSE, exitName));
    auto owned = stagedChild();
    require(signal.value && owned.value && GetProcessId(owned.value) == GetProcessId(child.value) &&
            ready() && overlayExists() && WaitForSingleObject(child.value, 0) == WAIT_TIMEOUT,
            "refusing to signal an unverified overlay");
    require(SetEvent(signal.value) != FALSE, "requesting graceful overlay exit");
}

void exited(const Handle& child) {
    until([&] { return WaitForSingleObject(child.value, 0) == WAIT_OBJECT_0; },
          3500, "overlay did not exit");
    DWORD code = STILL_ACTIVE;
    require(GetExitCodeProcess(child.value, &code) && code == 0, "overlay exit code was not zero");
    require(!overlayExists() && !ready(), "overlay still registered after exit");
}

void lastHostExit(const Handle& child) {
    const auto idleReads = observed[0].load();
    changeHost(0);
    exited(child);
    until([&] { return observed[0] > idleReads; }, 1500, "watcher did not observe no host");
}

void exercise(HANDLE worker) {
    until([] { return observed[0] >= 2; }, 1500, "idle host check");
    require(!overlayExists() && !stagedChild().value, "launched without a host");
    std::puts("PASS no host");

    auto first = launch(1);
    changeHost(2);
    until([] { return observed[2] > 0; }, 1800, "replacement host not detected");
    Sleep(160);
    require(WaitForSingleObject(first.value, 0) == WAIT_TIMEOUT && ready() &&
            GetProcessId(stagedChild().value) == GetProcessId(first.value),
            "host replacement must retain the same visible child");
    lastHostExit(first);
    std::puts("PASS shown, replacement host, final host exit code 0");

    auto second = launch(3);
    // Let the watcher observe Shown before emulating a user's quit. Keep
    // the host alive longer than the retry interval for a failed launch.
    Sleep(150);
    requestExit(second); // Same graceful UI shutdown while the host remains alive.
    exited(second);
    for (int i = 0; i < 32; ++i) {
        require(WaitForSingleObject(worker, pollMs) == WAIT_TIMEOUT, "worker left after manual quit");
        require(!overlayExists() && !stagedChild().value, "relaunched within the same host lifetime");
    }
    const auto idleReads = observed[0].load();
    changeHost(0);
    until([&] { return observed[0] > idleReads; }, 1800, "manual-quit suppression did not clear");
    std::puts("PASS graceful manual-quit simulation, same-host relaunch suppressed");

    auto third = launch(4);
    lastHostExit(third);
    require(!duplicateError && WaitForSingleObject(worker, 0) == WAIT_TIMEOUT, "watcher not alive");
    std::puts("PASS new host after manual quit, exit code 0");
}
} // namespace

int wmain(int argc, wchar_t** argv) {
    Handle worker;
    try {
        if(argc==2 && wcscmp(argv[1],L"--web")==0) return webTest();
        deadline = GetTickCount64() + 19500;
        require(argc == 2, "usage: LinkTest.exe <full path to staged Codex_Buddy.exe>");
        overlay = argv[1];
        std::wstring fullName(32768, L'\0');
        const DWORD resolved = GetFullPathNameW(overlay.c_str(), static_cast<DWORD>(fullName.size()),
                                               fullName.data(), nullptr);
        require(resolved > 0 && resolved < fullName.size() && _wcsicmp(fullName.c_str(), overlay.c_str()) == 0,
                "pass an absolute staged executable path");
        const auto slash = overlay.find_last_of(L"\\/");
        require(slash != std::wstring::npos && _wcsicmp(overlay.c_str() + slash + 1, L"Codex_Buddy.exe") == 0 &&
                GetFileAttributesW(overlay.c_str()) != INVALID_FILE_ATTRIBUTES, "invalid overlay argument");
        require(ProcessIdToSessionId(GetCurrentProcessId(), &session) != FALSE, "missing logon session");
        require(!overlayExists() && !stagedChild().value, "existing overlay; test refused");
        require(buddy::DetectionTests(), "desktop detection checks");
        std::puts("PASS desktop detection checks");
        stop.value = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        require(stop.value != nullptr, "creating stop event");
        for (unsigned i = 1; i < 5; ++i) {
            host[i].value = CreateEventW(nullptr, TRUE, FALSE, nullptr);
            require(host[i].value != nullptr, "creating simulated host");
        }
        worker.value = CreateThread(nullptr, 0, runWatch, nullptr, 0, nullptr);
        require(worker.value != nullptr, "starting test worker");
        exercise(worker.value);
        require(SetEvent(stop.value) && WaitForSingleObject(worker.value, 1200) == WAIT_OBJECT_0,
                "stop did not release idle watcher");
        DWORD code = STILL_ACTIVE;
        require(GetExitCodeThread(worker.value, &code) && code == 0, "watcher returned an error");
        require(!overlayExists() && !stagedChild().value, "overlay survived test");
        std::puts("PASS idle stop, no remaining overlay");
        return 0;
    } catch (const std::exception& ex) {
        std::fprintf(stderr, "FAIL %s\n", ex.what());
        if (worker.value) {
            SetEvent(stop.value);
            WaitForSingleObject(worker.value, 1000);
            try {
                auto child = stagedChild();
                if (child.value) {
                    WaitForSingleObject(child.value, 350);
                    if (WaitForSingleObject(child.value, 0) == WAIT_TIMEOUT) {
                        requestExit(child);
                        WaitForSingleObject(child.value, 1400);
                    }
                }
            } catch (const std::exception& issue) {
                std::fprintf(stderr, "Cleanup skipped: %s\n", issue.what());
            }
        }
        return 1;
    }
}
