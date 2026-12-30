#requires -RunAsAdministrator
[CmdletBinding()]
param([string]$InstallPath = "$env:ProgramFiles\SkyartGuard",[string]$TrustedPublisherThumbprint,[string]$ResultPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, System.Security
Add-Type -AssemblyName System.Windows.Forms
$root = Split-Path -Parent $PSScriptRoot
$payload = Join-Path $root 'app'
. (Join-Path $PSScriptRoot 'Verify-Package.ps1')
$stateRoot=Join-Path $env:ProgramData 'SkyartGuard'
if(Test-Path -LiteralPath $stateRoot){
 Assert-GuardTrustedStatePath $stateRoot
 foreach($name in @('config.dpapi','trusted-publisher.txt','recovery.lock')){
  $path=Join-Path $stateRoot $name
  if(Test-Path -LiteralPath $path){Assert-GuardTrustedStatePath $path}
 }
}
$script:PreviousConfig=$null
$trustFile=Join-Path $env:ProgramData 'SkyartGuard\trusted-publisher.txt'
if(Test-Path $trustFile){$TrustedPublisherThumbprint=(Get-Content $trustFile -Raw).Trim()}
$packageInfo=Test-GuardPackage -Root $root -RequireSignature:([bool]$TrustedPublisherThumbprint) -TrustedThumbprint $TrustedPublisherThumbprint
. (Join-Path $PSScriptRoot 'Installer-Settings.ps1')
. (Join-Path $PSScriptRoot 'Watchdog-Policy.ps1')
. (Join-Path $PSScriptRoot 'Watchdog-Install.ps1')
$installedState=Join-Path $InstallPath 'installed-release.json'
if(Test-Path $installedState){
 $installed=Get-Content $installedState -Raw|ConvertFrom-Json
 if((Compare-GuardVersion $packageInfo.Version $installed.version)-lt 0-or$packageInfo.SchemaVersion-lt$installed.databaseSchema){throw 'Eski uygulama/şema kurulumu reddedildi.'}
}
if(!$packageInfo.Authenticated){Write-Warning 'İmzasız geliştirme paketi. SHA256 bütünlüğü kontrol edildi; yayıncı kimliği doğrulanmadı.'}
if (!(Test-Path (Join-Path $payload 'SkyartGuard.Service.exe'))) { throw 'app\SkyartGuard.Service.exe bulunamadı. Önce Windows paketini indirin veya Build-Release.ps1 çalıştırın.' }
[xml]$xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Title="Skyart Guard · Kurulum" Width="820" Height="780" WindowStartupLocation="CenterScreen" Background="#F5F7FA">
 <DockPanel Margin="28"><StackPanel DockPanel.Dock="Top"><TextBlock Text="SKYART GUARD" FontSize="25" FontWeight="SemiBold" Foreground="#17385F"/><TextBlock Text="Yerel sunucu yapılandırması · Bilgiler Windows DPAPI ile korunur." Margin="0,8,0,20" Foreground="#64748B"/></StackPanel><StackPanel DockPanel.Dock="Bottom"><TextBlock Name="ErrorText" Foreground="#B94A48" TextWrapping="Wrap" Margin="0,12,0,8"/><Button Name="InstallButton" Content="Bağlantıyı doğrula ve kur" Padding="20,12" Background="#245DA3" Foreground="White" HorizontalAlignment="Right"/></StackPanel><ScrollViewer VerticalScrollBarVisibility="Auto"><StackPanel Name="Fields"/></ScrollViewer></DockPanel>
</Window>
'@
$window = [Windows.Markup.XamlReader]::Load((New-Object Xml.XmlNodeReader $xaml))
$fields = $window.FindName('Fields'); $controls = @{}
function Field([string]$key,[string]$label,[string]$value='', [bool]$secret=$false) {
 $t = New-Object Windows.Controls.TextBlock; $t.Text=$label; $t.Margin='0,10,0,5'; $fields.Children.Add($t)|Out-Null
 if($secret){$box=New-Object Windows.Controls.PasswordBox}else{$box=New-Object Windows.Controls.TextBox;$box.Text=$value}
 $box.Padding='8';$fields.Children.Add($box)|Out-Null;$controls[$key]=$box
}
function Header([string]$text){$t=New-Object Windows.Controls.TextBlock;$t.Text=$text;$t.FontSize=16;$t.FontWeight='SemiBold';$t.Margin='0,22,0,4';$fields.Children.Add($t)|Out-Null}
function Value([string]$key){$c=$controls[$key];if($c -is [Windows.Controls.PasswordBox]){return $c.Password};return $c.Text.Trim()}
Header 'PostgreSQL (önceden kurulmuş olmalı)'
Field 'DbHost' 'Adres (aynı sunucuda 127.0.0.1)' '127.0.0.1'
Field 'DbPort' 'Port' '5432'
Field 'Database' 'Veritabanı adı' 'skyart_guard'
Field 'DbUser' 'Uygulama kullanıcısı' 'skyart_guard_app'
Field 'DbPassword' 'Uygulama parolası' '' $true
Field 'MigrationUser' 'Migration kullanıcısı (veritabanı sahibi)' 'skyart_guard_migrator'
Field 'MigrationPassword' 'Migration parolası (yalnızca kurulum sırasında kullanılır)' '' $true
Field 'Psql' 'psql.exe yolu' 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
Header 'Panel HTTPS'
Field 'Hostname' 'Panel DNS adı (TLS sertifikasındaki ad)' 'guard.skyart.local'
Field 'Port' 'HTTPS portu' '7443'
Field 'TlsPath' 'Panel TLS sertifikası .pfx dosyası (özel anahtarlı)'
Field 'TlsPassword' 'TLS PFX parolası' '' $true
Header 'Microsoft Entra (izinleri son aşamada tanımlayacağız)'
Field 'TenantId' 'Tenant kimliği (GUID)'
Field 'ClientId' 'Log okuma uygulamasının client kimliği'
Field 'CertificatePath' 'Graph uygulama sertifikası .pfx yolu'
Field 'CertificatePassword' 'Graph PFX parolası' '' $true
Field 'WebClientId' 'Web giriş uygulamasının client kimliği'
Field 'WebSecret' 'Web giriş uygulamasının client secret değeri' '' $true
Field 'ResponseClientId' 'Müdahale uygulaması client kimliği (isteğe bağlı)'
Field 'ResponseCertificatePath' 'Müdahale sertifikası .pfx yolu (isteğe bağlı)'
Field 'ResponseCertificatePassword' 'Müdahale PFX parolası' '' $true
Field 'SenderMailbox' 'IT bildirimlerinin gönderileceği mailbox'
Header 'Bağımsız yedek kanal (gözcü açıksa zorunlu; kapalıysa isteğe bağlı)'
Field 'SmtpHost' 'SMTP sunucusu'
Field 'SmtpPort' 'SMTP TLS portu' '587'
Field 'SmtpUser' 'SMTP kullanıcı adı'
Field 'SmtpPassword' 'SMTP parolası / uygulama parolası' '' $true
Field 'SmtpSender' 'Yedek gönderici adresi'
Field 'OpsRecipients' 'Servis kesintisi yedek alıcıları (virgülle)'
Field 'WatchdogEnabled' 'Bağımsız sağlık gözcüsü: 1 açık, 0 kapalı (açıkken SMTP 587 ve alıcı gerekli)' '1'
$previousPath=Join-Path $env:ProgramData 'SkyartGuard\config.dpapi'
if(Test-Path $previousPath){
 try {
  $plain=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([IO.File]::ReadAllText($previousPath)),[Text.Encoding]::UTF8.GetBytes('SkyartGuard-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
  $script:PreviousConfig=[Text.Encoding]::UTF8.GetString($plain)|ConvertFrom-Json
  $oldFields=Get-GuardInstallerFields $script:PreviousConfig
  foreach($name in $oldFields.Keys){if($controls.ContainsKey($name)-and$null-ne$oldFields[$name]){if($controls[$name]-is [Windows.Controls.PasswordBox]){$controls[$name].Password=[string]$oldFields[$name]}else{$controls[$name].Text=[string]$oldFields[$name]}}}
  $window.FindName('ErrorText').Text='Mevcut ayarlar yüklendi. Migration parolasını tekrar girin; diğer alanları kontrol edin.'
 }catch{throw 'Önceki korumalı ayarlar okunamadı. Yanlışlıkla üzerine yazmamak için kurulum durduruldu.'}
}
$window.FindName('InstallButton').Add_Click({
 $button=$window.FindName('InstallButton');$button.IsEnabled=$false
 try {
  if(![Environment]::Is64BitOperatingSystem-or![Environment]::Is64BitProcess){throw 'Windows x64 ve 64-bit PowerShell gerekli.'}
  $os=Get-CimInstance Win32_OperatingSystem
  if([int]$os.BuildNumber-lt 20348){throw 'Bu paket Windows Server 2022 veya daha yeni desteklenen Windows sürümü gerektirir.'}
  $drive=Get-PSDrive -Name ([IO.Path]::GetPathRoot($InstallPath).TrimEnd(':\')) -ErrorAction Stop
  if($drive.Free-lt 1GB){throw 'Kurulum diski üzerinde en az 1 GB boş alan gerekli.'}
  foreach($k in @('Database','DbUser','MigrationUser')){if((Value $k)-notmatch '^[a-z][a-z0-9_]{2,62}$'){throw "$k yalnızca küçük harf, rakam ve alt çizgi içermeli."}}
  foreach($k in @('DbPassword','MigrationPassword')){if((Value $k).Length-lt 16){throw 'Veritabanı parolaları en az 16 karakter olmalı.'}}
  if((Value 'DbPassword')-eq(Value 'MigrationPassword')){throw 'Uygulama ve migration parolaları farklı olmalı.'}
  if(!(Test-Path (Value 'Psql'))){throw 'psql.exe bulunamadı.'}
  if((Value 'Hostname')-notmatch '^[a-zA-Z0-9.-]+$'){throw 'Panel DNS adı geçersiz.'}
  $port=[int](Value 'Port');if($port-lt 1024-or$port-gt 65535){throw 'Panel portu 1024–65535 arasında olmalı.'}
  $currentService=Get-CimInstance Win32_Service -Filter "Name='SkyartGuard'" -ErrorAction SilentlyContinue
  $listeners=@(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)
  if(@($listeners|Where-Object{!$currentService-or$_.OwningProcess-ne$currentService.ProcessId}).Count){throw 'Panel portu başka bir uygulama tarafından kullanılıyor. Başka boş port seçin.'}
  $tls=New-Object Security.Cryptography.X509Certificates.X509Certificate2((Value 'TlsPath'),(Value 'TlsPassword'))
  if(!$tls.HasPrivateKey-or$tls.NotAfter-lt(Get-Date)-or$tls.NotBefore-gt(Get-Date)){throw 'Geçerli özel anahtarlı HTTPS sertifikası gerekli.'}
  if((Value 'WatchdogEnabled')-notin @('0','1')){throw 'Sağlık gözcüsü alanı 1 veya 0 olmalı.'}
  $probeConfig=@{Watchdog=@{Enabled=((Value 'WatchdogEnabled')-eq '1')};Guard=@{BackupSmtpHost=(Value 'SmtpHost');BackupSmtpPort=[int](Value 'SmtpPort');BackupSender=(Value 'SmtpSender');BackupSmtpUser=(Value 'SmtpUser');BackupSmtpPassword=(Value 'SmtpPassword')};AllowedHosts=(Value 'Hostname');Kestrel=@{Endpoints=@{Https=@{Url="https://0.0.0.0:$port"}}};BackupOpsRecipients=@((Value 'OpsRecipients').Split(',')|ForEach-Object{$_.Trim()}|Where-Object{$_})}
  $watchdogConfig=Get-GuardWatchdogConfig $probeConfig $InstallPath
  $data=Join-Path $env:ProgramData 'SkyartGuard'
  if(Test-Path -LiteralPath $data){Assert-GuardTrustedStatePath $data}else{New-Item -ItemType Directory $data -ErrorAction Stop|Out-Null}
  Protect-GuardHealthPath $data -Directory
  if(Test-Path -LiteralPath (Join-Path $data 'recovery.lock')){Assert-GuardTrustedStatePath (Join-Path $data 'recovery.lock')}
  $recoveryLock=[IO.File]::Open((Join-Path $data 'recovery.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
  foreach($privateName in @('config.dpapi','panel.pfx','graph.pfx','response.pfx')){if(Test-Path -LiteralPath (Join-Path $data $privateName)){Protect-GuardHealthPath (Join-Path $data $privateName)}}
  & icacls.exe $data /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
  if($LASTEXITCODE-ne 0){throw 'Yapılandırma dizini izinleri ayarlanamadı.'}
  function QuoteCs([string]$s){return '"'+$s.Replace('"','""')+'"'}
  $ssl=if((Value 'DbHost')-in @('127.0.0.1','localhost','::1')){'Disable'}else{'VerifyFull'}
  $common="Host=$(QuoteCs (Value 'DbHost'));Port=$([int](Value 'DbPort'));Database=$(QuoteCs (Value 'Database'));SSL Mode=$ssl;Timeout=15;Command Timeout=90"
  $appCs="$common;Username=$(QuoteCs (Value 'DbUser'));Password=$(QuoteCs (Value 'DbPassword'))"
  $migrationCs="$common;Username=$(QuoteCs (Value 'MigrationUser'));Password=$(QuoteCs (Value 'MigrationPassword'))"
  # Verify migration connection without placing the password on the command line.
  $oldPassword=$env:PGPASSWORD
  try{$env:PGPASSWORD=Value 'MigrationPassword'; & (Value 'Psql') -h (Value 'DbHost') -p (Value 'DbPort') -U (Value 'MigrationUser') -d (Value 'Database') -v ON_ERROR_STOP=1 -c 'SELECT 1;' | Out-Null;if($LASTEXITCODE-ne 0){throw 'Migration bağlantısı başarısız.'}}finally{$env:PGPASSWORD=$oldPassword}
  $parsedTenant=[Guid]::Empty
  if(![Guid]::TryParse((Value 'TenantId'),[ref]$parsedTenant)){throw 'Tenant kimliği GUID olmalı.'}
  if(Get-Service SkyartGuard -ErrorAction SilentlyContinue){
   $backup=Join-Path $data ('updates\setup-backup-'+[Guid]::NewGuid().ToString('N'))
   New-Item -ItemType Directory -Force $backup|Out-Null
   & icacls.exe $backup /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F'|Out-Null
   if($LASTEXITCODE-ne 0){throw 'Yedek dizini korunamadı.'}
   Copy-Item $InstallPath (Join-Path $backup 'app') -Recurse
   Get-ChildItem $data -File|Where-Object{$_.Name-eq 'config.dpapi'-or$_.Extension-eq '.pfx'}|Copy-Item -Destination $backup
   Write-Output "Önceki dosya/yapılandırma yedeği: $backup. PostgreSQL yedeği ayrıca gereklidir."
   Stop-Service SkyartGuard -Force
  }
  New-Item -ItemType Directory -Force $InstallPath|Out-Null;Copy-Item "$payload\*" $InstallPath -Recurse -Force
  Copy-Item (Join-Path $root 'scripts'),(Join-Path $root 'docs') $InstallPath -Recurse -Force
  @{version=$packageInfo.Version;databaseSchema=$packageInfo.SchemaVersion}|ConvertTo-Json|Set-Content (Join-Path $InstallPath 'installed-release.json') -Encoding UTF8
  Copy-GuardCertificate (Value 'TlsPath') (Join-Path $data 'panel.pfx')
  $graphPath='';if(Value 'CertificatePath'){Copy-GuardCertificate (Value 'CertificatePath') (Join-Path $data 'graph.pfx');$graphPath=Join-Path $data 'graph.pfx'}
  $responsePath='';if(Value 'ResponseCertificatePath'){Copy-GuardCertificate (Value 'ResponseCertificatePath') (Join-Path $data 'response.pfx');$responsePath=Join-Path $data 'response.pfx'}
  $config=@{Guard=@{Database=$appCs;Demo=$false;TenantId=(Value 'TenantId');ClientId=(Value 'ClientId');CertificatePath=$graphPath;CertificatePassword=(Value 'CertificatePassword');ResponseClientId=(Value 'ResponseClientId');ResponseCertificatePath=$responsePath;ResponseCertificatePassword=(Value 'ResponseCertificatePassword');SenderMailbox=(Value 'SenderMailbox');DirectoryAuditEnabled=$true;InboxRulesEnabled=$false;MailboxIds=@();BackupSmtpHost=(Value 'SmtpHost');BackupSmtpPort=[int](Value 'SmtpPort');BackupSmtpUser=(Value 'SmtpUser');BackupSmtpPassword=(Value 'SmtpPassword');BackupSender=(Value 'SmtpSender')};Entra=@{ClientId=(Value 'WebClientId');ClientSecret=(Value 'WebSecret')};Kestrel=@{Endpoints=@{Https=@{Url="https://0.0.0.0:$port";Certificate=@{Path=(Join-Path $data 'panel.pfx');Password=(Value 'TlsPassword')}}}};AllowedHosts=(Value 'Hostname');DataProtection=@{Path=(Join-Path $data 'keys')};BackupOpsRecipients=@((Value 'OpsRecipients').Split(',')|ForEach-Object{$_.Trim()}|Where-Object{$_})}

  $config=Merge-GuardAdvancedSettings $config $script:PreviousConfig
  $config['Watchdog']=@{Enabled=((Value 'WatchdogEnabled')-eq '1')}
  $config['Installer']=@{MigrationUser=(Value 'MigrationUser');PsqlPath=(Value 'Psql')}
  $exe=Join-Path $InstallPath 'SkyartGuard.Service.exe'
  $oldDb=$env:Guard__Database;$oldMigration=$env:SKYART_MIGRATION_DATABASE;$oldTenant=$env:Guard__TenantId
  try{$env:Guard__Database=$migrationCs;$env:SKYART_MIGRATION_DATABASE=$migrationCs;$env:Guard__TenantId=Value 'TenantId';& $exe --migrate;if($LASTEXITCODE-ne 0){throw 'Veritabanı migration başarısız.'}}finally{$env:Guard__Database=$oldDb;$env:SKYART_MIGRATION_DATABASE=$oldMigration;$env:Guard__TenantId=$oldTenant}
  $oldPassword=$env:PGPASSWORD
  try{$env:PGPASSWORD=Value 'MigrationPassword';$appUser=Value 'DbUser';$grants=@"
GRANT USAGE ON SCHEMA public TO $appUser;
GRANT SELECT ON schema_versions TO $appUser;
GRANT SELECT,INSERT ON signins,audit TO $appUser;
GRANT SELECT,INSERT,UPDATE ON configuration,checkpoints,incidents,actions,outbox,dispatch_keys,license_renewals,dependency_health TO $appUser;
GRANT EXECUTE ON FUNCTION guard_cleanup(integer,integer) TO $appUser;
"@;$grants | & (Value 'Psql') -h (Value 'DbHost') -p (Value 'DbPort') -U (Value 'MigrationUser') -d (Value 'Database') -v ON_ERROR_STOP=1;if($LASTEXITCODE-ne 0){throw 'Uygulama tablo izinleri verilemedi.'}}finally{$env:PGPASSWORD=$oldPassword}
  $bytes=[Text.Encoding]::UTF8.GetBytes(($config|ConvertTo-Json -Depth 12));$encrypted=[Security.Cryptography.ProtectedData]::Protect($bytes,[Text.Encoding]::UTF8.GetBytes('SkyartGuard-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
  [IO.File]::WriteAllText((Join-Path $data 'config.dpapi'),[Convert]::ToBase64String($encrypted))
  if(!(Get-Service SkyartGuard -ErrorAction SilentlyContinue)){New-Service -Name SkyartGuard -DisplayName 'Skyart Guard Security Monitor' -BinaryPathName ('"'+$exe+'"') -StartupType Automatic | Out-Null}
  $svc=Get-CimInstance Win32_Service -Filter "Name='SkyartGuard'"
  $change=Invoke-CimMethod -InputObject $svc -MethodName Change -Arguments @{PathName=('"'+$exe+'"')}
  if($change.ReturnValue-ne 0){throw 'Servis uygulama yolu güncellenemedi.'}
  & sc.exe config SkyartGuard obj= 'NT SERVICE\SkyartGuard' start= delayed-auto | Out-Null;if($LASTEXITCODE-ne 0){throw 'Servis kimliği ayarlanamadı.'}
  & icacls.exe $data /grant 'NT SERVICE\SkyartGuard:(OI)(CI)RX' | Out-Null
  $keys=Join-Path $data 'keys';New-Item -ItemType Directory -Force $keys|Out-Null
  Protect-GuardHealthPath $keys -Directory -ServiceRights 'Modify'
  Protect-GuardHealthPath (Join-Path $data 'config.dpapi') -ServiceRights 'Read'
  & icacls.exe $keys /grant 'NT SERVICE\SkyartGuard:(OI)(CI)M' | Out-Null
  & icacls.exe (Join-Path $data 'config.dpapi') /inheritance:r /grant:r '*S-1-5-18:F' '*S-1-5-32-544:F' 'NT SERVICE\SkyartGuard:R' | Out-Null
  & icacls.exe $InstallPath /grant 'NT SERVICE\SkyartGuard:(OI)(CI)RX' | Out-Null
  & sc.exe failure SkyartGuard reset= 86400 actions= restart/60000/restart/120000/restart/300000 | Out-Null
  $healthPath=Join-Path $data 'health';New-Item -ItemType Directory -Force $healthPath|Out-Null
  Protect-GuardHealthPath $healthPath -Directory -ServiceRights 'Modify'
  & icacls.exe $healthPath /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' 'NT SERVICE\SkyartGuard:(OI)(CI)M'|Out-Null
  if($LASTEXITCODE-ne 0){throw 'Sağlık dosyası dizini izinleri ayarlanamadı.'}
  Install-GuardWatchdog $watchdogConfig $InstallPath $data (Join-Path $InstallPath 'scripts')

  # No public-profile firewall rule is created.
  Get-NetFirewallRule -DisplayName 'Skyart Guard HTTPS' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
  New-NetFirewallRule -DisplayName 'Skyart Guard HTTPS' -Direction Inbound -Action Allow -Protocol TCP -LocalPort $port -Profile Domain,Private -RemoteAddress LocalSubnet | Out-Null
  if((Value 'WebClientId')-and(Value 'WebSecret')-and(Value 'ClientId')-and$graphPath){Start-Service SkyartGuard;$message="Kurulum tamamlandı. https://$(Value 'Hostname'):$port adresini açın. Entra izinleri ve uygulama rolleri yapılandırılmış olmalı."}else{$message='Dosyalar ve veritabanı hazır. Entra alanları eksik olduğundan servis başlatılmadı. Entra yapılandırmasından sonra Setup.cmd dosyasını tekrar çalıştırın.'}
  $message+= $(if($watchdogConfig){' Bağımsız SYSTEM sağlık gözcüsü kuruldu: dakika başı kontrol, SMTP kanalını pilotta doğrulayın.'}else{' Sağlık gözcüsü kapalı; oturum açılmadan kesinti maili bu kurulumda gönderilmez.'})
  if($ResultPath){[IO.File]::WriteAllText($ResultPath,'Success')}
  [Windows.MessageBox]::Show($message,'Skyart Guard')|Out-Null;$window.Close()
 }catch{$window.FindName('ErrorText').Text=$_.Exception.Message}finally{if($recoveryLock){$recoveryLock.Dispose();$recoveryLock=$null};$button.IsEnabled=$true}
})
$window.ShowDialog()|Out-Null
