#ifndef PackageVersion
  #error PackageVersion is required
#endif
#ifndef PayloadDir
  #error PayloadDir is required
#endif
#ifndef OutputFolder
  #error OutputFolder is required
#endif
[Setup]
AppId={{41642F9D-59CC-4696-B5CE-78588C285724}
AppName=Skyart Guard
AppVersion={#PackageVersion}
AppPublisher=Skyart
DefaultDirName={autopf}\SkyartGuard
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.20348
OutputDir={#OutputFolder}
OutputBaseFilename=SkyartGuard-Setup-{#PackageVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
Uninstallable=yes
UninstallDisplayName=Skyart Guard
ExtraDiskSpaceRequired=1073741824
SetupLogging=yes
VersionInfoVersion=1.0.0.7
[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
[Files]
Source: "{#PayloadDir}\*"; DestDir: "{tmp}\SkyartGuardPayload"; Flags: recursesubdirs createallsubdirs deleteafterinstall
Source: "{#PayloadDir}\scripts\Uninstall.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\Skyart Guard\Skyart Guard Kaldır"; Filename: "{uninstallexe}"
Name: "{autoprograms}\Skyart Guard\Yedekleme ve Kurtarma"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -STA -ExecutionPolicy Bypass -File ""{app}\scripts\Recovery-Wizard.ps1"""; WorkingDir: "{app}"; Flags: runminimized
[UninstallDelete]
Type: filesandordirs; Name: "{app}"
[Code]
var Configured: Boolean;
procedure CurStepChanged(CurStep: TSetupStep);
var ResultCode: Integer; Params, Marker: String;
begin
 if CurStep = ssPostInstall then begin
  Marker := ExpandConstant('{tmp}\SkyartGuard-result.txt');
  DeleteFile(Marker);
  Params := '-NoProfile -STA -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\SkyartGuardPayload\scripts\Setup.ps1') + '" -InstallPath "' + ExpandConstant('{app}') + '" -ResultPath "' + Marker + '"';
  Configured := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Params, '', SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode);
  Configured := Configured and (ResultCode = 0) and FileExists(Marker);
 end;
end;
procedure CurPageChanged(CurPageID: Integer);
begin
 if (CurPageID = wpFinished) and not Configured then
  WizardForm.FinishedLabel.Caption := 'Yapılandırma tamamlanmadı. EXE kurulumunu yeniden çalıştırabilirsiniz. Kaldırıcı Windows uygulama listesinde hazırdır. Veritabanı ve korumalı ayarlar silinmez.';
end;
function InitializeUninstall(): Boolean;
var ResultCode: Integer;
begin
 Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\scripts\Uninstall.ps1') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
 Result := Result and (ResultCode = 0);
 if not Result then MsgBox('Servis veya ağ kuralı temizlenemedi. Dosyalar silinmeden kaldırma durduruldu; yöneticiyle kontrol edin.', mbError, MB_OK);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
 Result := '';
 if CompareText(RemoveBackslashUnlessRoot(ExpandConstant('{app}')), RemoveBackslashUnlessRoot(ExpandConstant('{autopf}\SkyartGuard'))) <> 0 then
  Result := 'Bu paket yalnızca Program Files\SkyartGuard dizinine kurulabilir.';
end;
