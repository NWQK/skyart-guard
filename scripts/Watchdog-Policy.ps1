# Pure helpers: safe to test without Windows tasks, credentials or network.
function Get-GuardWatchdogUrl($Config) {
 if($Config.Url){$url=[string]$Config.Url}else{
  $hostName=([string]$Config.AllowedHosts).Split(';')[0].Trim()
  if($hostName-notmatch '^[a-zA-Z0-9.-]+$'){throw 'Watchdog için geçerli ilk DNS adı gerekli.'}
  $port=([uri]$Config.Kestrel.Endpoints.Https.Url).Port;$url="https://${hostName}:$port/health/ready"
 }
 $uri=[uri]$url
 if(!$uri.IsAbsoluteUri-or$uri.Scheme-ne 'https'-or$uri.UserInfo-or$uri.Query-or$uri.Fragment-or$uri.AbsolutePath-ne '/health/ready'){throw 'Watchdog yalnız sabit HTTPS /health/ready adresini kabul eder.'}
 return $uri.AbsoluteUri
}
function Get-GuardWatchdogProblems($ServiceStatus,[bool]$Live,[bool]$Ready,$Snapshot,[DateTimeOffset]$Now,[bool]$LowDisk=$false) {
 $problems=New-Object 'Collections.Generic.List[string]'
 if($ServiceStatus-ne 'Running'){$problems.Add('ServiceNotRunning')}
 if(!$Live){$problems.Add('HttpsUnavailable')}elseif(!$Ready){$problems.Add('ReadinessFailed')}
 if($LowDisk){$problems.Add('DiskSpaceLow')}
 if($ServiceStatus-eq 'Running'){
  $stamp=[DateTimeOffset]::MinValue
  if(!$Snapshot-or![DateTimeOffset]::TryParse([string]$Snapshot.generatedAt,[ref]$stamp)-or$Now-$stamp-gt[TimeSpan]::FromMinutes(2)-or$stamp-$Now-gt[TimeSpan]::FromMinutes(1)){$problems.Add('HeartbeatStale')}
  else {
   foreach($pair in @(@('databaseAvailable','DatabaseUnavailable'),@('collectorLease','CollectorInactive'),@('collectionHealthy','CollectionUnhealthy'),@('detectionHealthy','DetectionStale'),@('deliveryLoopHealthy','DeliveryWorkerStale'),@('deliveryHealthy','DeliveryUnhealthy'))){
    if($Snapshot.($pair[0])-isnot[bool]-or!$Snapshot.($pair[0])){$problems.Add($pair[1])}
   }
  }
 }
 return @($problems|Sort-Object -Unique)
}
function Get-GuardWatchdogDecision($State,[string[]]$Problems,[DateTimeOffset]$Now,[double]$BootMinutes) {
 if(!$State){$State=[pscustomobject]@{Failures=0;Active=$false;LastSignature='';LastSent=$null;LastFailure=$null}}
 # An outage is considered recovered only after a real healthy sample; grace doesn't clear active state.
 if($BootMinutes-ge 0-and$BootMinutes-lt 3){return [pscustomobject]@{Kind='Grace';State=$State}}
 $signature=($Problems|Sort-Object -Unique)-join ','
 if($signature){
  $State.Failures=[Math]::Min(100000,[long]$State.Failures+1);$State.LastFailure=$Now.ToString('O')
  $last=[DateTimeOffset]::MinValue
  if($State.LastSent){[void][DateTimeOffset]::TryParse([string]$State.LastSent,[ref]$last)}
  if($State.Failures-ge 2-and(!$State.Active-or$State.LastSignature-ne$signature-or$Now-$last-ge[TimeSpan]::FromMinutes(60)-or$last-gt$Now.AddMinutes(1))){return [pscustomobject]@{Kind='Failure';State=$State}}
  return [pscustomobject]@{Kind='Wait';State=$State}
 }
 $State.Failures=0
 if($State.Active){return [pscustomobject]@{Kind='Recovery';State=$State}}
 return [pscustomobject]@{Kind='Healthy';State=$State}
}
function Complete-GuardWatchdogNotification($Decision,[string[]]$Problems,[DateTimeOffset]$Now) {
 if($Decision.Kind-eq 'Failure'){$Decision.State.Active=$true;$Decision.State.LastSignature=($Problems|Sort-Object -Unique)-join ',';$Decision.State.LastSent=$Now.ToString('O')}
 elseif($Decision.Kind-eq 'Recovery'){$Decision.State.Active=$false;$Decision.State.LastSignature='';$Decision.State.LastSent=$Now.ToString('O')}
 return $Decision.State
}

function Test-GuardWatchdogState($State) {
 if(!$State){return $false}
 if(($State.Failures-isnot[int]-and$State.Failures-isnot[long])-or$State.Failures-lt 0-or$State.Failures-gt 100000-or$State.Active-isnot[bool]){return $false}
 foreach($key in @('LastSignature','LastSent','LastFailure')){if($null-eq$State.PSObject.Properties[$key]){return $false}}
 return $State.LastSignature-is[string]
}
function Resolve-GuardWatchdogDecision($State,[string[]]$Problems,[DateTimeOffset]$Now,[double]$BootMinutes,[scriptblock]$Persist) {
 $decision=Get-GuardWatchdogDecision $State $Problems $Now $BootMinutes
 $decision|Add-Member NoteProperty Problems @($Problems)
 $decision|Add-Member NoteProperty StateWritable $true
 try{& $Persist $decision.State}
 catch{
  # No persistent debounce/cooldown is possible: fail visibly rather than wait forever at failure #1.
  $decision.Kind='Failure';$decision.Problems=@($Problems)+@('StatePersistenceFailed');$decision.StateWritable=$false
 }
 return $decision
}
