#pragma once
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <string>

namespace buddy {
    // Caller transfers ownership of each non-null handle returned by findDesktop.
    int Watch(HANDLE stop, HANDLE (*findDesktop)(), const std::wstring& overlayPath, DWORD pollMs);
    HANDLE FindCodex();
    bool DetectionTests();
}
