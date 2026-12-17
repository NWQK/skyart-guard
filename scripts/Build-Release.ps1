[CmdletBinding()]param([string]$Version='1.0.0',[string]$SigningCertificateThumbprint)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
 npm ci --prefix web;if($LASTEXITCODE-ne 0){throw 'npm ci failed'}
 npm run build --prefix web;if($LASTEXITCODE-ne 0){throw 'Frontend build failed'}
 dotnet restore SkyartGuard.slnx --locked-mode;if($LASTEXITCODE-ne 0){throw 'Restore failed'}
 node ./scripts/Generate-DependencyCatalog.mjs;if($LASTEXITCODE-ne 0){throw 'Dependency catalog failed'}
 $out=Join-Path $root "artifacts\SkyartGuard-$Version-win-x64";if(Test-Path $out){Remove-Item $out -Recurse -Force};New-Item -ItemType Directory -Force $out|Out-Null
 dotnet publish src/SkyartGuard.Service --no-restore -c Release -r win-x64 --self-contained true -o "$out\app" -p:Version=$Version -p:PublishSingleFile=false
 if($LASTEXITCODE-ne 0){throw 'Publish failed'}
 $runtime=Get-Content "$out\app\SkyartGuard.Service.runtimeconfig.json" -Raw|ConvertFrom-Json
 foreach($framework in $runtime.runtimeOptions.includedFrameworks){
  if($framework.name-in @('Microsoft.NETCore.App','Microsoft.AspNetCore.App')-and[version]$framework.version-lt[version]'11.0.1'){throw 'Unpatched embedded runtime rejected'}
 }
 $deps=Get-Content "$out\app\SkyartGuard.Service.deps.json" -Raw|ConvertFrom-Json
 $crypto=@($deps.libraries.PSObject.Properties.Name|Where-Object{$_-like 'Microsoft.Bcl.Cryptography/*'})
 if($crypto.Count-ne 1-or[version]($crypto[0].Split('/')[1])-lt[version]'11.0.1'){throw 'Unpatched cryptography dependency rejected'}
 New-Item -ItemType Directory -Force "$out\scripts"|Out-Null
 Copy-Item scripts/Setup.cmd,scripts/Setup.ps1,scripts/Uninstall.ps1,scripts/Initialize-Database.ps1,scripts/Watchdog.ps1,scripts/Watchdog-Policy.ps1,scripts/Watchdog-Install.ps1,scripts/Verify-Package.ps1,scripts/Update.ps1,scripts/Trust-Publisher.ps1,scripts/Installer-Settings.ps1,scripts/Recovery-Wizard.ps1 "$out\scripts"
 Copy-Item docs "$out\docs" -Recurse -Force
 Copy-Item README.md "$out\README.md"
 # Windows PowerShell 5.1 needs a BOM for Turkish source text. Normalize before signing/hashing.
 Get-ChildItem "$out\scripts\*.ps1"|ForEach-Object{[IO.File]::WriteAllText($_.FullName,[IO.File]::ReadAllText($_.FullName),[Text.UTF8Encoding]::new($true))}
 if($SigningCertificateThumbprint){
  $certificate=Get-Item "Cert:\CurrentUser\My\$SigningCertificateThumbprint"
  Get-ChildItem "$out\scripts\*.ps1"|ForEach-Object{
   $signature=Set-AuthenticodeSignature -LiteralPath $_.FullName -Certificate $certificate -HashAlgorithm SHA256
   if($signature.Status-ne 'Valid'){throw 'PowerShell yayıncı imzası doğrulanamadı.'}
  }
 }
 & ./scripts/New-PackageManifest.ps1 -Root $out -Version $Version -SigningCertificateThumbprint $SigningCertificateThumbprint
 . ./scripts/Verify-Package.ps1
 Test-GuardPackage -Root $out -RequireSignature:([bool]$SigningCertificateThumbprint) -TrustedThumbprint $SigningCertificateThumbprint | Out-Null
 Compress-Archive -Path "$out\*" -DestinationPath "$out.zip" -Force
 Get-FileHash "$out.zip" -Algorithm SHA256|Format-List
}finally{Pop-Location}
