# İşletim ve güncelleme

- Servis: `Get-Service SkyartGuard`, `Restart-Service SkyartGuard`.
- `/health/live`: process yanıt veriyor mu? `/health/ready`: veritabanı okunabiliyor mu ve bütün etkin akışlar yakın zamanda toplandı mı? Hassas veri döndürmez.
- Windows servis restart politikası kurulumda eklenir. Uygulama ciddi/yapılandırma hatasında çalışıyor gibi kalmaz; process durur. PostgreSQL kesintisinde collector lease kaybolursa servis restart politikasına bırakılır; checkpoint korunduğu için toparlanınca dilimler yeniden toplanır.
- Üretim application log sağlayıcısı Windows Event Log/servis altyapısıyla birlikte yapılandırılmalıdır. Varsayılan .NET konsol logları kalıcı log deposu değildir. Secrets/configuration değerlerini loglamayın.
- SMTP kanalında 587 STARTTLS veya 465 implicit TLS doğrulanır; watchdog .NET SmtpClient kullandığı için 587 STARTTLS kullanın. Gmail/Outlook'ta sağlayıcı politikasına uygun app password/OAuth/relay gerekir. SMTP AUTH'ı sırf uygulama için tenant genelinde gevşetmeyin.

## Bağımsız watchdog

RC.8 setup'ta sağlık gözcüsü `1` seçilir ve bağımsız SMTP 587 ile IT alıcıları girilirse SYSTEM scheduled task otomatik kurulur. `0` açıkça kapatır. Ana servis/DB veya config'in açılmasına bağımlı olmayan ayrı script ve DPAPI profili ProgramData altında korunur. Windows/panel login'i gerekmez.

Dakikada bir kontrol, 3 dakika boot grace, iki başarısız örnek sonrası alarm; aynı neden için 60 dakika hatırlatma ve sağlıklı örnekte toparlanma bildirimi. Snapshot dosyası mail/analiz durumunu da kapsar; /health/ready tek başına bütün bunları kanıtlamaz. [Gözcü rehberi ve gerçek test komutu](WATCHDOG.md).

Gözcü kendi SMTP/state hatalarını Application olay kaynağı SkyartGuardWatchdog (9101/9102) ve Task Scheduler'a yansıtır. Kendi mail kanalı bozuksa mail garanti edilemez. Tam sunucu/güç/ağ kaybı için farklı makine/altyapıdan izleme hâlâ gereklidir. Gözcü otomatik hesap/DB müdahalesi yapmaz.

## Güncelleme / geri dönüş

1. Değişiklikleri ve güvenlik duyurularını inceleyin; geliştirmede derleme/test/tarama yapın.
2. PostgreSQL ve korumalı yapılandırmayı yedekleyin. DPAPI dosyası başka makinede açılamaz; sertifika ve sırları ayrıca kurumsal kasada tutun.
3. Servisi durdurun. Önceki uygulama dizinini sürüm numarasıyla koruyun.
4. Yeni paketi açıp Setup'ı çalıştırın; sihirbaz aynı makinedeki korumalı ayarları doldurur. Migration parolası saklanmadığından kasadan tekrar girilir; alanları doğrulayın.
5. Hazır olma, log toplama, panel girişi ve bildirim teslimini doğrulayın. SQL şema değişikliği varsa yalnızca uygulama dosyasını geri almak yeterli olmayabilir.

Runtime self-contained yayımlanır; .NET güvenlik güncellemeleri için paketi yeniden derleyip dağıtın. Windows/PostgreSQL güncellemeleri ayrı bakım gerektirir. Zamanı NTP ile senkronize tutun.
