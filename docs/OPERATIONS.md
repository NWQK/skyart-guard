# İşletim ve güncelleme

- Servis: `Get-Service SkyartGuard`, `Restart-Service SkyartGuard`.
- `/health/live`: process yanıt veriyor mu? `/health/ready`: veritabanı okunabiliyor mu ve bütün etkin akışlar yakın zamanda toplandı mı? Hassas veri döndürmez.
- Windows servis restart politikası kurulumda eklenir. Uygulama ciddi/yapılandırma hatasında çalışıyor gibi kalmaz; process durur. PostgreSQL kesintisinde collector lease kaybolursa servis restart politikasına bırakılır; checkpoint korunduğu için toparlanınca dilimler yeniden toplanır.
- Üretim application log sağlayıcısı Windows Event Log/servis altyapısıyla birlikte yapılandırılmalıdır. Varsayılan .NET konsol logları kalıcı log deposu değildir. Secrets/configuration değerlerini loglamayın.
- SMTP kanalında 587 STARTTLS veya 465 implicit TLS doğrulanır; watchdog .NET SmtpClient kullandığı için 587 STARTTLS kullanın. Gmail/Outlook'ta sağlayıcı politikasına uygun app password/OAuth/relay gerekir. SMTP AUTH'ı sırf uygulama için tenant genelinde gevşetmeyin.

## Bağımsız watchdog

DB tabanlı alarm kuyruğu DB kesildiğinde çalışamaz. `scripts/Watchdog.ps1` servisten ayrı çalışacak şekilde hazırlanmıştır. Kurulumda girilen SMTP ve yedek operasyon alıcılarını kullanır. Setup bu görevi otomatik açmaz; DNS/TLS ve gerçek gönderimi doğruladıktan sonra yönetici kurmalıdır:

```powershell
$script='C:\Program Files\SkyartGuard\Watchdog.ps1'
# Paketteki scripts\Watchdog.ps1 dosyasını bu yola kopyalayın; yalnızca yöneticiler yazabilsin.
$action=New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -File `"$script`""
$trigger=New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(5) -RepetitionInterval (New-TimeSpan -Minutes 5)
Register-ScheduledTask -TaskName SkyartGuardWatchdog -Action $action -Trigger $trigger -User SYSTEM -RunLevel Highest
```

Adres HTTPS sertifikasıyla doğrulanır; sertifika doğrulaması atlanmaz. Bir arızada en fazla saatte bir yedek mesaj gönderir. Tüm fiziksel sunucu veya internet kesilirse aynı makinedeki watchdog da çalışamaz; bağımsız dış sistem health kontrolü ekleyin.

## Güncelleme / geri dönüş

1. Değişiklikleri ve güvenlik duyurularını inceleyin; geliştirmede derleme/test/tarama yapın.
2. PostgreSQL ve korumalı yapılandırmayı yedekleyin. DPAPI dosyası başka makinede açılamaz; sertifika ve sırları ayrıca kurumsal kasada tutun.
3. Servisi durdurun. Önceki uygulama dizinini sürüm numarasıyla koruyun.
4. Yeni paketi açıp Setup'ı çalıştırın; sihirbaz önceki yapılandırmayı ekrana otomatik doldurmaz. Sırları kurumsal kasadan girin.
5. Hazır olma, log toplama, panel girişi ve bildirim teslimini doğrulayın. SQL şema değişikliği varsa yalnızca uygulama dosyasını geri almak yeterli olmayabilir.

Runtime self-contained yayımlanır; .NET güvenlik güncellemeleri için paketi yeniden derleyip dağıtın. Windows/PostgreSQL güncellemeleri ayrı bakım gerektirir. Zamanı NTP ile senkronize tutun.
