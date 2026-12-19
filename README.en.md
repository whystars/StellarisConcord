<p align="center">
  <img src="Desktop/Assets/icon.png" width="84" height="84" alt="Stellaris Concord">
</p>
<h1 align="center">Stellaris Concord · 群星同调院</h1>
<p align="center">Find which Steam Workshop mods differ when Stellaris multiplayer checksums disagree.</p>

<p align="center">
  <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.1"><img src="https://img.shields.io/badge/preview-v0.1.0--beta.1-00796b" alt="v0.1.0-beta.1"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0669ad" alt="Windows 10 / 11 x64">
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET_Desktop-10-512bd4" alt=".NET Desktop 10"></a>
  <a href="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml"><img src="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml/badge.svg?branch=main" alt="Windows build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0--only-3e5766" alt="GPL-3.0-only"></a>
</p>
<p align="center">
  <a href="https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-x64.exe"><strong>Download Portable x64</strong></a> ·
  <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.1">Release notes &amp; downloads</a> ·
  <a href="https://github.com/whystars/StellarisConcord/issues/new/choose">Report an issue</a> ·
  <a href="README.md">简体中文</a>
</p>

**Requirements** — Windows 10 or 11 x64, Stellaris on Steam and the official Paradox Launcher. The interface is in Simplified Chinese. The app includes [Noto Sans SC](Desktop/Fonts/NOTICE.txt) under the [SIL Open Font License](Desktop/Fonts/OFL.txt). Windows 11 x64 has been tested locally. Windows 10 and live multiplayer on separate PCs still need field testing.

| Download v0.1.0-beta.1 | Runtime | Choose this for |
|---|---|---|
| **[Portable](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-x64.exe)** | Includes .NET 10.0.16 | One EXE to send to friends |
| [Portable Lite](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-Lite-x64.exe) | Requires [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) | A smaller download on a PC with the runtime |
| [Setup](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Setup-x64.exe) | Detects .NET 10 Desktop Runtime x64 and offers a download link | Per-user installation |

This preview is unsigned. Compare the output of PowerShell’s `Get-FileHash` with [SHA256SUMS.txt](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/SHA256SUMS.txt).

## Same version, different installation

All four players see version 4.6.2, but one player's Workshop manifest differs and the recorded update is a day older. Ask that player to check Steam downloads first, even if they host the game.

![Four players have the same mod version but different Workshop manifests. Demo data only.](docs/images/comparison.png)

[Local check in light mode](docs/images/local.png) · [Preview notes](docs/PREVIEW.md)

## First check

1. Put **StellarisConcord-Portable-x64.exe** in a writable folder and run it. The full portable package includes its runtime. The smaller Portable-Lite and Setup editions require .NET 10 Desktop Runtime x64.
2. Check the active playset, select **设置昵称** to set your nickname, and select **导出文件** to export a .concord file. Send that file to the other players. **复制校验数据** copies a compressed string starting with SC1. Use the file if a chat app truncates it.
3. In **多人对比**, choose **加入本机** to include this PC. Drop other players' files into the window or paste a single result. Check versions, update times and installed manifest IDs. After fixing a problem in Steam, use **重新校验**, export again and replace the previous result.
4. If the issue remains, use **深度校验** on the same selected mods on both computers. Force a full read if a file could have changed without changing its size or timestamp. The game remains the final check.

The majority can be out of date. The comparison separates evidence of relative update time from playset votes. Historical data and settings stay local. Only share a current export. The optional online check asks before sending Workshop item IDs to Steam. The utility does not edit game files or subscriptions.

## Feedback

[Report an issue](https://github.com/whystars/StellarisConcord/issues/new/choose) with Windows version, language, display scaling, app version and package. Describe differences using anonymous players. Please omit exported checks, raw logs, account details and personal paths. Crop screenshots before posting.

## Build

Use Windows x64, .NET 10 SDK (tested with 10.0.301), Visual Studio 2022 C++ x64 build tools and the Windows SDK. Inno Setup 6 is required for the installer (tested with 6.7.3). Run in the project directory.

```powershell
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
.\packaging\build.ps1 -SkipInstaller
```

To include the installer, replace -SkipInstaller with -Iscc followed by the path to ISCC.exe. Outputs go to `artifacts/releases/<version>/`. Run `./packaging/check-ui.ps1` for the synthetic WPF rendering checks. For locked restores with SDK 10.0.301, run `dotnet restore --locked-mode` and `dotnet restore Desktop -p:SelfContained=true --locked-mode`.

## License

This independent fan project is distributed under [GPL-3.0-only](LICENSE). See the [corresponding source](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-0.1.0-beta.1-source.zip) and [third-party notices](THIRD-PARTY-NOTICES.txt).
