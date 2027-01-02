# SPDX-License-Identifier: GPL-3.0-only
# Windows only. Test signed downloads and native handoff around a headless payload.
# Supply ISCC to also install, update and uninstall a private copy of the wizard.
param([string]$Iscc)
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
Copy-Item -LiteralPath "$repo\Desktop\UpdateHandoff.cs","$repo\Core\UpdateManifest.cs","$repo\Local\ReleaseUpdates.cs","$repo\Local\AppStorage.cs" -Destination "$work\fixture"
Copy-Item -LiteralPath "$repo\Tests\TestFeed.cs.in" -Destination "$work\fixture\TestFeed.cs"
Copy-Item -LiteralPath "$repo\Tests\UpdateFixture.cs.in" -Destination "$work\fixture\Program.cs"
function Set-FixtureVersion([int]$Number) {
    Set-Content -LiteralPath "$work\artifacts\version.h" -Encoding Ascii -Value @(
        "#define SMT_NUMBERS 0,0,$Number,0", ('#define SMT_VERSION "0.0.' + $Number + '"'))
}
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
    Set-FixtureVersion $number
    New-FixturePackage launcher $out
    Copy-Item -LiteralPath "$work\artifacts\smt\app\SMTLauncher.exe" -Destination "$work\artifacts\$out"
    New-FixturePackage "0.0.$number" $out
}
Copy-Item -LiteralPath "$work\artifacts\new\SMT.exe" -Destination "$work\artifacts\smt\installer\SMT-Setup-x64.exe"
New-FixturePackage setup new

$sample = "$work\sample"
dotnet run --project "$repo\Tests" -c Release -- --create-update-fixture $sample
if ($LASTEXITCODE) { throw 'Could not generate sample history' }
$profileHashes = @{}
foreach ($file in 'settings.json','history.db','NameBackups\20261201-100000-0000000.txt') {
    $profileHashes[$file] = (Get-FileHash -LiteralPath "$sample\$file").Hash
}
$newLauncher = (Get-FileHash -LiteralPath "$work\artifacts\new\SMTLauncher.exe").Hash

function Test-UpdateScenario([string]$Name, [switch]$WithSetup) {
    $root = (New-Item -ItemType Directory -Path "$work\演练 $Name").FullName
    $data = (New-Item -ItemType Directory -Path "$root\Data").FullName
    Copy-Item -LiteralPath $sample -Destination "$data\SMT" -Recurse
    $stage = (New-Item -ItemType Directory -Path "$data\SMT\Updates").FullName
    [IO.File]::WriteAllText("$root\test-only.txt", $Name)
    $installed = $Name.StartsWith('installed')
    $feed = "$work\artifacts\new"
    if ($installed) {
        $exe = "$root\SMTLauncher.exe"
        $payload = "$root\SMT.exe"
        $new = "$feed\SMT.exe"
        if ($WithSetup) {
            $feed = "$work\artifacts\wizard-new"
            $options = '/CURRENTUSER /SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LANG=zhCN /TASKS=desktopicon /DIR="' + $root + '"'
            $p = Start-Process -FilePath "$work\artifacts\wizard-old\SMT-Setup-x64.exe" -WindowStyle Hidden -PassThru -ArgumentList $options -Environment @{TEMP=$work; TMP=$work} -WorkingDirectory $work
            if (!$p.WaitForExit(30000) -or $p.ExitCode -ne 0) { throw "Old setup failed in $root" }
        } else {
            Copy-Item -LiteralPath "$work\artifacts\old\SMTLauncher.exe" -Destination $exe
            Copy-Item -LiteralPath "$work\artifacts\old\SMT.exe" -Destination $payload
            Copy-Item -LiteralPath $new -Destination "$root\next.exe"
            Copy-Item -LiteralPath "$work\artifacts\new\SMTLauncher.exe" -Destination "$root\next-launcher.exe"
            [void](New-Item -ItemType File -Path "$root\installed.mode")
            if ($Name.StartsWith('installed-machine-')) {
                [void](New-Item -ItemType File -Path "$root\machine.mode")
            }
        }
    } else {
        $exe = $payload = "$root\便携 版.exe"
        $new = "$feed\SMT-Portable-x64.exe"
        Copy-Item -LiteralPath "$work\artifacts\old\SMT-Portable-x64.exe" -Destination $exe
    }
    $launcherHash = (Get-FileHash -LiteralPath $exe).Hash
    if ($installed -and $launcherHash -eq $newLauncher) { throw 'Launcher fixture needs distinct versions' }
    $original = (Get-FileHash -LiteralPath $payload).Hash
    $next = (Get-FileHash -LiteralPath $new).Hash
    if ($original -eq $next) { throw "Expected distinct versions" }
    $expected = if ($Name.EndsWith('-ok')) {'ready'} elseif ($Name -match '-changed|-refused|-unsigned|-corrupt') {'rejected'} else {'restored'}
    $start = [Diagnostics.ProcessStartInfo]::new($exe)
    $start.UseShellExecute = $false
    $start.WindowStyle = 'Hidden'
    $start.WorkingDirectory = $root
    $start.Environment['SMT_FIXTURE_ROOT'] = $root
    $start.Environment['SMT_FIXTURE_FEED'] = $feed
    $start.Environment['SMT_FIXTURE_VERSION'] = '0.0.2'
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
    if ($installed -and !$WithSetup -and $expected -ne 'rejected' -and !(Test-Path -LiteralPath "$root\setup-ran")) { throw 'Setup was skipped' }
    if (($expected -ne 'rejected') -ne (Test-Path -LiteralPath "$root\accepted")) { throw 'Wrong handoff state' }
    $desired = if ($expected -eq 'ready') { $next } else { $original }
    if ((Get-FileHash -LiteralPath $payload).Hash -ne $desired) { throw "$Name wrong version" }
    if ($expected -eq 'restored' -and ((Get-FileHash -LiteralPath $exe).Hash -ne $launcherHash -or
        (Get-ChildItem -LiteralPath $root -Filter '*.restore'))) { throw "Launcher recovery failed in $root" }
    $earlyRejection = $Name -match '-unsigned|-corrupt'
    if ($earlyRejection -eq (Test-Path -LiteralPath "$root\downloaded") -or
        ($earlyRejection -and (Get-ChildItem -LiteralPath $stage -Force)) -or
        (Get-ChildItem -LiteralPath $stage -Filter '*.download')) { throw "Wrong download state in $root" }
    if ($installed -and $expected -eq 'ready' -and (Get-FileHash -LiteralPath $exe).Hash -ne $newLauncher) {
        throw "Installer did not replace the old launcher in $root"
    }
    if ($WithSetup) {
        if ((Get-Content -LiteralPath "$root\$expected" -Raw) -ne $payload -or
            !(Test-Path -LiteralPath "$root\installed.mode") -or (Test-Path -LiteralPath "$root\machine.mode")) {
            throw "Incorrect restart or installer scope in $root"
        }
        foreach ($location in 'Menu','Desktop') {
            $links = @(Get-ChildItem -LiteralPath "$root\$location" -Filter '*.lnk')
            if ($links.Count -ne 1 -or (New-Object -ComObject WScript.Shell).CreateShortcut($links[0].FullName).TargetPath -ne $exe) {
                throw "Incorrect $location shortcut after update"
            }
        }
        Test-IsolatedUninstall $root $work
        if (Get-ChildItem -LiteralPath $root -Recurse -Filter '*.lnk') { throw 'Shortcut survived uninstall' }
    }
    foreach ($file in $profileHashes.Keys) {
        if ((Get-FileHash -LiteralPath "$data\SMT\$file").Hash -ne $profileHashes[$file]) {
            throw "$file changed in $Name"
        }
    }
    Write-Output "PASS $Name ($expected)"
}
foreach ($case in 'portable-ok','portable-startup-failure','portable-changed','portable-refused',
                   'portable-unsigned','portable-corrupt','installed-unsigned','installed-corrupt',
                   'installed-partial-install','installed-ok','installed-startup-failure','installed-setup-failure',
                   'installed-machine-ok','installed-machine-partial-install','installed-machine-setup-failure','installed-machine-startup-failure') {
    Test-UpdateScenario $case
}

if ($Iscc) {
    . "$PSScriptRoot\isolated-setup.ps1"
    Copy-Item -LiteralPath "$repo\LICENSE","$repo\THIRD-PARTY-NOTICES.txt" -Destination $work
    foreach ($file in 'zh-CN.isl','installed.mode','wizard.bmp','wizard-small.bmp') {
        Copy-Item -LiteralPath "$repo\packaging\$file" -Destination "$work\packaging"
    }
    $source = Get-Content -LiteralPath "$repo\packaging\setup.iss" -Raw
    $script = New-IsolatedSetup $source "SMT-TEST-$([Guid]::NewGuid())"
    Set-Content -LiteralPath "$work\packaging\setup.iss" -Encoding utf8BOM -Value $script
    foreach ($number in 1,2) {
        $out = if ($number -eq 1) { 'old' } else { 'new' }
        $target = New-Item -ItemType Directory -Path "$work\artifacts\wizard-$out"
        Copy-Item -LiteralPath "$work\artifacts\$out\SMT.exe" -Destination "$work\artifacts\smt\app\SMT.exe" -Force
        Copy-Item -LiteralPath "$work\artifacts\$out\SMTLauncher.exe" -Destination "$work\artifacts\smt\app\SMTLauncher.exe" -Force
        Set-FixtureVersion $number
        & $Iscc /Q "/DSmtVersion=0.0.$number" "/O$work\artifacts\smt\installer" "$work\packaging\setup.iss"
        if ($LASTEXITCODE) { throw 'Could not compile private installer' }
        New-FixturePackage setup "wizard-$out"
        Copy-Item -LiteralPath "$work\artifacts\$out\SMT-Portable-x64.exe" -Destination $target.FullName
    }
    Test-UpdateScenario 'installed-wizard-ok' -WithSetup
    Test-UpdateScenario 'installed-wizard-startup-failure' -WithSetup
}
