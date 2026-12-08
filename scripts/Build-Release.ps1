[CmdletBinding()]param([string]$Version='1.0.0',[string]$SigningCertificateThumbprint)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
 npm ci --prefix web;if($LASTEXITCODE-ne 0){throw 'npm ci failed'}
 npm run build --prefix web;if($LASTEXITCODE-ne 0){throw 'Frontend build failed'}
 dotnet restore SkyartGuard.slnx --locked-mode;if($LASTEXITCODE-ne 0){throw 'Restore failed'}
 $out=Join-Path $root "artifacts\SkyartGuard-$Version-win-x64";if(Test-Path $out){Remove-Item $out -Recurse -Force};New-Item -ItemType Directory -Force $out|Out-Null
 dotnet publish src/SkyartGuard.Service --no-restore -c Release -r win-x64 --self-contained true -o "$out\app" -p:Version=$Version -p:PublishSingleFile=false
 if($LASTEXITCODE-ne 0){throw 'Publish failed'}
 New-Item -ItemType Directory -Force "$out\scripts"|Out-Null
 Copy-Item scripts/Setup.cmd,scripts/Setup.ps1,scripts/Uninstall.ps1,scripts/Initialize-Database.ps1,scripts/Watchdog.ps1,scripts/Verify-Package.ps1,scripts/Update.ps1,scripts/Trust-Publisher.ps1 "$out\scripts"
 Copy-Item docs "$out\docs" -Recurse -Force
 Copy-Item README.md "$out\README.md"
 if($SigningCertificateThumbprint){
  $certificate=Get-Item "Cert:\CurrentUser\My\$SigningCertificateThumbprint"
  Get-ChildItem "$out\scripts\*.ps1"|ForEach-Object{
   $signature=Set-AuthenticodeSignature -LiteralPath $_.FullName -Certificate $certificate -HashAlgorithm SHA256
   if($signature.Status-ne 'Valid'){throw 'PowerShell yayıncı imzası doğrulanamadı.'}
  }
 }
 & ./scripts/New-PackageManifest.ps1 -Root $out -Version $Version -SigningCertificateThumbprint $SigningCertificateThumbprint
 Compress-Archive -Path "$out\*" -DestinationPath "$out.zip" -Force
 Get-FileHash "$out.zip" -Algorithm SHA256|Format-List
}finally{Pop-Location}
