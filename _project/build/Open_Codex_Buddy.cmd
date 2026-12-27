@echo off
setlocal
set "buddy=%LOCALAPPDATA%\Programs\Codex_Buddy\Codex_Buddy.exe"
if not exist "%buddy%" (
    echo Install Codex Buddy first using Codex_Buddy_Setup.exe.
    pause
    exit /b 1
)
start "" "%buddy%"
exit /b 0
