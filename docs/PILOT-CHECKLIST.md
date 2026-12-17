# İlk şirket pilotu — RC.4

Bu liste kullanıcı sunucusundaki kabul adımlarıdır; geliştirme ortamındaki otomatik testlerden ayrıdır.

## Kurulum öncesi

- [ ] Başarılı RC.4 GitHub Release ZIP'i açıldı; SHA256 karşılaştırıldı. Paket imzasız geliştirme sürümü olduğundan kaynağı doğrulandı.
- [ ] Windows ve .NET Framework güvenlik yamaları uygulandı; yeniden başlatma gereği kontrol edildi. Uygulamanın .NET 11 runtime'ı host işletim sisteminin yamalarını kapsamaz.
- [ ] PostgreSQL verileri ve ayarlar yedeklendi; mevcut DB silinmeyecek. `Initialize-Database.ps1` yalnız yeni veritabanı içindir.
- [ ] DNS/HTTPS adı/port ve Entra Web redirect URI tam eşleşiyor. Sertifika özel anahtarlı, geçerli ve istemcilerce güvenilir.
- [ ] Web / Collector / isteğe bağlı Response kimlikleri karıştırılmadı. Token/sır/PFX özel anahtarı sohbete veya repoya konmadı.
- [ ] Gönderici mailbox için dar mail kapsamı doğrulandı. Exchange RBAC ile Entra geniş Mail.Send grant'larının toplamsal olduğu dikkate alındı.

- [ ] Sunucu saati / NTP doğru (`w32tm /query /status`); Entra token, sertifika ve checkpoint zamanları buna bağlı.

## Kurulum ve ilk açılış

- [ ] Yeni paketin Setup.cmd dosyasıyla şema 4 uygulandı. Runtime DB hesabı superuser değil.
- [ ] Servis `Running`. `/health/live` ve ilk toplama sonrasında `/health/ready` gerçek HTTPS üzerinden başarılı.
- [ ] Yalnız LAN/VPN erişimi var; public internet port yönlendirmesi yok. PostgreSQL dış internete açılmadı.
- [ ] IT hesabı Skyart.Admin rolüyle giriyor. Yetkisiz test hesabı ayar/müdahale API'sine erişemiyor.
- [ ] **Acil durdurma açık**, kurallar **Observe**. Korunan/acil erişim hesapları listelendi.

## Log / bildirim

- [ ] Bağlantı test merkezi: PostgreSQL, sign-ins, etkinse directory audit başarılı. Token testi gerçek müdahale izni doğrulaması sanılmadı.
- [ ] Sıradan test hesabıyla kontrollü başarısız giriş yapıldı; log gecikmesi beklenerek doğru kullanıcı/kod/zaman görüldü.
- [ ] IT alıcı kuralı oluşturuldu ve kaydedildi. Gerçek Graph test maili geldi; yapılandırılmışsa SMTP test maili ayrıca geldi.
- [ ] Normal olayın outbox / teslimat geçmişi incelendi. Sağlayıcı kabulü ile gelen kutusuna teslim ayrıldı.
- [ ] Günlük/haftalık özet ve isteniyorsa lisans genel anahtarı/alıcıları/takvimi kaydedildi.
- [ ] Kütüphane güncelliği aralığı (varsayılan 24 saat) kontrol edildi. NuGet/npm/OSV TCP 443 çıkışı izinliyse manuel tarama tamamlandı. Kaynak hatası “güvenli” sayılmadı.

## Kontrollü işletim

- [ ] Yeniden başlatmadan sonra servis otomatik başladı ve log toplama devam etti.
- [ ] RC.8 setup sağlık gözcüsü 1/0 tercihi doğrulandı; açıkken otomatik SYSTEM görevi, ayrı SMTP 587 profili, gerçek test maili ve servis durdur/toparlanma denemesi doğrulandı (WATCHDOG.md).
- [ ] Geri yükleme / güncelleme geri dönüş planı kayıtlı. Şema değişikliğinde yalnız EXE geri almak yeterli değil.
- [ ] İlk günlerde yanlış alarm ve log kapsamı izlendi. Gerçek kullanıcıları kilitleyecek saldırı testi yapılmadı.

Otomatik müdahale bu pilotun ilk adımı değildir. Ayrı test hesabında manuel/onaylı işlemler ve Entra etkisi doğrulanmadan otomatik modu açmayın. Sunucu tamamen kapanırsa aynı makinedeki uygulama/watchdog alarm üretemez; bağımsız izleme ayrıca gereklidir.
