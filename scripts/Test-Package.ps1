$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Verify-Package.ps1')
$work=Join-Path ([IO.Path]::GetTempPath()) ('guard-package-test-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force (Join-Path $work 'app')|Out-Null
try {
 'sample'|Set-Content (Join-Path $work 'app/sample.txt')
 & (Join-Path $PSScriptRoot 'New-PackageManifest.ps1') -Root $work -Version '1.0.0-rc.3'
 $result=Test-GuardPackage -Root $work
 if($result.Authenticated-or$result.Version-ne '1.0.0-rc.3'){throw 'Unsigned manifest must not claim publisher authentication'}
 $blocked=$false;try{Test-GuardPackage -Root $work -RequireSignature -TrustedThumbprint 'BAD'|Out-Null}catch{$blocked=$true};if(!$blocked){throw 'Unsigned update accepted'}
 'tampered'|Set-Content (Join-Path $work 'app/sample.txt')
 $blocked=$false;try{Test-GuardPackage -Root $work|Out-Null}catch{$blocked=$true};if(!$blocked){throw 'Tampering accepted'}
 & (Join-Path $PSScriptRoot 'New-PackageManifest.ps1') -Root $work -Version '1.0.0-rc.3'
 'extra'|Set-Content (Join-Path $work 'extra.exe')
 $blocked=$false;try{Test-GuardPackage -Root $work|Out-Null}catch{$blocked=$true};if(!$blocked){throw 'Unlisted file accepted'}
 if((Compare-GuardVersion '1.0.0-rc.10' '1.0.0-rc.3')-le 0){throw 'Numeric RC order failed'}
 if((Compare-GuardVersion '1.0.0' '1.0.0-rc.10')-le 0){throw 'Release order failed'}
 if((Compare-GuardVersion '1.0.0' '1.0.0')-ne 0){throw 'Replay comparison failed'}
 foreach($name in @('../escape','.. /escape','C:/escape','app/NUL.txt','app/x.','app/x ')){
  $blocked=$false;try{Assert-GuardRelativePath $name}catch{$blocked=$true};if(!$blocked){throw "Unsafe path accepted: $name"}
 }
 'Package integrity / unsigned rejection / version / path tests passed.' 
}finally{Remove-Item $work -Recurse -Force}
