<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="Desktop/Assets/logo-night.png">
    <img src="Desktop/Assets/icon.png" width="84" height="84" alt="SMT">
  </picture>
</p>
<h1 align="center">SMT · 群星联机工具箱</h1>
<p align="center">Stellaris Multiplayer Toolkit</p>
<p align="center">
  <img src="https://img.shields.io/badge/preview-0.2.0--beta.1-24697b" alt="0.2.0-beta.1">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0669ad" alt="Windows 10 / 11 x64">
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET_Desktop_Runtime-10_x64-512bd4" alt=".NET Desktop Runtime 10 x64"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPL--3.0--only-3e5766" alt="GPL-3.0-only"></a>
</p>
<p align="center"><a href="README.en.md">English</a> · <a href="VALIDATION.md">验证记录</a> · <a href="DEVELOPMENT_PLAN.md">开发计划</a> · <a href="https://github.com/whystars/StellarisMultiplayerToolkit/issues/new/choose">反馈</a></p>

联机前先互发环境指纹。如果指纹不同，导入全队报告，就能核对哪些人启用了不同的 Mod、谁的创意工坊版本可能落后，或哪些文件受加载顺序影响。房主也可以是需要更新的人。

**[v0.2.0-beta.1 公开预览版](https://github.com/whystars/StellarisMultiplayerToolkit/releases/tag/v0.2.0-beta.1)**　[下载安装版](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SMT-Setup-x64.exe) · [下载便携版](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SMT-Portable-x64.exe) · [校验值](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SHA256SUMS.txt) · [完整源码](https://github.com/whystars/StellarisMultiplayerToolkit/releases/download/v0.2.0-beta.1/SMT-0.2.0-beta.1-source.zip)

请全队使用同一版本重新校验。首次使用可参考[预览版试用流程](docs/PREVIEW.md)。更新清单由维护者签名，两个 EXE 均未使用 Windows Authenticode 签名。

> **下载的是 beta.1**，安装版仅为当前用户安装。以下截图和说明对应 [beta.2 候选版](docs/releases/v0.2.0-beta.2.md)，安装向导和界面已有变化。

## 运行环境

目标平台为 Windows 10 / 11 x64、Steam 版《群星》和官方 Paradox 启动器。需要单独安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。界面为简体中文，内嵌中文字体。Windows 10 实机兼容性待验证。

| 程序 | 用法 | 数据位置 |
|---|---|---|
| `SMT-Setup-x64.exe` | 新装默认面向所有用户，目录为 `%ProgramFiles%\SMT`。选择「仅为我安装」时默认使用 `%LOCALAPPDATA%\Programs\SMT` | `%LOCALAPPDATA%\SMT` |
| `SMT-Portable-x64.exe` | 放在可写目录，双击运行。分享程序时只发这个 EXE | EXE 旁的 `Data\SMT` |

安装向导跟随 Windows 明暗主题，提供简体中文和英文。可勾选「创建桌面快捷方式」，完成页可立即启动。从 beta.1 通过「软件更新」升级时沿用当前用户目录。新装选择「为所有用户安装」时，按 Windows 提示确认管理员权限。

首次运行跟随 Windows 应用主题。点左侧「设置」可选日间、夜间或跟随系统，点顶部日月图标可直接切换。已保存的主题会保留。关闭 Windows 动画效果后，星球跟随、页面切换和弹窗动效会一起停用。点击左上角 SMT 图标可查看版本、快捷键和许可。

## 和队友核对

1. 打开「本机校验」。工具会核对启动器播放集和实际加载清单。两者冲突时可选择一份生成报告，解决冲突后再计算环境指纹。
2. 点「复制指纹」，把完整内容发给队友。对方按 Ctrl+V 即可核对。首页只显示前 16 位，工具会核对算法标识、Steam Build 和完整指纹。
3. 有差异或缺少证据时，点「分享报告」。复制 `SMT1:` 开头的文本，或发送 `.smt` 文件。进入「多人对比」，加入本机并粘贴或拖入其他玩家的报告。
4. 点开差异项，核对每个人的版本、安装批次和时间。点「复制建议」发给相关玩家。由玩家在 Steam 里检查下载，必要时重新订阅，再按 F5 复查并发回新报告。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/local.png">
  <img src="docs/images/local-light.png" alt="本机校验与环境指纹，使用模拟数据">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/comparison.png">
  <img src="docs/images/comparison-light.png" alt="四人示例中，一位玩家的安装批次和生效内容与其余三人不同">
</picture>

上图中四人都显示 4.6.2，林深的安装批次和生效内容却与另三人不同。可以先请林深检查创意工坊下载，再交换指纹。默认按多数人的配置给出建议，遇到平票需人工核对。

### 优先看哪些差异

| 对比结果 | 建议 |
|---|---|
| 游戏 Build、校验清单或本体内容不同 | 先核对游戏版本、测试分支及 Steam 文件完整性 |
| 生效内容不同 | 同一路径下的文件内容不同。即使版本和安装批次相同，也可定位到相关 Mod。点开查看各组玩家、文件数量和摘要 |
| 生效范围不同 | 先核对文件增删和加载顺序。其他 Mod 可能覆盖了这个 Mod 的一部分文件 |
| 安装批次不同，生效内容一致 | 仍保留每人的版本和更新时间，优先复查其他差异 |

![同版本同批次的内容差异，模拟数据](docs/images/same-batch.png)

环境指纹每次重读清单内生效的文件。深度校验则覆盖整个 Mod，允许复用本机缓存。两种结果用途不同。报告只附带数量和摘要，文件路径与内容留在本机。大列表建议分享 `.smt` 文件，避免群聊截断。

安装批次号不能直接比较大小，判断新旧还要看更新时间。要核对某个 Mod 的完整文件，可勾选后使用「深度校验」。怀疑缓存漏掉改动时勾选「强制完整复核」。

环境指纹采用游戏校验清单与同路径覆盖规则，仍需真实跨机验证。进房以游戏结果为准。实验依据和限制见[配对验证](research/ChecksumLab/README.md)。

## 快速查找 Mod

点环境指纹右上角的箭头收起大图，保留指纹、复制和核对按钮。工具会记住这项选择。搜索后，表头勾选框仅影响筛选结果。「深度校验」括号中的数量包括暂时隐藏的已选项。

| 快捷键 | 操作 |
|---|---|
| Ctrl + 1 / Ctrl + 2 | 切换本机和多人页面 |
| Ctrl + F / Esc | 搜索 Mod 名称或创意工坊 ID，清空搜索。多人对比时会切到完整列表 |
| ↓ / ↑ | 从搜索框按 ↓ 进入本机列表，随后上下移动 |
| 空格 / Enter | 勾选当前 Mod 或打开详情 |
| Page Up / Page Down / Home / End | 翻页或跳到首尾 |
| F5 | 重新校验本机 |

![模拟长列表，收起指纹区](docs/images/long-list.png)

## 上次能进房，今天变了什么

进房成功后，可在「校验历史」找到对应记录，点「标记联机成功」。下次打开历史，点顶部的「与本机对比」，能看到新增或停用的 Mod、相对顺序、版本、安装批次、更新时间和生效文件的变化。没有成功标记也能排查，在任意一条记录上点「选作对照」，再选另一条「对比两次」。

![按时间对比两次校验，模拟数据](docs/images/history-changes.png)

工具只记录运行过的校验。重复快查会更新最近检查时间，保留已标记的快照和以前的深度校验证据。筛选条件按最近检查时间计算。清理未标记记录会覆盖所有时间范围，确认前请检查数量。

## 联机昵称

先退出群星和 Paradox 启动器。打开「联机昵称」，输入新名字或填入报告昵称。点「备份并修改」核对新旧值，确认后工具会备份当前 `settings.txt`，只替换顶层 `name` 字段。要撤销，在备份列表选择「恢复此昵称」，其他游戏设置保留当前值。账号或启动器可能覆盖昵称，请在大厅确认。

![联机昵称与恢复，模拟数据](docs/images/nickname.png)

## 本机数据

- 报告昵称只用于分享。`NameBackups` 保存每次修改前的完整设置文件，请勿公开分享。
- 设置、历史、缓存、昵称备份留在本机。报告含昵称、播放集、Mod 列表和校验信息，建议仅在联机小组内分享。反馈问题前请遮住个人信息。
- 校验可离线进行。可选创意工坊查询会向 Steam 发送工坊 ID。工具不会自动改订阅或清理旧数据。

## 软件更新

默认在启动 8 秒后检查一次，之后每 6 小时检查一次。可在侧栏「软件更新」关闭自动检查。检查更新只请求发布清单和签名，不上传玩家报告。

- 自动模式同时访问 GitHub、gh-proxy.com 和 ghproxy.net。选择通过签名验证的最新版本，同版本优先用响应快的线路。也可以固定其中一条线路，或填写[自定义 HTTPS 镜像](docs/RELEASE_PLAN.md#线路约定)。
- 侧栏显示「发现新版本」或「有新版本」时，点开查看变更和包大小。选择「下载并重启」后会下载对应的安装版或便携版。下载期间可取消，自动模式下下载失败会换线。
- 「未找到发布清单」表示线路没有返回清单。可切换到自动模式后重试。连接超时、缺少签名、校验失败会单独列出。只有通过签名、大小和 SHA-256 校验的更新包才会启动。

全机安装的更新可能需要管理员确认。若新版首次启动失败且无法自动写回原程序，请保留提示中的备份，用原版本安装包选择相同范围和目录覆盖安装。个人设置和历史保存在独立的数据目录。

![软件更新示例，版本与线路状态均为模拟](docs/images/updates.png)

## 构建与测试

完整构建需要 Windows x64、PowerShell 7.4 以上、.NET 10 SDK、MSVC x64、Windows SDK 和 Inno Setup 6.6 以上。构建脚本按锁文件还原依赖并运行核心与指纹测试。从仓库根目录执行，按本机安装位置调整编译器路径。

```powershell
$iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
.\packaging\build.ps1 -Iscc $iscc
.\Tests\installer.ps1 -Iscc $iscc
.\Tests\update-handoff.ps1 -Iscc $iscc
.\packaging\check-ui.ps1
.\packaging\check-desktop.ps1
```

包输出到 `artifacts\releases\<版本>`。仅生成便携版可加 `-SkipInstaller`。如需重绘图像，用安装了 Pillow、NumPy、SciPy 的 Python 运行 `python tools/artwork/art.py`。详见[打包流程](docs/RELEASE_PLAN.md)。

## 许可

独立玩家工具，采用 [GPL-3.0-only](LICENSE)。参见[第三方声明](THIRD-PARTY-NOTICES.txt)和[字体许可](Desktop/Fonts/OFL.txt)。
