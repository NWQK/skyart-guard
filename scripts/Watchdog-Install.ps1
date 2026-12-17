function Protect-GuardHealthPath([string]$Path,[switch]$Directory,[string]$ServiceRights='') {
 if(([IO.File]::GetAttributes($Path)-band[IO.FileAttributes]::ReparsePoint)-ne 0){throw 'Sağlık/gözcü yolu dosya sistemi bağlantısı olamaz.'}
 $acl=$(if($Directory){New-Object Security.AccessControl.DirectorySecurity}else{New-Object Security.AccessControl.FileSecurity})
 $admin=New-Object Security.Principal.SecurityIdentifier('S-1-5-32-544')
 $acl.SetOwner($admin);$acl.SetAccessRuleProtection($true,$false)
 $inherit=$(if($Directory){[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit'}else{[Security.AccessControl.InheritanceFlags]::None})
 foreach($id in @('S-1-5-18','S-1-5-32-544')){
  $sid=New-Object Security.Principal.SecurityIdentifier($id)
  $rule=New-Object Security.AccessControl.FileSystemAccessRule($sid,'FullControl',$inherit,'None','Allow');$acl.AddAccessRule($rule)
 }
 if($ServiceRights){$acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule('NT SERVICE\SkyartGuard',$ServiceRights,$inherit,'None','Allow')))}
 Set-Acl -LiteralPath $Path -AclObject $acl
}
# Loaded from a verified package by Setup. Registration functions require local Windows administrator.
function Get-GuardWatchdogConfig($MainConfig,[string]$InstallPath) {
 if(!$MainConfig.Watchdog.Enabled){return $null}
 if(!$MainConfig.Guard.BackupSmtpHost-or!$MainConfig.Guard.BackupSender-or@($MainConfig.BackupOpsRecipients).Count-eq 0){throw 'Sağlık gözcüsü açık: bağımsız SMTP sunucusu, gönderici ve servis kesintisi IT alıcıları gerekli. Yalnız hazırlık kurulumu için gözcüyü 0 yapabilirsiniz.'}
 if([int]$MainConfig.Guard.BackupSmtpPort-ne 587){throw 'Sağlık gözcüsü SMTP 587 STARTTLS gerektirir. 465 uygulama kanalında kullanılabilir; gözcü için ayrı 587 yapılandırması gerekir.'}
 if([string]$MainConfig.Guard.BackupSmtpHost-notmatch '^[a-zA-Z0-9.-]+$'){throw 'Gözcü SMTP hostname geçersiz.'}
 $recipients=@($MainConfig.BackupOpsRecipients)
 if($recipients.Count-gt 20){throw 'Gözcü alıcı sayısı en fazla 20 olabilir.'}
 foreach($email in @($MainConfig.Guard.BackupSender)+$recipients){
  $address=New-Object Net.Mail.MailAddress([string]$email)
  if($address.Address-cne[string]$email){throw 'Gözcü gönderici/alıcıları yalnız geçerli e-posta adresi olmalı.'}
 }
 return @{Url=(Get-GuardWatchdogUrl $MainConfig);SmtpHost=[string]$MainConfig.Guard.BackupSmtpHost;SmtpPort=587;SmtpUser=[string]$MainConfig.Guard.BackupSmtpUser;SmtpPassword=[string]$MainConfig.Guard.BackupSmtpPassword;Sender=[string]$MainConfig.Guard.BackupSender;Recipients=$recipients;InstallPath=$InstallPath}
}
function Install-GuardWatchdog($Config,[string]$InstallPath,[string]$DataPath,[string]$SourceScripts) {
 $dir=Join-Path $DataPath 'watchdog'
 if(!$Config){
  $task=Get-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue
  if($task){Stop-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue;Unregister-ScheduledTask -TaskName 'SkyartGuardWatchdog' -Confirm:$false}
  return
 }
 $existing=Get-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue
 if($existing){Stop-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue}
 New-Item -ItemType Directory -Force $dir|Out-Null
 Protect-GuardHealthPath $dir -Directory

 Copy-Item -LiteralPath (Join-Path $SourceScripts 'Watchdog.ps1'),(Join-Path $SourceScripts 'Watchdog-Policy.ps1') -Destination $dir -Force
 $plain=[Text.Encoding]::UTF8.GetBytes(($Config|ConvertTo-Json -Depth 5))
 try{$protected=[Security.Cryptography.ProtectedData]::Protect($plain,[Text.Encoding]::UTF8.GetBytes('SkyartGuard-watchdog-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)}finally{[Array]::Clear($plain,0,$plain.Length)}
 $temp=Join-Path $dir ([Guid]::NewGuid().ToString('N')+'.tmp');$file=Join-Path $dir 'config.dpapi'
 try{
  [IO.File]::WriteAllText($temp,[Convert]::ToBase64String($protected))
  if(Test-Path -LiteralPath $file){[IO.File]::Replace($temp,$file,$null)}else{[IO.File]::Move($temp,$file)}
 }finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp -Force}}
 $runLock=[IO.File]::Open((Join-Path $dir 'run.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None);$runLock.Dispose()
 foreach($child in Get-ChildItem -LiteralPath $dir -File){Protect-GuardHealthPath $child.FullName}
 if(![Diagnostics.EventLog]::SourceExists('SkyartGuardWatchdog')){New-EventLog -LogName Application -Source 'SkyartGuardWatchdog'}
 $script=Join-Path $dir 'Watchdog.ps1'
 if($script-match '["\r\n]'-or$DataPath-match '["\r\n]'){throw 'Gözcü yolu geçersiz.'}
 $action=New-ScheduledTaskAction -Execute (Join-Path ([Environment]::GetFolderPath('System')) 'WindowsPowerShell\v1.0\powershell.exe') -Argument ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "'+$script+'" -DataPath "'+$DataPath+'"')
 $startup=New-ScheduledTaskTrigger -AtStartup
 $repeat=New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 1)
 $principal=New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
 $settings=New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Seconds 55) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
 Register-ScheduledTask -TaskName 'SkyartGuardWatchdog' -Action $action -Trigger @($startup,$repeat) -Principal $principal -Settings $settings -Description 'Skyart Guard independent local health monitor; no interactive login required.' -Force|Out-Null
}
