<p align="center"><img src="Desktop/Assets/icon.png" width="84" height="84" alt="SMT"></p>
<h1 align="center">SMT · Stellaris Multiplayer Toolkit</h1>
<p align="center">
  <img src="https://img.shields.io/badge/build-0.2.0--beta.1-24697b" alt="0.2.0-beta.1">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0669ad" alt="Windows 10 / 11 x64">
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET_Desktop_Runtime-10_x64-512bd4" alt=".NET Desktop Runtime 10 x64"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0--only-3e5766" alt="GPL-3.0-only"></a>
</p>
<p align="center"><a href="README.md">简体中文</a> · <a href="VALIDATION.md">Validation notes</a> · <a href="https://github.com/whystars/StellarisMultiplayerToolkit/issues/new/choose">Feedback</a></p>

Compare your environment fingerprint with other Stellaris players before starting the game. When results differ, compare Steam Workshop revisions, timestamps, declared versions and load order, then recheck the affected players.

**[v0.2.0-beta.1 public preview](https://github.com/whystars/StellarisMultiplayerToolkit/releases/tag/v0.2.0-beta.1)** · [Portable](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SMT-Portable-x64.exe) · [Installer](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SMT-Setup-x64.exe) · [Checksums](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SHA256SUMS.txt) · [Source code](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SMT-0.2.0-beta.1-source.zip)

Everyone in the group should generate fresh reports with the same version. The maintainer signs the update manifest. Neither EXE has a Windows Authenticode signature.

## Requirements

Target platforms are Windows 10 and 11 x64 with Steam Stellaris, the official Paradox Launcher and the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0). The interface is in Simplified Chinese. Windows 10 still needs testing.

| Program | Usage | Local data |
|---|---|---|
| `SMT-Portable-x64.exe` | Run from a writable folder. Send only the EXE to friends. | `Data\SMT` beside the EXE |
| `SMT-Setup-x64.exe` | Install for the current user and launch from Start. | `%LOCALAPPDATA%\SMT` |

## First check

1. Open 本机校验. Resolve any disagreement between the current playset and the game's load list. You can still share a report when a fingerprint is unavailable.
2. Use 复制指纹 to copy the full fingerprint. A teammate can paste it with Ctrl+V. The comparison uses the entire value, algorithm identifier and Steam Build.
3. If results differ, use 分享报告 to send a `.smt` file or the compressed `SMT1:` text. In 多人对比, add your own report, then paste or drop files from other players.
4. Check each player's revisions and timestamps. A majority is only a suggestion and the host can be behind. Resolve subscriptions manually in Steam. Press F5 and import a new report to recheck.

![Example local environment](docs/images/local.png)
![Four-player comparison](docs/images/comparison.png)

Expand a difference to see which players share the same effective files. Matching versions and Workshop revisions can still hide content changes. Differences in the set of effective paths may reflect overrides or load order. Check the base game separately when the manifest or game files differ. Only counts and digests are shared for each source. For large playsets, send a `.smt` file to avoid clipboard truncation.

The fingerprint uses the game's file manifest and observed file precedence rules. Cross-machine validation is pending. Confirm the result in the game.

## Navigate large playsets

Collapse the fingerprint illustration using the arrow in its upper-right corner to show more rows. Copy and compare remain available. Press Ctrl+F to search by name or Workshop ID, Esc to clear, and Down to enter the local list. Use the arrow keys, Home, End, Page Up and Page Down to move, Space to select, and Enter to inspect. Selecting all affects the filtered results. The deep check count includes selections hidden by the filter.

## Compare with a previous session

After joining a game successfully, open 校验历史 and choose 标记联机成功 on the matching scan. Next time, use 与本机对比 at the top to compare with that session. You can also choose 选作对照 on one saved scan and 对比两次 on another. The earlier scan appears on the left. SMT only records scans made while the tool is open.

![Two simulated scans in chronological order](docs/images/history-changes.png)

Repeated quick checks preserve marked snapshots and earlier deep scans. Time filters use the last check time. Clearing unmarked entries applies to all dates.

## Privacy and settings

Keep your data folder private. Reports include player and playset names, mod details and fingerprints. Share them only with your group. Workshop lookup sends Workshop IDs to Steam upon confirmation.

The report alias is separate from the in-game nickname. Close Stellaris and the launcher before editing 联机昵称. SMT backs up `settings.txt` under `NameBackups` before changing the name. Use 恢复此昵称 to restore a nickname while keeping all other current settings. Backups contain the complete settings file and should be kept private. Lobby behavior remains unverified.

## Software updates

SMT checks for updates eight seconds after launch and every six hours while running. Turn off 自动检查更新 in 软件更新 to disable background checks. Update checks request the manifest and signature without sending player reports.

Automatic mode queries GitHub, gh-proxy.com and ghproxy.net in parallel. It prefers the latest verified version, then the fastest source for that version. Pin one source or use a custom HTTPS mirror to limit requests to that source. A missing manifest, timeout and invalid signature appear separately.

When 发现新版本 appears, select 下载并重启 to download the matching portable or installed package. You can cancel the download. Automatic mode retries failed transfers on another route. SMT verifies the signature, file length and SHA-256 before launching the package.

![Simulated update and source status](docs/images/updates.png)

## Build

Use Windows, PowerShell 7 and the .NET 10 SDK. Native packaging also requires MSVC x64, the Windows SDK and Inno Setup 6. Run from the repository root.

```powershell
dotnet restore SMT.slnx --locked-mode
dotnet build SMT.slnx -c Release --no-restore
dotnet run --project Tests -c Release --no-build
dotnet run --project research/ChecksumLab -c Release --no-build -- --self-test
.\packaging\check-ui.ps1
.\packaging\check-desktop.ps1
.\Tests\update-handoff.ps1
.\packaging\build.ps1
```

Packages appear under `artifacts\releases\<version>`. Pass `-SkipInstaller` for a portable-only build. The generated artwork is included. To regenerate it, run `python tools/artwork/art.py` with Pillow, NumPy and SciPy installed.

## License

Independent community software under [GPL-3.0-only](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.txt) and the [font license](Desktop/Fonts/OFL.txt).
