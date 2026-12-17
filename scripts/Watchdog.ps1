#Requires -Version 5.1
# Scheduled under SYSTEM from a separate protected ProgramData copy; no interactive login or app DB required.
param([string]$DataPath=(Join-Path $env:ProgramData 'SkyartGuard'),[switch]$TestNotification)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Watchdog-Policy.ps1')
Add-Type -AssemblyName System.Security
$directory=Join-Path $DataPath 'watchdog';$lock=$null
function Write-WatchdogEvent([string]$Message,[bool]$ErrorEvent=$true) {
 try{Write-EventLog -LogName Application -Source 'SkyartGuardWatchdog' -EntryType $(if($ErrorEvent){'Error'}else{'Information'}) -EventId $(if($ErrorEvent){9101}else{9102}) -Message $Message}catch{}
 Write-Output $Message
}
function Save-WatchdogState($State) {
 $file=Join-Path $directory 'state.json';$temp=Join-Path $directory ([Guid]::NewGuid().ToString('N')+'.tmp')
 try {
  [IO.File]::WriteAllText($temp,($State|ConvertTo-Json -Depth 5),[Text.Encoding]::UTF8)
  if(Test-Path -LiteralPath $file){[IO.File]::Replace($temp,$file,$null)}else{[IO.File]::Move($temp,$file)}
 }finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp -Force}}
}
function Test-WatchdogHttp([string]$Url,[string]$Expected) {
 try{$r=Invoke-WebRequest -Uri $Url -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 10;return $r.StatusCode-eq 200-and($r.Content|ConvertFrom-Json).status-eq$Expected}catch{return $false}
}
try {
 $lock=[IO.File]::Open((Join-Path $directory 'run.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
 $bytes=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $directory 'config.dpapi'))),[Text.Encoding]::UTF8.GetBytes('SkyartGuard-watchdog-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
 try{$config=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json}finally{[Array]::Clear($bytes,0,$bytes.Length)}
 if([int]$config.SmtpPort-ne 587){throw 'Watchdog bağımsız SMTP 587 STARTTLS gerektirir.'}
 $url=Get-GuardWatchdogUrl $config
 $now=[DateTimeOffset]::UtcNow;$bootMinutes=999
 try{$boot=(Get-CimInstance Win32_OperatingSystem -OperationTimeoutSec 5).LastBootUpTime.ToUniversalTime();$bootMinutes=($now.UtcDateTime-$boot).TotalMinutes}catch{Write-WatchdogEvent 'Windows açılış zamanı okunamadı; grace uygulanmadan sağlık kontrolü sürdürüldü.'}
 $service=Get-Service -Name 'SkyartGuard' -ErrorAction SilentlyContinue
 $live=Test-WatchdogHttp ($url.Replace('/health/ready','/health/live')) 'alive'
 $ready=Test-WatchdogHttp $url 'ready'
 $snapshot=$null;try{$snapshot=Get-Content -LiteralPath (Join-Path $DataPath 'health\snapshot.json') -Raw|ConvertFrom-Json}catch{}
 $state=$null
 if(Test-Path -LiteralPath (Join-Path $directory 'state.json')){
  try{$state=Get-Content -LiteralPath (Join-Path $directory 'state.json') -Raw|ConvertFrom-Json;if(!(Test-GuardWatchdogState $state)){throw 'State invalid'}}catch{$state=$null;Write-WatchdogEvent 'Watchdog önceki durum kaydı okunamadı; tekrar bildirim oluşabilir.'}
 }
 $low=$false
 foreach($path in @($DataPath,[string]$config.InstallPath)){
  if($path){$drive=New-Object IO.DriveInfo([IO.Path]::GetPathRoot($path));if($drive.IsReady-and($drive.AvailableFreeSpace-lt 1GB-or$drive.AvailableFreeSpace/[double]$drive.TotalSize-lt 0.05)){$low=$true}}
 }
 $problems=@(Get-GuardWatchdogProblems $(if($service){[string]$service.Status}else{'Missing'}) $live $ready $snapshot $now $low)
 if($TestNotification){$decision=Get-GuardWatchdogDecision $state $problems $now $bootMinutes;$decision.Kind='Test';$problems=@('WatchdogTest')}
 else{$decision=Resolve-GuardWatchdogDecision $state $problems $now $bootMinutes {param($value) Save-WatchdogState $value};$problems=@($decision.Problems)}
 if($decision.Kind-in @('Failure','Recovery','Test')){
  $msg=New-Object Net.Mail.MailMessage
  try {
   $msg.From=[string]$config.Sender
   foreach($address in $config.Recipients){$msg.To.Add([string]$address)}
   $msg.Subject=$(if($decision.Kind-eq 'Test'){'Skyart Guard · Bağımsız gözcü bağlantı testi'}elseif($decision.Kind-eq 'Recovery'){'Skyart Guard · İzleme yeniden sağlıklı'}else{'Skyart Guard · Sistem sağlığı alarmı'})
   $msg.Body="Sunucu: $env:COMPUTERNAME`nZaman (UTC): $($now.ToString('O'))`nDurum: $($decision.Kind)`nKontroller: $($problems -join ', ')`nPanel girişi gerektirmeyen bağımsız gözcü bildirimi. Windows servis/uygulama/PG/HTTPS ve bildirim kanalını kontrol edin. Bu ileti sağlayıcı kabulünden sonra teslimat/okundu garantisi vermez. Gözcü otomatik hesap veya DB müdahalesi yapmaz. Recovery kontrol göstergelerinin düzeldiğini belirtir; geçmiş Failed maillerin teslim edildiği anlamına gelmez."
   $smtp=New-Object Net.Mail.SmtpClient([string]$config.SmtpHost,[int]$config.SmtpPort);$smtp.EnableSsl=$true;$smtp.Timeout=20000
   try{if($config.SmtpUser){$smtp.Credentials=New-Object Net.NetworkCredential([string]$config.SmtpUser,[string]$config.SmtpPassword)};$smtp.Send($msg)}finally{$smtp.Dispose()}
   $decision.State=Complete-GuardWatchdogNotification $decision $problems $now
   Write-WatchdogEvent ("Watchdog sağlayıcısı bildirimi kabul etti: "+$decision.Kind+"; "+($problems -join ', ')) $false
  }finally{$msg.Dispose()}
 }
 if(!$TestNotification-and$decision.StateWritable){Save-WatchdogState $decision.State}
}catch{
 Write-WatchdogEvent ("Watchdog kontrolü/gönderimi tamamlanamadı. Hata türü: "+$_.Exception.GetType().Name+". Ana servis, bağımsız config ve SMTP kontrol edilmeli. Ayrıntıya sır eklenmedi.")
 exit 1
}finally{if($lock){$lock.Dispose()}}
