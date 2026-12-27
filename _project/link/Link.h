#pragma once
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <string>

namespace buddy {
    bool StartWebIfEnabled(const std::wstring& local,const std::wstring& file,
                           decltype(&CreateProcessW) launch=CreateProcessW);
    bool SignalStops(const wchar_t* link,const wchar_t* web);
    // Caller transfers ownership of each non-null handle returned by findDesktop.
    int Watch(HANDLE stop, HANDLE (*findDesktop)(), const std::wstring& overlayPath, DWORD pollMs);
    HANDLE FindCodex();
    bool DetectionTests();
}
