[CmdletBinding()]param([Parameter(Mandatory)][string]$Root,[Parameter(Mandatory)][string]$Version,[string]$SigningCertificateThumbprint)
$ErrorActionPreference='Stop'
$Root=[IO.Path]::GetFullPath($Root)
$files=@(Get-ChildItem -LiteralPath $Root -File -Recurse|Where-Object{$_.Name-notin @('package-manifest.json','package-manifest.p7s')}|Sort-Object FullName|ForEach-Object{@{path=$_.FullName.Substring($Root.TrimEnd([IO.Path]::DirectorySeparatorChar).Length+1).Replace('\','/');sha256=(Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}})
$json=@{schema=1;version=$Version;databaseSchema=3;files=$files}|ConvertTo-Json -Depth 5
$path=Join-Path $Root 'package-manifest.json'
[IO.File]::WriteAllText($path,$json,(New-Object Text.UTF8Encoding $false))
if($SigningCertificateThumbprint){
 Add-Type -AssemblyName System.Security
 $cert=Get-Item "Cert:\CurrentUser\My\$SigningCertificateThumbprint"
 if(!$cert.HasPrivateKey){throw 'İmzalama özel anahtarı bulunamadı.'}
 $content=New-Object Security.Cryptography.Pkcs.ContentInfo -ArgumentList (,[IO.File]::ReadAllBytes($path))
 $cms=New-Object Security.Cryptography.Pkcs.SignedCms -ArgumentList $content,$true
 $signer=New-Object Security.Cryptography.Pkcs.CmsSigner -ArgumentList $cert
 $signer.DigestAlgorithm=New-Object Security.Cryptography.Oid '2.16.840.1.101.3.4.2.1'
 $cms.ComputeSignature($signer)
 [IO.File]::WriteAllBytes((Join-Path $Root 'package-manifest.p7s'),$cms.Encode())
}else{Write-Warning 'Yayıncı sertifikası verilmedi. Bu geliştirme paketi imzasızdır; güvenilir güncelleyici kabul etmez.'}
