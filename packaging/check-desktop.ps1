# SPDX-License-Identifier: GPL-3.0-only
# Run the native launchers with an isolated WPF test payload, never the production executable.
param([ValidateRange(1,10)][int]$Repeats=3)
$ErrorActionPreference='Stop'
$repo = Split-Path -Parent $PSScriptRoot
$work = (New-Item -ItemType Directory -Path (Join-Path $repo ("artifacts\desktop-check-" + [guid]::NewGuid().ToString('N').Substring(0,8)))).FullName
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Requires MSVC x64 tools.' }
$version = ([xml](Get-Content -LiteralPath "$repo\Directory.Build.props" -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^(\d+)\.(\d+)\.(\d+)(-[a-z0-9.]+)?$') { throw 'Invalid version' }
$numbers = "$($Matches[1]),$($Matches[2]),$($Matches[3]),0"
Write-Output $work
foreach ($dir in 'packaging','Desktop\Assets','artifacts\smt\app','portable') {
    [void](New-Item -ItemType Directory -Path (Join-Path $work $dir))
}
foreach ($name in 'portable.cmd','portable.cpp','launcher.cpp','portable.rc','launcher.rc','update.h') {
    Copy-Item -LiteralPath "$repo\packaging\$name" -Destination "$work\packaging"
}
Copy-Item -LiteralPath "$repo\Desktop\Assets\smt.ico" -Destination "$work\Desktop\Assets"
Set-Content -LiteralPath "$work\artifacts\version.h" -Encoding Ascii -Value @(
    "#define SMT_NUMBERS $numbers",('#define SMT_VERSION "' + $version + '"'))
$app = "$work\artifacts\smt\app"
dotnet restore "$repo\Desktop" --locked-mode -v quiet
if ($LASTEXITCODE) { throw 'Restore failed' }
dotnet publish "$repo\Desktop" -c Release -r win-x64 --self-contained false --no-restore -p:SmtSmoke=true -o $app -v quiet
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item -LiteralPath "$repo\packaging\installed.mode" -Destination $app
& "$work\packaging\portable.cmd" $vs launcher portable
if ($LASTEXITCODE) { throw 'Launcher build failed' }
& "$work\packaging\portable.cmd" $vs $version portable
if ($LASTEXITCODE) { throw 'Portable build failed' }

function Measure-SmtDesktop([string]$Name,[string]$File,[string]$OutputFolder,[string]$Mode='startup') {
    $start = [Diagnostics.ProcessStartInfo]::new($File)
    $start.UseShellExecute = $false
    $start.WindowStyle = 'Hidden'
    $start.WorkingDirectory = Split-Path -Parent $File
    $start.Environment['SMT_BENCHMARK'] = $Mode
    $start.Environment['SMT_READ_ONLY'] = '0'
    $path = Join-Path $OutputFolder 'timing.txt'
    $from = [DateTime]::UtcNow
    $start.Environment['SMT_START_TICKS'] = [Diagnostics.Stopwatch]::GetTimestamp().ToString()
    $proc = [Diagnostics.Process]::Start($start)
    if (!$proc.WaitForExit(60000)) { throw "Timed out during $Name" }
    if ($proc.ExitCode -or !(Test-Path -LiteralPath $path) -or (Get-Item -LiteralPath $path).LastWriteTimeUtc -lt $from) {
        Get-Content -LiteralPath "$OutputFolder\failure.txt" -ErrorAction SilentlyContinue | Write-Warning
        throw "Missing measurement for $Name"
    }
    $log = Get-Content -LiteralPath $path
    if (!($log -match '^start_ms=') -or ($Mode -eq 'list' -and !($log -match '^PASS desktop benchmark'))) {
        throw "Incomplete result for $Name"
    }
    "$Name  $($log -join '  ')"
    $proc.Dispose()
}
$portable = "$work\portable\SMT-Portable-x64.exe"
$expanded = "$work\portable\Data\SMT\App\$version"
Measure-SmtDesktop 'portable-first' $portable $expanded
foreach ($i in 1..$Repeats) {
    Measure-SmtDesktop "portable-reuse-$i" $portable $expanded
    Measure-SmtDesktop "installed-$i" "$app\SMTLauncher.exe" $app
}
Measure-SmtDesktop 'list' "$app\SMTLauncher.exe" $app 'list'
