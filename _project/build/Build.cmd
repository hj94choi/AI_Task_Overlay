@echo off
setlocal
set "DOTNET_CLI_HOME=%CD%\.build"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1"
set "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false"
set "DOTNET_GENERATE_ASPNET_CERTIFICATE=false"
set "NUGET_PACKAGES=%USERPROFILE%\.nuget\packages"
set "TEMP=%CD%\.build\temp"
set "TMP=%TEMP%"
if not exist "%TEMP%" mkdir "%TEMP%" || exit /b 1
set "dll=bin\Release\net9.0-windows\win-x64\Codex_Buddy.dll"
set "app=.build\publish\Codex_Buddy.exe"
dotnet restore Codex_Buddy.csproj --configfile NuGet.Config || exit /b 1
dotnet publish Codex_Buddy.csproj -c Release --no-restore -p:UseSharedCompilation=false -o .build\publish || exit /b 1
if not exist "%app%" exit /b 1
call "_project\build\Build_Link.cmd" || exit /b 1
if not exist ".build\publish\Codex_Buddy_Link.exe" exit /b 1
dotnet "%dll%" --test || exit /b 1
dotnet "%dll%" --window-test || exit /b 1
dotnet "%dll%" --guide-test .build\guide.png || exit /b 1
dotnet "%dll%" --preview .build\Codex_Buddy-Preview.png || exit /b 1
"%app%" --test || exit /b 1
if /i "%~1"=="--lifecycle" (
    for %%X in ("%app%") do ".build\link\LinkTest.exe" "%%~fX" || exit /b 1
)
echo Verified .build\publish\Codex_Buddy.exe
if /i "%~1"=="--setup" (
    call "_project\build\Build_Portable.cmd" || exit /b 1
)
exit /b 0
