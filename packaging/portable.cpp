// SPDX-License-Identifier: GPL-3.0-only
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>
#include <algorithm>
#include <cwchar>
#include <cstring>

namespace fs = std::filesystem;
const wchar_t* runtimeUrl=L"https://dotnet.microsoft.com/download/dotnet/10.0";

std::wstring sharedHostPath(HKEY hive) {
    HKEY key{}; if(RegOpenKeyExW(hive,L"SOFTWARE\\dotnet\\Setup\\InstalledVersions\\x64\\sharedhost",0,KEY_READ|KEY_WOW64_64KEY,&key)!=ERROR_SUCCESS)return L"";
    wchar_t path[32768]{};DWORD size=sizeof(path);DWORD type=0;
    bool ok=RegQueryValueExW(key,L"Path",nullptr,&type,reinterpret_cast<BYTE*>(path),&size)==ERROR_SUCCESS&&type==REG_SZ;
    RegCloseKey(key);return ok?std::wstring(path):L"";
}
bool runtimeAt(const std::wstring& root) {
    if(root.empty())return false;
    std::error_code e;const fs::path shared=fs::path(root)/L"shared"/L"Microsoft.WindowsDesktop.App";
    if(!fs::is_directory(shared,e))return false;
    for(const auto& item:fs::directory_iterator(shared,fs::directory_options::skip_permission_denied,e)) {
        if(e)break;if(!item.is_directory(e))continue;
        const auto version=item.path().filename().wstring();
        if(version.compare(0,5,L"10.0.")==0&&version.find(L'-')==std::wstring::npos)return true;
    }
    return false;
}
bool runtimeReady(){
    if(runtimeAt(sharedHostPath(HKEY_LOCAL_MACHINE))||runtimeAt(sharedHostPath(HKEY_CURRENT_USER)))return true;
    wchar_t root[32768]{};DWORD size=GetEnvironmentVariableW(L"ProgramFiles",root,32768);
    if(size&&size<32768&&runtimeAt(std::wstring(root)+L"\\dotnet"))return true;
    size=GetEnvironmentVariableW(L"LOCALAPPDATA",root,32768);
    return size&&size<32768&&runtimeAt(std::wstring(root)+L"\\Microsoft\\dotnet");
}
int missingRuntime() {
    if(MessageBoxW(nullptr,L"群星同调院需要 .NET 10 Desktop Runtime（x64）。它不会随应用安装。现在打开微软官方下载页吗？安装完成后请重新启动本工具。",L"需要 .NET Desktop Runtime",MB_YESNO|MB_ICONINFORMATION)!=IDYES)return 2;
    ShellExecuteW(nullptr,L"open",runtimeUrl,nullptr,nullptr,SW_SHOWNORMAL);return 2;
}
int updateLauncher(const wchar_t* targetName,DWORD parentPid) {
    if(!parentPid||!targetName||!*targetName)return 1;
    HANDLE parent=OpenProcess(SYNCHRONIZE,FALSE,parentPid);
    if(!parent)return 1;
    WaitForSingleObject(parent,INFINITE);CloseHandle(parent);
    wchar_t own[32768]{};if(!GetModuleFileNameW(nullptr,own,32768))return 1;
    fs::path target(targetName), staged(target.wstring()+L".incoming"),backup(target.wstring()+L".previous");
    if(!CopyFileW(own,staged.c_str(),FALSE))return 1;
    if(!MoveFileExW(target.c_str(),backup.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH)){DeleteFileW(staged.c_str());return 1;}
    if(!MoveFileExW(staged.c_str(),target.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH)){
        MoveFileExW(backup.c_str(),target.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH);return 1;
    }
    auto started=ShellExecuteW(nullptr,L"open",target.c_str(),nullptr,target.parent_path().c_str(),SW_SHOWNORMAL);
    if(reinterpret_cast<INT_PTR>(started)<=32){
        MoveFileExW(target.c_str(),staged.c_str(),MOVEFILE_REPLACE_EXISTING);
        MoveFileExW(backup.c_str(),target.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH);
        return 1;
    }
    return 0;
}
bool matches(const fs::path& path,const char* bytes,DWORD size) {
    std::error_code e;if(fs::file_size(path,e)!=size||e)return false;
    std::ifstream in(path,std::ios::binary);std::vector<char> block(262144);
    for(DWORD pos=0;pos<size;){DWORD count=std::min<DWORD>(size-pos,static_cast<DWORD>(block.size()));if(!in.read(block.data(),count)||memcmp(block.data(),bytes+pos,count))return false;pos+=count;}return true;
}
bool prepare(const fs::path& root,const char* data,DWORD size,fs::path& exe) {
    std::error_code e;const auto cache=root/L"App"/BUNDLE_VERSION;fs::create_directories(cache,e);if(e)return false;
    exe=cache/L"StellarisConcord.exe";
    if(!matches(exe,data,size)){
        auto temp=cache/(L"setup-"+std::to_wstring(GetCurrentProcessId())+L".tmp");std::ofstream out(temp,std::ios::binary|std::ios::trunc);out.write(data,size);out.close();
        if(!out||!MoveFileExW(temp.c_str(),exe.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH)){fs::remove(temp,e);if(!matches(exe,data,size))return false;}
    }return SetEnvironmentVariableW(L"CONCORD_PORTABLE_DATA",root.c_str());
}
int error(const wchar_t* message){MessageBoxW(nullptr,message,L"群星同调院",MB_ICONERROR);return 1;}
int WINAPI wWinMain(HINSTANCE,HINSTANCE,LPWSTR,int show) try {
    int argc=0;wchar_t** argv=CommandLineToArgvW(GetCommandLineW(),&argc);
    if(argc==4&&std::wstring(argv[1])==L"--apply-update"){DWORD pid=_wtoi(argv[3]);int r=updateLauncher(argv[2],pid);LocalFree(argv);return r;}
    LocalFree(argv);
    wchar_t filename[32768]{};if(!GetModuleFileNameW(nullptr,filename,32768))return 1;
    if(!runtimeReady())return missingRuntime();
    HINSTANCE instance=GetModuleHandleW(nullptr);auto resource=FindResourceW(instance,MAKEINTRESOURCE(101),RT_RCDATA);auto data=resource?static_cast<const char*>(LockResource(LoadResource(instance,resource))):nullptr;auto size=resource?SizeofResource(instance,resource):0;
    if(!data||!size)return error(L"便携版程序文件缺失，请重新下载。");
    fs::path exe;auto root=fs::path(filename).parent_path()/L"Data";
    if(!prepare(root,data,size,exe))return error(L"无法准备程序文件。请把便携版移至可写文件夹后重试。");
    SetEnvironmentVariableW(L"CONCORD_LAUNCHER_PATH",filename);
    SetEnvironmentVariableW(L"CONCORD_LAUNCHER_PID",std::to_wstring(GetCurrentProcessId()).c_str());
    STARTUPINFOW si{};si.cb=sizeof(si);si.dwFlags=STARTF_USESHOWWINDOW;si.wShowWindow=static_cast<WORD>(show);PROCESS_INFORMATION pi{};
    if(!CreateProcessW(exe.c_str(),nullptr,nullptr,nullptr,FALSE,0,nullptr,exe.parent_path().c_str(),&si,&pi))return error(L"无法启动群星同调院。请检查文件夹权限和 .NET 桌面运行时。");
    CloseHandle(pi.hThread);WaitForSingleObject(pi.hProcess,INFINITE);DWORD result=1;GetExitCodeProcess(pi.hProcess,&result);CloseHandle(pi.hProcess);return static_cast<int>(result);
}catch(...){return error(L"无法读取便携版数据。请移动到可写目录后重试。");}
