// SPDX-License-Identifier: GPL-3.0-only
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <filesystem>
#include <string>
namespace fs=std::filesystem;
std::wstring sharedHostPath(HKEY hive){
 HKEY key{};if(RegOpenKeyExW(hive,L"SOFTWARE\\dotnet\\Setup\\InstalledVersions\\x64\\sharedhost",0,KEY_READ|KEY_WOW64_64KEY,&key)!=ERROR_SUCCESS)return L"";
 wchar_t path[32768]{};DWORD size=sizeof(path),type=0;bool ok=RegQueryValueExW(key,L"Path",nullptr,&type,reinterpret_cast<BYTE*>(path),&size)==ERROR_SUCCESS&&type==REG_SZ;RegCloseKey(key);return ok?std::wstring(path):L"";
}
bool runtimeAt(const std::wstring& root){
 if(root.empty())return false;std::error_code e;auto shared=fs::path(root)/L"shared"/L"Microsoft.WindowsDesktop.App";if(!fs::is_directory(shared,e))return false;
 for(const auto& item:fs::directory_iterator(shared,fs::directory_options::skip_permission_denied,e)){if(e)break;if(!item.is_directory(e))continue;auto version=item.path().filename().wstring();if(version.compare(0,5,L"10.0.")==0&&version.find(L'-')==std::wstring::npos)return true;}return false;
}
bool runtime(){
 if(runtimeAt(sharedHostPath(HKEY_LOCAL_MACHINE))||runtimeAt(sharedHostPath(HKEY_CURRENT_USER)))return true;
 wchar_t root[32768]{};DWORD size=GetEnvironmentVariableW(L"ProgramFiles",root,32768);if(size&&size<32768&&runtimeAt(std::wstring(root)+L"\\dotnet"))return true;
 size=GetEnvironmentVariableW(L"LOCALAPPDATA",root,32768);return size&&size<32768&&runtimeAt(std::wstring(root)+L"\\Microsoft\\dotnet");
}
int WINAPI wWinMain(HINSTANCE,HINSTANCE,LPWSTR args,int show){
 if(!runtime()){
  if(MessageBoxW(nullptr,L"群星联机工具箱需要 .NET 10 Desktop Runtime（x64）。它不会随应用安装。现在打开微软官方下载页吗？安装完成后请重新启动本工具。",L"需要 .NET Desktop Runtime",MB_YESNO|MB_ICONINFORMATION)==IDYES)ShellExecuteW(nullptr,L"open",L"https://dotnet.microsoft.com/download/dotnet/10.0",nullptr,nullptr,SW_SHOWNORMAL);return 2;
 }
 wchar_t path[32768]{};GetModuleFileNameW(nullptr,path,32768);std::wstring exe(path),command=L"\""+exe.substr(0,exe.find_last_of(L"\\/"))+L"\\SMT.exe\"";if(args&&*args){command+=L" ";command+=args;}
 SetEnvironmentVariableW(L"SMT_LAUNCHER_PATH",path);
 SetEnvironmentVariableW(L"SMT_LAUNCHER_PID",std::to_wstring(GetCurrentProcessId()).c_str());
 STARTUPINFOW si{};si.cb=sizeof(si);si.dwFlags=STARTF_USESHOWWINDOW;si.wShowWindow=static_cast<WORD>(show);PROCESS_INFORMATION pi{};
 if(!CreateProcessW(nullptr,command.data(),nullptr,nullptr,FALSE,0,nullptr,exe.substr(0,exe.find_last_of(L"\\/")).c_str(),&si,&pi))return 1;
 CloseHandle(pi.hThread);WaitForSingleObject(pi.hProcess,INFINITE);DWORD code=1;GetExitCodeProcess(pi.hProcess,&code);CloseHandle(pi.hProcess);return static_cast<int>(code);
}
