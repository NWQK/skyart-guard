#requires -RunAsAdministrator
[CmdletBinding(SupportsShouldProcess)]param()
$ErrorActionPreference='Stop'
if($PSCmdlet.ShouldProcess('SkyartGuard','Remove service/firewall/watchdog; retain database/configuration')){
 $task=Get-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue
 if($task){Stop-ScheduledTask -TaskName 'SkyartGuardWatchdog' -ErrorAction SilentlyContinue;Unregister-ScheduledTask -TaskName 'SkyartGuardWatchdog' -Confirm:$false -ErrorAction Stop}
 $service=Get-Service SkyartGuard -ErrorAction SilentlyContinue
 if($service){
  if($service.Status-ne 'Stopped'){Stop-Service SkyartGuard -Force -ErrorAction Stop}
  $service.Dispose()
  & sc.exe delete SkyartGuard | Out-Null
  if($LASTEXITCODE-ne 0){throw 'Servis silinemedi; program dosyaları kaldırılmadı.'}
 }
 Get-NetFirewallRule -DisplayName 'Skyart Guard HTTPS' -ErrorAction SilentlyContinue|Remove-NetFirewallRule -ErrorAction Stop
 Write-Host 'Servis, firewall kuralı ve watchdog kaldırıldı. Veritabanı, sertifikalar ve korumalı ayarlar korundu.'
}
