#requires -RunAsAdministrator
[CmdletBinding()]param([string]$Psql='C:\Program Files\PostgreSQL\18\bin\psql.exe',[string]$HostName='127.0.0.1',[int]$Port=5432)
$ErrorActionPreference='Stop'
function Plain([Security.SecureString]$s){$p=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($s);try{[Runtime.InteropServices.Marshal]::PtrToStringBSTR($p)}finally{[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($p)}}
$admin=Read-Host 'PostgreSQL yönetici hesabı (ör. postgres)'
$adminSecret=Read-Host 'PostgreSQL yönetici parolası' -AsSecureString
$m=Plain (Read-Host 'YENİ skyart_guard_migrator parolası (en az 16 karakter)' -AsSecureString)
$a=Plain (Read-Host 'YENİ skyart_guard_app parolası (farklı, en az 16 karakter)' -AsSecureString)
if($m.Length-lt 16-or$a.Length-lt 16-or$m-eq$a){throw 'Parolalar en az 16 karakter ve farklı olmalı.'}
$old=$env:PGPASSWORD
try{
 $env:PGPASSWORD=Plain $adminSecret
 $existing=& $Psql -h $HostName -p $Port -U $admin -d postgres -tAc "SELECT count(*) FROM pg_database WHERE datname='skyart_guard'"
 if($LASTEXITCODE-ne 0){throw 'Yönetici bağlantısı başarısız.'}
 if($existing.Trim()-ne '0'){throw 'skyart_guard zaten var. Veri koruması için kurulum durduruldu; Setup.cmd üzerinden mevcut veritabanını kullanın.'}
 $mp=$m.Replace("'","''");$ap=$a.Replace("'","''")
 @"
CREATE ROLE skyart_guard_migrator LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD '$mp';
CREATE ROLE skyart_guard_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD '$ap';
CREATE DATABASE skyart_guard OWNER skyart_guard_migrator;
REVOKE ALL ON DATABASE skyart_guard FROM PUBLIC;
GRANT CONNECT ON DATABASE skyart_guard TO skyart_guard_app;
"@ | & $Psql -h $HostName -p $Port -U $admin -d postgres -v ON_ERROR_STOP=1
 if($LASTEXITCODE-ne 0){throw 'Veritabanı oluşturulamadı. Tekrar çalıştırmadan mevcut rolleri kontrol edin.'}
 & $Psql -h $HostName -p $Port -U $admin -d skyart_guard -v ON_ERROR_STOP=1 -c 'REVOKE CREATE ON SCHEMA public FROM PUBLIC;'
 if($LASTEXITCODE-ne 0){throw 'Şema erişim ayarı başarısız.'}
 Write-Host 'Veritabanı ve roller hazır. Şimdi scripts\Setup.cmd çalıştırın.'
}finally{$env:PGPASSWORD=$old;$a=$null;$m=$null;$mp=$null;$ap=$null}
