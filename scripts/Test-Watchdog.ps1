$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Watchdog-Policy.ps1')
. (Join-Path $PSScriptRoot 'Watchdog-Install.ps1')
function Assert([bool]$Condition,[string]$Name){if(!$Condition){throw "Watchdog assertion: $Name"}}
$now=[DateTimeOffset]::Parse('2026-12-17T10:00:00Z')
$healthy=[pscustomobject]@{generatedAt=$now.ToString('O');databaseAvailable=$true;collectorLease=$true;collectionHealthy=$true;detectionHealthy=$true;deliveryLoopHealthy=$true;deliveryHealthy=$true}
Assert (@(Get-GuardWatchdogProblems 'Running' $true $true $healthy $now).Count-eq 0) 'healthy sample'
Assert (@(Get-GuardWatchdogProblems 'Stopped' $false $false $null $now)-contains 'ServiceNotRunning') 'service failure'
Assert (@(Get-GuardWatchdogProblems 'Running' $true $true $null $now)-contains 'HeartbeatStale') 'missing heartbeat'
$healthy.generatedAt=$now.AddMinutes(-3).ToString('O')
Assert (@(Get-GuardWatchdogProblems 'Running' $true $true $healthy $now)-contains 'HeartbeatStale') 'stale heartbeat'
$healthy.generatedAt=$now.ToString('O');$healthy.deliveryHealthy=$false
Assert (@(Get-GuardWatchdogProblems 'Running' $true $true $healthy $now)-contains 'DeliveryUnhealthy') 'mail failure despite ready'
$healthy.deliveryHealthy='false'
Assert (@(Get-GuardWatchdogProblems 'Running' $true $true $healthy $now)-contains 'DeliveryUnhealthy') 'malformed flag'
$first=Get-GuardWatchdogDecision $null @('ServiceNotRunning') $now 10
Assert ($first.Kind-eq 'Wait') 'one failure does not notify'
$second=Get-GuardWatchdogDecision $first.State @('ServiceNotRunning') $now.AddMinutes(1) 11
Assert ($second.Kind-eq 'Failure') 'second failure notifies'
Assert (!$second.State.Active) 'failed SMTP must not mark alert sent'
$state=Complete-GuardWatchdogNotification $second @('ServiceNotRunning') $now.AddMinutes(1)
$state=$state|ConvertTo-Json|ConvertFrom-Json
Assert (Test-GuardWatchdogState $state) 'persisted state roundtrip'
Assert (!(Test-GuardWatchdogState ([pscustomobject]@{Failures='bad';Active=$true}))) 'corrupt state rejection'
$hold=Get-GuardWatchdogDecision $state @('ServiceNotRunning') $now.AddMinutes(2) 12
Assert ($hold.Kind-eq 'Wait') 'cooldown'
$changed=Get-GuardWatchdogDecision $state @('DatabaseUnavailable') $now.AddMinutes(2) 12
Assert ($changed.Kind-eq 'Failure') 'new cause does not wait one hour'
$reminder=Get-GuardWatchdogDecision $state @('ServiceNotRunning') $now.AddMinutes(62) 72
Assert ($reminder.Kind-eq 'Failure') 'hourly reminder'
$recovery=Get-GuardWatchdogDecision $state @() $now.AddMinutes(3) 13
Assert ($recovery.Kind-eq 'Recovery') 'recovery notification'
Assert ($recovery.State.Active) 'SMTP recovery failure must remain active'
$state=Complete-GuardWatchdogNotification $recovery @() $now.AddMinutes(3)
Assert ((Get-GuardWatchdogDecision $state @() $now.AddMinutes(4) 14).Kind-eq 'Healthy') 'only one recovery after acceptance'
Assert ((Get-GuardWatchdogDecision $state @('ServiceNotRunning') $now 1).Kind-eq 'Grace') 'boot grace'
Assert ((Get-GuardWatchdogDecision $null @('ServiceNotRunning') $now -5).Kind-ne 'Grace') 'clock jump must not silence forever'
$main=@{Watchdog=@{Enabled=$true};AllowedHosts='guard.example.com';Kestrel=@{Endpoints=@{Https=@{Url='https://0.0.0.0:7443'}}};Guard=@{BackupSmtpHost='smtp.example.com';BackupSmtpPort=587;BackupSender='monitor@example.com';BackupSmtpUser='monitor';BackupSmtpPassword='test-only'};BackupOpsRecipients=@('it@example.com')}
$profile=Get-GuardWatchdogConfig $main 'C:\Program Files\SkyartGuard'
Assert ($profile.Url-eq 'https://guard.example.com:7443/health/ready') 'standalone target'
Assert (!$profile.ContainsKey('Database')-and!$profile.ContainsKey('Entra')) 'no main credential copy'
$main.Guard.BackupSmtpPort=465;$rejected=$false;try{Get-GuardWatchdogConfig $main 'C:\App'|Out-Null}catch{$rejected=$true}
Assert $rejected '465 must be rejected rather than pretend TLS support'
foreach($name in @('Watchdog.ps1','Watchdog-Policy.ps1','Watchdog-Install.ps1','Setup.ps1')){
 $tokens=$null;$errors=$null
 [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $name),[ref]$tokens,[ref]$errors)|Out-Null
 Assert (!$errors) ("parse "+$name)
}
'Watchdog policy/config/parse tests passed; no email sent; Windows task/SMTP pilot still required.'
$main.Guard.BackupSmtpPort=587;$main.Guard.BackupSmtpHost='';$rejected=$false
try{Get-GuardWatchdogConfig $main 'C:\App'|Out-Null}catch{$rejected=$true}
Assert $rejected 'missing SMTP cannot silently enable monitor'
$main.Watchdog.Enabled=$false
Assert ($null-eq(Get-GuardWatchdogConfig $main 'C:\App')) 'explicit disable permits preparation setup'

$diskFailure=Resolve-GuardWatchdogDecision $null @('DiskSpaceLow') $now 10 {param($value) throw [IO.IOException]::new('isolated disk failure')}
Assert ($diskFailure.Kind-eq 'Failure'-and$diskFailure.Problems-contains 'StatePersistenceFailed'-and!$diskFailure.StateWritable) 'disk full must not silently reset debounce forever'
$stateFailure=Resolve-GuardWatchdogDecision $null @() $now 1 {param($value) throw [UnauthorizedAccessException]::new('isolated state ACL failure')}
Assert ($stateFailure.Kind-eq 'Failure') 'monitor state failure must bypass grace even when app is healthy'
$normal=Resolve-GuardWatchdogDecision $null @() $now 10 {param($value)}
Assert ($normal.Kind-eq 'Healthy'-and$normal.StateWritable) 'successful preflight preserves normal behavior'
'Watchdog state-persistence fault injection passed; no mail sent.'
