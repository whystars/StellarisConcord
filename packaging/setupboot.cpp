// SPDX-License-Identifier: GPL-3.0-only
// Inno Setup needs an executable workspace even when the system's TEMP is unwritable.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <objbase.h>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>

namespace fs=std::filesystem;
#include "update.h"
static int fail() {
    MessageBoxW(nullptr,L"无法准备安装文件。请把安装包移至可写目录后重试。",L"群星联机工具箱",MB_ICONERROR);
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
// A cancelled installer can leave either executable untouched or replaced.
// Do not require write access when the original bytes are already present.
static bool sameContents(const fs::path& original, const fs::path& current) {
    std::ifstream a(original, std::ios::binary), b(current, std::ios::binary);
    if (!a || !b) return false;
    std::vector<char> left(65536), right(65536);
    do {
        a.read(left.data(), left.size());
        b.read(right.data(), right.size());
        if (a.bad() || b.bad() || a.gcount() != b.gcount() ||
            !std::equal(left.begin(), left.begin() + a.gcount(), right.begin())) return false;
    } while (a && b);
    return a.eof() && b.eof();
}

static bool restoreOriginal(const fs::path& original, const fs::path& current, const std::wstring& id) {
    if (sameContents(original, current)) return true;
    // Stage beside the destination so an interrupted copy cannot truncate it.
    auto staged = current;
    staged += L"." + id + L".restore";
    if (!CopyFileW(original.c_str(), staged.c_str(), TRUE)) return false;
    if (!MoveFileExW(staged.c_str(), current.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) {
        DeleteFileW(staged.c_str());
        return false;
    }
    return sameContents(original, current);
}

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
        auto candidate=base/(std::wstring(L"SMT-")+guid);
        if(!CreateDirectoryW(candidate.c_str(),nullptr)) continue;
        work.folder=candidate;
        break;
    }
    if(work.folder.empty())return fail();
    auto setup=work.folder/L"SMT-Setup.exe";
    HANDLE out=CreateFileW(setup.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(out==INVALID_HANDLE_VALUE)return fail();
    work.setup=setup;
    DWORD written=0;
    BOOL ok=WriteFile(out,bytes,size,&written,nullptr);
    CloseHandle(out);
    if(!ok || written!=size)return fail();
    auto runSetup = [&](const std::wstring& options) -> int {
        if(!SetEnvironmentVariableW(L"TEMP",work.folder.c_str()) ||
           !SetEnvironmentVariableW(L"TMP",work.folder.c_str()))return 1;
        STARTUPINFOW si{};si.cb=sizeof(si);
        si.dwFlags=STARTF_USESHOWWINDOW;si.wShowWindow=static_cast<WORD>(show);
        PROCESS_INFORMATION pi{};
        std::wstring command=L"\""+setup.wstring()+L"\" "+options;
        if(!CreateProcessW(setup.c_str(),command.data(),nullptr,nullptr,FALSE,0,nullptr,
                            work.folder.c_str(),&si,&pi))return 1;
        CloseHandle(pi.hThread);
        WaitForSingleObject(pi.hProcess,INFINITE);
        DWORD status=1;
        GetExitCodeProcess(pi.hProcess,&status);
        CloseHandle(pi.hProcess);
        return static_cast<int>(status);
    };
    std::wstring commandLine(args ? args : L"");
    const std::wstring prefix = L"--smt-update ";
    if (!commandLine.starts_with(prefix)) return runSetup(commandLine);

    UpdateSession session;
    if (!session.begin(commandLine.substr(prefix.size()), true)) return 1;
    auto appFile = session.directory/L"SMT.exe";
    auto oldApp = work.folder/L"app.bak", oldLauncher = work.folder/L"launcher.bak";
    if (!CopyFileW(appFile.c_str(), oldApp.c_str(), TRUE) ||
        !CopyFileW(session.launcher.c_str(), oldLauncher.c_str(), TRUE)) {
        DeleteFileW(oldApp.c_str());
        return session.recover();
    }
    wchar_t oldTemp[32768]{}, oldTmp[32768]{};
    GetEnvironmentVariableW(L"TEMP", oldTemp, 32768);
    GetEnvironmentVariableW(L"TMP", oldTmp, 32768);
    // Preserve the original install scope, including beta.1 per-user installs.
    const bool machine = fs::is_regular_file(session.directory/L"machine.mode");
    const std::wstring scope = machine ? L"/ALLUSERS" : L"/CURRENTUSER";
    int status = runSetup(scope + L" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /DIR=\"" +
                          session.directory.wstring() + L"\"");
    SetEnvironmentVariableW(L"TEMP", oldTemp);
    SetEnvironmentVariableW(L"TMP", oldTmp);
    auto result = status == 0 ? session.restart() : UpdateSession::Start::Failed;
    if (result == UpdateSession::Start::Failed) {
        if (!restoreOriginal(oldApp, appFile, session.id) ||
            !restoreOriginal(oldLauncher, session.launcher, session.id)) {
            std::wstring note = L"无法确认原版本已恢复。请保留下方备份，使用原版本的安装包覆盖安装到原目录。";
            if (machine) note += L"选择“为所有用户安装”，并按 Windows 提示确认管理员权限。";
            note += L"\n\n安装目录：" + session.directory.wstring() + L"\n备份目录：" + work.folder.wstring();
            MessageBoxW(nullptr, note.c_str(), L"SMT", MB_ICONERROR);
            return 1;
        }
        session.recover();
    }
    if (result != UpdateSession::Start::Pending) {
        DeleteFileW(oldApp.c_str());
        DeleteFileW(oldLauncher.c_str());
    }
    return result == UpdateSession::Start::Failed ? 1 : 0;
} catch(...){return fail();}
