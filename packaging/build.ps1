param([string]$Iscc, [switch]$SkipInstaller)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    function Invoke-ConcordDotnet {
        & dotnet @args
        if ($LASTEXITCODE -ne 0) { throw "dotnet failed with $LASTEXITCODE" }
    }
    Invoke-ConcordDotnet build StellarisConcord.slnx -c Release
    Invoke-ConcordDotnet run --project Tests -c Release --no-build
    $version = ([xml](Get-Content -LiteralPath 'Directory.Build.props' -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^(\d+)\.(\d+)\.(\d+)(-[a-z0-9.]+)?$') { throw "Invalid package version" }
    $release = "artifacts\releases\$version"
    New-Item -ItemType Directory -Path $release -Force | Out-Null
    $numbers = "$($Matches[1]),$($Matches[2]),$($Matches[3]),0"
    Set-Content -LiteralPath 'artifacts\version.h' -Encoding Ascii -Value @(
        "#define CONCORD_NUMBERS $numbers", ('#define CONCORD_VERSION "' + $version + '"')
    )
    foreach ($mode in @('lite','full')) {
        $self = if ($mode -eq 'full') { 'true' } else { 'false' }
        $name = if ($mode -eq 'full') { 'Portable' } else { 'Portable-Lite' }
        Invoke-ConcordDotnet publish Desktop -c Release --self-contained $self "-p:EnableCompressionInSingleFile=$self" -o "artifacts\$mode"
        if ($mode -eq 'lite') {
            Copy-Item -LiteralPath "artifacts\$mode\StellarisConcord.exe" -Destination "$release\StellarisConcord-$name-x64.exe" -Force
        } else {
            $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
            $vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
            if (-not $vs) { throw "MSVC x64 build tools are required." }
            $bundle = (Get-FileHash -Algorithm SHA256 -LiteralPath "artifacts\full\StellarisConcord.exe").Hash.Substring(0,12)
            & .\packaging\portable.cmd $vs $bundle $release
            if ($LASTEXITCODE -ne 0) { throw "Could not build portable launcher." }
        }
    }
    if (-not $SkipInstaller) {
        if (-not $Iscc) {
            $Iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
            if (-not $Iscc) { $Iscc = "artifacts\compiler\tools\ISCC.exe" }
        }
        $innerSetup = New-Item -ItemType Directory -Path 'artifacts\installer' -Force
        & $Iscc /Qp "/DConcordVersion=$version" ("/O"+$innerSetup.FullName) packaging\setup.iss
        if ($LASTEXITCODE -ne 0) {throw "Inno Setup failed with $LASTEXITCODE"}
        & .\packaging\portable.cmd $vs setup $release
        if ($LASTEXITCODE -ne 0) { throw "Could not build the installer launcher." }
    }
    Get-ChildItem -LiteralPath $release -File | Select-Object Name, Length
} finally {
    Pop-Location
}
