#requires -RunAsAdministrator
[CmdletBinding()]param([Parameter(Mandatory)][string]$CertificatePath)
$ErrorActionPreference='Stop'
$cert=New-Object Security.Cryptography.X509Certificates.X509Certificate2((Resolve-Path $CertificatePath).Path)
$chain=New-Object Security.Cryptography.X509Certificates.X509Chain
$chain.ChainPolicy.RevocationMode='Online'
if(!$chain.Build($cert)){throw 'Yayıncı sertifika zinciri güvenilir değil.'}
$eku=@($cert.Extensions|Where-Object{$_.Oid.Value-eq '2.5.29.37'}|ForEach-Object{$_.EnhancedKeyUsages}|ForEach-Object{$_.Value})
if('1.3.6.1.5.5.7.3.3'-notin$eku){throw 'Kod imzalama sertifikası gerekli.'}
$data=Join-Path $env:ProgramData 'SkyartGuard'
New-Item -ItemType Directory -Force $data|Out-Null
& icacls.exe $data /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F'|Out-Null
if($LASTEXITCODE-ne 0){throw 'Yayıncı güven dosyası korunamadı.'}
$cert.Thumbprint|Set-Content (Join-Path $data 'trusted-publisher.txt') -Encoding ASCII
Write-Output "Yayıncı sabitlendi: $($cert.Subject) / $($cert.Thumbprint). Sertifika yenilemesinde bu yönetici işlemini tekrarlayın."
