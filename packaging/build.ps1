param([string]$Iscc, [switch]$SkipInstaller)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    function Invoke-SmtDotnet {
        & dotnet @args
        if ($LASTEXITCODE -ne 0) { throw "dotnet failed with $LASTEXITCODE" }
    }
    Invoke-SmtDotnet restore SMT.slnx --locked-mode
    Invoke-SmtDotnet build SMT.slnx -c Release --no-restore
    Invoke-SmtDotnet run --project Tests -c Release --no-build
    Invoke-SmtDotnet run --project research/ChecksumLab -c Release --no-build -- --self-test
    & (Join-Path $PSScriptRoot '../Tests/cleanup-legacy-appdata.tests.ps1')
    $version = ([xml](Get-Content -LiteralPath 'Directory.Build.props' -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^(\d+)\.(\d+)\.(\d+)(-[a-z0-9.]+)?$') { throw "Invalid package version" }
    $release = "artifacts\releases\$version"
    New-Item -ItemType Directory -Path $release -Force | Out-Null
    $numbers = "$($Matches[1]),$($Matches[2]),$($Matches[3]),0"
    Set-Content -LiteralPath 'artifacts\version.h' -Encoding Ascii -Value @(
        "#define SMT_NUMBERS $numbers", ('#define SMT_VERSION "' + $version + '"')
    )
    Invoke-SmtDotnet publish Desktop -c Release -r win-x64 --self-contained false --no-restore -o artifacts\smt\app
    Invoke-SmtDotnet run --project Tests -c Release --no-build -- --symbols "Desktop\bin\Release\net10.0-windows\win-x64\SMT.dll"
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (-not $vs) { throw "MSVC x64 build tools are required." }
    & .\packaging\portable.cmd $vs launcher $release
    if ($LASTEXITCODE -ne 0) { throw "Could not build application runtime checker." }
    & .\packaging\portable.cmd $vs $version $release
    if ($LASTEXITCODE -ne 0) { throw "Could not build portable launcher." }
    Invoke-SmtDotnet run --project Tests -c Release --no-build -- --package $version "artifacts\smt\app\SMTLauncher.exe"
    Invoke-SmtDotnet run --project Tests -c Release --no-build -- --package $version "$release\SMT-Portable-x64.exe" "artifacts\smt\app\SMT.exe"
    if (-not $SkipInstaller) {
        if (-not $Iscc) {
            $Iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
            if (-not $Iscc) {
                $systemIscc = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe'
                $Iscc = @($systemIscc, "artifacts\compiler\tools\ISCC.exe") |
                    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
            }
            if (-not $Iscc) { throw "Specify Inno Setup 6.6 or newer with -Iscc or build only the portable app with -SkipInstaller." }
        }
        $innerSetup = New-Item -ItemType Directory -Path 'artifacts\smt\installer' -Force
        & $Iscc /Qp "/DSmtVersion=$version" ("/O"+$innerSetup.FullName) packaging\setup.iss
        if ($LASTEXITCODE -ne 0) {throw "Inno Setup failed with $LASTEXITCODE"}
        & .\packaging\portable.cmd $vs setup $release
        if ($LASTEXITCODE -ne 0) { throw "Could not build the installer launcher." }
        Invoke-SmtDotnet run --project Tests -c Release --no-build -- --package $version "$release\SMT-Setup-x64.exe" "$innerSetup\SMT-Setup-x64.exe"
    }
    Get-ChildItem -LiteralPath $release -File | Select-Object Name, Length
} finally {
    Pop-Location
}
