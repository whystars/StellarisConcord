<p align="center"><img src="Desktop/Assets/icon.png" width="84" height="84" alt="群星同调院"></p>
<h1 align="center">群星同调院 · Stellaris Concord</h1>
<p align="center">群星联机校验码不同？逐人对比 Mod 版本、创意工坊安装批次和加载顺序。</p>
<p align="center">
  <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.3"><img src="https://img.shields.io/badge/preview-v0.1.0--beta.3-00796b" alt="v0.1.0-beta.3"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0669ad" alt="Windows 10 / 11 x64">
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET_Desktop_Runtime-10_x64-512bd4" alt=".NET Desktop Runtime 10 x64"></a>
  <a href="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml"><img src="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml/badge.svg?branch=main" alt="Windows build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0--only-3e5766" alt="GPL-3.0-only"></a>
</p>
<p align="center"><a href="https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe"><strong>下载便携版</strong></a> · <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.3">预览说明与全部下载</a> · <a href="https://github.com/whystars/StellarisConcord/issues/new/choose">反馈问题</a> · <a href="README.en.md">English</a></p>

**运行环境**　目标为 Windows 10 / 11 x64、Steam 版《群星》与官方 Paradox 启动器。需要用户自行安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。界面为简体中文，内置中文字体。本预览在 Windows 11 x64 本机测试。Windows 10 尚未实测。微软当前 .NET 10 支持表对 Windows 10 限于 LTSC 与 Enterprise 版本，Windows 10 Home / Pro 兼容性未确认。详见[微软支持列表](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)。

| 下载 v0.1.0-beta.3 | 用途 |
|---|---|
| **[便携版](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe)** | 单 EXE。缺少运行时会询问是否打开微软下载页 |
| [安装版](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-Setup-x64.exe) | 安装到当前用户目录，检查运行时 |
| [完整源码](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-0.1.0-beta.3-source.zip) | GPL-3.0-only 对应源码与构建脚本 |
| [SHA-256 清单](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/SHA256SUMS.txt) | 校验上面三个文件 |

程序文件目前没有 Authenticode 代码签名。自动更新会验证 ECDSA 签名清单和下载文件的 SHA-256。

## 同一个版本，为什么还进不去？

四位玩家看到的 Mod 版本都是 4.6.2。展开「安装批次不同」可看到一人的 Steam 安装记录较早。

![多人对比示例。四位玩家版本相同，其中一人的安装批次和日期不同](docs/images/comparison.png)

[日间主题的本机校验页](docs/images/local.png) · 两张截图均使用虚构数据。

## 第一次使用

1. 安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。玩家不需要 .NET SDK。
2. 启动便携版或安装版。便携版数据存于 EXE 旁的 Data 文件夹。
3. 设置昵称，导出 .concord 文件或复制以 SC1: 开头的校验数据发给队友。
4. 在「多人对比」中加入本机并拖入队友文件，或粘贴数据。
5. 展开差异查看版本、更新时间和安装批次。玩家自行处理 Steam 下载或订阅，再重新校验。

只分享校验文件或复制的数据。不要发送 Data 文件夹、启动器数据库或 Steam 日志。

## 更新

启动后后台自动检查更新。默认并行检查 GitHub 和 `gh-proxy.com`、`ghproxy.net` 两条线路，采用通过 ECDSA 签名验证且版本最新的清单。下载时也会按线路重试，只有文件 SHA-256 正确才应用。设置中可立即检查、固定某条线路或填写自定义 HTTPS 镜像。检查失败时会显示线路和 HTTP 错误，方便排查。

更新清单位于项目 `main` 分支的 `updates/latest/update.json` 与 `update.sig`。GitHub 路线读取 raw 文件，国内线路代理相同清单与 release 下载。自定义镜像根目录提供 latest/update.json、latest/update.sig 和 <版本标签>/<文件名> 下的程序。用户确认后才下载并应用，个人数据保留在原处。

beta.1 和 beta.2 的更新器仍使用 GitHub API。用户需手动安装 beta.3 一次，后续版本再由新更新器自动发现。

## 怎样理解结果

- 「多数推测」用于启用状态和共同项顺序。房主也可能落后。
- 安装批次号不能用来排序。时间证据不足时只列出分组。
- 快查不扫描全部 Mod 内容。仍无法进房时，双方对相同 Mod 做深度校验。
- 快查、深度校验与游戏内校验码是不同证据，最终以游戏内结果为准。
- 默认离线。只有确认后才向 Steam 查询启用项 ID。工具不改订阅、加载顺序或游戏文件。

## 显示与反馈

程序内置 [Noto Sans SC](Desktop/Fonts/NOTICE.txt)，按 [SIL OFL 1.1](Desktop/Fonts/OFL.txt) 分发。生僻字符仍可能依赖系统字体。

遇到缺字、截断或窗口问题，请用[桌面反馈模板](https://github.com/whystars/StellarisConcord/issues/new?template=desktop.md)。误判请用[联机反馈模板](https://github.com/whystars/StellarisConcord/issues/new?template=comparison.md)，说明匿名玩家的版本、时间、批次和复查结果。不要上传完整校验数据或原始日志。

## 构建与检查

| 开发依赖 | 用途 |
|---|---|
| .NET 10 SDK（测试版本 10.0.301） | 编译 WPF 应用与测试 |
| Visual Studio 2022 C++ x64 工具、Windows SDK | 构建原生启动器 |
| Inno Setup 6（测试版本 6.7.3） | 安装包 |

在项目根目录运行：

```powershell
dotnet restore --locked-mode
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
.\packaging\check-ui.ps1
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

构建结果位于 `artifacts/releases/<版本号>`。使用 `-SkipInstaller` 可跳过安装版。界面测试使用合成数据。`--local` 测试会读取当前 Steam 环境。

## 文档与许可

[验证记录](VALIDATION.md) · [开发计划](DEVELOPMENT_PLAN.md) · [发布流程](docs/RELEASE_PLAN.md) · [预览说明](docs/PREVIEW.md) · [GPL-3.0-only](LICENSE) · [第三方声明](THIRD-PARTY-NOTICES.txt)

> 愿万千机魂，共应一声。
