# 群星同调院发布流程

当前公开预览为 v0.1.0-beta.2。beta.1 用户需要手动安装 beta.2 一次。之后的预览和稳定版由已验证的应用更新器分发。

## 构建与签名

1. 安装 .NET 10 SDK、Visual Studio 2022 C++ x64 工具、Windows SDK 和 Inno Setup 6。
2. 在项目根目录执行以下命令，确保依赖来自锁文件，测试与两个发布包成功。
3. 创建只发便携版的发布构建后，签名更新清单。私钥保存在本机 LocalAppData\StellarisConcord\signing，绝不进 Git。要迁移发布流程，维护者需要通过安全渠道备份 P-256 私钥。公钥固定在应用中。

```powershell
dotnet restore --locked-mode
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
.\packaging\check-ui.ps1
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
.\packaging\sign-update.ps1 -ReleaseDirectory .\artifacts\releases\0.1.0-beta.2
```

签名脚本产生 update.json 与 update.sig。清单绑定版本、标签、说明文字、两个下载包的文件名、长度和 SHA-256。应用先校验清单签名，再检查下载内容摘要。每个发布使用同一公钥。

## 发布检查

- 确认版本、日期、README 和预览说明匹配。
- 从清单逐个核对 EXE 名称、大小、哈希。便携版为单 EXE 原生启动器，应用本体依赖用户安装的 .NET 10 Desktop Runtime x64。
- 测试 Windows 10、11，已装和未装运行时两种环境。检查两个启动器都能让玩家主动打开微软官方下载页。
- 验证 GitHub 自动更新、立即检查、镜像选择、镜像故障回退、签名失败和摘要不符。
- 在便携模式验证更新能替换启动 EXE、等待进程退出、启动新版本并保留 Data。安装模式验证安装程序可关闭旧应用且保留用户目录。
- 通过 GitHub Actions 后，将完整源码 ZIP、两个 EXE、SHA256SUMS.txt、update.json、update.sig 上传为 Pre-release。设置远端标签与本地提交一致，公开前下载附件核对哈希。
- beta.1 用户要手动安装 beta.2。之后的更新由应用处理。稳定版发布前必须在受支持的 Windows 10 / 11 环境补齐未验收项目。

## 镜像协议

镜像根目录按以下结构发布与 GitHub 完全相同的签名文件和原始程序。

```text
mirror-root/
  latest/update.json
  latest/update.sig
  v0.1.0-beta.2/StellarisConcord-Portable-x64.exe
  v0.1.0-beta.2/StellarisConcord-Setup-x64.exe
```

镜像不重打包、不编辑清单，也不生成新的签名。把同一 release 的 signed manifest 和 assets 原样复制即可。设置里手动指定镜像根地址。自动模式只有在 GitHub 检查失败后才尝试这个地址。

## 稳定版验收

覆盖 Windows 10 和 11、实际跨机结果交换、至少两人和多人配置、安装更新与回退、镜像离线和错误下载。调查公开反馈中的启动失败、数据损坏和错误归因。整理新的验证记录后再决定发布 v0.1.0。
