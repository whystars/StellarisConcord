// SPDX-License-Identifier: GPL-3.0-only
// Keep .NET's native bundle cache in the portable user's own data directory.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>
#include <algorithm>

namespace fs = std::filesystem;

bool matches(const fs::path& path, const char* bytes, DWORD size) {
    std::error_code e;
    if (fs::file_size(path,e) != size || e) return false;
    std::ifstream in(path,std::ios::binary);
    std::vector<char> block(262144);
    for (DWORD pos=0; pos<size;) {
        DWORD count=std::min<DWORD>(size-pos,static_cast<DWORD>(block.size()));
        if (!in.read(block.data(),count) || memcmp(block.data(),bytes+pos,count)) return false;
        pos+=count;
    }
    return true;
}

bool prepare(const fs::path& root, const char* data, DWORD size, fs::path& exe) {
    std::error_code e;
    const auto cache=root/L"Runtime"/BUNDLE_VERSION;
    fs::create_directories(cache,e);
    if (e) return false;
    exe=cache/L"StellarisConcord.exe";
    if (!matches(exe,data,size)) {
        auto temp=cache/(L"setup-"+std::to_wstring(GetCurrentProcessId())+L".tmp");
        std::ofstream out(temp,std::ios::binary|std::ios::trunc);
        out.write(data,size);
        out.close();
        const bool ok=out && MoveFileExW(temp.c_str(),exe.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH);
        if (!ok) {
            fs::remove(temp,e);
            if (!matches(exe,data,size)) return false;
        }
    }
    return SetEnvironmentVariableW(L"DOTNET_BUNDLE_EXTRACT_BASE_DIR",(cache/L"dotnet").c_str()) &&
           SetEnvironmentVariableW(L"CONCORD_PORTABLE_DATA",root.c_str());
}
static int error(const wchar_t* message) {
    MessageBoxW(nullptr,message,L"群星同调院",MB_ICONERROR);
    return 1;
}
int WINAPI wWinMain(HINSTANCE app,HINSTANCE,LPWSTR,int show) try {
    wchar_t filename[32768]{};
    if(!GetModuleFileNameW(nullptr,filename,32768)) return 1;
    auto resource=FindResourceW(app,MAKEINTRESOURCE(101),RT_RCDATA);
    auto data=resource?static_cast<const char*>(LockResource(LoadResource(app,resource))):nullptr;
    auto size=resource?SizeofResource(app,resource):0;
    if(!data || !size) return error(L"缺少程序文件，请重新下载便携完整版。");
    fs::path exe;
    auto folder=fs::path(filename).parent_path()/L"Data";
    if(!prepare(folder,data,size,exe)) {
        wchar_t local[32768]{};
        if(!GetEnvironmentVariableW(L"LOCALAPPDATA",local,32768) ||
            !prepare(fs::path(local)/L"StellarisConcord-Portable",data,size,exe))
            return error(L"无法准备运行时。请将便携版移动到可写目录后再试。");
        SetEnvironmentVariableW(L"CONCORD_FALLBACK",L"1");
    }
    STARTUPINFOW start{};
    start.cb=sizeof(start);
    start.dwFlags=STARTF_USESHOWWINDOW;
    start.wShowWindow=static_cast<WORD>(show);
    PROCESS_INFORMATION process{};
    if (!CreateProcessW(exe.c_str(),nullptr,nullptr,nullptr,FALSE,0,nullptr,exe.parent_path().c_str(),&start,&process))
        return error(L"无法启动群星同调院。请检查文件夹权限或重新下载。");
    CloseHandle(process.hThread);
    WaitForSingleObject(process.hProcess,INFINITE);
    DWORD result=1;
    GetExitCodeProcess(process.hProcess,&result);
    CloseHandle(process.hProcess);
    if((result&0xffffff00)==0x80008000) return error(L"运行时启动失败。请尝试移动到较短的可写路径，或使用精简版。");
    return static_cast<int>(result);
} catch (...) { return error(L"无法读取便携程序目录。请移动到可写文件夹后重试。"); }
