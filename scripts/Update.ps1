#requires -RunAsAdministrator
[CmdletBinding()]param([Parameter(Mandatory)][string]$PackagePath,[string]$InstallPath="$env:ProgramFiles\SkyartGuard")
$ErrorActionPreference='Stop'
if(Get-ChildItem -LiteralPath $InstallPath -Filter 'unins*.exe' -ErrorAction SilentlyContinue){throw 'EXE ile kurulan sürümleri yeni EXE kurulumuyla güncelleyin; Windows kaldırma kaydı korunmalıdır.'}
# Run this INSTALLED script, never the copy inside a newly downloaded ZIP.
. (Join-Path $PSScriptRoot 'Verify-Package.ps1')
$data=Join-Path $env:ProgramData 'SkyartGuard'
Assert-GuardTrustedStatePath $data
Assert-GuardTrustedStatePath (Join-Path $data 'trusted-publisher.txt')
$trust=([IO.File]::ReadAllText((Join-Path $data 'trusted-publisher.txt'))).Trim()
$work=Join-Path $data ('updates\'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work|Out-Null
& icacls.exe $work /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F'|Out-Null
if($LASTEXITCODE-ne 0){throw 'Güncelleme dizini korunamadı.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $PackagePath))
try{
 if($zip.Entries.Count-gt 20000-or($zip.Entries|Measure-Object Length -Sum).Sum-gt 2GB){throw 'Paket boyutu sınırı aşıldı.'}
 $names=New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
 foreach($entry in $zip.Entries){
  $name=$entry.FullName
  Assert-GuardRelativePath $name.TrimEnd('/')
  if($name.Contains('\')-or$name.Contains(':')-or$name.StartsWith('/')-or@($name.TrimEnd('/').Split('/')|Where-Object{$_-in @('..','.','')}).Count-or!$names.Add($name)){throw 'Güvensiz ZIP yolu.'}
 }
}finally{$zip.Dispose()}
Expand-Archive -LiteralPath $PackagePath -DestinationPath $work
$package=Test-GuardPackage -Root $work -RequireSignature -TrustedThumbprint $trust
$current=Get-Content -LiteralPath (Join-Path $InstallPath 'installed-release.json') -Raw|ConvertFrom-Json
# Schema downgrades and same-version replays are refused. Cross-schema updates require the backed-up Setup flow.
if($package.SchemaVersion-ne$current.databaseSchema){throw 'Şema değişiyor. DB yedeği alıp yeni paketin Setup akışını kullanın; otomatik dosya güncellemesi uygulanmadı.'}
if((Compare-GuardVersion $package.Version $current.version)-le 0){throw 'Aynı/eski sürüm yüklenemez.'}
$backup=Join-Path $data ('updates\rollback-'+(Get-Date -Format yyyyMMdd-HHmmss)+'-'+[Guid]::NewGuid().ToString('N'))
Copy-Item $InstallPath $backup -Recurse
$service=Get-Service SkyartGuard
Stop-Service SkyartGuard -Force
try {
 # Only app files change. Config, certificates and DB are not overwritten.
 Get-ChildItem -LiteralPath $InstallPath -Force|Remove-Item -Recurse -Force
 Copy-Item (Join-Path $work 'app\*') $InstallPath -Recurse -Force
 Copy-Item (Join-Path $work 'scripts') $InstallPath -Recurse -Force
 Copy-Item (Join-Path $work 'docs') $InstallPath -Recurse -Force
 Copy-Item (Join-Path $work 'README.md') $InstallPath -Force
 @{version=$package.Version;databaseSchema=$package.SchemaVersion}|ConvertTo-Json|Set-Content (Join-Path $InstallPath 'installed-release.json') -Encoding UTF8
 Start-Service SkyartGuard
 Add-Type -AssemblyName System.Security
 $clear=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $data 'config.dpapi'))),[Text.Encoding]::UTF8.GetBytes('SkyartGuard-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
 $config=[Text.Encoding]::UTF8.GetString($clear)|ConvertFrom-Json
 $binding=[uri]$config.Kestrel.Endpoints.Https.Url
 $hostName=($config.AllowedHosts.Split(';'))[0]
 $url="https://${hostName}:$($binding.Port)/health/ready"
 $ready=$false
 for($i=0;$i-lt 6;$i++){
  Start-Sleep -Seconds 5
  if((Get-Service SkyartGuard).Status-ne 'Running'){break}
  try{$r=Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5;if($r.StatusCode-eq 200){$ready=$true;break}}catch{}
 }
 if(!$ready){throw 'HTTPS sağlık kontrolü başarısız.'}
 Write-Output 'Paket doğrulandı ve servis başlatıldı. Panel /health/ready ve gerçek log/mail akışını doğrulayın. Servisin çalışması uygulama sağlığı kanıtı değildir.'
}catch{
 Stop-Service SkyartGuard -Force -ErrorAction SilentlyContinue
 Get-ChildItem -LiteralPath $InstallPath -Force|Remove-Item -Recurse -Force
 Copy-Item (Join-Path $backup '*') $InstallPath -Recurse -Force
 Start-Service SkyartGuard
 throw 'Güncelleme başarısız; önceki dosyalar geri yüklendi. Servis ve akış sağlığını kontrol edin.'
}
