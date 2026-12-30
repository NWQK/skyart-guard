function Test-GuardPackage {
 [CmdletBinding()]param([Parameter(Mandatory)][string]$Root,[switch]$RequireSignature,[string]$TrustedThumbprint)
 $ErrorActionPreference='Stop'
 $Root=[IO.Path]::GetFullPath($Root)
 $manifestPath=Join-Path $Root 'package-manifest.json'
 $bytes=[IO.File]::ReadAllBytes($manifestPath)
 $manifest=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json
 if($manifest.schema-ne 1-or$manifest.version-notmatch '^\d+\.\d+\.\d+(-[a-zA-Z0-9.]+)?$'-or$manifest.files.Count-lt 1-or$manifest.files.Count-gt 20000){throw 'Paket manifesti geçersiz.'}
 if(($manifest.databaseSchema-isnot [int]-and$manifest.databaseSchema-isnot [long])-or$manifest.databaseSchema-lt 1){throw 'Paket şema sürümü geçersiz.'}
 $authenticated=$false
 if($RequireSignature){
  if(!$TrustedThumbprint){throw 'Güvenilen yayıncı sertifikası tanımlanmamış; güncelleme kapalı.'}
  Add-Type -AssemblyName System.Security
  $content=New-Object Security.Cryptography.Pkcs.ContentInfo -ArgumentList (,$bytes)
  $cms=New-Object Security.Cryptography.Pkcs.SignedCms -ArgumentList $content,$true
  $cms.Decode([IO.File]::ReadAllBytes((Join-Path $Root 'package-manifest.p7s')))
  $cms.CheckSignature($false)
  if($cms.SignerInfos.Count-ne 1){throw 'Tek yayıncı imzası gerekli.'}
  if($cms.SignerInfos[0].DigestAlgorithm.Value-ne '2.16.840.1.101.3.4.2.1'){throw 'SHA256 imza özeti gerekli.'}
  $cert=$cms.SignerInfos[0].Certificate
  if($cert.Thumbprint-ne$TrustedThumbprint.Replace(' ','').ToUpperInvariant()){throw 'Yayıncı sertifikası eşleşmiyor.'}
  if($cert.NotAfter-lt(Get-Date)-or$cert.NotBefore-gt(Get-Date)){throw 'Yayıncı sertifikasının süresi geçersiz.'}
  $eku=@($cert.Extensions|Where-Object{$_.Oid.Value-eq '2.5.29.37'}|ForEach-Object{$_.EnhancedKeyUsages}|ForEach-Object{$_.Value})
  if('1.3.6.1.5.5.7.3.3'-notin$eku){throw 'Kod imzalama sertifikası gerekli.'}
  $authenticated=$true
 }
 foreach($item in Get-ChildItem -LiteralPath $Root -Recurse -Force){if($item.Attributes-band[IO.FileAttributes]::ReparsePoint){throw 'Paket dosya sistemi bağlantısı içeriyor.'}}
 $known=New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
 foreach($file in $manifest.files){
  $name=[string]$file.path
  Assert-GuardRelativePath $name
  if(!$name-or$name.Contains('\')-or$name.Contains(':')-or$name.StartsWith('/')-or@($name.Split('/')|Where-Object{$_-in @('','..','.')}).Count-or!$known.Add($name)-or$file.sha256-notmatch '^[a-fA-F0-9]{64}$'){throw 'Güvensiz veya yinelenen paket yolu.'}
  $path=Join-Path $Root $name
  $item=Get-Item -LiteralPath $path -Force
  if($item.PSIsContainer-or($item.Attributes-band[IO.FileAttributes]::ReparsePoint)){throw 'Paket bağlantı/dizin içeriyor.'}
  if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash-ne$file.sha256){throw "Paket dosyası değişmiş: $name"}
 }
 foreach($file in Get-ChildItem -LiteralPath $Root -Recurse -File -Force){
  $rel=$file.FullName.Substring($Root.TrimEnd([IO.Path]::DirectorySeparatorChar).Length+1).Replace('\','/')
  if($rel-notin @('package-manifest.json','package-manifest.p7s')-and!$known.Contains($rel)){throw "Manifest dışı dosya: $rel"}
 }
 return [pscustomobject]@{Version=$manifest.version;Authenticated=$authenticated;Files=$manifest.files.Count;SchemaVersion=$manifest.databaseSchema}
}
function Compare-GuardVersion([string]$Left,[string]$Right) {
 $a=$Left.Split('-',2);$b=$Right.Split('-',2)
 $core=([version]$a[0]).CompareTo([version]$b[0]);if($core-ne 0){return $core}
 if($a.Count-eq 1-and$b.Count-eq 1){return 0};if($a.Count-eq 1){return 1};if($b.Count-eq 1){return -1}
 $ap=$a[1].Split('.');$bp=$b[1].Split('.')
 for($i=0;$i-lt[Math]::Min($ap.Count,$bp.Count);$i++){
  $an=$ap[$i]-match '^\d+$';$bn=$bp[$i]-match '^\d+$'
  if($an-and$bn){Add-Type -AssemblyName System.Numerics;$n=([Numerics.BigInteger]::Parse($ap[$i])).CompareTo([Numerics.BigInteger]::Parse($bp[$i]))}
  elseif($an){$n=-1}elseif($bn){$n=1}else{$n=[StringComparer]::Ordinal.Compare($ap[$i],$bp[$i])}
  if($n-ne 0){return $n}
 }
 return $ap.Count.CompareTo($bp.Count)
}
function Assert-GuardRelativePath([string]$Name) {
 if(!$Name-or$Name-match '(^/|\\|:|[<>"|?*\x00-\x1f])'){throw 'Güvensiz paket yolu.'}
 foreach($part in $Name.Split('/')){
  if($part-in @('','..','.')-or$part-match '[. ]$'-or$part-match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)'){throw 'Güvensiz Windows paket yolu.'}
 }
}

# DPAPI LocalMachine encrypts data; it does not establish who created the file.
# Never adopt installer state planted by an unprivileged local account.
function Assert-GuardTrustedStatePath([Parameter(Mandatory)][string]$Path) {
 $item=Get-Item -LiteralPath $Path -Force -ErrorAction Stop
 $cursor=$item
 while($null-ne$cursor){
  if($cursor.Attributes-band[IO.FileAttributes]::ReparsePoint){throw 'Kurulum durumu dosya sistemi bağlantısı içeriyor; işlem durduruldu.'}
  if($cursor-is [IO.FileInfo]){$cursor=$cursor.Directory}else{$cursor=$cursor.Parent}
 }
 $acl=Get-Acl -LiteralPath $Path -ErrorAction Stop
 $trusted=@('S-1-5-18','S-1-5-32-544')
 $owner=$acl.GetOwner([Security.Principal.SecurityIdentifier]).Value
 if($owner-notin$trusted){throw 'Kurulum durumu yöneticilere/SYSTEM hesabına ait değil; işlem durduruldu.'}
 $write=[Security.AccessControl.FileSystemRights]::Write-bor[Security.AccessControl.FileSystemRights]::Delete-bor[Security.AccessControl.FileSystemRights]::DeleteSubdirectoriesAndFiles-bor[Security.AccessControl.FileSystemRights]::ChangePermissions-bor[Security.AccessControl.FileSystemRights]::TakeOwnership
 foreach($ace in $acl.Access){
  if($ace.AccessControlType-eq [Security.AccessControl.AccessControlType]::Allow-and($ace.FileSystemRights-band$write)){
   $sid=$ace.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value
   if($sid-notin$trusted){throw 'Kurulum durumu ayrıcalıksız hesaplarca değiştirilebilir; işlem durduruldu.'}
  }
 }
}
