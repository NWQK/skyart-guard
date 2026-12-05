#requires -RunAsAdministrator
[CmdletBinding(SupportsShouldProcess)]param()
if($PSCmdlet.ShouldProcess('SkyartGuard','Stop and remove Windows service; retain database/configuration')){
 if(Get-Service SkyartGuard -ErrorAction SilentlyContinue){Stop-Service SkyartGuard -Force;sc.exe delete SkyartGuard}
 Get-NetFirewallRule -DisplayName 'Skyart Guard HTTPS' -ErrorAction SilentlyContinue|Remove-NetFirewallRule
 Unregister-ScheduledTask -TaskName 'SkyartGuardWatchdog' -Confirm:$false -ErrorAction SilentlyContinue
 Write-Host 'Servis kaldırıldı. Veritabanı, sertifikalar ve korumalı yapılandırma korunmuştur.'
}
