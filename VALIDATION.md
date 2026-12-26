# 群星同调院本地验证记录

本记录仅描述已在当前开发机执行的检查。自动化样例不代表真实多人联机成功。

## v0.1.0-beta.2 已验证

- Windows 11 Pro 23H2 x64，系统 Build 22631，.NET SDK 10.0.301，已安装 .NET 10 Desktop Runtime。
- `dotnet build StellarisConcord.slnx -c Release` 完成，0 警告、0 错误。
- `dotnet run --project Tests -c Release` 的 39 项测试通过，包含快照拒绝、签名清单篡改、GitHub 发布数据、镜像回退、下载摘要和篡改包拒绝。
- `packaging/build.ps1` 成功生成便携版和安装版。便携启动器约 10.1 MiB，安装包约 9.1 MiB。发布 EXE 尚无 Authenticode 签名。
- `packaging/check-ui.ps1` 完成合成数据下的 11 个界面场景，覆盖日间、夜间、长文本和 100% / 125% / 150% 缩放，字体检查通过。
- 将便携 EXE 复制到包含中文和空格的新目录后启动。原生启动器识别已安装运行时，成功展开并启动框架依赖 WPF 应用，关闭后启动器正常退出。

## 尚未验收

- Windows 10、不同 Windows 用户以及没有 .NET Desktop Runtime 的干净系统。微软当前 .NET 10 支持表对 Windows 10 限于 LTSC 与 Enterprise 版本，Home / Pro 兼容性仍需实测，详见[微软支持列表](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)。
- 安装包在隔离 Windows 用户目录中的完整安装、覆盖升级、卸载和无运行时提示流程。
- 应用对真实 GitHub release 的端到端升级，和真实镜像的传输。更新器目前通过带合成 HTTP 响应与测试密钥的自动化测试验证。
- 另一台电脑互传、群聊传输、真实多人联机及游戏内校验码。
- 不同 .NET 10 servicing 版本和各类显示缩放设备。

## 复现

在项目目录运行：

```powershell
dotnet restore --locked-mode
dotnet build StellarisConcord.slnx -c Release
dotnet run --project Tests -c Release
.\packaging\check-ui.ps1
.\packaging\build.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

`--local` 会读取当前 Steam 与官方启动器数据。界面检查使用合成结果，不会把本机校验数据写入截图。

远端 Windows 构建状态见 [GitHub Actions](https://github.com/whystars/StellarisConcord/actions/workflows/windows.yml)。
