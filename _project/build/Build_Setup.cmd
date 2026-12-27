@echo off
setlocal
if not exist ".build\link\LinkVersion.h" exit /b 1
if not exist ".build\publish\Codex_Buddy_Link.exe" exit /b 1
if not exist ".build\portable\Codex_Buddy.exe" exit /b 1
if not exist ".build\setup" mkdir ".build\setup" || exit /b 1
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%vswhere%" exit /b 2
set "vs="
for /f "usebackq tokens=*" %%i in (`"%vswhere%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
if not defined vs exit /b 2
call "%vs%\Common7\Tools\VsDevCmd.bat" -no_logo -arch=amd64 -host_arch=amd64 || exit /b 1
set "icon="
if exist "_project\local\Codex_Buddy.ico" set "icon=/d BUDDY_LOCAL_ICON"
rc.exe /nologo %icon% /i .build\link /fo .build\setup\Setup.res _project\setup\Setup.rc || exit /b 1
cl.exe /nologo /std:c++17 /utf-8 /EHsc /MT /W4 /WX /O2 /DUNICODE /D_UNICODE /Fo.build\setup\Setup.obj _project\setup\Setup.cpp .build\setup\Setup.res /Fe.build\setup\Codex_Buddy_Setup.exe /link /SUBSYSTEM:WINDOWS /MANIFEST:EMBED /MANIFESTUAC:"level='asInvoker' uiAccess='false'" /MANIFESTDEPENDENCY:"type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'" comctl32.lib shell32.lib ole32.lib uuid.lib user32.lib || exit /b 1
exit /b 0
