<p align="center"><img src="Desktop/Assets/icon.png" width="84" height="84" alt="Stellaris Concord"></p>
<h1 align="center">Stellaris Concord · 群星同调院</h1>
<p align="center">Find which Steam Workshop mods differ when Stellaris multiplayer checksums disagree.</p>
<p align="center">
  <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.2"><img src="https://img.shields.io/badge/preview-v0.1.0--beta.2-00796b" alt="v0.1.0-beta.2"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0669ad" alt="Windows 10 / 11 x64">
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET_Desktop_Runtime-10_x64-512bd4" alt=".NET Desktop Runtime 10 x64"></a>
  <a href="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml"><img src="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml/badge.svg?branch=main" alt="Windows build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0--only-3e5766" alt="GPL-3.0-only"></a>
</p>
<p align="center"><a href="https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-Portable-x64.exe"><strong>Download Portable x64</strong></a> · <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.2">Preview notes &amp; downloads</a> · <a href="https://github.com/whystars/StellarisConcord/issues/new/choose">Report an issue</a> · <a href="README.md">简体中文</a></p>

**Requirements** — Targeting Windows 10 / 11 x64, Steam Stellaris and the official Paradox Launcher. Install [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) yourself. The runtime is not bundled. The portable launcher opens Microsoft's download page if it is missing. The UI is in Simplified Chinese and embeds Noto Sans SC under the [SIL Open Font License](Desktop/Fonts/OFL.txt). Locally tested on Windows 11 x64. Windows 10 has not been tested. Microsoft's current .NET 10 support table limits Windows 10 to LTSC and Enterprise editions, so Windows 10 Home / Pro compatibility is unverified. See the [Microsoft support table](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions).

| v0.1.0-beta.2 | Purpose |
|---|---|
| **[Portable](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-Portable-x64.exe)** | Single EXE. Prompts to open Microsoft's runtime download page when needed |
| [Setup](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-Setup-x64.exe) | Per-user install with a runtime check |
| [Source ZIP](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-0.1.0-beta.2-source.zip) | Corresponding GPL-3.0-only source and build scripts |
| [SHA256SUMS.txt](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/SHA256SUMS.txt) | Hashes for the three downloads |

The EXE files are not Authenticode-signed. The app updater validates its ECDSA-signed manifest and each downloaded asset's SHA-256.

![Four players have the same mod version but different Workshop manifests. Demo data only.](docs/images/comparison.png)

## First check

1. Install .NET 10 Desktop Runtime x64. The .NET SDK is not required on player PCs.
2. Run Portable or Setup. Portable data stays in a Data folder beside the EXE.
3. Set a nickname, export a .concord file or copy the SC1: text, then share it with your group.
4. In 多人对比, join this PC and drop or paste other players' results.
5. Expand differences to compare versions, update times and installation batches. Players handle Steam downloads or subscriptions and recheck.

## Updates

The app checks in the background at launch. Settings offers a manual check and three source modes. Automatic tries GitHub first, then the configured mirror.

A mirror serves latest/update.json, latest/update.sig, and program assets under <tag>/<filename>. The app verifies the pinned ECDSA signature and package SHA-256 before asking to apply an update. User data stays in place.

v0.1.0-beta.1 has no updater. Users on that release must install beta.2 manually once.

## Build

| Dependency | Version or use |
|---|---|
| .NET SDK | 10.0.301, locked restore |
| Visual Studio 2022 C++ x64 tools and Windows SDK | Native launchers |
| Inno Setup | 6.7.3 tested |

```powershell
dotnet restore --locked-mode
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
.\packaging\check-ui.ps1
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

Build output is written to `artifacts/releases/<version>`. Use `-SkipInstaller` to omit the setup package. UI tests use synthetic data. `--local` reads the current Steam installation.

## License

This independent fan project is distributed under [GPL-3.0-only](LICENSE). See the [third-party notices](THIRD-PARTY-NOTICES.txt).

> May the machine spirits align.
