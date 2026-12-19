# 群星同调院 GitHub 发布流程

[v0.1.0-beta.1](https://github.com/whystars/StellarisConcord/releases/tag/v0.1.0-beta.1) 为首个公开预览版，用于收集实际联机反馈。首发支持目标为 Windows 10 / 11 x64、Steam 版群星和官方 Paradox 启动器。

## 发布前检查

- 更新[中英文说明](../README.md)、合成数据截图、[预览版文案](PREVIEW.md)、问题模板和[验证记录](../VALIDATION.md)，确保版本与下载链接对应。
- 核对 [GPL-3.0-only](../LICENSE) 全文、[第三方声明](../THIRD-PARTY-NOTICES.txt)、字体来源及许可。代码和打包脚本随源码提供。
- 复核 Git 作者信息与提交清单。排除游戏文件、真实快照、日志、个人路径、缓存、构建目录、私钥和安装工具。检查截图只含演示数据。

## 打包与发布

1. 将检查过的更改合入 `main`。检查 Windows 工作流的打包和合成界面测试。工作流只读，无自动发布步骤。缺少 Inno Setup 时工作流只构建两个便携版。
2. 在干净目录从待发布提交构建三个包，运行 [README 中的测试](../README.md)。核对产品版本和许可证，确认发布用程序为正常构建。记录实际验证范围。将标签 `v0.1.0-beta.1` 指向同一提交。
3. 用同一标签导出对应完整源码，在发布目录生成 SHA-256 清单。以下命令在项目根目录执行，要求已有本地标签，发布目录只放本次产物。

```powershell
$version = '0.1.0-beta.1'
$dir = "artifacts/releases/$version"
$archive = "StellarisConcord-$version-source.zip"
git archive --format=zip --prefix=StellarisConcord/ --output="$dir/$archive" "v$version"
if ($LASTEXITCODE -ne 0) { throw 'Archive failed' }
$names = @($archive, 'StellarisConcord-Portable-x64.exe', 'StellarisConcord-Portable-Lite-x64.exe', 'StellarisConcord-Setup-x64.exe')
$rows = foreach ($name in $names) {
    $hash = Get-FileHash -LiteralPath "$dir/$name" -Algorithm SHA256 -ErrorAction Stop
    $hash.Hash.ToLowerInvariant() + '  ' + $name
}
$rows | Set-Content -LiteralPath "$dir/SHA256SUMS.txt" -Encoding ascii
```

4. 依照 [GitHub 发布说明](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository) 创建草稿，使用[首发文案](PREVIEW.md)。勾选 **Pre-release**，上传三个 EXE、源码 ZIP 和 `SHA256SUMS.txt`。下载草稿附件复核哈希与源码后再公开。预览版不标为稳定版。
5. 通过 Issues 记录试用结果。若修复问题，递增为 `beta.2` 等新版本，保留旧版附件和复现记录。严重误判、数据暴露或无法启动时先明确公告受影响的版本。

## 预览期最有价值的反馈

| 场景 | 需要确认的结果 |
|---|---|
| 两人版本字符串相同、安装批次不同，恰好房主落后 | 玩家和房主各自能看到双方证据。较早一方更新后重新导入，记录差异是否消失、游戏是否进房 |
| 三人启用状态为 2 对 1，或两人 1 对 1 | 多数建议有推测标识。平票、时间未知或冲突时不武断指定落后者 |
| 文件和群聊文本分别传递一次 | 两端得出相同分组。截断或损坏的内容有可理解的提示。替换同名玩家后人数正确 |
| 非中文系统、小窗口、跨屏幕移动 | 在 100%、125%、150% 实际缩放下检查两页、弹窗和两套主题，重点看中文、长名称、版本和完整批次 |
| Windows 10 与 11，普通账户和无桌面运行时的环境 | 完整版首次启动、精简版提示、安装引导、升级、卸载和数据保留符合说明 |
| 快查一致仍无法进房 | 对相同 Mod 进行深度校验，核实建议、耗时、复查结果与游戏内表现。单独测试自愿启用的在线查询 |

## 何时转稳定版

建议在两种 Windows 版本上复核上述安装与显示场景，收齐至少一次真实双人和一次三人以上对比反馈，覆盖一次实际的创意工坊更新不同步和修复复查。解决仍可复现的启动失败、数据损坏、隐私泄露和错误指定更新对象等问题。用候选提交再次跑完测试，更新已知限制，再决定是否发布 **v0.1.0**。没有固定倒计时。
