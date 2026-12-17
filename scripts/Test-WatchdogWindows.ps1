#Requires -Version 5.1
# CI-only Windows registration test. Never starts the monitor or sends mail.
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS-ne 'true'-or[Environment]::OSVersion.Platform-ne[PlatformID]::Win32NT){throw 'Isolated Windows GitHub runner required.'}
. (Join-Path $PSScriptRoot 'Watchdog-Policy.ps1')
. (Join-Path $PSScriptRoot 'Watchdog-Install.ps1')
Add-Type -AssemblyName System.Security
if(Get-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue){throw 'Existing task found; integration test will not overwrite it.'}
function Assert([bool]$Ok,[string]$Name){if(!$Ok){throw "Windows watchdog assertion: $Name"}}
$root=Join-Path ([IO.Path]::GetTempPath()) ('skyart-watchdog-ci-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $root|Out-Null
$hadSource=[Diagnostics.EventLog]::SourceExists('SkyartGuardWatchdog')
try {
 $profile=@{Url='https://localhost:7443/health/ready';SmtpHost='127.0.0.1';SmtpPort=587;SmtpUser='fake';SmtpPassword='fake-ci-only';Sender='test@example.com';Recipients=@('test@example.com');InstallPath=$root}
 Install-GuardWatchdog $profile $root $root $PSScriptRoot
 # Startup isn't triggered by registration and repetition starts a minute later. Disable immediately.
 Disable-ScheduledTask -TaskName 'SkyartGuardWatchdog'|Out-Null
 $task=Get-ScheduledTask -TaskName 'SkyartGuardWatchdog'
 Assert ($task.Principal.UserId-in @('SYSTEM','S-1-5-18','NT AUTHORITY\SYSTEM')) 'SYSTEM principal'
 Assert ([string]$task.Principal.LogonType-eq 'ServiceAccount') 'no interactive logon'
 Assert (@($task.Triggers|Where-Object{$_.CimClass.CimClassName-eq 'MSFT_TaskBootTrigger'}).Count-eq 1) 'boot trigger'
 Assert (@($task.Triggers|Where-Object{$_.Repetition.Interval-eq 'PT1M'}).Count-eq 1) 'minute trigger'
 Assert ([string]$task.Settings.MultipleInstances-eq 'IgnoreNew') 'no overlapping task'
 Assert ($task.Settings.ExecutionTimeLimit-eq 'PT55S') 'bounded runtime'
 Assert (!$task.Actions[0].Arguments.Contains('fake-ci-only')) 'no credential in command line'
 $dir=Join-Path $root 'watchdog'
 foreach($path in @($dir,(Join-Path $dir 'config.dpapi'),(Join-Path $dir 'Watchdog.ps1'))){
  $acl=Get-Acl -LiteralPath $path
  foreach($ace in $acl.Access){
   $sid=$ace.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value
   Assert ($sid-in @('S-1-5-18','S-1-5-32-544')) 'only administrators and SYSTEM ACL'
  }
 }
 $bytes=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $dir 'config.dpapi'))),[Text.Encoding]::UTF8.GetBytes('SkyartGuard-watchdog-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
 try{$decoded=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json;Assert ($decoded.SmtpPassword-eq 'fake-ci-only') 'independent DPAPI profile roundtrip'}finally{[Array]::Clear($bytes,0,$bytes.Length)}
 Assert ($null-eq$decoded.Database-and$null-eq$decoded.Entra) 'no main DB/Entra credential'
 'Windows SYSTEM task/trigger/ACL/DPAPI registration test passed. No task invocation or mail occurred.'
}finally{
 $task=Get-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue
 if($task){Stop-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue;Unregister-ScheduledTask -TaskName 'SkyartGuardWatchdog' -Confirm:$false}
 if(!$hadSource-and[Diagnostics.EventLog]::SourceExists('SkyartGuardWatchdog')){Remove-EventLog -Source 'SkyartGuardWatchdog'}
 Remove-Item -LiteralPath $root -Recurse -Force
}
