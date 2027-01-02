# SPDX-License-Identifier: GPL-3.0-only
# Compile a private copy of the wizard. No real shortcuts, registration or elevation.
param([Parameter(Mandatory)][string]$Iscc)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$version = ([xml](Get-Content -LiteralPath "$repo\Directory.Build.props" -Raw)).Project.PropertyGroup.Version
$work = Join-Path $repo ('artifacts\setup-test-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$source = Get-Content -LiteralPath "$repo\packaging\setup.iss" -Raw
foreach ($expected in 'DefaultDirName={autopf}\SMT','PrivilegesRequired=admin','PrivilegesRequiredOverridesAllowed=dialog',
    'WizardStyle=modern dynamic','{cm:CreateDesktopIcon}',
    'UsePreviousPrivileges=yes','skipifsilent runasoriginaluser','Check: IsAdminInstallMode','{autodesktop}','{autoprograms}') {
    if (!$source.Contains($expected)) { throw "Installer contract missing $expected" }
}
foreach ($folder in 'packaging','Desktop\Assets','artifacts\smt\app') {
    New-Item -ItemType Directory -Path "$work\$folder" | Out-Null
}
foreach ($file in 'zh-CN.isl','installed.mode','wizard.bmp','wizard-small.bmp') {
    Copy-Item -LiteralPath "$repo\packaging\$file" -Destination "$work\packaging"
}
Copy-Item -LiteralPath "$repo\LICENSE","$repo\THIRD-PARTY-NOTICES.txt" -Destination $work
Copy-Item -LiteralPath "$repo\Desktop\Assets\smt.ico" -Destination "$work\Desktop\Assets"
# Inert substitutes ensure even a broken post-install setting cannot start SMT.
foreach ($name in 'SMT.exe','SMTLauncher.exe') {
    Set-Content -LiteralPath "$work\artifacts\smt\app\$name" -Value 'fixture' -Encoding Ascii
}
. "$PSScriptRoot\isolated-setup.ps1"
$script = New-IsolatedSetup $source "SMT-TEST-$([Guid]::NewGuid())"
# Redirect only the runtime root. Run the production folder scan before any writes.
$script = $script.Replace("Pattern := AddBackslash(Root)", "Pattern := AddBackslash(ExpandConstant('{src}\runtime'))")
Set-Content -LiteralPath "$work\packaging\setup.iss" -Encoding utf8BOM -Value $script
& $Iscc /Q "/DSmtVersion=$version" "/O$work" "$work\packaging\setup.iss"
if ($LASTEXITCODE) { throw 'Could not compile test wizard' }
function Invoke-TestInstall([string]$dir, [string]$lang, [string]$tasks, [switch]$ShouldRefuse, [string]$LogFile = "$dir-$lang.log") {
    $options = '/CURRENTUSER /SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LANG=' + $lang +
        ' /TASKS=' + $tasks + ' /DIR="' + $dir + '" /LOG="' + $LogFile + '"'
    $p = Start-Process -FilePath "$work\SMT-Setup-x64.exe" -WindowStyle Hidden -Environment @{ TEMP=$work; TMP=$work } -WorkingDirectory $work -PassThru -ArgumentList $options
    if (!$p.WaitForExit(30000)) { throw "Setup timed out for $lang in $work" }
    if ($ShouldRefuse) {
        if (!$p.ExitCode -or (Test-Path -LiteralPath $dir)) { throw "Unexpected installation in $dir" }
    } elseif ($p.ExitCode -ne 0) { throw "Setup failed for $lang with exit code $($p.ExitCode) in $work" }
}

$desktopRuntime = "$work\runtime\shared\Microsoft.WindowsDesktop.App"
Invoke-TestInstall "$work\missing" 'zhCN' '!desktopicon' -ShouldRefuse
foreach ($folder in '9.0.1','10.0.0-preview.1') {
    New-Item -ItemType Directory -Path "$desktopRuntime\$folder" | Out-Null
}
Invoke-TestInstall "$work\preview only" 'en' '!desktopicon' -ShouldRefuse
New-Item -ItemType Directory -Path "$desktopRuntime\10.0.1" | Out-Null
Write-Output 'PASS missing, older and preview-only runtime folders leave no install'

# A regular file in place of the parent directory exercises the real create-directory failure.
$blocked = "$work\occupied"
$failureLog = "$work\blocked-zhCN.log"
[IO.File]::WriteAllText($blocked, 'preserve')
Invoke-TestInstall "$blocked\SMT" 'zhCN' '!desktopicon' -ShouldRefuse -LogFile $failureLog
$failure = Get-Content -LiteralPath $failureLog -Raw
if ([IO.File]::ReadAllText($blocked) -ne 'preserve' -or !$failure.Contains('无法创建目录') -or
    !$failure.Contains('可写的安装位置') -or !$failure.Contains('错误 183') -or
    !$failure.Contains('安装程序未完成安装') -or $failure.Contains('Setup was not completed.')) {
    throw "Check localized installation failure and original file in $failureLog"
}
Write-Output 'PASS zhCN blocked destination shows recovery advice and preserves the blocking file'

foreach ($lang in 'zhCN','en') {
    # Exercise shortcut names and paths outside the system ANSI code page.
    $dir = "$work\test ⭐ $lang"
    $tasks = if ($lang -eq 'zhCN') { 'desktopicon' } else { '!desktopicon' }
    Invoke-TestInstall $dir $lang $tasks
    $label = if ($lang -eq 'zhCN') { '群星联机工具箱' } else { 'Stellaris Multiplayer Toolkit' }
    if (!(Test-Path -LiteralPath "$dir\Menu\$label.lnk") -or
        (Test-Path -LiteralPath "$dir\Desktop\$label.lnk") -ne ($lang -eq 'zhCN') -or
        !(Test-Path -LiteralPath "$dir\installed.mode") -or (Test-Path -LiteralPath "$dir\machine.mode")) {
        throw "Incorrect scope, language or shortcuts in $dir"
    }
    $target = Get-ShortcutTarget "$dir\Menu\$label.lnk"
    if ($target -ne "$dir\SMTLauncher.exe") { throw "Wrong shortcut target '$target' in $dir" }
    if ($lang -eq 'zhCN') {
        Copy-Item -LiteralPath "$dir\Menu\$label.lnk" -Destination "$work\other.lnk"
    }
    Write-Output "PASS $lang current user, menu launcher, desktop option $tasks"

    $other = if ($lang -eq 'zhCN') { 'en' } else { 'zhCN' }
    Invoke-TestInstall $dir $other $tasks
    $links = @(Get-ChildItem -LiteralPath $dir -Recurse -Filter '*.lnk')
    $expected = if ($lang -eq 'zhCN') { 2 } else { 1 }
    if ($links.Count -ne $expected -or !(Test-Path -LiteralPath "$dir\Menu\$label.lnk") -or
        (Test-Path -LiteralPath "$dir\Desktop\$label.lnk") -ne ($lang -eq 'zhCN')) {
        throw "Changed or duplicate shortcuts after $lang -> $other in $dir"
    }
    Write-Output "PASS $lang -> $other keeps existing shortcut names and desktop choice"
    Test-IsolatedUninstall $dir $work
    if (Get-ChildItem -LiteralPath $dir -Recurse -Filter '*.lnk') { throw "Shortcut left behind in $dir" }
    Write-Output "PASS $lang uninstall removes files and shortcuts, leaves unrelated data"
}

# Similar shortcut names can also belong to a different installation.
$dir = "$work\separate install"
New-Item -ItemType Directory -Path "$dir\Menu" | Out-Null
$otherLink = "$dir\Menu\群星联机工具箱.lnk"
Copy-Item -LiteralPath "$work\other.lnk" -Destination $otherLink
$before = (Get-FileHash -LiteralPath $otherLink).Hash
Invoke-TestInstall $dir 'en' '!desktopicon'
if ((Get-FileHash -LiteralPath $otherLink).Hash -ne $before -or
    !(Test-Path -LiteralPath "$dir\Menu\Stellaris Multiplayer Toolkit.lnk")) {
    throw 'A shortcut belonging to a different install was reused'
}
Write-Output 'PASS alternate language shortcut for a different target was left alone'

Test-IsolatedUninstall $dir $work
if ((Get-FileHash -LiteralPath $otherLink).Hash -ne $before) { throw 'Removed a different installation shortcut' }
Write-Output 'PASS uninstall scoped to this installation'
