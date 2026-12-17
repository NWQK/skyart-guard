# Install as a separate scheduled task under SYSTEM. Checks the actual configured HTTPS hostname.
$ErrorActionPreference='Stop'
function Get-GuardWatchdogUrl($Config) {
 $hostName=([string]$Config.AllowedHosts).Split(';')[0].Trim()
 if($hostName-notmatch '^[a-zA-Z0-9.-]+$'){throw 'Watchdog için geçerli ilk DNS adı gerekli.'}
 $port=([uri]$Config.Kestrel.Endpoints.Https.Url).Port
 return "https://${hostName}:$port/health/ready"
}
Add-Type -AssemblyName System.Security
$data=Join-Path $env:ProgramData 'SkyartGuard'
$raw=[Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $data 'config.dpapi')))
$c=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect($raw,[Text.Encoding]::UTF8.GetBytes('SkyartGuard-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine))|ConvertFrom-Json
if(!$c.Guard.BackupSmtpHost-or!$c.BackupOpsRecipients){exit 0}
$url=Get-GuardWatchdogUrl $c
if([int]$c.Guard.BackupSmtpPort-ne 587){throw 'Watchdog yalnız SMTP 587 STARTTLS destekler; ayrı izleme kanalını buna göre yapılandırın.'}
try{$r=Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 20;if($r.StatusCode-eq 200){exit 0}}catch{}
$stamp=Join-Path $data 'watchdog.last'
if((Test-Path $stamp)-and((Get-Date)-(Get-Item $stamp).LastWriteTime).TotalMinutes-lt 60){exit 0}
$msg=New-Object Net.Mail.MailMessage;$msg.From=$c.Guard.BackupSender
foreach($address in $c.BackupOpsRecipients){$msg.To.Add($address)}
$msg.Subject='Skyart Guard · İzleme servisi erişilemiyor';$msg.Body='İzleme servisi veya log toplama sağlığı doğrulanamadı. Sunucuyu kontrol edin. Bu mesaj şirket dışı yedek kanaldan gönderildi.'
$smtp=New-Object Net.Mail.SmtpClient($c.Guard.BackupSmtpHost,[int]$c.Guard.BackupSmtpPort)
$smtp.EnableSsl=$true;$smtp.Timeout=20000
if($c.Guard.BackupSmtpUser){$smtp.Credentials=New-Object Net.NetworkCredential($c.Guard.BackupSmtpUser,$c.Guard.BackupSmtpPassword)}
try{$smtp.Send($msg);Set-Content $stamp (Get-Date).ToString('O')}finally{$smtp.Dispose();$msg.Dispose()}
