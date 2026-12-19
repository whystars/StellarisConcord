<p align="center">
  <img src="Desktop/Assets/icon.png" width="84" height="84" alt="Stellaris Concord">
</p>
<h1 align="center">群星同调院 · Stellaris Concord</h1>
<p align="center">群星联机校验码不同？逐人对比 Mod 版本、创意工坊安装批次和加载顺序。</p>

<p align="center">
  <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.1"><img src="https://img.shields.io/badge/preview-v0.1.0--beta.1-00796b" alt="v0.1.0-beta.1"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0669ad" alt="Windows 10 / 11 x64">
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET_Desktop-10-512bd4" alt=".NET Desktop 10"></a>
  <a href="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml"><img src="https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml/badge.svg?branch=main" alt="Windows build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0--only-3e5766" alt="GPL-3.0-only"></a>
</p>
<p align="center">
  <a href="https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-x64.exe"><strong>下载便携完整版</strong></a> ·
  <a href="https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.1">预览版说明与全部下载</a> ·
  <a href="https://github.com/whystars/StellarisConcord/issues/new/choose">反馈问题</a> ·
  <a href="README.en.md">English</a>
</p>

**运行环境**　Windows 10 / 11 x64，Steam 版《群星》，官方 Paradox 启动器。界面为简体中文，内置中文字体。已在 Windows 11 x64 本机测试，Windows 10 和真实跨机联机仍待验证。

| 下载 v0.1.0-beta.1 | 运行时要求 | 适合谁 |
|---|---|---|
| **[便携完整版](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-x64.exe)** | 自带 .NET 10.0.16，无需预装 | 临时排查，给朋友只发这一个 EXE |
| [便携精简版](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-Lite-x64.exe) | 预装 [.NET 10 桌面运行时 x64](https://dotnet.microsoft.com/download/dotnet/10.0) | 已装运行时，想减小下载体积 |
| [安装版](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Setup-x64.exe) | 检测 .NET 10 桌面运行时 x64，缺少时引导下载 | 常用电脑，安装到当前用户目录 |

本预览版未做代码签名。可用 PowerShell 的 `Get-FileHash` 核对 [SHA-256 清单](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/SHA256SUMS.txt)。开发依赖见[构建与检查](#构建与检查)。

## 同一个版本，为什么还进不去？

四位玩家看到的 Mod 版本都是 4.6.2。展开「安装批次不同」可以看到，林深的安装记录比另外三人早一天。可以先请他检查 Steam 下载，再重新校验。

![多人对比示例。四位玩家版本相同，其中一人的安装批次和日期不同](docs/images/comparison.png)

[查看日间主题的本机校验页](docs/images/local.png) · 两张图均使用虚构数据。

## 第一次使用

1. 给朋友只发 **StellarisConcord-Portable-x64.exe**。放进自己可写的新文件夹，双击运行。第一次会解出运行组件，留出约 300 MB 可用空间。
2. 等待自动检查。确认播放集、游戏 Build 和启用数量。点击「设置昵称」，填写队友认识的名字。若两份本地记录不一致，先核对启动器和游戏清单。
3. 点击「导出文件」，把生成的 **.concord** 小文件发回群里。也可以点「复制校验数据」，将整段以 `SC1:` 开头的文本发给朋友。聊天软件截断长消息时请用文件。
4. 进入「多人对比」，点「加入本机」，再把收到的文件一起拖入或按 Ctrl+V 粘贴一份校验数据。房主也可以只比较导入的结果。旧工具导出的 v2、v3 环境 JSON 可以直接导入。
5. 展开问题 Mod 核对版本、更新时间和安装批次。切换「按玩家查看」复制个人清单。玩家自行检查 Steam 下载、播放集和订阅，完成后点「重新校验」，再次分享。导入时核对同名玩家后替换旧结果。

**只分享校验文件或复制的数据。** 不要发送 Data 文件夹、启动器数据库或 Steam 日志。旧版原始 JSON 可能含私人路径，建议直接重新采集。

## 怎样理解结果

- 「多数推测」仅用于启用状态和共同项的顺序。房主和多数人也可能下载了较早版本。
- 同一作者版本可能对应不同安装批次。安装批次号不能用来排序。时间证据不足时仅展示分组。
- 快查读取清单和描述文件，不扫描所有 Mod 内容。仍无法进房时，双方勾选同一批可疑 Mod，点「深度校验」重新分享。怀疑文件被手改时可强制复核全部文件。深度扫描可取消。
- 增量检查按路径、批次、大小和修改时间复用哈希。强制复核绕过缓存。快查、深度核对和实际游戏校验码是三种不同证据，最终以游戏内结果为准。
- 「近期变化」按需读取本机 Steam 日志。日志可轮换，发现新版本不表示已经装好。历史只存本机结果，可标记联机成功。点击左上角徽记查看关于页。
- 默认离线。只有主动确认「查询创意工坊更新」才会把启用的创意工坊条目 ID 交给 Steam 查询。创意工坊链接由浏览器打开。工具不代改订阅、加载顺序或游戏文件。

## 本地数据与升级

便携版将偏好、历史与缓存分别存入 Data 下的 settings.json、history.db 和 cache。完整版无法写入旁边目录时尝试当前用户的 LocalAppData 下的 StellarisConcord-Portable。安装版使用 LocalAppData 下的 StellarisConcord。可在设置里查看实际目录。关闭程序后替换 EXE 即可升级便携版。迁移可仅复制设置和历史，换机器后重新选择游戏库。

## 显示与反馈

程序内置 [Noto Sans SC](Desktop/Fonts/NOTICE.txt) 简体中文字体，按 [SIL OFL 1.1](Desktop/Fonts/OFL.txt) 分发，无需手动安装。按钮图标使用矢量图形。部分生僻字和其他语言的 Mod 名称可能依赖系统字体。若出现方框、重叠或看不清的文字，请在[显示问题反馈](https://github.com/whystars/StellarisConcord/issues/new?template=desktop.md)中注明 Windows 版本、系统语言、屏幕缩放、主题和页面，可附遮住个人信息的局部截图。

若遇到误判，请在[联机反馈](https://github.com/whystars/StellarisConcord/issues/new?template=comparison.md)中用玩家 A、B 说明各自的版本、时间和批次是否相同，以及处理后能否进房。请勿在公开反馈里粘贴完整校验数据或上传原始日志。

## 构建与检查

| 开发依赖 | 用途 |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（验证版本 10.0.301） | 编译 WPF 应用和运行测试 |
| Visual Studio 2022 C++ x64 构建工具、Windows SDK | 生成便携完整版和安装引导程序 |
| Inno Setup 6（验证版本 6.7.3） | 仅构建安装版时需要 |

在项目根目录用 PowerShell 执行以下命令。

```powershell
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
dotnet run --project Desktop -c Release
.\packaging\check-ui.ps1
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

要严格复现依赖，在上述 SDK 下先运行 `dotnet restore --locked-mode` 和 `dotnet restore Desktop -p:SelfContained=true --locked-mode`。普通构建和自带运行时的构建分别使用 `Desktop/packages.lock.json` 和 `Desktop/packages.full.lock.json`。其他 SDK 补丁版本可能会调整构建工具依赖。

界面检查使用模拟数据，输出在 `artifacts/ui-fixture`。最后一步生成的程序在 `artifacts/releases/<版本号>/`。只生成两个便携版可改用 `./packaging/build.ps1 -SkipInstaller`。第一个构建命令需要还原 NuGet 依赖。额外的 `dotnet run --project Tests -c Release -- --local` 会读取本机 Steam 环境。`--measure` 还会完整读取启用的 Mod 文件，耗时与数据量有关。

## 相关文档与许可

[验证记录](VALIDATION.md) · [开发计划](DEVELOPMENT_PLAN.md) · [发布流程](docs/RELEASE_PLAN.md) · [对应源码](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-0.1.0-beta.1-source.zip)

本项目为独立制作的玩家工具。许可为 [GPL-3.0-only](LICENSE)。[第三方声明](THIRD-PARTY-NOTICES.txt)。分发时保留许可证并向接收者提供与二进制版本对应的源码及构建脚本。

> 愿万千机魂，共应一声。
