# Doğrulama kaydı — 15 Aralık 2026

Bu sürüm Linux geliştirme ortamında .NET SDK 11.0.101, Node 24 ve izole PostgreSQL 18.7 ile kontrol edildi.

- Release derlemesi: başarılı, 0 uyarı / 0 hata.
- .NET testleri: 38 başarılı. Eşik/zaman/hesap ayrımı, cihaz kimliği eksikliği, scoped bildirim, korunan hesap, acil durdurma, rollback/checkpoint atomikliği, optimistic settings concurrency ve sınırlı DB rolü kontrolleri.
- 50.000 giriş kaydı batch ile saklandı; aynı 50.000 kayıt tekrar gönderildiğinde 0 yeni kayıt yazıldı. Bu bir kapasite/SLA garantisi veya eşzamanlı yük testi değildir.
- Playwright: 5 senaryo başarılı. Anonim API erişimi, CSRF, yerel demo girişi, kural/bildirim ekranları, ayar kaydı, audit ve mobil taşma kontrolü.
- Yeni operasyon testleri: kısa ay/şubat, yıl geçişi ve Türkiye gece yarısı; günlük/haftalık dönem; scoped özet; kalıcı tekilleştirme; eski hatırlatma iptali; yenilendi beyanı; atama bilgisinin korunması ve gecikme tekilleştirmesi.
- React TypeScript/Vite production build: başarılı.
- NuGet transitif ve npm paket taraması: tarama anında bilinen açık bulunmadı.
- Windows x64 self-contained publish: başarılı.
- PowerShell betikleri PowerShell parser kontrolünden geçti.

## Henüz ortam üzerinde doğrulanmayanlar

Windows Server servis kurulumu/UAC/WPF/DPAPI/ACL/firewall; gerçek tenant'ın OIDC rolleri ve Graph izinleri; SMTP/Graph mail teslimi; gerçek cihaz verileri; P2 risk sinyalleri ve Entra müdahalesi. Windows üzerinde kurulmadan ve ayrı test hesaplarında entegrasyon kontrolleri tamamlanmadan genel şirket kullanımı açılmamalı.

![Demo paneli](images/dashboard-demo.png)

RC.4: lisans genel anahtarıyla kuyruk durdurma/devam ve teslimat filtreleri; 10.000 geçmiş kaydın tek cihaz gözlemine indirilmesi ve tespit eşdeğerliği test edildi. Paket testleri: değişmiş/ekstra dosya, imzasız güncelleme reddi, SemVer RC sırası ve güvensiz Windows yolları. Gerçek sertifika ile imzalı güncelleme/otomatik geri dönüş Windows ortamında henüz doğrulanmadı.


RC.4 yeni doğrulamaları: xUnit v3/MTP altında 38 test; paket güncellik kontrolünde başarısız/aşırı büyük/eksik yanıtın güvenli sayılmaması; 120 bileşen için gerçek NuGet/npm/OSV sorgusunda 0 kaynak hatası ve 0 güvenlik eşleşmesi. Bu zaman damgasındaki sonuçtur, sonraki duyurular için garanti değildir. İlk canlı kontrol .NET 11.0.1 ortamında yapıldı; Windows runtime'ı ayrıca yayımlanan pakette doğrulanır. Kaynakların ulaşılabilirliği şirket ağında farklı olabilir.

## RC.6 — 17 Aralık 2026

- 44 backend testi başarılı: PostgreSQL 18 izole DB, atomik kayıt/checkpoint, sınırlı DB rolü, üretimde ayrıcalıklı runtime hesabı reddi, HTTP rol/IDOR/CSRF/GET sınırları, SQL saldırı girdisi, sahte forwarding IP başlığı, OIDC ticket rol kontrolü, login audit/mail transaction'ı ve salt müdahale ön izlemesi dahil.
- Şifreli yedek için yanlış parola, tahrifat, mevcut dosyayı koruma; gerçek binary COPY yedek/ayrı DB restore, kayıt sayısı, güvenli başlangıç ve mevcut DB'nin reddi doğrulandı.
- 6 Chromium/Playwright akışı doğrulandı. Son eklenen akışta ön izleme/erişim ekranı, çoklu IT adresi ve Kestrel 128 KB sınırı (413) denendi. Test sertifikası yalnız izole HTTPS demo içindir; browser testinde self-signed sertifika doğrulaması atlanır, üretim kodunda böyle bir bypass yoktur.
- NuGet bütün projeler/transitif dahil ve npm audit: bilinen güvenlik bildirimi 0. Doğrudan güncellik kontrolünde bulunan MailKit 5.1.1, Lucide 1.94.0 ve Vite 8.4.4 uygulandı, katalog/lock dosyaları yenilendi.
- Paket bütünlük/yol/sürüm ve kurulum ayarı koruma testleri geçti; Setup/Recovery PowerShell sözdizimi kontrol edildi. WPF/UAC etkileşimi, Windows hizmet yaşam döngüsü ve gerçek Entra/Exchange/CA/sertifika zinciri şirket pilotunda doğrulanmalı.
- Güvenlik kapsamı ve sınırları: [inceleme](SECURITY-REVIEW-2026-12-17.md). Kurtarma adımları: [rehber](RECOVERY.md). Şirket ağına port/zafiyet taraması yapılmadı; bu kontrol bağımsız penetrasyon testi değildir.

## RC.7 — Arıza ve kurtarma çalışması

52 backend testi başarılı (izole PostgreSQL 18). Ek testler: PG ana sürüm uyum matrisi, mevcut staging/son dosyayı koruma, doğrulaması tamamlanmayan yedeğin son adla yayınlanmaması, iptal edilen şifrelemenin çıktı bırakmaması, DB kuyruğu hatasında delivery worker'ın fault etmemesi/mail göndermemesi. Önceki HTTP yetki/CSRF/IDOR ve gerçek DB restore testleri de geçti.

PowerShell kurulum alanı koruma, Setup/Recovery/Watchdog parse kontrolü ve watchdog çoklu hostname URL testi geçti; paket bütünlüğü/yol/sürüm testleri geçti. UI işlevi değişmedi (yalnız sürüm etiketi); frontend derleme kontrolü yapılır. Gerçek Windows UAC/ACL/SCM ve SMTP kesintisi, donanım güç/disk arızası, yeni hosta tam felaket kurtarma bu çalışmada test edilmiş değildir. Bu ayrım [68 senaryolu rehberde](ARIZA-VE-KURTARMA.md) her tatbikatın durumu ile belirtilir. [14 işletim kararı](BEKLEYEN-KARARLAR.md) etkinleştirilmeden bekler.

## RC.8 — bağımsız yerel sağlık gözcüsü

54 backend testi geçti; sağlık snapshot değerlendirme ve DB outbox metadata sorgusu testleri eklendi. PowerShell saf politika/config testleri: boot grace, iki hata, cooldown/değişen neden, toparlanma, başarısız SMTP'nin sent sayılmaması, JSON state roundtrip/bozuk state, eksik heartbeat, mail bozulduğu halde ready açık kalması, eksik SMTP/465 reddi ve explicit disable; parse kontrolleri. Saf politika testleri gerçek mail göndermez ve Windows task kaydı çalıştırmaz. Yayın akışında ayrıca Windows PowerShell 5.1 ile izole task/trigger/ACL/DPAPI kayıt testi eklenmiştir; görev hemen devre dışı bırakılıp kaldırılır, çalıştırılmaz/mail göndermez. Gerçek SYSTEM/Task Scheduler, DPAPI/ACL, Windows Event Log ve bağımsız SMTP kabulü saha pilotunda ayrıca doğrulanmalıdır. Fiziksel host/güç/ağ arızası için dış gözcü kurulmuş değildir.

## RC.9 — API envanteri ve kurulum güven sınırı

57 backend testi başarılı (0 başarısız/atlanan): kayıtlı 22 API uç noktasında anonim erişim, Viewer/Analyst rol sınırları ve bütün yazma isteklerinde eksik CSRF reddi; null ayarların HTTP 400 ile reddi ve ayar sürümü/içeriğinin değişmemesi; bozuk iç içe listeler/adlar ve null not. Önceki IDOR/SQL/restore/health testleri de geçti.

6 Chromium/Playwright akışı yeniden geçti; müdahale ön izlemesi, erişim ekranı, 128 KiB gövde sınırı ve demo dış bağlantı engeli dahil. Test HTTPS sertifikasına yalnız izole browser ortamında istisna uygulanır. Frontend production build ve paket/kurulum ayarı/gözcü PowerShell testleri geçti. NuGet tüm projeler ve transitifler dahil, npm audit geliştirme paketleri dahil: tarama sırasında bilinen bildirim 0.

Windows release workflow'undaki gerçek ACL/DPAPI/task testine sahiplik, kullanıcı-yazılabilir dosya ve üst dizin junction reddi eklendi. Bu yerel Linux kaydı Windows testinin sonucu yerine geçmez; ilgili release workflow sonucundan kontrol edilir. Gerçek şirket Entra/SMTP/ağ/pilot kurulumu bu çalışma kapsamında yapılmadı. Daybreak erişimi `denied`: otomatik Daybreak taraması başlamadı. [Ayrıntılı kapsam ve bulgular](API-GUVENLIK-INCELEMESI.md).
