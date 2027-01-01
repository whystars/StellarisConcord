# SPDX-License-Identifier: GPL-3.0-only
# Windows only. Build real native launchers around a headless payload and mock installer.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$work = (New-Item -ItemType Directory -Path (Join-Path $repo ("artifacts\handoff-" + [guid]::NewGuid().ToString('N').Substring(0,8)))).FullName
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Requires MSVC x64 tools.' }
Write-Output $work
foreach ($dir in 'packaging','Desktop\Assets','fixture','artifacts\smt\app','artifacts\smt\installer','artifacts\old','artifacts\new') {
    [void](New-Item -ItemType Directory -Path (Join-Path $work $dir))
}
foreach ($name in 'portable.cmd','portable.cpp','setupboot.cpp','launcher.cpp','portable.rc','launcher.rc','update.h') {
    Copy-Item -LiteralPath "$repo\packaging\$name" -Destination "$work\packaging"
}
Copy-Item -LiteralPath "$repo\Desktop\Assets\smt.ico" -Destination "$work\Desktop\Assets"
Copy-Item -LiteralPath "$repo\Desktop\UpdateHandoff.cs" -Destination "$work\fixture"
Copy-Item -LiteralPath "$repo\Tests\UpdateFixture.cs.in" -Destination "$work\fixture\Program.cs"
Set-Content -LiteralPath "$work\artifacts\version.h" -Encoding Ascii -Value @(
    '#define SMT_NUMBERS 0,0,1,0','#define SMT_VERSION "0.0.1"')
Set-Content -LiteralPath "$work\fixture\Fixture.csproj" -Encoding Ascii -Value @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <OutputType>WinExe</OutputType>
    <PublishSingleFile>true</PublishSingleFile>
    <AssemblyName>SMT</AssemblyName>
  </PropertyGroup>
</Project>
'@
function New-FixturePackage([string]$Kind, [string]$Target) {
    & "$work\packaging\portable.cmd" $vs $Kind "artifacts\$Target"
    if ($LASTEXITCODE) { throw "Native fixture build failed for $Kind" }
}
Copy-Item -LiteralPath "$repo\Tests\UpdateFixture.lock.json" -Destination "$work\fixture\packages.lock.json"
dotnet restore "$work\fixture" -r win-x64 --locked-mode -p:SelfContained=false -v quiet
if ($LASTEXITCODE) { throw 'Fixture restore failed' }
foreach ($number in 1,2) {
    $out = if ($number -eq 1) { 'old' } else { 'new' }
    dotnet publish "$work\fixture" -c Release --no-restore -r win-x64 --self-contained false -p:Version=0.0.$number -o "$work\artifacts\$out" -v quiet
    if ($LASTEXITCODE) { throw 'Fixture publish failed' }
    Copy-Item -LiteralPath "$work\artifacts\$out\SMT.exe" -Destination "$work\artifacts\smt\app\SMT.exe" -Force
    New-FixturePackage "0.0.$number" $out
}
Copy-Item -LiteralPath "$work\artifacts\new\SMT.exe" -Destination "$work\artifacts\smt\installer\SMT-Setup-x64.exe"
New-FixturePackage launcher new
New-FixturePackage setup new

function Test-UpdateScenario([string]$Name) {
    $root = (New-Item -ItemType Directory -Path "$work\演练 $Name").FullName
    $stage = (New-Item -ItemType Directory -Path "$root\Data\SMT\Updates").FullName
    [IO.File]::WriteAllText("$root\test-only.txt", $Name)
    [IO.File]::WriteAllText("$root\Data\SMT\settings.json", 'preserve')
    if ($Name.StartsWith('installed')) {
        $exe = "$root\SMTLauncher.exe"
        $payload = "$root\SMT.exe"
        $new = "$work\artifacts\new\SMT.exe"
        Copy-Item -LiteralPath "$work\artifacts\smt\app\SMTLauncher.exe" -Destination $exe
        Copy-Item -LiteralPath "$work\artifacts\old\SMT.exe" -Destination $payload
        Copy-Item -LiteralPath $new -Destination "$root\next.exe"
        Copy-Item -LiteralPath "$work\artifacts\new\SMT-Setup-x64.exe" -Destination $stage
        [void](New-Item -ItemType File -Path "$root\installed.mode")
    } else {
        $exe = $payload = "$root\便携 版.exe"
        $new = "$work\artifacts\new\SMT-Portable-x64.exe"
        Copy-Item -LiteralPath "$work\artifacts\old\SMT-Portable-x64.exe" -Destination $exe
        Copy-Item -LiteralPath $new -Destination $stage
    }
    $original = (Get-FileHash -LiteralPath $payload).Hash
    $next = (Get-FileHash -LiteralPath $new).Hash
    if ($original -eq $next) { throw "Expected distinct versions" }
    $expected = if ($Name.EndsWith('-ok')) {'ready'} elseif ($Name -match '-changed|-refused') {'rejected'} else {'restored'}
    $start = [Diagnostics.ProcessStartInfo]::new($exe)
    $start.UseShellExecute = $false
    $start.WindowStyle = 'Hidden'
    $start.WorkingDirectory = $root
    $start.Environment['SMT_FIXTURE_ROOT'] = $root
    $start.Environment['TEMP'] = $start.Environment['TMP'] = $root
    $app = [Diagnostics.Process]::Start($start)
    if (!$app.WaitForExit(25000)) { throw "$Name did not exit" }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while (!(Test-Path -LiteralPath "$root\$expected") -and !(Test-Path -LiteralPath "$root\error.txt") -and $clock.Elapsed.TotalSeconds -lt 15) {
        Start-Sleep -Milliseconds 100
    }
    if (Test-Path -LiteralPath "$root\error.txt") { throw (Get-Content -LiteralPath "$root\error.txt" -Raw) }
    if ($app.ExitCode -or !(Test-Path -LiteralPath "$root\$expected")) { throw "Missing $expected in $Name" }
    if ($Name.EndsWith('-startup-failure') -and !(Test-Path -LiteralPath "$root\restart-attempted")) { throw 'New version never ran' }
    if ($Name.StartsWith('installed') -and !(Test-Path -LiteralPath "$root\setup-ran")) { throw 'Setup was skipped' }
    if (($expected -ne 'rejected') -ne (Test-Path -LiteralPath "$root\accepted")) { throw 'Wrong handoff state' }
    $desired = if ($expected -eq 'ready') { $next } else { $original }
    if ((Get-FileHash -LiteralPath $payload).Hash -ne $desired) { throw "$Name wrong version" }
    if ((Get-Content -LiteralPath "$root\Data\SMT\settings.json" -Raw) -ne 'preserve') { throw 'Data changed' }
    Write-Output "PASS $Name ($expected)"
}
foreach ($case in 'portable-ok','portable-startup-failure','portable-changed','portable-refused',
                   'installed-ok','installed-startup-failure','installed-setup-failure') {
    Test-UpdateScenario $case
}
