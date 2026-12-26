@echo off
setlocal
call "%~1\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
pushd "%~dp0"
if "%~2"=="setup" goto :installer
if "%~2"=="launcher" goto :launcher
rc.exe /nologo /fo ..\artifacts\portable.res portable.rc
if errorlevel 1 exit /b 1
cl.exe /nologo /O2 /EHsc /utf-8 /std:c++20 /MT /DUNICODE /D_UNICODE /DBUNDLE_VERSION=L\"%~2\" portable.cpp /Fo..\artifacts\portable.obj /Fe..\%~3\StellarisConcord-Portable-x64.exe ..\artifacts\portable.res user32.lib shell32.lib advapi32.lib /link /subsystem:windows
if errorlevel 1 exit /b 1
popd
exit /b 0
:launcher
rc.exe /nologo /fo ..\artifacts\launcher.res launcher.rc
if errorlevel 1 exit /b 1
cl.exe /nologo /O2 /EHsc /utf-8 /std:c++20 /MT /DUNICODE /D_UNICODE launcher.cpp /Fo..\artifacts\launcher.obj /Fe..\artifacts\app\StellarisConcordLauncher.exe ..\artifacts\launcher.res user32.lib shell32.lib advapi32.lib /link /subsystem:windows
if errorlevel 1 exit /b 1
popd
exit /b 0
:installer
rc.exe /nologo /d INSTALLER /fo ..\artifacts\setup.res portable.rc
if errorlevel 1 exit /b 1
cl.exe /nologo /O2 /EHsc /utf-8 /std:c++20 /MT /DUNICODE /D_UNICODE setupboot.cpp /Fo..\artifacts\setup.obj /Fe..\%~3\StellarisConcord-Setup-x64.exe ..\artifacts\setup.res user32.lib ole32.lib /link /subsystem:windows
if errorlevel 1 exit /b 1
popd
exit /b 0
