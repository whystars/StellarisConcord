# 群星同调院 v0.1.0-beta.2 · 公开预览版

> 愿帝皇赐福每一次更新。镜像若有异，请以签名为准。

本版新增 Windows 原生窗口边框与启动入口，要求用户安装 .NET 10 Desktop Runtime x64，不附带 .NET。启动后自动检查更新，也可在设置里手动检查或指定镜像。更新清单经 ECDSA 签名，应用还会校验文件 SHA-256，确认后才应用。

## 下载

目标平台是 Windows 10 / 11 x64、Steam 版群星和官方 Paradox 启动器。中文界面，内嵌简体中文字体。请先从[微软官方下载页](https://dotnet.microsoft.com/download/dotnet/10.0)安装 .NET 10 Desktop Runtime x64。缺少运行时时，两个原生启动入口都会询问是否打开下载页。

| 文件 | 用途 |
|---|---|
| [StellarisConcord-Portable-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-Portable-x64.exe) | 单文件便携版。数据存放在旁边的 Data 文件夹 |
| [StellarisConcord-Setup-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-Setup-x64.exe) | 安装到当前用户目录。升级保留用户数据 |
| [完整源码 ZIP](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/StellarisConcord-0.1.0-beta.2-source.zip) | GPL-3.0-only 对应的源码与构建脚本 |
| [SHA256SUMS.txt](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.2/SHA256SUMS.txt) | 发布文件摘要 |

首次公开版 beta.1 没有更新检查器，现有用户需手动安装 beta.2 一次。

## 使用与更新

在「本机校验」检查播放集、设置昵称并导出 .concord。队友在「多人对比」中导入结果，逐人检查版本、更新时间、安装批次和加载顺序。处理后重新校验并替换旧结果。最后以群星内的校验码和能否进房为准。

应用默认启动时检查 GitHub。设置可选自动、只用 GitHub或只用镜像，也提供立即检查。自动模式在 GitHub 失败后尝试设置的镜像。镜像根目录按以下结构提供当前清单与版本文件。

```text
mirror-root/
  latest/update.json
  latest/update.sig
  v0.1.0-beta.2/
    StellarisConcord-Portable-x64.exe
    StellarisConcord-Setup-x64.exe
```

签名清单固定了程序公钥和文件哈希。无有效签名或哈希不匹配时，应用会拒绝更新。不会静默安装。用户确认后，安装版启动已校验的安装程序，便携版通过原生启动器安全替换主 EXE。

## 本机验证与未验收项目

Windows 11 x64 开发机上通过 39 项测试、框架依赖发布构建和更新器合成 HTTP 测试。签名清单、GitHub 与镜像源选择、自动回退和下载摘要均已通过自动化验证。便携启动入口检查运行时后可以启动 WPF 应用，系统窗口边框随 Windows 原生绘制。公开 GitHub Actions 状态以实际发布提交为准。

Windows 10、无运行时的干净电脑、完整安装升级卸载、另一台电脑互传和真实多人联机还未验收。微软当前 .NET 10 支持表对 Windows 10 限于 LTSC 与 Enterprise 版本，Windows 10 Home / Pro 兼容性尚未实测。程序没有 Authenticode 签名。本机用户安装的运行时只在本机复测，尚未验证不同 .NET 10 servicing 版本。请使用[问题模板](https://github.com/whystars/StellarisConcord/issues/new/choose)反馈。不要公开上传校验文件、原始日志、账号或本机路径。详见[微软 .NET Windows 支持列表](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)。

[中文指南](README.md) · [English guide](README.en.md) · [详细验证记录](VALIDATION.md)

群星同调院是独立制作的玩家工具，采用 GPL-3.0-only。
