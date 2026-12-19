// SPDX-License-Identifier: GPL-3.0-only
// Inno Setup needs an executable workspace even when the system's TEMP is unwritable.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <objbase.h>
#include <filesystem>
#include <string>
#include <vector>

namespace fs=std::filesystem;
static int fail() {
    MessageBoxW(nullptr,L"无法准备安装文件。请把安装包移至可写目录，或使用便携完整版。",L"群星同调院",MB_ICONERROR);
    return 1;
}
struct Workspace {
    fs::path folder;
    fs::path setup;
    ~Workspace() {
        if (!setup.empty()) DeleteFileW(setup.c_str());
        if (!folder.empty()) RemoveDirectoryW(folder.c_str());
    }
};
int WINAPI wWinMain(HINSTANCE app,HINSTANCE,LPWSTR args,int show) try {
    auto r=FindResourceW(app,MAKEINTRESOURCE(101),RT_RCDATA);
    auto bytes=r?LockResource(LoadResource(app,r)):nullptr;
    auto size=r?SizeofResource(app,r):0;
    if(!bytes || !size) return fail();
    GUID random{};
    wchar_t guid[48]{}, temp[32768]{}, local[32768]{}, path[32768]{};
    if(FAILED(CoCreateGuid(&random)) || !StringFromGUID2(random,guid,48))return fail();
    GetTempPathW(32768,temp);
    GetEnvironmentVariableW(L"LOCALAPPDATA",local,32768);
    GetModuleFileNameW(nullptr,path,32768);
    Workspace work;
    for (const auto& base : {fs::path(temp),fs::path(local),fs::path(path).parent_path()}) {
        if(base.empty() || !base.is_absolute())continue;
        auto candidate=base/(std::wstring(L"Concord-")+guid);
        if(!CreateDirectoryW(candidate.c_str(),nullptr)) continue;
        work.folder=candidate;
        break;
    }
    if(work.folder.empty())return fail();
    auto setup=work.folder/L"StellarisConcord-Setup.exe";
    HANDLE out=CreateFileW(setup.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(out==INVALID_HANDLE_VALUE)return fail();
    work.setup=setup;
    DWORD written=0;
    BOOL ok=WriteFile(out,bytes,size,&written,nullptr);
    CloseHandle(out);
    if(!ok || written!=size)return fail();
    if(!SetEnvironmentVariableW(L"TEMP",work.folder.c_str()) ||
       !SetEnvironmentVariableW(L"TMP",work.folder.c_str()))return fail();
    STARTUPINFOW si{};si.cb=sizeof(si);
    si.dwFlags=STARTF_USESHOWWINDOW;si.wShowWindow=static_cast<WORD>(show);
    PROCESS_INFORMATION pi{};
    std::wstring command=L"\""+setup.wstring()+L"\" "+args;
    if(!CreateProcessW(setup.c_str(),command.data(),nullptr,nullptr,FALSE,0,nullptr,
                        work.folder.c_str(),&si,&pi))return fail();
    CloseHandle(pi.hThread);
    WaitForSingleObject(pi.hProcess,INFINITE);
    DWORD status=1;
    GetExitCodeProcess(pi.hProcess,&status);
    CloseHandle(pi.hProcess);
    return static_cast<int>(status);
} catch(...){return fail();}
