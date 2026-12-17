# Pure mapping helpers: no plaintext settings are written to disk or logs.
function Get-GuardInstallerFields($Config) {
 Add-Type -AssemblyName System.Data
 $db=New-Object System.Data.Common.DbConnectionStringBuilder
 $db.set_ConnectionString([string]$Config.Guard.Database)
 $url=[uri]$Config.Kestrel.Endpoints.Https.Url
 $map=@{DbHost=$db.get_Item('Host');DbPort=$db.get_Item('Port');Database=$db.get_Item('Database');DbUser=$db.get_Item('Username');DbPassword=$db.get_Item('Password');Hostname=($Config.AllowedHosts.Split(';')[0]);Port=$url.Port;TlsPath=$Config.Kestrel.Endpoints.Https.Certificate.Path;TlsPassword=$Config.Kestrel.Endpoints.Https.Certificate.Password;WebClientId=$Config.Entra.ClientId;WebSecret=$Config.Entra.ClientSecret;OpsRecipients=($Config.BackupOpsRecipients -join ', ')}
 foreach($name in @('TenantId','ClientId','CertificatePath','CertificatePassword','ResponseClientId','ResponseCertificatePath','ResponseCertificatePassword','SenderMailbox')){$map[$name]=$Config.Guard.$name}
 foreach($pair in @(@('SmtpHost','BackupSmtpHost'),@('SmtpPort','BackupSmtpPort'),@('SmtpUser','BackupSmtpUser'),@('SmtpPassword','BackupSmtpPassword'),@('SmtpSender','BackupSender'))){$map[$pair[0]]=$Config.Guard.($pair[1])}
 if($null-ne$Config.Watchdog.Enabled){$map['WatchdogEnabled']=$(if($Config.Watchdog.Enabled){'1'}else{'0'})}
 if($Config.Installer.MigrationUser){$map['MigrationUser']=$Config.Installer.MigrationUser}
 if($Config.Installer.PsqlPath){$map['Psql']=$Config.Installer.PsqlPath}
 return $map
}
function Copy-GuardCertificate([string]$Source,[string]$Destination) {
 if(![string]::Equals([IO.Path]::GetFullPath($Source),[IO.Path]::GetFullPath($Destination),[StringComparison]::OrdinalIgnoreCase)){Copy-Item -LiteralPath $Source -Destination $Destination -Force}
}
function Merge-GuardAdvancedSettings($New,$Previous) {
 if(!$Previous){return $New}
 if($Previous.ViewerScopes){$New['ViewerScopes']=$Previous.ViewerScopes}
 foreach($name in @('DirectoryAuditEnabled','InboxRulesEnabled','MailboxIds')){
  if($null-ne$Previous.Guard.PSObject.Properties[$name]){$New.Guard[$name]=$Previous.Guard.$name}
 }
 return $New
}
