# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $dir = Join-Path (Get-Location) 'artifacts\smt-ui'
    & dotnet restore Desktop --locked-mode
    if ($LASTEXITCODE -ne 0) { throw "Cannot restore the UI test build." }
    & dotnet publish Desktop -c Release -r win-x64 --self-contained false --no-restore -p:SmtSmoke=true -o $dir
    if ($LASTEXITCODE -ne 0) { throw "Cannot publish the UI test build." }
    $started = [DateTime]::UtcNow
    $app = Start-Process -FilePath (Join-Path $dir 'SMT.exe') -WorkingDirectory $dir -PassThru -WindowStyle Hidden
    if (-not $app.WaitForExit(60000)) {
        $app.Kill()
        throw 'UI test timed out.'
    }
    if ($app.ExitCode -ne 0) {
        Get-Content -LiteralPath (Join-Path $dir 'failure.txt') -Encoding UTF8 -ErrorAction SilentlyContinue | Write-Warning
        throw "UI test exited with $($app.ExitCode)."
    }
    if ((Get-Item -LiteralPath (Join-Path $dir 'smoke.txt')).LastWriteTimeUtc -lt $started) {
        throw 'Missing fresh smoke test results.'
    }
    $report = Get-Content -LiteralPath (Join-Path $dir 'smoke.txt') -Encoding UTF8
    $report
    foreach ($screen in 'local','planet-hover','list-end','states','verify','details','settings','nickname','local-light','states-light',
        'day-settings','updates','download-light','updates-small','search','example-history','history-changes','history-small','nickname-small','empty','demo','player','comparison-light','comparison',
        'view1','view2','small','small-local','small-settings','highdpi','same-batch','stress','long-list',
        'dpi-light-100','dpi-light-125','dpi-light-150','dpi-dark-100','dpi-dark-125','dpi-dark-150','narrow-filter') {
        if (-not ($report -match "^$screen +\d+x\d+ +embedded font runs: [1-9]")) {
            throw "UI report missing: $screen"
        }
    }
    foreach ($test in 'window icon decoded','first-run theme','read-only history','list fades','4 player import','virtual selection','system theme','1000 multiplayer entries') {
        if (-not ($report -match "^PASS $test")) { throw "UI flow not verified: $test" }
    }
} finally {
    Pop-Location
}
