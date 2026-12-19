# 群星同调院 v0.1.0-beta.1 · 首个公开预览版

> 愿帝皇赐福每一次下载。若校验码仍有异，请先看看房主。

几个人打开了同一份播放集，游戏里却显示不同的校验码？同调院会把每个人的 Mod 版本、更新时间和 Steam 安装批次列在一起，帮你找出先检查谁的哪一个 Mod。房主也可能落后。

## 下载一个就够了

适用于 Steam 版群星、官方 Paradox 启动器，目标平台为 Windows 10 / 11 x64。界面为中文，已内置简体中文字体。

| 文件 | 适用场景 |
|---|---|
| [StellarisConcord-Portable-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-x64.exe) | 推荐给临时排查的玩家。自带 .NET 10.0.16，放入可写文件夹后双击 |
| [StellarisConcord-Portable-Lite-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Portable-Lite-x64.exe) | 已装 .NET 10 桌面运行时 x64，想下载小一点的便携版 |
| [StellarisConcord-Setup-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-Setup-x64.exe) | 常用电脑安装，检测并引导下载桌面运行时 |
| [StellarisConcord-0.1.0-beta.1-source.zip](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/StellarisConcord-0.1.0-beta.1-source.zip) | 对应源码、许可和构建脚本 |
| [SHA256SUMS.txt](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.1/SHA256SUMS.txt) | 上述四个文件的摘要，可用 PowerShell 的 `Get-FileHash` 核对 |

## 两分钟开始排查

1. 每个人打开「本机校验」，检查播放集，设置不同的昵称。
2. 导出 `.concord` 发给队友，也可以复制整段校验数据。只发给一起联机的人，别发整个 Data 目录。
3. 任何人都可以进入「多人对比」，加入本机并拖入队友的文件。展开差异，逐人核实版本、时间和批次。加载配置按多数推测，版本新旧单独判断。
4. 在 Steam 里自行处理下载或订阅，再点「重新校验」并替换旧结果。仍进不去时，双方选择相同的可疑 Mod 进行深度校验。

工具默认离线，不修改订阅、加载顺序或游戏文件。可选的创意工坊查询会在确认后向 Steam 发送启用的创意工坊条目 ID。

## 已知限制和反馈

本版未签名。已在 Windows 11 x64 上测试两种便携版，另用模拟玩家验证多人对比。Windows 10、无运行时的干净系统、安装升级卸载、非中文系统、跨屏缩放和真实多人联机仍待验证。工具无法保证游戏内校验码相同。

欢迎通过 [Issues](https://github.com/whystars/StellarisConcord/issues/new/choose) 反馈。尤其想知道「哪一方更新了哪个 Mod，复查和实际进房结果如何」。请用 A、B 代替真实昵称，隐去账号和路径。不要公开上传校验文件、复制文本或原始日志。

**English** — This preview compares Stellaris Workshop manifests and playsets on Windows x64. The UI is in Chinese. Choose **Portable** for the bundled runtime. Only share exports with your group. Please report anonymized results and any rendering issues.

[使用说明](https://github.com/whystars/StellarisConcord/blob/v0.1.0-beta.1/README.md) · [English guide](https://github.com/whystars/StellarisConcord/blob/v0.1.0-beta.1/README.en.md) · [验证记录](https://github.com/whystars/StellarisConcord/blob/v0.1.0-beta.1/VALIDATION.md)

群星同调院是独立制作的玩家工具，采用 GPL-3.0-only。字体与第三方组件的许可随源码提供。
