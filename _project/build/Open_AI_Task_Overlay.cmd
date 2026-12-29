@echo off
setlocal
set "buddy=%LOCALAPPDATA%\Programs\Codex_Buddy\Codex_Buddy.exe"
if not exist "%buddy%" (
    echo Install AI Task Overlay first using AI_Task_Overlay_Setup.exe.
    pause
    exit /b 1
)
start "" "%buddy%"
exit /b 0
