// SPDX-License-Identifier: GPL-3.0-only
#pragma once
#include <algorithm>
#include <cwctype>
#include <system_error>

// Both packages run from Updates. Only the already running SMT launcher can
// supply the destination. Acquire its process handle before the UI shuts down.
struct UpdateSession {
    fs::path launcher, directory;
    std::wstring id;
    HANDLE ready = nullptr;
    ~UpdateSession() { if (ready) CloseHandle(ready); }

    bool begin(const std::wstring& nonce, bool installed) {
        if (nonce.size() != 32 || !std::all_of(nonce.begin(), nonce.end(), [](auto c){return iswxdigit(c);})) return false;
        id = nonce;
        wchar_t pid[16]{}, expected[32768]{}, path[32768]{}, own[32768]{};
        if (!GetEnvironmentVariableW(L"SMT_LAUNCHER_PID", pid, 16) ||
            !GetEnvironmentVariableW(L"SMT_LAUNCHER_PATH", expected, 32768) ||
            !GetModuleFileNameW(nullptr, own, 32768)) return false;
        auto parent = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, wcstoul(pid, nullptr, 10));
        if (!parent) return false;
        DWORD len = 32768;
        bool ok = QueryFullProcessImageNameW(parent, 0, path, &len) && !_wcsicmp(expected, path);
        launcher = path;
        directory = launcher.parent_path();
        std::error_code ec;
        if (installed) {
            ok = ok && !_wcsicmp(launcher.filename().c_str(), L"SMTLauncher.exe") &&
                fs::is_regular_file(directory/L"installed.mode", ec) && fs::is_regular_file(directory/L"SMT.exe", ec);
        } else {
            ok = ok && fs::equivalent(fs::path(own).parent_path(), directory/L"Data"/L"SMT"/L"Updates", ec)
                && !fs::equivalent(launcher, own, ec);
        }
        auto accepted = OpenEventW(EVENT_MODIFY_STATE, FALSE, (L"Local\\SMT.Accept." + id).c_str());
        ready = CreateEventW(nullptr, TRUE, FALSE, (L"Local\\SMT.Ready." + id).c_str());
        ok = ok && accepted && ready && SetEvent(accepted);
        if (accepted) CloseHandle(accepted);
        if (ok) ok = WaitForSingleObject(parent, 60000) == WAIT_OBJECT_0;
        CloseHandle(parent);
        return ok;
    }

    enum class Start { Ready, Failed, Pending };
    Start restart(bool restored = false) {
        SetEnvironmentVariableW(L"SMT_UPDATE_READY", restored ? nullptr : id.c_str());
        SetEnvironmentVariableW(L"SMT_UPDATE_ROLLBACK", restored ? L"1" : nullptr);
        STARTUPINFOW si{}; si.cb = sizeof(si);
        PROCESS_INFORMATION pi{};
        if (!CreateProcessW(launcher.c_str(), nullptr, nullptr, nullptr, FALSE, 0, nullptr,
                            directory.c_str(), &si, &pi)) return Start::Failed;
        CloseHandle(pi.hThread);
        HANDLE waits[]{ready, pi.hProcess};
        auto status = restored ? WAIT_OBJECT_0 : WaitForMultipleObjects(2, waits, FALSE, 45000);
        CloseHandle(pi.hProcess);
        // A slow but live app must not be replaced underneath the user.
        if (status == WAIT_OBJECT_0) return Start::Ready;
        return status == WAIT_OBJECT_0 + 1 ? Start::Failed : Start::Pending;
    }

    int recover() {
        if (restart(true) == Start::Failed)
            MessageBoxW(nullptr,L"更新未完成，请从原目录重新启动 SMT。",L"群星联机工具箱",MB_ICONWARNING);
        return 1;
    }
};
