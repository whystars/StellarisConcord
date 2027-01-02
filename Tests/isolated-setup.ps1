# SPDX-License-Identifier: GPL-3.0-only
# Test-only Inno compiler settings. All paths and shortcuts stay in a fresh workspace.
function New-IsolatedSetup([string]$Source, [string]$AppId) {
    $script = $Source.Replace('AppId=StellarisMultiplayerToolkit', "AppId=$AppId")
    $script = $script.Replace('[Setup]', "[Setup]`nUninstallable=yes`nCreateUninstallRegKey=no")
    $script = $script.Replace('CloseApplications=yes','CloseApplications=no')
    $script = $script.Replace('{autodesktop}', '{app}\Desktop').Replace('{autoprograms}', '{app}\Menu')
    $script = $script.Replace('{userprograms}', '{app}\Menu')
    if ($script -match '\{(auto|common|user)(desktop|programs)\}' -or
        $script -match '(?im)^\s*\[(Registry|UninstallRun|UninstallDelete|InstallDelete)\]' -or
        !$script.Contains("AppId=SMT-TEST-") -or !$script.Contains('CreateUninstallRegKey=no') -or
        !$script.Contains('CloseApplications=no')) {
        throw 'Setup fixture is not isolated'
    }
    return $script
}

function Get-ShortcutTarget([string]$Path) {
    $file = Get-Item -LiteralPath $Path
    $folder = (New-Object -ComObject Shell.Application).NameSpace($file.DirectoryName)
    return $folder.ParseName($file.Name).ExtendedProperty('System.Link.TargetParsingPath')
}

function Test-IsolatedUninstall([string]$Directory, [string]$Workspace) {
    $work = (Resolve-Path -LiteralPath $Workspace).Path
    $dir = Get-Item -LiteralPath $Directory
    $exe = Get-Item -LiteralPath (Join-Path $dir.FullName 'unins000.exe')
    if ($dir.Parent.FullName -ne $work -or $dir.LinkType -or $exe.LinkType -or
        !(Test-Path -LiteralPath "$dir\installed.mode") -or (Test-Path -LiteralPath "$dir\machine.mode")) {
        throw "Not an isolated current-user installation in $work"
    }
    $sentinel = Join-Path $dir.FullName '玩家自存.txt'
    [IO.File]::WriteAllText($sentinel, 'preserve')
    $options = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG="' + $dir.FullName + '-uninstall.log"'
    $p = Start-Process -FilePath $exe.FullName -WindowStyle Hidden -Environment @{TEMP=$work; TMP=$work} -WorkingDirectory $work -PassThru -ArgumentList $options
    if (!$p.WaitForExit(30000) -or $p.ExitCode -ne 0) { throw "Uninstaller failed in $dir" }
    # The first process exits while Inno's temporary copy removes the uninstaller.
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ((Test-Path -LiteralPath $exe.FullName) -and $timer.Elapsed.TotalSeconds -lt 10) {
        Start-Sleep -Milliseconds 100
    }
    foreach ($name in 'SMT.exe','SMTLauncher.exe','installed.mode','LICENSE','THIRD-PARTY-NOTICES.txt','unins000.exe','unins000.dat') {
        if (Test-Path -LiteralPath "$dir\$name") { throw "Uninstaller left $name behind in $dir" }
    }
    if ([IO.File]::ReadAllText($sentinel) -ne 'preserve') { throw "Uninstaller changed an unrelated file in $dir" }
}
