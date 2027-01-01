# SPDX-License-Identifier: GPL-3.0-only
param([Parameter(Mandatory)][string]$ReleaseDirectory)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$release = (Resolve-Path -LiteralPath $ReleaseDirectory).Path
$manifestPath = Join-Path $release 'update.json'
$signaturePath = Join-Path $release 'update.sig'
$manifestBytes = [IO.File]::ReadAllBytes($manifestPath)
$signatureText = [IO.File]::ReadAllText($signaturePath).Trim()
$signature = [Convert]::FromBase64String($signatureText)
$source = [IO.File]::ReadAllText((Join-Path $root 'Core\UpdateManifest.cs'))
$keyMatch = [regex]::Match($source,'-----BEGIN PUBLIC KEY-----[\s\S]+?-----END PUBLIC KEY-----')
if (-not $keyMatch.Success) { throw 'Embedded update public key was not found.' }
$verifier = [Security.Cryptography.ECDsa]::Create()
$verifier.ImportFromPem($keyMatch.Value)
if (-not $verifier.VerifyData($manifestBytes,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)) {
    throw 'Update feed signature does not match the public key embedded in the application.'
}
$manifest = [Text.Encoding]::UTF8.GetString($manifestBytes) | ConvertFrom-Json
$version = ([xml](Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
if ($manifest.version -cne $version) { throw 'Manifest does not match the project release version.' }
if ($manifest.schema -ne 1 -or $manifest.portable.name -cne 'SMT-Portable-x64.exe' -or
    $manifest.installer.name -cne 'SMT-Setup-x64.exe' -or $manifest.tag -cne "v$($manifest.version)") {
    throw 'Expected a signed SMT release.'
}
foreach ($asset in @($manifest.portable,$manifest.installer)) {
    $path = Join-Path $release $asset.name
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing release asset $($asset.name)." }
    $file = Get-Item -LiteralPath $path
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
    if ($file.Length -ne $asset.size -or $hash -ne $asset.sha256) { throw "Release asset check failed for $($asset.name)." }
}
$feed = Join-Path $root 'updates\smt'
New-Item -ItemType Directory -Path $feed -Force | Out-Null
Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $feed 'update.json') -Force
Copy-Item -LiteralPath $signaturePath -Destination (Join-Path $feed 'update.sig') -Force
Write-Output "Verified v$($manifest.version). Commit the two feed files, then push main only after the matching GitHub Release is public."
