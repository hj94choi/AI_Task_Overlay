@echo off
setlocal
if not exist ".build\link" mkdir ".build\link" || exit /b 1
if not exist ".build\publish" mkdir ".build\publish" || exit /b 1
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%vswhere%" exit /b 2
set "vs="
for /f "usebackq tokens=*" %%i in (`"%vswhere%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
if not defined vs exit /b 2
call "%vs%\Common7\Tools\VsDevCmd.bat" -no_logo -arch=amd64 -host_arch=amd64 || exit /b 1
set "ver="
for /f "tokens=3 delims=<>" %%i in ('findstr /C:"<Version>" Codex_Buddy.csproj') do set "ver=%%i"
if not defined ver exit /b 1
> ".build\link\LinkVersion.h" echo #define LINK_VERSION %ver:.=,%
>> ".build\link\LinkVersion.h" echo #define LINK_LABEL "%ver%"
set "icon="
if exist "_project\local\Codex_Buddy.ico" set "icon=/d BUDDY_LOCAL_ICON"
rc.exe /nologo %icon% /i .build\link /fo .build\link\Link.res _project\link\Link.rc || exit /b 1
set "opts=/nologo /std:c++17 /utf-8 /EHsc /MT /W4 /WX /O2 /DUNICODE /D_UNICODE /Fo.build\link\\"
cl.exe %opts% _project\link\Desktop.cpp _project\link\Link.cpp _project\link\Main.cpp .build\link\Link.res /Fe.build\publish\Codex_Buddy_Link.exe /link /SUBSYSTEM:WINDOWS shell32.lib ole32.lib uuid.lib || exit /b 1
if "%~1"=="main" exit /b 0
cl.exe %opts% _project\link\LinkTest.cpp .build\link\Link.obj .build\link\Desktop.obj /Fe.build\link\LinkTest.exe || exit /b 1
".build\link\LinkTest.exe" --web || exit /b 1
exit /b 0
