# Skyart Guard

Yerel sunucuda çalışan Microsoft 365 erken uyarı ve inceleme sistemi. .NET 10, React/TypeScript ve PostgreSQL. Windows Server 2022'ye doğrudan servis kurulumu hedeflenir. Active Directory kurulumu gerekmez; mümkünse domain controller üzerinde çalıştırmayın.

## İçerik

- Etkileşimli ve etkileşimsiz kullanıcı girişlerini Graph üzerinden toplama; sayfalama, örtüşmeli zaman dilimleri ve kalıcı kontrol noktası.
- Tenant + kaynak kimliği ile tekrar ayıklama; Npgsql batch işlemleri; kayıtlar ve kontrol noktası tek transaction içinde.
- Hesap bazında başarısız deneme, IP üzerinden farklı hesaplara deneme, şirket geneli yoğunluk, başarısızlık sonrası başarı, cihaz sayısı, alışılmadık cihaz, belirli dizin değişiklikleri ve isteğe bağlı gelen kutusu yönlendirme kuralı kontrolleri.
- Panelden eşik, süre, önem seviyesi, istisnalar, hesap bazlı özel kural kopyaları, müdahale modu, alıcı kapsamları ve saklama süresi yönetimi.
- Olay birleştirme, kullanıcı zaman çizelgesi, inceleme durumu/notları, denetim ve müdahale geçmişi.
- Graph mail ve bağımsız SMTP kanalı; kalıcı outbox, sınırlı yeniden deneme, kapsam denetimi.
- Entra OIDC giriş; güvenli HttpOnly cookie; CSRF, rol denetimi, CSP, istek sınırları. React'a Graph token'ı veya veritabanı parolası verilmez.
- Gözlem / yetkili onayı / koşullu otomatik müdahale; acil durdurma, korunan hesaplar, saatlik sınır, belirsiz işlemi otomatik tekrarlamama.
- Windows kurulum ekranı, DPAPI yapılandırması, sanal servis hesabı, HTTPS ve yerel ağ firewall kuralı.

## İlk kurulum — Windows

1. Windows x64 paketini indirin ve yerel diske açın. SHA256 dosyasıyla karşılaştırın.
2. PostgreSQL 18'i resmi dağıtımdan kurun. Aynı sunucuda yalnızca localhost dinlesin, host kimlik doğrulaması SCRAM olsun. Mevcut şirket veritabanını yeniden başlatmayın/silmeyin.
3. Yönetici PowerShell'de `scripts/Initialize-Database.ps1` çalıştırın. Bu yalnızca **yeni** `skyart_guard` veritabanı için ayrı migration ve uygulama rolleri oluşturur. Güçlü, farklı parolaları parola yöneticisinde tutun. Var olan veritabanını kullanacaksanız `docs/DATABASE.md` belgesini izleyin.
4. Sertifikadaki DNS adı için şirket içi DNS kaydı hazırlayın. Özel anahtarlı, istemcilerin güvendiği bir HTTPS PFX sertifikası sağlayın. Üretimde sertifika doğrulamasını kapatmayın.
5. `scripts/Setup.cmd` çalıştırın; UAC ile yönetici olarak açın. PostgreSQL, panel sertifikası, Entra uygulamaları ve isteğe bağlı SMTP bilgilerini girin. Migration parolası saklanmaz. Uygulama bilgileri `%ProgramData%\SkyartGuard\config.dpapi` içinde makineye bağlı DPAPI ile korunur; ACL yalnızca SYSTEM/yöneticiler ve servis hesabına izin verir.
6. Entra uygulamalarını ve rolleri en son `docs/ENTRA.md` belgesine göre tamamlayın. Gerekli Entra alanları yoksa sihirbaz servis dosyalarını hazırlar ancak servisi başlatmaz. Alanlar tamamlandığında sihirbazı tekrar çalıştırın.
7. `https://PANEL-DNS-ADI:7443` üzerinden giriş yapın. Bildirim alıcıları varsayılan olarak **boştur**. Önce IT alıcı kuralını oluşturun ve gerçek bir test olayıyla teslimi doğrulayın.
8. İlk günlerde bütün kurallar gözlem modunda kalsın. Acil durdurma varsayılan olarak açıktır.

Sunucu internete Graph/Entra için HTTPS çıkışı yapar. Panel dış internete yayınlanmamalıdır. Kurulum firewall kuralı yalnızca Domain/Private profillerinde LocalSubnet'e izin verir; VPN alt ağları gerekiyorsa yöneticiniz dar kapsamlı ayrı kural eklemelidir. Windows servis adı: `SkyartGuard`.

## Geliştirme

.NET SDK `global.json` sürümü, Node 22.12+ (Node 24 önerilir), PostgreSQL 18 gerekir.

```bash
npm ci --prefix web
npm run build --prefix web
dotnet restore SkyartGuard.slnx --locked-mode
dotnet build SkyartGuard.slnx
```

Yerel demo için `docs/DEVELOPMENT.md` belgesini izleyin. Demo yalnızca Development ortamında ve loopback oturum açılışıyla çalışır; dışarı mail göndermez ve hesaplara müdahale edemez. Üretimde demo oturumu yoktur.

```powershell
# Windows dağıtımını yeniden üretir; self-contained .NET runtime dahildir.
.\scripts\Build-Release.ps1 -Version 1.0.0-rc.3
```

## Yapı

```
src/SkyartGuard.Core             Modeller, kurallar, güvenlik ve bildirim politikası
src/SkyartGuard.Infrastructure   PostgreSQL, Graph, SMTP ve dış bağlantılar
src/SkyartGuard.Service          API, Entra oturumu, Worker, DI ve Windows servisi
web                             React paneli ve tarayıcı kontrolleri
database                        Şema migration'ı
scripts                         Windows kurulum, güncelleme, kaldırma ve watchdog
 tests/SkyartGuard.Tests         Kural ve gerçek PostgreSQL testleri
```

## Önemli sınırlar

- Bu teslim bir **release candidate**'dır. Graph/Entra, gerçek mail teslimi ve Windows servis kurulumu şirket ortamında henüz doğrulanmamıştır. Çalışan demo, gerçek Microsoft entegrasyonunun doğrulandığı anlamına gelmez.
- Giriş loglarının Microsoft tarafındaki gecikmesi nedeniyle anlık engelleme garantisi vermez. Giriş anındaki koruma için Entra politikaları ayrıca kullanılmalıdır. Yalnızca başarısız denemeler otomatik hesap kapatmaya yetmez.
- Otomatik müdahale yalnızca `SuccessAfterFailures` tespitinde Graph'ın `high` risk sinyaliyle yüksek güven işaretlendiğinde mümkündür; P2 risk verisi gerektirebilir. Diğer tespitler bildirim veya yönetici onayıyla müdahale sağlar.
- Tanınmayan cihaz kimliğine sahip loglardan kesin cihaz sayısı çıkarmayız. Cihaz sayısı aktif oturum sayısı değildir. Yeni cihaz kontrolü önceki başarılı giriş geçmişine dayanır; IT onayı veya cihazı güvenilir ilan etme akışı yoktur.
- Dizin denetimi bilinen İngilizce aktivite adı ailelerini filtreler; tenant üzerinde örnek olaylarla doğrulayın. Gelen kutusu kuralı kontrolü yalnızca yapılandırılan mailbox'ları tarar. Exchange transport kuralları ve mailbox-level SMTP forwarding bu connector kapsamında değildir.
- Tek collector instance desteklenir. PostgreSQL advisory lock ikinci instance'ı durdurur. Çok sunuculu yüksek erişilebilirlik bu sürümün kapsamında değildir.
- Mail teslimi at-least-once davranır: sağlayıcı mesajı kabul ettikten hemen sonra process kesilirse nadiren tekrar teslim olabilir; exactly-once mail garantisi yoktur.
- Bildirimler anlık önem filtresi ve cooldown ile yönlendirilir. Günlük e-posta digest'i bu sürümde yoktur. Scoped alıcı, çok hesaplı olayda yalnızca bütün hesapları kapsamındaysa mail alır; veri sızıntısını önlemek için kısmi olay özeti oluşturulmaz.
- Saklama temizliği saatlik, sınırlı gruplar hâlindedir; yoğun birikimde tam silinme gecikebilir. Yedeklerin saklama politikası ayrıdır. Silinmiş Entra kayıtları uygulama tarafından geri getirilemez.
- PostgreSQL erişilemezse DB tabanlı outbox da kullanılamaz. Bağımsız Windows watchdog bu durum için ayrıca kurulmalıdır (`docs/OPERATIONS.md`).
- DPAPI sunucu yöneticisine karşı koruma sağlamaz; yönetici ve servis güvenliği şarttır. Kurulum betikleri/code-signing sertifikasıyla imzalanmamıştır.

Marka logosu şirketin talebiyle [resmi Skyart sitesinden](https://www.skyart.com/) alınmıştır. Kaynak: `https://www.skyart.com/cdn/Delivery/Public/Theme/default/dist/assets/images/logo.svg`.

## Operasyon özellikleri

Bağlantı test merkezi, olay sorumlusu/son tarih ve gecikme bildirimi, kapsamlı günlük/haftalık yönetici özetleri, elle tanımlanan aylık lisans yenileme gününe 7 ve 5 gün kala satın alma hatırlatmaları eklendi. Detaylar ve yükseltme: [operasyon özellikleri](docs/OPERATIONS-FEATURES.md).

RC.3: teslimat geçmişi ve filtreler, lisans takvimi/genel kapatma anahtarı, ayar taslak koruması, SQL ile daraltılan analiz ve doğrulanmış paket güncelleme altyapısı. [Güncelleme rehberi](docs/UPDATES.md). Kod imzalama sertifikası henüz tanımlanmadığı için dağıtılan RC.3 geliştirme paketi imzasızdır.
