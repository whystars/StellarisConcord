# SPDX-License-Identifier: GPL-3.0-only
param([Parameter(Mandatory)][string]$ReleaseDirectory,[string]$KeyPath)
$ErrorActionPreference='Stop'
$version=([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Directory.Build.props') -Raw)).Project.PropertyGroup.Version
if(-not $KeyPath){$KeyPath=Join-Path $env:LOCALAPPDATA 'StellarisConcord\signing\update-manifest-private.pem'}
$key=[Security.Cryptography.ECDsa]::Create()
$key.ImportFromPem([IO.File]::ReadAllText((Resolve-Path -LiteralPath $KeyPath)))
if($key.KeySize -ne 256){throw 'Update signing key must be ECDSA P-256.'}
$dir=(Resolve-Path -LiteralPath $ReleaseDirectory).Path
function Get-Asset([string]$name){
 $path=Join-Path $dir $name
 if(-not(Test-Path -LiteralPath $path)){throw "Missing $name"}
 $file=Get-Item -LiteralPath $path
 return [ordered]@{name=$name;size=[long]$file.Length;sha256=(Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()}
}
$notes='群星联机工具箱 '+$version+' · 改进安装向导、主题切换和列表操作。更新失败时尝试恢复原程序。全机安装可能需要管理员确认或手动重装。请全队使用同版本重新校验。'
$manifest=[ordered]@{schema=1;version=$version;tag="v$version";notes=$notes;portable=Get-Asset 'SMT-Portable-x64.exe';installer=Get-Asset 'SMT-Setup-x64.exe'}
$json=$manifest | ConvertTo-Json -Depth 8 -Compress
$payload=[Text.Encoding]::UTF8.GetBytes($json)
$signature=$key.SignData($payload,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)
$manifestSource=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\Core\UpdateManifest.cs'))
$publicKeyMatch=[regex]::Match($manifestSource,'TrustedPublicKey\s*=\s*"""\s*(?<key>-----BEGIN PUBLIC KEY-----[\s\S]+?-----END PUBLIC KEY-----)\s*"""')
if(-not $publicKeyMatch.Success){throw 'Embedded update public key was not found.'}
$verifier=[Security.Cryptography.ECDsa]::Create()
$verifier.ImportFromPem($publicKeyMatch.Groups['key'].Value)
if(-not $verifier.VerifyData($payload,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)){throw 'Signing key does not match the public key embedded in the application.'}
[IO.File]::WriteAllBytes((Join-Path $dir 'update.json'),$payload)
[IO.File]::WriteAllText((Join-Path $dir 'update.sig'),[Convert]::ToBase64String($signature),[Text.Encoding]::ASCII)
Write-Output 'Signed update.json and update.sig with the local ECDSA P-256 release key.'
