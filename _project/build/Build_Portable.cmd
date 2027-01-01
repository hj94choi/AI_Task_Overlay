@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0..\.." || exit /b 1
call :package
set "result=%errorlevel%"
popd
exit /b %result%

:package
rem Use the native helper and version header from the verified application build.
if not exist ".build\publish\Codex_Buddy_Link.exe" goto missing
if not exist ".build\link\LinkVersion.h" goto missing
set "DOTNET_CLI_HOME=%CD%\.build"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1"
set "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"
set "DOTNET_BUNDLE_EXTRACT_BASE_DIR=%CD%\.build\bundle"
if not defined NUGET_PACKAGES set "NUGET_PACKAGES=%USERPROFILE%\.nuget\packages"
set "TEMP=%CD%\.build\temp"
set "TMP=%TEMP%"
if not exist "%TEMP%" mkdir "%TEMP%" || exit /b 1
set "bundle=-p:StockIcon=true -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true"
dotnet restore Codex_Buddy.csproj --configfile NuGet.Config %bundle% -warnaserror || goto restore_failed
dotnet clean Codex_Buddy.csproj -c Release %bundle% -warnaserror -v:q || exit /b 1
dotnet publish Codex_Buddy.csproj -c Release --no-restore %bundle% -warnaserror -flp:logfile=.build\portable.log -p:UseSharedCompilation=false -o .build\portable || exit /b 1
if not exist ".build\portable\Codex_Buddy.exe" exit /b 1
".build\portable\Codex_Buddy.exe" --test || exit /b 1
".build\portable\Codex_Buddy.exe" --window-test || exit /b 1
set "BUDDY_DESKTOP_BUILD=packaged"
".build\portable\Codex_Buddy.exe" --guide-test .build\guide-portable.png || exit /b 1
set "BUDDY_DESKTOP_BUILD="
if not exist "_build\Desktop_Controls.json" exit /b 1
if not exist "_build\Desktop_Interactions.json" exit /b 1
call "_project\build\Build_Setup.cmd" || exit /b 1
if not exist ".build\setup\AI_Task_Overlay_Setup.exe" exit /b 1
".build\setup\AI_Task_Overlay_Setup.exe" --self-test
set "testResult=%errorlevel%"
if not "%testResult%"=="0" (
    echo Installer extraction and shortcut verification failed with code %testResult%. 1>&2
    exit /b %testResult%
)
python -I -B _project\build\Package_Release.py --stamp-setup || exit /b 1
echo Verified .build\setup\AI_Task_Overlay_Setup.exe
exit /b 0

:missing
echo Run Build_AI_Task_Overlay.cmd before packaging the Windows x64 installer. 1>&2
exit /b 1

:restore_failed
echo Check that the matching .NET win-x64 runtime packs are available in the local NuGet cache. 1>&2
exit /b 1
