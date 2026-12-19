@echo off
setlocal
call "%~1\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
pushd "%~dp0"
if "%~2"=="setup" goto :installer
rc.exe /nologo /fo ..\artifacts\portable.res portable.rc
if errorlevel 1 exit /b 1
cl.exe /nologo /O2 /EHsc /utf-8 /std:c++17 /MT /DUNICODE /D_UNICODE /DBUNDLE_VERSION=L\"%~2\" portable.cpp /Fo..\artifacts\portable.obj /Fe..\%~3\StellarisConcord-Portable-x64.exe ..\artifacts\portable.res user32.lib /link /subsystem:windows
if errorlevel 1 exit /b 1
popd
exit /b 0
:installer
rc.exe /nologo /d INSTALLER /fo ..\artifacts\setup.res portable.rc
if errorlevel 1 exit /b 1
cl.exe /nologo /O2 /EHsc /utf-8 /std:c++17 /MT /DUNICODE /D_UNICODE setupboot.cpp /Fo..\artifacts\setup.obj /Fe..\%~3\StellarisConcord-Setup-x64.exe ..\artifacts\setup.res user32.lib ole32.lib /link /subsystem:windows
if errorlevel 1 exit /b 1
popd
exit /b 0
