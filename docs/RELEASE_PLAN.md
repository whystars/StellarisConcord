# SMT 发布流程

在 [StellarisMultiplayerToolkit](https://github.com/whystars/StellarisMultiplayerToolkit) 发布 [v0.2.0-beta.1 公开预览版](https://github.com/whystars/StellarisMultiplayerToolkit/releases/tag/v0.2.0-beta.1)，保留原有提交历史和更新签名身份。

## 构建

使用 Windows x64、PowerShell 7、.NET 10 SDK、Visual Studio C++ x64 工具、Windows SDK 和 Inno Setup 6。从源码根目录运行。版本在 `Directory.Build.props` 统一维护。

```powershell
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
.\packaging\check-ui.ps1
.\packaging\check-desktop.ps1
.\Tests\update-handoff.ps1
```

- 构建脚本按锁文件还原 `SMT.slnx`，运行核心、实验和隔离清理测试，再生成两种原生包。包检查读取版本、图标与嵌入程序，未实际安装到系统。
- `check-desktop.ps1` 在独立目录构建原生启动器和离屏测试程序，记录便携首次准备、复用和安装入口响应，使用合成播放集测试 1,000 行、搜索和滚动。输出在 `artifacts/desktop-check-*`。计时用于观察同机变化，CI 仅检查交互与按需渲染是否正常。
- 离屏检查写入 `artifacts\smt-ui`，默认只使用合成数据。发布截图仅使用模拟场景。
- `-SkipInstaller` 仅用于便携版开发。正式发布前使用干净输出目录构建全部包，并在 Windows 10 / 11、非管理员账号、缺少运行时的环境测试。
- 更新演练在独立临时目录编译两个版本的无窗口测试程序，使用正式交接代码和原生启动器。内层安装程序用测试替身，演练不会注册或卸载系统应用。发布前另测真实 Inno Setup 升级、恢复与卸载。
- 在已发布 SMT 清单后运行 `dotnet run --project Tests -c Release --no-build -- --probe-updates`，记录真实线路状态，再用已发布的两个版本分别完成便携和安装升级。

## 签名与发布

1. 核对版本和发布说明。使用当前维护者已有的 ECDSA P-256 签名身份。`sign-update.ps1` 在本机读取密钥，签名后用内置公钥复验。签名对象是更新清单，EXE 的 Authenticode 状态需另行说明。
2. 确认发布包最终字节不再改变。维护者在本机执行下列命令。私钥文件绝不随源码、产物或日志分发。

```powershell
$version = ([xml](Get-Content -LiteralPath .\Directory.Build.props -Raw)).Project.PropertyGroup.Version
$release = ".\artifacts\releases\$version"
.\packaging\sign-update.ps1 -ReleaseDirectory $release
.\packaging\publish-update-feed.ps1 -ReleaseDirectory $release
```

3. 发布脚本核对签名、版本标签、两个包的文件名、长度和摘要，复制 `update.json`、`update.sig` 到 `updates/smt/`。客户端只使用 SMT 专用清单。
4. 从对应版本标签生成完整 GPL-3.0-only 源码 ZIP。附上两个 EXE、源码、SHA256SUMS.txt、更新清单和签名。检查许可、截图、README 下载地址和仓库主题。
5. 先验证 GitHub Pre-release 上的文件可下载，再把更新清单发布到 `main`。复核远端哈希、签名、标签和 Actions。用以下命令从新的空目录路径验证签名和两个包的下载。该检查不会运行下载的程序。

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
