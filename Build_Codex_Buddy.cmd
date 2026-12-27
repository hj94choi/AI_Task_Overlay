@echo off
setlocal
pushd "%~dp0" || exit /b 1
call "_project\build\Build.cmd" %1
set "result=%errorlevel%"
popd
exit /b %result%
