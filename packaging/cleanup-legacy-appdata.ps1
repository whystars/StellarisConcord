# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
<#
.SYNOPSIS
预览或清理当前 Windows 用户的群星同调院旧版数据。
.EXAMPLE
.\cleanup-legacy-appdata.ps1
只列出待清理内容。
.EXAMPLE
.\cleanup-legacy-appdata.ps1 -Apply
退出旧版后永久删除列出的项目。可加 -Confirm 要求再次确认。
.DESCRIPTION
只处理 LocalAppData 下已知的旧版数据、缓存和临时文件。保留 signing、
未知文件、安装目录、SMT 数据和游戏文件。不会卸载程序或修改注册表。
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param([switch] $Apply)

function Invoke-ConcordLegacyCleanup {
    [CmdletBinding(SupportsShouldProcess = $true)]
    param(
        [Parameter(Mandatory)][string] $LocalRoot,
        [switch] $Apply
    )
    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    if ($env:OS -ne 'Windows_NT' -or $LocalRoot -notmatch '^[a-zA-Z]:[\\/]') {
        throw '未找到当前用户的本地 AppData，已停止。'
    }
    $root = [IO.Path]::GetFullPath($LocalRoot).TrimEnd('\')
    if ($root.Length -le 3 -or !(Test-Path -LiteralPath $root -PathType Container)) {
        throw 'AppData 目录无效，已停止。'
    }
    $prefix = $root + '\'
    $plan = [Collections.Generic.List[object]]::new()
    $linkFlag = [IO.FileAttributes]::ReparsePoint

    # No recursive deletes. Recheck every component immediately before each operation.
    function Assert-ConcordPath([string] $Path, [bool] $IsDirectory) {
        $full = [IO.Path]::GetFullPath($Path)
        if (($full -ne $root -and !$full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) -or $full -ne $Path) {
            throw "路径越界，已停止：$Path"
        }
        $cursor = [IO.Path]::GetPathRoot($full)
        foreach ($part in $full.Substring($cursor.Length).Split('\')) {
            $cursor = [IO.Path]::Combine($cursor, $part)
            $attrs = [IO.File]::GetAttributes($cursor)
            if ($attrs -band $linkFlag) { throw "路径包含链接，已停止：$cursor" }
        }
        if ([bool]($attrs -band [IO.FileAttributes]::Directory) -ne $IsDirectory) {
            throw "项目类型已改变，已停止：$Path"
        }
    }

    # Only enter listed subdirectories. In particular, never inspect the signing directory.
    $guidFolder = '^Concord-\{[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\}$'
    $rules = @{
        Local = @{
            '^StellarisConcord$' = 'Profile'
            '^StellarisConcord-Portable$' = 'Portable'
            '^Temp$' = 'Temp'
            $guidFolder = 'Setup'
        }
        Temp = @{
            '^\.net$' = 'DotNet'
            '^stellaris-concord-update\.(json|sig)$' = 'File'
            $guidFolder = 'Setup'
        }
        Profile = @{
            '^(settings\.json|history\.db(?:-wal|-shm|-journal)?)$' = 'File'
            '^cache$' = 'Cache'
            '^Updates$' = 'Updates'
        }
        Cache = @{ '^[0-9a-f]{64}\.json(?:\.tmp)?$' = 'File' }
        Updates = @{ '^StellarisConcord-(Portable|Setup)-x64\.exe(?:\.download)?$' = 'File' }
        Setup = @{ '^StellarisConcord-Setup\.exe$' = 'File' }
        Runtime = @{ '^[0-9a-f]{12}$' = 'Bundle' }
        Bundle = @{
            '^(StellarisConcord\.exe|setup-\d+\.tmp)$' = 'File'
            '^dotnet$' = 'PrivateDotNet'
        }
        DotNet = @{ '^(StellarisConcord|群星同调院)$' = 'Extracts' }
        Extracts = @{ '^[a-z0-9_-]{12}$' = 'Native' }
        Native = @{
            '^(D3DCompiler_47_cor3|PenImc_cor3|PresentationNative_cor3|vcruntime140_cor3|wpfgfx_cor3|e_sqlite3)\.dll$' = 'File'
        }
    }
    $rules.Portable = $rules.Profile + @{ '^Runtime$' = 'Runtime' }
    $rules.PrivateDotNet = $rules.DotNet

    function Find-ConcordItems([string] $Folder, [string] $Kind) {
        $keep = $Kind -in 'Local','Temp','DotNet'
        $children = Get-ChildItem -LiteralPath $Folder -Force
        # A GUID directory without the original setup executable is ambiguous.
        if ($Kind -eq 'Setup' -and !($children | Where-Object Name -eq 'StellarisConcord-Setup.exe')) {
            return $false
        }
        foreach ($entry in $children) {
            $next = $null
            foreach ($pattern in $rules[$Kind].Keys) {
                if ($entry.Name -match $pattern) { $next = $rules[$Kind][$pattern]; break }
            }
            if (!$next) {
                $keep = $true
                if ($Kind -notin 'Local','Temp','DotNet') { Write-Host "保留  $($entry.FullName)" }
                continue
            }
            if (($entry.Attributes -band $linkFlag) -or ($entry.PSIsContainer -ne ($next -ne 'File'))) {
                Write-Warning "已跳过链接或类型异常的项目：$($entry.FullName)"
                $keep = $true
                continue
            }
            $path = $entry.FullName
            Assert-ConcordPath $path $entry.PSIsContainer
            if ($entry.PSIsContainer) {
                if (!(Find-ConcordItems $path $next)) { $keep = $true }
            } else {
                $plan.Add([pscustomobject]@{ Path = $path; Dir = $false; Bytes = $entry.Length; Stamp = $entry.LastWriteTimeUtc })
            }
        }
        if (!$keep) {
            $plan.Add([pscustomobject]@{ Path = $Folder; Dir = $true; Bytes = 0; Stamp = $null })
        }
        return !$keep
    }

    # Check the root and its parents before listing even the first directory.
    Assert-ConcordPath $root $true
    [void](Find-ConcordItems $root 'Local')
    $files = 0
    $bytes = 0L
    foreach ($item in $plan) {
        if ($item.Dir) { Write-Host "空目录  $($item.Path)" }
        else { Write-Host "文件    $($item.Path)"; $files++; $bytes += $item.Bytes }
    }
    if (!$plan.Count) { Write-Host '没有可清理的旧版残留。'; return }
    $summary = "$files 个文件，$($plan.Count - $files) 个清理后为空的目录，$bytes 字节"
    Write-Host "合计    $summary"
    if (!$Apply) {
        Write-Host '仅预览，未删除任何文件。确认后加 -Apply 执行永久清理。'
        return
    }
    if (!$PSCmdlet.ShouldProcess($root, "永久清理旧版数据和临时文件（$summary）")) { return }
    if (Get-Process -Name 'StellarisConcord','StellarisConcordLauncher','StellarisConcord-Portable-x64','StellarisConcord-Setup-x64','StellarisConcord-Setup','群星同调院' -ErrorAction SilentlyContinue) {
        throw '请先退出群星同调院和旧版安装程序，再执行清理。'
    }
    $done = 0
    foreach ($item in $plan) {
        try {
            if ($item.Path -eq $root) { throw '不能删除 AppData 根目录。' }
            Assert-ConcordPath $item.Path $item.Dir
            if ($item.Dir) {
                [IO.Directory]::Delete($item.Path, $false)
            } else {
                $current = Get-Item -LiteralPath $item.Path -Force
                if ($current.Length -ne $item.Bytes -or $current.LastWriteTimeUtc -ne $item.Stamp) {
                    throw '文件在预览后发生变化，请重新检查。'
                }
                Remove-Item -LiteralPath $item.Path -ErrorAction Stop -Confirm:$false
            }
            $done++
        } catch {
            throw "已清理 $done 项，处理 $($item.Path) 时停止。$($_.Exception.Message)"
        }
    }
    Write-Host "已清理 $summary。"
}

if ($MyInvocation.InvocationName -ne '.') {
    Invoke-ConcordLegacyCleanup -LocalRoot ([Environment]::GetFolderPath('LocalApplicationData')) @PSBoundParameters
}
