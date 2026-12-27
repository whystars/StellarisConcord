# 群星同调院 v0.1.0-beta.3 · 公开预览版

> 愿帝皇赐福每一次更新。镜像若有异，请以签名为准。

beta.3 更新器改用固定签名清单，避开 GitHub Releases API 的匿名请求限额。启动时自动并行探测 GitHub、`gh-proxy.com` 和 `ghproxy.net`，选取签名有效且版本最新的清单。下载失败或 SHA-256 不符时尝试其他线路。设置里也可手动选择线路或填写自定义 HTTPS 镜像。

## 下载

目标平台是 Windows 10 / 11 x64、Steam 版群星和官方 Paradox 启动器。中文界面，内嵌简体中文字体。请先从[微软官方下载页](https://dotnet.microsoft.com/download/dotnet/10.0)安装 .NET 10 Desktop Runtime x64。缺少运行时时，两个原生启动入口都会询问是否打开下载页。

| 文件 | 用途 |
|---|---|
| [StellarisConcord-Portable-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-Portable-x64.exe) | 单文件便携版。数据存放在旁边的 Data 文件夹 |
| [StellarisConcord-Setup-x64.exe](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-Setup-x64.exe) | 安装到当前用户目录。升级保留用户数据 |
| [完整源码 ZIP](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/StellarisConcord-0.1.0-beta.3-source.zip) | GPL-3.0-only 对应源码与构建脚本 |
| [SHA256SUMS.txt](https://github.com/whystars/StellarisConcord/releases/download/v0.1.0-beta.3/SHA256SUMS.txt) | 发布文件摘要 |

beta.1 和 beta.2 用户需手动安装 beta.3 一次。之后的版本通过静态签名 feed 检查更新。

## 使用与更新

在「本机校验」检查播放集、设置昵称并导出 .concord。队友在「多人对比」中导入结果，逐人检查版本、更新时间、安装批次和加载顺序。处理后重新校验并替换旧结果。最后以群星内的校验码和能否进房为准。

自动更新清单在 GitHub 仓库 `main` 分支的 `updates/latest/`。国内线路代理读取相同的原始清单和 release 文件。自定义镜像根目录按以下结构提供同一签名清单和发布包。

```text
mirror-root/
  latest/update.json
  latest/update.sig
  v0.1.0-beta.3/
    StellarisConcord-Portable-x64.exe
    StellarisConcord-Setup-x64.exe
```

签名清单固定了程序公钥和文件哈希。签名无效时不接受清单，SHA-256 不匹配时丢弃当前下载并换线路尝试。用户确认后才应用更新，不会静默安装。

## 本机验证与未验收项目

Windows 11 x64 开发机上通过 41 项测试、框架依赖发布构建和更新器合成 HTTP 测试。当前网络对 GitHub release 与两个默认代理的清单读取均成功。便携启动入口检查运行时后可以启动 WPF 应用，系统窗口边框随 Windows 原生绘制。GitHub Actions 状态见发布页关联的构建记录。

Windows 10、无运行时的干净电脑、完整安装升级卸载、真实更新替换和多人联机还未验收。微软当前 .NET 10 支持表对 Windows 10 限于 LTSC 与 Enterprise 版本，Home / Pro 兼容性尚未实测。程序没有 Authenticode 签名。请使用[问题模板](https://github.com/whystars/StellarisConcord/issues/new/choose)反馈。不要公开上传校验文件、原始日志、账号或本机路径。

[中文指南](README.md) · [English guide](README.en.md) · [详细验证记录](VALIDATION.md)

群星同调院是独立制作的玩家工具，采用 GPL-3.0-only。
