# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\packaging\cleanup-legacy-appdata.ps1')

# The fixture is a separate, uniquely named directory. Never invoke -Apply on the real profile.
$base = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$label = 'SMT-cleanup-' + [guid]::NewGuid().ToString('N')
$work = (New-Item -ItemType Directory -Path (Join-Path $base $label)).FullName
$local = Join-Path $work '本地 [Local]'
$outside = Join-Path $work 'outside'
$link = Join-Path $work 'links\StellarisConcord'
$hash = 'a' * 64
$setup = 'Concord-' + [guid]::NewGuid().ToString('B')
$remove = @(
    'StellarisConcord\settings.json'
    'StellarisConcord\history.db'
    'StellarisConcord\history.db-wal'
    'StellarisConcord\history.db-shm'
    "StellarisConcord\cache\$hash.json"
    "StellarisConcord\cache\$hash.json.tmp"
    'StellarisConcord\Updates\StellarisConcord-Setup-x64.exe.download'
    'StellarisConcord-Portable\settings.json'
    'StellarisConcord-Portable\Runtime\112233445566\StellarisConcord.exe'
    'StellarisConcord-Portable\Runtime\112233445566\dotnet\StellarisConcord\4bvGBhhoBl7Y\wpfgfx_cor3.dll'
    'Temp\.net\群星同调院\Ch_4BlCKyHa0\PresentationNative_cor3.dll'
    'Temp\.net\StellarisConcord\Ch_4BlCKyHa0\vcruntime140_cor3.dll'
    "Temp\$setup\StellarisConcord-Setup.exe"
    'Temp\stellaris-concord-update.json'
    'Temp\stellaris-concord-update.sig'
)
$keep = @(
    'StellarisConcord\signing\settings.json'
    'StellarisConcord\cache\personal.json'
    'StellarisConcord\export.concord'
    'StellarisConcord-Portable-other\settings.json'
    'Programs\StellarisConcord\StellarisConcord.exe'
    'SMT-Preview\NameBackups\settings.txt'
    'SMT\history.db'
    'Temp\notes.txt'
    'Temp\.net\SMT\Ch_4BlCKyHa0\wpfgfx_cor3.dll'
    "Temp\$setup\other.txt"
    "$setup\personal.txt"
)
function Assert-FixtureFiles([string[]]$Files) {
    foreach ($file in $Files) {
        if ([IO.File]::ReadAllText((Join-Path $local $file)) -ne 'sentinel') { throw "Modified: $file" }
    }
}

try {
    foreach ($file in ($keep + $remove)) {
        $path = Join-Path $local $file
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        [IO.File]::WriteAllText($path, 'sentinel')
    }
    Invoke-ConcordLegacyCleanup -LocalRoot $local 6>$null
    Assert-FixtureFiles ($remove + $keep)
    Invoke-ConcordLegacyCleanup -LocalRoot $local -Apply -WhatIf 6>$null
    Assert-FixtureFiles ($remove + $keep)
    Invoke-ConcordLegacyCleanup -LocalRoot $local -Apply 6>$null
    foreach ($name in ($remove + @('StellarisConcord-Portable','StellarisConcord\Updates','Temp\.net\群星同调院'))) {
        if (Test-Path -LiteralPath (Join-Path $local $name)) { throw "Unexpected leftover: $name" }
    }
    Invoke-ConcordLegacyCleanup -LocalRoot $local -Apply 6>$null
    Assert-FixtureFiles $keep

    [void][IO.Directory]::CreateDirectory($outside)
    [void][IO.Directory]::CreateDirectory((Join-Path $work 'links'))
    $sentinel = Join-Path $outside 'settings.json'
    [IO.File]::WriteAllText($sentinel, 'keep')
    [void](New-Item -Path $link -ItemType Junction -Target $outside)
    try {
        Invoke-ConcordLegacyCleanup -LocalRoot (Join-Path $work 'links') -Apply 6>$null
        if (!(Test-Path -LiteralPath $link) -or [IO.File]::ReadAllText($sentinel) -ne 'keep') {
            throw 'The junction or its target changed.'
        }
    } finally {
        [IO.Directory]::Delete($link, $false)
    }
    Write-Host "PASS PowerShell $($PSVersionTable.PSVersion): preview, WhatIf, apply, repeat, preserved files and junction."
} finally {
    $resolved = (Resolve-Path -LiteralPath $work).ProviderPath
    if ($resolved -ne (Join-Path $base $label) -or (Test-Path -LiteralPath $link) -or
        ([IO.File]::GetAttributes($resolved) -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected fixture path: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse
}
