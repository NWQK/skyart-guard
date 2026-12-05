# Install as a separate scheduled task under SYSTEM. Checks the actual configured HTTPS hostname.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
$data=Join-Path $env:ProgramData 'SkyartGuard'
$raw=[Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $data 'config.dpapi')))
$c=[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect($raw,[Text.Encoding]::UTF8.GetBytes('SkyartGuard-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine))|ConvertFrom-Json
if(!$c.Guard.BackupSmtpHost-or!$c.BackupOpsRecipients){exit 0}
$port=([uri]$c.Kestrel.Endpoints.Https.Url).Port
try{$r=Invoke-WebRequest "https://$($c.AllowedHosts):$port/health/ready" -UseBasicParsing -TimeoutSec 20;if($r.StatusCode-eq 200){exit 0}}catch{}
$stamp=Join-Path $data 'watchdog.last'
if((Test-Path $stamp)-and((Get-Date)-(Get-Item $stamp).LastWriteTime).TotalMinutes-lt 60){exit 0}
$msg=New-Object Net.Mail.MailMessage;$msg.From=$c.Guard.BackupSender
foreach($address in $c.BackupOpsRecipients){$msg.To.Add($address)}
$msg.Subject='Skyart Guard · İzleme servisi erişilemiyor';$msg.Body='İzleme servisi veya log toplama sağlığı doğrulanamadı. Sunucuyu kontrol edin. Bu mesaj şirket dışı yedek kanaldan gönderildi.'
$smtp=New-Object Net.Mail.SmtpClient($c.Guard.BackupSmtpHost,[int]$c.Guard.BackupSmtpPort)
$smtp.EnableSsl=$true
if($c.Guard.BackupSmtpUser){$smtp.Credentials=New-Object Net.NetworkCredential($c.Guard.BackupSmtpUser,$c.Guard.BackupSmtpPassword)}
try{$smtp.Send($msg);Set-Content $stamp (Get-Date).ToString('O')}finally{$smtp.Dispose();$msg.Dispose()}
