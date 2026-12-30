#Requires -Version 5.1
param([string]$InstallPath=(Join-Path $env:ProgramFiles 'SkyartGuard'))
$ErrorActionPreference='Stop'
if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
 if($PSCommandPath-match '["\r\n]' -or $InstallPath-match '["\r\n]'){throw 'Geçersiz kurulum yolu.'}
 Start-Process -FilePath (Join-Path ([Environment]::GetFolderPath('System')) 'WindowsPowerShell\v1.0\powershell.exe') -Verb RunAs -ArgumentList ('-NoProfile -STA -ExecutionPolicy Bypass -File "'+$PSCommandPath+'" -InstallPath "'+$InstallPath+'"') -Wait
 exit
}

Add-Type -AssemblyName PresentationFramework,System.Windows.Forms,Microsoft.VisualBasic,System.Security
$data=Join-Path $env:ProgramData 'SkyartGuard'
. (Join-Path $PSScriptRoot 'Verify-Package.ps1')
Assert-GuardTrustedStatePath $data
Assert-GuardTrustedStatePath (Join-Path $data 'config.dpapi')
$exe=Join-Path $InstallPath 'SkyartGuard.Service.exe'
if(!(Test-Path -LiteralPath $exe)){throw 'Kurulu Skyart Guard bulunamadı.'}
function Private-Folder([string]$path) {
 New-Item -ItemType Directory -Path $path -Force|Out-Null
 & icacls.exe $path /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F'|Out-Null
 if($LASTEXITCODE-ne 0){throw 'Kurtarma çalışma dizini korunamadı.'}
}
function Secret([bool]$confirm) {
 [xml]$x=@'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="Yedek parolası" Width="470" Height="260" WindowStartupLocation="CenterScreen" ResizeMode="NoResize"><StackPanel Margin="22"><TextBlock Text="En az 16 karakter. Parola kaybolursa yedek kurtarılamaz." TextWrapping="Wrap"/><PasswordBox Name="First" Margin="0,12,0,4"/><TextBlock Name="Label" Text="Parolayı tekrar girin"/><PasswordBox Name="Second" Margin="0,6,0,12"/><Button Name="Accept" Content="Devam" Padding="10"/></StackPanel></Window>
'@
 $win=[Windows.Markup.XamlReader]::Load((New-Object Xml.XmlNodeReader $x))
 if(!$confirm){$win.FindName('Second').Visibility='Collapsed';$win.FindName('Label').Visibility='Collapsed'}
 $win.FindName('Accept').Add_Click({
  if($win.FindName('First').Password.Length-lt 16){[Windows.MessageBox]::Show('En az 16 karakter girin.')|Out-Null;return}
  if($confirm-and$win.FindName('First').Password-cne$win.FindName('Second').Password){[Windows.MessageBox]::Show('Parolalar uyuşmuyor.')|Out-Null;return}
  $win.DialogResult=$true
 })
 if($win.ShowDialog()-ne$true){throw 'İşlem iptal edildi.'}
 return $win.FindName('First').Password
}
[xml]$x=@'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="Skyart Guard · Yedekleme ve kurtarma" Width="650" Height="390" WindowStartupLocation="CenterScreen" ResizeMode="NoResize"><StackPanel Margin="28"><TextBlock FontSize="22" FontWeight="Bold" Text="Yedekleme ve kurtarma"/><TextBlock Margin="0,16,0,20" TextWrapping="Wrap" Text="Yedek: veritabanı, DPAPI yapılandırması, PFX dosyaları ve oturum anahtarları parola ile şifrelenir. Servis kısa süre durdurulur. Kurtarma: mevcut veritabanı değiştirilmeden ayrı bir veritabanı oluşturulur. Sonrasında kurulumla kontrollü geçiş yapılır. Başka Windows kurulumunda DPAPI sırlarını yeniden girmeniz gerekir."/><Button Name="Backup" Content="1 · Şifreli yedek oluştur" Padding="12" Margin="0,0,0,12"/><Button Name="Restore" Content="2 · Yedeği ayrı veritabanına geri yükle" Padding="12"/><TextBlock Margin="0,18,0,0" TextWrapping="Wrap" Text="Yedek parolasını ayrı bir parola kasasında, yedeği sunucu dışında korumalı bir konumda saklayın. Bu araç PostgreSQL sunucusunu kurmaz."/></StackPanel></Window>
'@
$window=[Windows.Markup.XamlReader]::Load((New-Object Xml.XmlNodeReader $x))
$script:mode=''
$window.FindName('Backup').Add_Click({$script:mode='backup';$window.DialogResult=$true})
$window.FindName('Restore').Add_Click({$script:mode='restore';$window.DialogResult=$true})
if($window.ShowDialog()-ne$true){exit 0}
$work=$null;$lock=$null;$restart=$false;$success=$false
try {
 $lock=[IO.File]::Open((Join-Path $data 'recovery.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
 $clear=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String([IO.File]::ReadAllText((Join-Path $data 'config.dpapi'))),[Text.Encoding]::UTF8.GetBytes('SkyartGuard-v1'),[Security.Cryptography.DataProtectionScope]::LocalMachine)
 $config=[Text.Encoding]::UTF8.GetString($clear)|ConvertFrom-Json
 [Array]::Clear($clear,0,$clear.Length)
 $recovery=Join-Path $data 'recovery';Private-Folder $recovery
 $work=Join-Path $recovery ([Guid]::NewGuid().ToString('N'));Private-Folder $work
 $password=Secret ($script:mode-eq 'backup')
 $argsList=@(('--'+$script:mode),'--work',$work)
 if($script:mode-eq 'backup'){
  $dialog=New-Object Windows.Forms.SaveFileDialog;$dialog.Filter='Skyart Guard şifreli yedek|*.sgbackup';$dialog.FileName='SkyartGuard-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.sgbackup';$dialog.OverwritePrompt=$true
  if($dialog.ShowDialog()-ne 'OK'){throw 'İşlem iptal edildi.'}
  if(Test-Path -LiteralPath $dialog.FileName){throw 'Var olan yedek değiştirilmez; yeni bir dosya adı seçin.'}
  $argsList+=@('--file',$dialog.FileName)
  $service=Get-Service SkyartGuard -ErrorAction SilentlyContinue
  if($service-and$service.Status-eq 'Running'){$restart=$true;Stop-Service SkyartGuard -Force;$service.WaitForStatus('Stopped',[TimeSpan]::FromSeconds(60))}
 }else{
  $dialog=New-Object Windows.Forms.OpenFileDialog;$dialog.Filter='Skyart Guard şifreli yedek|*.sgbackup'
  if($dialog.ShowDialog()-ne 'OK'){throw 'İşlem iptal edildi.'}
  $target=[Microsoft.VisualBasic.Interaction]::InputBox('Yeni ve boş hedef veritabanı adı. Mevcut veritabanı kullanılmaz.','Kurtarma hedefi',('skyart_restore_'+(Get-Date -Format yyyyMMdd_HHmmss)))
  if(!$target){throw 'İşlem iptal edildi.'}
  $owner=[string]$config.Installer.MigrationUser
  if(!$owner){$owner=[Microsoft.VisualBasic.Interaction]::InputBox('Mevcut migration/şema sahibi rolünün adı','Şema sahibi','skyart_migrator')}
  $credential=Get-Credential -Message 'Hedef veritabanını oluşturabilen ve şema sahibi rolüne geçebilen PostgreSQL DBA hesabı' -UserName 'postgres'
  if(!$credential){throw 'İşlem iptal edildi.'}
  $cs=New-Object System.Data.Common.DbConnectionStringBuilder;$cs.set_ConnectionString($config.Guard.Database)
  $cs.set_Item('Username',$credential.UserName);$cs.set_Item('Password',$credential.GetNetworkCredential().Password);$cs.set_Item('Database','postgres')
  $env:SKYART_RECOVERY_DATABASE=$cs.get_ConnectionString()
  $argsList+=@('--file',$dialog.FileName,'--target',$target,'--owner',$owner)
 }
 $env:SKYART_BACKUP_PASSWORD=$password
 $nativeArgs=($argsList|ForEach-Object{if($_-match '["\r\n]'){throw 'Geçersiz işlem parametresi.'};'"'+$_+'"'})-join ' '
 $progress=New-Object Windows.Forms.Form;$progress.Text='Skyart Guard · İşlem sürüyor';$progress.Width=510;$progress.Height=140;$progress.ControlBox=$false;$progress.StartPosition='CenterScreen'
 $label=New-Object Windows.Forms.Label;$label.Text='Yedekleme/kurtarma sürüyor. Bu pencereyi kapatmayın.';$label.AutoSize=$true;$label.Location=New-Object Drawing.Point(18,15);$progress.Controls.Add($label)
 $bar=New-Object Windows.Forms.ProgressBar;$bar.Style='Marquee';$bar.Width=450;$bar.Location=New-Object Drawing.Point(18,48);$progress.Controls.Add($bar)
 $progress.Show();[Windows.Forms.Application]::DoEvents()
 try {
  $process=Start-Process -FilePath $exe -ArgumentList $nativeArgs -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $work 'operation.log') -RedirectStandardError (Join-Path $work 'error.log')
  while(!$process.WaitForExit(150)){[Windows.Forms.Application]::DoEvents()}
  $process.WaitForExit();$result=$process.ExitCode;$process.Dispose()
 } finally {$progress.Close();$progress.Dispose()}
 if($result-ne 0){throw "İşlem tamamlanmadı. Ayrıntı: $work\operation.log ve error.log. Başarısız yeni hedef varsa DBA inceleyip kaldırabilir; mevcut veritabanı korunur."}
 $success=$true
 if($script:mode-eq 'backup'){
  & icacls.exe $dialog.FileName /inheritance:r /grant:r '*S-1-5-18:F' '*S-1-5-32-544:F'|Out-Null
  if($LASTEXITCODE-ne 0){throw 'Yedek oluşturuldu ancak dosya ACL koruması doğrulanamadı; dosyayı korumalı konuma taşıyın.'}
  [Windows.MessageBox]::Show("Şifreli yedek doğrulandı: $($dialog.FileName). Parolayı ayrı saklayın. Düzenli kurtarma provası yapın.")|Out-Null
 }else{
  [Windows.MessageBox]::Show("Ayrı hedef hazır: $target. Canlı sistem değiştirilmedi. Müdahaleler durduruldu; kurallar gözlemde, eski bekleyen mailler iptal edildi. Yerel dosyalar: $work\local. Yeni EXE kurulumunda hedef DB'yi seçip runtime yetkilerini verin. Başka Windows kurulumunda sırları yeniden girin. Ayrıntılar: docs\RECOVERY.md.")|Out-Null
 }
}catch{[Windows.MessageBox]::Show($_.Exception.Message,'İşlem sonucu')|Out-Null}
finally {
 $password=$null;$credential=$null;$cs=$null;$env:SKYART_BACKUP_PASSWORD=$null;$env:SKYART_RECOVERY_DATABASE=$null
 if($restart){try{Start-Service SkyartGuard}catch{[Windows.MessageBox]::Show('Servis yeniden başlatılamadı. Windows Hizmetleri üzerinden kontrol edin.')|Out-Null}}
 if($lock){$lock.Dispose()}
 if($work-and$script:mode-eq 'backup'-and$success){Remove-Item -LiteralPath $work -Recurse -Force}
}
