# SMT 发布流程

[v0.2.0-beta.1](https://github.com/whystars/StellarisMultiplayerToolkit/releases/tag/v0.2.0-beta.1) 已公开。[beta.2 发布说明](releases/v0.2.0-beta.2.md)待确认，核对[验证记录](../VALIDATION.md)后再签发。保留现有提交历史和更新签名身份。

## 构建

使用 Windows x64、PowerShell 7.4 以上、.NET 10 SDK、Visual Studio C++ x64 工具、Windows SDK 和 Inno Setup 6.6 或更高版本。本轮在 6.7.3 验证。从源码根目录运行。版本在 `Directory.Build.props` 统一维护。

```powershell
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
.\packaging\check-ui.ps1
.\packaging\check-desktop.ps1
.\Tests\update-handoff.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
.\Tests\installer.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

- 构建脚本按锁文件还原 `SMT.slnx`，运行核心、实验和隔离清理测试，再生成两种原生包。包检查读取版本、图标与嵌入程序，并解码桌面程序集的内嵌调试符号，拒绝未映射路径、Source Link 和内嵌源码。构建过程不安装应用。
- `check-desktop.ps1` 在独立目录构建原生启动器和离屏测试程序，记录便携首次准备、复用和安装入口响应，使用合成播放集测试 1,000 行、搜索和滚动。输出在 `artifacts/desktop-check-*`。计时用于观察同机变化，CI 仅检查交互与按需渲染是否正常。
- 离屏检查写入 `artifacts\smt-ui`，默认只使用合成数据。发布截图仅使用模拟场景。
- `-SkipInstaller` 仅用于便携版开发。Windows CI 必须同时构建两种包，缺失编译器或不支持动态主题时中止。正式发布前使用干净输出目录构建全部包，并在 Windows 10 / 11、非管理员账号、缺少运行时的环境测试。
- 安装向导采用 [Inno Setup 内置的现代样式](https://jrsoftware.org/ishelp/topic_setup_wizardstyle.htm)，明暗跟随 Windows。简体中文采用[上游语言包](https://github.com/kira-96/Inno-Setup-Chinese-Simplified-Translation)，固定版本和许可见 THIRD-PARTY-NOTICES.txt。升级翻译时整份替换 packaging/zh-CN.isl，产品提示集中在 packaging/setup.iss。原生入口负责准备工作目录、承接已发布客户端的升级请求和失败恢复。
- 安装向导测试要求 PowerShell 7.4 以上。它会在独立目录编译向导，关闭系统卸载注册，将快捷方式写入测试目录。用模拟运行时目录验证拒绝安装，检查两种语言与桌面选项、换语言复装、卸载和个人文件保留。在独立 Windows 测试机分别验证两种安装范围、UAC、完成页启动和系统注册卸载，测试时保留用户数据。独立目录测试无法证明用户目录和系统入口可写。
- 更新演练使用一次性测试密钥和本地 HTTP 响应替身。检查签名与包摘要，首条下载线路模拟 HTTP 503，核对换线、原位更新、首启和恢复。若传入 `-Iscc`，额外运行两项通过真实安装向导和卸载程序的演练。不传参数时只运行原生入口和模拟安装器。测试不会读取正式签名密钥。
- 在已发布 SMT 清单后运行 `dotnet run --project Tests -c Release --no-build -- --probe-updates`，记录真实线路状态，再用已发布的两个版本分别完成便携和安装升级。

## 发布确认前

1. 使用 `Directory.Build.props` 的版本号核对两份 README、双语发布说明、第三方版本与许可、截图和已知限制。公开下载、徽章、仓库更新清单保持已发布版本。
2. 检查新增文件和暂存区，确保未纳入私人报告、游戏日志、证书、签名密钥或构建缓存。对照源码清单逐项检查 ZIP 的内容。用解压后的源码从空输出目录构建，核对程序包摘要。
3. 汇总安装、升级、卸载和人工恢复证据，区分模拟结果和真实用户环境。维护者确认前不创建远端标签、不发布、不替换公开清单。

## 确认后签名与发布

1. 提交审核过的源码，确认 Windows CI 完整通过。核对版本，准备对应版本标签，从该提交导出完整源码并在干净目录重建。为新装和升级分别核对范围、路径、设置与历史。记录构建环境和测试限制。
2. 确认程序包字节固定后，使用现有维护者身份签署更新清单。脚本用内置公钥复验签名。签名覆盖更新清单，Windows Authenticode 状态另行说明。私钥不随源码、产物或日志分发。

```powershell
$version = ([xml](Get-Content -LiteralPath .\Directory.Build.props -Raw)).Project.PropertyGroup.Version
$release = ".\artifacts\releases\$version"
.\packaging\sign-update.ps1 -ReleaseDirectory $release
```

3. 生成 `SHA256SUMS.txt`，覆盖两个 EXE、对应源码 ZIP、`update.json` 和 `update.sig`。上传这六个文件并发布 GitHub Pre-release。先从发布页复核六项下载、校验值、版本标签、签名和两份程序包，核对仓库主题。此时现有玩家仍读取旧清单。
4. 在两份 README 中切换下载、源码、摘要与版本徽章，移除候选版提示，更新试用说明、开发计划与验证记录。确认发布包可下载后才执行以下命令。该脚本会写入工作区 `updates/smt/`，核对变更后单独提交并推送到 `main`。

```powershell
.\packaging\publish-update-feed.ps1 -ReleaseDirectory $release
```

5. 用新的空目录校验线上签名和下载内容。该命令不会运行下载文件。另在测试机上分别从上个公开版本验证安装和便携更新、重启、失败恢复及卸载。记录真实线路与可用性。

```powershell
dotnet run --project Tests -c Release --no-build -- --verify-release $version ("artifacts/verify-" + [guid]::NewGuid()) Automatic
```

## 线路约定

内置线路为 GitHub、gh-proxy.com、ghproxy.net。自动选择时并行核对签名，以验证通过的最新版本为准。同版本优先使用耗时最短的线路。若同一最新版本的已签名发布内容不同则中止。下载换线时沿用已选定的标签、文件名、长度及摘要。手动选定的线路不回退到其他来源。自定义 HTTPS 镜像按以下相对路径存放同一批发布文件。

```text
latest/update.json
latest/update.sig
v0.2.0-beta.1/SMT-Portable-x64.exe
v0.2.0-beta.1/SMT-Setup-x64.exe
```

发布验收涵盖断网、超时、HTTP 错误、过期镜像、签名异常、下载摘要不符、空间不足、取消、文件占用、回退及重启。真实线路与模拟响应分开记录。
