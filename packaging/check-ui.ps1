# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
$oldFixture = $env:CONCORD_FIXTURE
$oldData = $env:CONCORD_PORTABLE_DATA
try {
    $dir = Join-Path (Get-Location) 'artifacts\ui-fixture'
    & dotnet restore Desktop --locked-mode
    if ($LASTEXITCODE -ne 0) { throw "Cannot restore the UI test build." }
    & dotnet publish Desktop -c Release -r win-x64 --self-contained false --no-restore -p:ConcordSmoke=true -o $dir
    if ($LASTEXITCODE -ne 0) { throw "Cannot publish the UI test build." }
    $env:CONCORD_FIXTURE = '1'
    $env:CONCORD_PORTABLE_DATA = Join-Path $dir 'Data'
    $app = Start-Process -FilePath (Join-Path $dir 'StellarisConcord.exe') -WorkingDirectory $dir -PassThru -WindowStyle Hidden
    if (-not $app.WaitForExit(60000)) {
        $app.Kill()
        throw 'UI test timed out.'
    }
    if ($app.ExitCode -ne 0) {
        Get-Content -LiteralPath (Join-Path $dir 'failure.txt') -Encoding UTF8 -ErrorAction SilentlyContinue
        throw "UI test exited with $($app.ExitCode)."
    }
    $report = Get-Content -LiteralPath (Join-Path $dir 'smoke.txt') -Encoding UTF8
    $report
    if (@($report -match 'embedded font runs:').Count -ne 11 -or -not ($report -match '^PASS ')) {
        throw 'Incomplete UI report.'
    }
} finally {
    $env:CONCORD_FIXTURE = $oldFixture
    $env:CONCORD_PORTABLE_DATA = $oldData
    Pop-Location
}
