@echo off
setlocal
set "DOTNET_CLI_HOME=%CD%\.build"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1"
set "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"
if not defined NUGET_PACKAGES set "NUGET_PACKAGES=%USERPROFILE%\.nuget\packages"
set "TEMP=%CD%\.build\temp"
set "TMP=%TEMP%"
if not exist "%TEMP%" mkdir "%TEMP%" || exit /b 1
set "app=.build\publish\Codex_Buddy.exe"
for %%F in (Desktop_Controls Desktop_Development Desktop_Interactions Interaction_Development Setup_Release Design_Observations) do (
    if exist "_build\%%F.json" del /q "_build\%%F.json"
    if exist "_build\%%F.json" exit /b 1
)
node --test _project\browser\Detect.test.cjs _project\browser\Worker.test.cjs || exit /b 1
python -I -B _project\build\Test_Package.py || exit /b 1
rem Generate the same companion icon for all targets, without loading the Windows user profile.
dotnet restore Codex_Buddy.csproj --configfile NuGet.Config -warnaserror || exit /b 1
dotnet build Codex_Buddy.csproj -c Release --no-restore --no-incremental -warnaserror -flp:logfile=.build\bootstrap.log -p:UseSharedCompilation=false -o .build\bootstrap || exit /b 1
dotnet .build\bootstrap\Codex_Buddy.dll --icon .build\AI_Task_Overlay.ico || exit /b 1
rem Recompile with the generated icon even if the bootstrap output is current.
dotnet clean Codex_Buddy.csproj -c Release -p:StockIcon=true -warnaserror -v:q || exit /b 1
dotnet publish Codex_Buddy.csproj -c Release --no-restore -warnaserror -flp:logfile=.build\publish.log -p:StockIcon=true -p:UseSharedCompilation=false -o .build\publish || exit /b 1
if not exist "%app%" exit /b 1
call "_project\build\Build_Link.cmd" || exit /b 1
if not exist ".build\publish\Codex_Buddy_Link.exe" exit /b 1
"%app%" --test || exit /b 1
"%app%" --window-test || exit /b 1
set "BUDDY_DESKTOP_BUILD=development"
"%app%" --guide-test .build\guide.png || exit /b 1
set "BUDDY_DESKTOP_BUILD="
"%app%" --preview .build\AI_Task_Overlay-Preview.png || exit /b 1
if /i "%~1"=="--lifecycle" (
    for %%X in ("%app%") do ".build\link\LinkTest.exe" "%%~fX" || exit /b 1
)
call "_project\build\Build_Portable.cmd" || exit /b 1
echo Verified both AI Task Overlay builds and installer
exit /b 0
