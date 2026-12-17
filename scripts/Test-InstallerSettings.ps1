$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Installer-Settings.ps1')
$config=@{
 Guard=@{Database='Host=127.0.0.1;Port=5432;Database=skyart_guard;Username=skyart_guard_app;Password="test;quoted"';TenantId='test-tenant';ClientId='test-client';CertificatePath='collector.pfx';CertificatePassword='test-pfx';BackupSmtpHost='smtp.example.com';BackupSmtpPort=587;InboxRulesEnabled=$true;DirectoryAuditEnabled=$false;MailboxIds=@('test-mailbox')}
 Entra=@{ClientId='web-client';ClientSecret='test-web-secret'}
 Kestrel=@{Endpoints=@{Https=@{Url='https://0.0.0.0:8443';Certificate=@{Path='panel.pfx';Password='test-panel'}}}}
 AllowedHosts='guard.example.com';BackupOpsRecipients=@('it@example.com');Installer=@{MigrationUser='custom_migrator';PsqlPath='test-psql.exe'};ViewerScopes=@{'viewer'=@('target')}
}|ConvertTo-Json -Depth 12|ConvertFrom-Json
$map=Get-GuardInstallerFields $config
if($map.DbPassword-ne 'test;quoted'-or$map.Port-ne 8443-or$map.WebSecret-ne 'test-web-secret'-or$map.MigrationUser-ne 'custom_migrator'){throw 'Old configuration mapping failed'}
if($map.ContainsKey('MigrationPassword')){throw 'Migration password must not be restored/stored'}
$new=Merge-GuardAdvancedSettings @{Guard=@{InboxRulesEnabled=$false;DirectoryAuditEnabled=$true;MailboxIds=@()}} $config
if(!$new.Guard.InboxRulesEnabled-or$new.Guard.DirectoryAuditEnabled-or$new.Guard.MailboxIds[0]-ne 'test-mailbox'-or!$new.ViewerScopes){throw 'Advanced settings were not preserved'}
$path=Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N')+'.pfx')
try{'test-certificate'|Set-Content $path;Copy-GuardCertificate $path $path;if((Get-Content $path)-ne 'test-certificate'){throw 'Same-file certificate changed'}}finally{Remove-Item $path -Force}
'Installer settings mapping/preservation tests passed; no credentials displayed.'

foreach($script in @('Setup.ps1','Recovery-Wizard.ps1')) {
 $tokens=$null;$parseErrors=$null
 [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $script),[ref]$tokens,[ref]$parseErrors)|Out-Null
 if($parseErrors){throw "PowerShell syntax invalid: $script"}
}
Write-Output 'Setup/recovery syntax verified; native Windows UI still requires pilot validation.'
$tokens=$null;$errors=$null
$tree=[System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'Watchdog.ps1'),[ref]$tokens,[ref]$errors)
if($errors){throw 'Watchdog syntax invalid'}
$fn=$tree.Find({param($node) $node-is[System.Management.Automation.Language.FunctionDefinitionAst]-and$node.Name-eq 'Get-GuardWatchdogUrl'},$true)
. ([scriptblock]::Create($fn.Extent.Text))
$test=@{AllowedHosts='guard.example.com;localhost';Kestrel=@{Endpoints=@{Https=@{Url='https://0.0.0.0:8443'}}}}
if((Get-GuardWatchdogUrl $test)-ne 'https://guard.example.com:8443/health/ready'){throw 'Watchdog hostname selection failed'}
Write-Output 'Watchdog multi-host URL test passed.'
