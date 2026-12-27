# 群星同调院发布流程

当前预览为 v0.1.0-beta.3。beta.1 / beta.2 用户需手动安装 beta.3 一次。beta.3 起，应用通过仓库静态签名 feed 探测更新，不请求 GitHub Releases API。

## 构建与签名

1. 安装 .NET 10 SDK、Visual Studio 2022 C++ x64 工具、Windows SDK 和 Inno Setup 6。
2. 锁定还原、测试、检查界面并构建便携版和安装版。
3. 使用本机 LocalAppData 中的 ECDSA P-256 私钥生成更新清单。私钥永不进入 Git。脚本会验证它与应用内固定公钥匹配。

```powershell
dotnet restore --locked-mode
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
.\packaging\check-ui.ps1
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
.\packaging\sign-update.ps1 -ReleaseDirectory .\artifacts\releases\0.1.0-beta.3
```

清单绑定版本、标签、说明、两个发布包的文件名、长度和 SHA-256。应用校验签名后才信任清单。

## 发布顺序

1. 检查两个 EXE 并生成 SHA-256 清单。程序目前没有 Authenticode 签名。
2. 运行 `publish-update-feed.ps1`，脚本验证清单签名和资产哈希，并把 feed 文件复制到 `updates/latest/`。将代码与 feed 一起提交、打版本标签，再从标签生成 GPL-3.0-only 源码 ZIP。
3. 先建立 GitHub Pre-release 并上传源码 ZIP、两个 EXE、SHA256SUMS.txt、update.json 和 update.sig。
4. 确认 Release 对外可下载后，推送包含 feed 的 `main` 提交。这样客户端在 release 资产可用后才会发现新版本。
5. 复查 feed 的 ECDSA 签名、发布包哈希、GitHub 远端资产摘要、标签和 Actions。

## 更新线路

内置线路读取同一份签名 feed。GitHub 使用 `raw.githubusercontent.com` 和 GitHub Releases 下载。国内线路为 `gh-proxy.com` 与 `ghproxy.net`，经当前网络实测可读 release 小文件。更多线路需经真实请求验证后再加入。代理只提供传输，不能改写签名清单或替换程序内容。

自动检查并行请求三条内置线路，选取签名通过的最新版本。下载失败或摘要不匹配会尝试其他线路。设置可固定线路或填写自定义 HTTPS 镜像。失败提示保留每条线路的 HTTP 状态或超时信息。GitHub API 不用于客户端更新检查，避免匿名 IP 限流。

自定义镜像根目录按以下结构提供与 GitHub 完全相同的文件。

```text
mirror-root/
  latest/update.json
  latest/update.sig
  v0.1.0-beta.3/StellarisConcord-Portable-x64.exe
  v0.1.0-beta.3/StellarisConcord-Setup-x64.exe
```

## 预览验收

- 运行锁定还原、构建、核心测试和两个主题的界面检查。
- 测试 GitHub 或镜像超时、HTTP 错误、签名错误、旧缓存和线路返回不同版本。
- 测试下载线路失败、摘要不符、安装更新、便携启动器替换和数据保留。
- 补做 Windows 10 / 11、未安装运行时、真实跨机结果交换和多人联机验证。没有执行的项目标明未验收。
- 确认 GPL-3.0-only 源码、字体和第三方声明随 release 可查。

稳定版发布前整理公开反馈，复查 Windows 10 支持范围、安装升级、实际更新替换和多人联机结果。
