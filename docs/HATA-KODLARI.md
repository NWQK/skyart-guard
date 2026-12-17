# Hata kodu ve mesajı karşılaştırma listesi

Bu liste RC.7 tabanlı uygulama mesajlarını, RC.8 gözcü sinyallerini ve dış bileşenlerin yaygın teknik kodlarını karşılaştırmak içindir. Yeni `SG-...` kodları veya yeni bir hata mekanizması eklenmemiştir. Sayılar ve birebir mesajlar, ekran/servis/sağlayıcı kaydında gördüğünüz değerlerle aranabilir. Bir satırın listede olması hatanın şirkette yaşandığı ya da bütün ortamlarda aynı ayrıntıyla gösterileceği anlamına gelmez.

## Nasıl kullanılır?

1. **Nerede gördüğünüzü belirleyin:** panel API, servis, kurulum, PostgreSQL, Entra giriş olayı, Graph veya SMTP. Örneğin panel `403` ile Graph `403` farklı yetkilerdir.
2. Bu sayfada **Ctrl+F** ile kodu veya ayırt edici mesaj parçasını arayın. Excel'de filtrelemek için [CSV listesini](HATA-KODLARI.csv) indirin (UTF-8 BOM, noktalı virgül ayırıcı).
3. **Önce nereye bakılır?** sütununa gidin; **ilk aksiyonu** uygulamadan önce bağlamın eşleştiğini doğrulayın. İlgili `Sxx` numarasını [arıza rehberinde](ARIZA-VE-KURTARMA.md) arayın; ayrıntılı kurtarma/kabul adımları oradadır.
4. Yalnız exception türü veya HTTP status görünüyorsa bu bir kök neden teşhisi değildir. Bazı API hataları ayrıntıyı gizleyip `traceId` döndürür: aynı trace, zaman ve işlemle sunucu kaydını eşleştirin. `traceId` hata kodu değil ilişkilendirme kimliğidir.
5. **Graph hata gövdesindeki ayrıntılı kodlar ve SMTP sayısal cevapları mevcut uygulamada her zaman saklanmaz/gösterilmez.** Yalnız `GraphFailure HTTP 403` veya `SmtpCommandException` varsa, altta hangi özel kod olduğunu varsaymayın. Yetkili sağlayıcı/DB kaydında varsa ikinci aşamada karşılaştırın; sonradan log iyileştirmesi gerekebilir.

**Örnek yönlendirme:** `42501` → PostgreSQL SQLSTATE → hangi rol/tablo? → S11/S40/S45. `AADSTS50011` → Entra Web callback → DNS/port/redirect → S48/S50. `Yedek parolası yanlış veya dosya değiştirilmiş.` → parola/kopya → S32/S33. `İşlem sonucu doğrulanamadı...` → aksiyon/Entra gerçek durum → S56; tekrar düğmesine basılmaz.

Bu liste korumaları kapatma talimatı değildir. `Acil durdurma açık.`, `Korunan hesap.` veya demo engeli beklenen davranış olabilir. Belirsiz **hesap müdahalesi ve mail gönderimi otomatik olarak geri alınmış sayılmaz**. Destek kaydına parola, token, cookie, PFX özel anahtarı veya çözülmüş DPAPI içeriği koymayın.

## Bileşen → bakılacak yer

| Kaynak | İlk bakılacak yer |
|---|---|
| Panel / API | Ekran mesajı, istek yolu/yöntemi, HTTP status, varsa traceId; aynı zamanlı servis kaydı |
| Toplama / analiz | Servis logu, stream adı, son toplama/checkpoint; panel sağlık ve olay kaydı |
| PostgreSQL | SQLSTATE varsa tam 5 karakter; ilgili nesne/rol ve PG sunucu logu |
| Entra Web giriş | Enterprise app assignment/roller, Authentication redirect; Entra sign-in details |
| Collector / Response | İlgili ayrı app Client ID/tenant/public cert; servis/Graph hata durumu |
| Mail | Bildirim teslimatları ve kanal; sağlayıcı kabulü/son teslim için Exchange/SMTP trace |
| Yedek / restore | Sihirbaz mesajı; `%ProgramData%\SkyartGuard\recovery\<iş>\operation.log` ve `error.log` |
| Kurulum / güncelleme | Setup mesajı ve kurulum günlüğü; servis Windows Application/System kayıtları; doğru EXE/DB sürümü |
| Watchdog | `SkyartGuardWatchdog` kuruluysa Task Scheduler kaydı; ilk DNS adı, HTTPS ve ayrı SMTP 587 |
| Kütüphane kontrolü | Paket raporundaki errors/exception türü, son kontrol ve complete durumu |


## HTTP — panel ve sağlık

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `400 / Güvenlik doğrulaması başarısız; sayfayı yenileyin.` | CSRF doğrulaması reddedildi. | Panel oturumu ve /auth/csrf; API. | Sayfayı yenileyip geçerli oturumla deneyin; CSRF kontrolünü kaldırmayın. | S53 |
| `400 / diğer doğrulama mesajları` | Girdi veya güvenlik/iş kuralı reddi; response body mesajı belirleyici. | İlgili ekran ve aşağıdaki birebir uygulama mesajı. | Önce mesajdaki koşulu düzeltin; aynı geçersiz isteği tekrarlamayın. | S55, S58 |
| `401 / panel API` | Geçerli yerel oturum yok veya süresi dolmuş. | Panel → Entra giriş akışı; tarayıcı cookie/TLS. | Yeniden giriş yapın; sürekli oluyorsa Web app ayarlarını inceleyin. | S49, S50 |
| `403 / panel API` | Uygulama rolü veya hesap kapsamı yetersiz. | Entra Web uygulama rolü/assignment; ilgili endpoint; ViewerScopes. | Doğru kullanıcı ve en az gerekli rolü doğrulayın; Graph izinleriyle karıştırmayın. | S50, S53 |
| `404 / panel API` | Kayıt/yol yok veya kapsam dışı nesne gizlenmiş. | URL, olay kimliği ve kullanıcının kapsamı. | Doğru kaydı/URL’yi kontrol edin; yalnız 404’ten kayıt kesin yok sonucunu çıkarmayın. | S53, S58 |
| `405 / HTTP Method Not Allowed` | Yöntem endpoint ile uyuşmuyor; altyapı/route kaynaklı olabilir. | İstek yöntemi ve route; bilinmeyen GET bizde 404 de dönebilir. | POST/PUT işini GET ile zorlamayın; doğru istemci sürümünü kullanın. | S53 |
| `409 / Ayarlar başka bir oturumda değişti. Yenileyin.` | Ayar sürüm çakışması. | Panel ayar taslağı ve denetim geçmişi. | Uzak sürümü yükleyip taslağı karşılaştırın; kör overwrite yapmayın. | S58 |
| `413 / Payload Too Large` | İstek gövdesi boyut sınırını aşmış. | Kestrel; API isteği (mevcut limit 128 KB). | Gereksiz büyük içeriği azaltın; sınırı kontrolsüz büyütmeyin. | S53, S58 |
| `429 / panel API` | API/login/health hız limiti veya aynı anda ön izleme çalışması. | İstek yolu, kullanıcı/IP, ön izleme işi. | Bekleyin; otomatik sorgu/yenileme döngüsünü azaltın. Graph 429’dan ayırın. | S25, S53 |
| `503 / İşlem tamamlanamadı.` | API içinde tamamlanamayan işlem; tek başına DB hatası demek değil. | Yanıttaki traceId varsa aynı trace ile servis kaydı; sonra hata türü. | Kök exception ve bileşeni bulun; HTTP 503’e bakarak DB restore yapmayın. | S03, S06, S63 |
| `503 /health/ready` | DB veya son toplama sağlığı doğrulanamadı/eskidi. | Panel sağlık/akış zamanları; servis, PostgreSQL, Graph. | Önce P-B teşhisi; yalnız prosesin açık olması yeterli değil. | S03, S06, S13 |
| `502 / 504 / bağlantı gateway hatası` | Varsa proxy/VPN/gateway uygulamadan cevap alamıyor. | Proxy/gateway kaydı, DNS/TCP ve gerçek Kestrel adresi. | Doğrudan yetkili LAN yoluyla karşılaştırın; uygulamanın kendisi bu kodu üretmek zorunda değil. | S01, S19, S48 |

## PostgreSQL — SQLSTATE

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `08001 / sqlclient_unable_to_establish_sqlconnection` | Bağlantı kurulamadı. | Host/port, PG servisi, DNS/firewall; S06. | Bağlantı yolunu düzeltip yeniden deneyin. | S06, S19 |
| `08006 / connection_failure` | Bağlantı kayboldu. | PG/OS/ağ günlüğü; lease ve transaction durumu. | PG iyileşince servis/akış kontrolü; sonucu belirsiz işlemi kör tekrarlamayın. | S06, S23, S56 |
| `28P01 / invalid_password` | DB parolası doğrulanmadı. | Kurulumdaki runtime/migration hesabı ve doğru hedef. | Kasadaki doğru parolayı setup’a girin; superuser’a geçmeyin. | S11 |
| `28000 / invalid_authorization_specification` | Kimlik doğrulama tanımı/erişim kuralı sorunu. | PG pg_hba.conf, kullanıcı ve auth ayarı. | DBA ile dar yetkili erişim kuralını düzeltin; trust açmayın. | S11 |
| `3D000 / invalid_catalog_name` | DB adı bulunamadı. | Bağlanılan sunucu ve Database alanı. | Doğru mevcut DB’yi seçin; veri beklenen yere boş DB oluşturmayın. | S11, S37 |
| `3F000 / invalid_schema_name` | Şema bulunamadı. | Doğru DB, public şeması ve migration. | Doğru migration/uyumlu hedefi inceleyin. | S45 |
| `42501 / insufficient_privilege` | Tablo/şema/işlem yetkisi yok. | Hangi rol ve hangi nesne? __EFMigrationsHistory eski öğrenme projesine aittir; mevcut ürün schema_versions kullanır. | Migration sahibi ile runtime’ı ayırın; yalnız gerekli grant’i düzeltin. | S11, S40, S45 |
| `42P01 / undefined_table` | Tablo yok. | DB adı, schema_versions ve migration kayıtları. | Doğru paketin migration’ını yetkili rol ile uygulayın; rastgele tablo oluşturmayın. | S45 |
| `42703 / undefined_column` | Sütun yok. | Uygulama sürümü–DB şeması uyumu. | Uyumlu sürüm/migration doğrulayın; elle kolon eklemeyin. | S45 |
| `42P04 / duplicate_database` | Restore hedefi zaten var. | Yeni hedef adı ve DBA DB envanteri. | Başka yeni hedef kullanın; mevcut DB’yi silmeyin. | S37 |
| `23505 / unique_violation` | Tekil anahtar çakışması. | Nesne/constraint, kaynak ID ve aksiyon tekrar kaydı. | Normal sign-in tekrarları ON CONFLICT ile elenir; bu hata geldiyse ilgili nesneyi inceleyin, unique korumasını kaldırmayın. | S05, S23, S56 |
| `23502 / not_null_violation` | Zorunlu alan eksik. | İlgili tablo/kolon ve kaynak veri. | Veri/mapping/migration uyumunu düzeltin; zorunluluğu kör kaldırmayın. | S17, S45 |
| `23503 / foreign_key_violation` | Referans bütünlüğü sağlanmıyor. | Hatanın tablo/constraint bilgisi. | İlgili başka/özel tablo veya sürümü DBA incelesin; mevcut temel şemada FK yoktur, normal beklenen hata değildir. | S45 |
| `40001 / serialization_failure` | Transaction çakışması nedeniyle iptal. | Eşzamanlı işler ve transaction sonucu. | Yalnız rollback olduğu bilinen DB işini kontrollü tekrar edin; Graph/mail yan etkisini ayrıca doğrulayın. | S09, S23 |
| `40P01 / deadlock_detected` | Karşılıklı DB kilidi; transaction iptal. | PG lock/transaction kayıtları. | DBA bloklama sırasını incelesin; topluca bağlantı öldürmeyin. | S09 |
| `55P03 / lock_not_available` | Gerekli DB kilidi alınamadı. | Bakım/uzun transaction ve lock timeout. | Kilidin sahibini bulun; kontrollü bekleyin. | S09 |
| `57014 / query_canceled` | Sorgu iptal edildi; timeout veya yönetici/kapanma olabilir. | İptal nedeni ve uygulama stoppingToken zamanı. | Normal kapanışsa arıza saymayın; timeout ise yük/kilit inceleyin. | S09, S27 |
| `53300 / too_many_connections` | PG bağlantı sınırı dolu. | pg_stat_activity, pool ve ikinci kurulum. | DBA kaynağı incelesin; limiti sınırsız artırmayın. | S05, S09 |
| `53100 / disk_full` | PG disk alanı dolu. | PG data/WAL diski ve OS. | DBA ile alanı genişletin; data/WAL dosyası silmeyin. | S07 |
| `53200 / out_of_memory` | PG bellek ayıramıyor. | PG/OS bellek ve sorgu yükü. | Ağır işleri azaltıp kapasiteyi düzeltin. | S04 |
| `57P01 / admin_shutdown` | DB yönetici tarafından kapatılıyor. | PG bakım/servis geçmişi. | Planlıysa bekleyin; PG açılınca app sağlığını doğrulayın. | S06 |
| `57P03 / cannot_connect_now` | PG henüz bağlantı kabul etmiyor (başlangıç/recovery vb.). | PG başlangıç/kurtarma günlüğü. | Recovery bitmesini bekleyin; tekrarlı zorla kapatmayın. | S06, S10 |
| `58030 / io_error` | Disk/OS I/O hatası. | Depolama, PG ve Windows System günlükleri. | P-A; DBA/depolama ekibi, sağlam ayrı hedef kurtarması. | S10 |
| `XX001 / data_corrupted` | PG veri bozulması bildirimi. | PG ayrıntısı ve checksum/depolama durumu. | Kaynağı koruyun; tek canlı kopyada onarım/pg_resetwal yapmayın. | S10 |
| `XX002 / index_corrupted` | PG indeks bozulması bildirimi. | Belirtilen indeks ve disk sağlığı. | DBA güvenli yeniden oluşturma/restore kararını versin; rastgele indeks silmeyin. | S10 |

## Microsoft Graph — dış hizmet

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `Graph HTTP 400` | Graph isteği/parametresi geçersiz. | İlgili stream/endpoint, object ID ve uygulama sürümü. | İsteği/scope’u inceleyin; aynı hatalı payload’ı tekrar göndermeyin. | S17 |
| `Graph HTTP 401` | Microsoft tokenı kabul etmiyor. | Collector/Response uygulama kimliği, tenant, cert ve saat. | Doğru kimliği ve credential’ı düzeltin; panel cookie’siyle karıştırmayın. | S15, S49, S52 |
| `Graph HTTP 403` | Graph yetkisi/lisansı veya mail RBAC kapsamı yetersiz. | Hata veren okuma, sendMail veya müdahale uygulaması. | En az gerekli app izni/consent/RBAC’ı düzeltin; Web rolü vermek bunu çözmez. | S15, S20 |
| `Graph HTTP 404` | Kaynak/nesne/mailbox/endpoint bulunamadı. | Doğru tenant, object ID, sender mailbox ve endpoint. | Yanlış hedefi düzeltin; hesabın kesin silindiği varsayılmaz. | S15, S20 |
| `Graph HTTP 429` | Microsoft hız sınırı. | Retry-After ve stream hata kaydı. | Mevcut bekleme mekanizmasına izin verin; collect’e art arda basmayın. | S14 |
| `Graph HTTP 500 / 502 / 503 / 504` | Microsoft veya aradaki ağ geçici hata veriyor. | Microsoft hizmet durumu ve ağ/proxy. | Akış/bekleme/checkpoint’i izleyin; sonucu belirsiz müdahaleyi tekrar etmeyin. | S13, S16, S56 |
| `Authorization_RequestDenied / ErrorAccessDenied` | Sağlayıcı ayrıntısında erişim reddi. | Graph/Exchange tarafındaki izin, mail scope ve doğru service principal. | Varsa sağlayıcı izini kullanın; uygulama normalde yalnız HTTP status saklayabilir. | S15, S20 |
| `InvalidAuthenticationToken` | Sağlayıcı token hatası. | Microsoft tarafı ve ilgili credential. | Tenant/audience/saat/credential kontrolü; tokenı destek kaydına yapıştırmayın. | S15, S49, S52 |

## Entra — AADSTS ve izlenen giriş olayları

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `AADSTS50011` | Redirect URI eşleşmiyor. | Entra Web app Authentication ve gerçek HTTPS DNS/port/callback. | Tam callback adresini karşılaştırın; yalnız host adı aynı olması yetmez. | S48, S50 |
| `AADSTS50105` | Kullanıcı uygulamaya atanmadı. | Enterprise application → Users and groups / Assignment. | Yalnız yetkili kullanıcıya uygun Skyart rolünü atayın; assignment korumasını kapatmayın. | S50, S53 |
| `AADSTS700016` | Uygulama belirtilen tenant’ta bulunamadı. | Tenant ID ve doğru Client ID. | Web/Collector/Response kimliklerinin karışmadığını doğrulayın. | S15, S49 |
| `AADSTS7000215` | Client secret doğrulanmadı. | Web uygulaması secret VALUE (secret ID değil). | Doğru/güncel değeri setup ile girin; burada paylaşmayın. | S49 |
| `AADSTS7000222` | Client secret süresi dolmuş. | Entra Web uygulaması credential takvimi. | Yeni secret tanımlayıp setup’ta güncelleyin; doğrulamadan eskiyi kaldırmayın. | S49 |
| `AADSTS700027` | Client assertion sertifika imzası doğrulanmadı. | Collector/Response public cert–private PFX eşleşmesi, tenant/client ve credential. | Cert eşleşmesini/süreyi kontrol edin; bu kod yalnızca süre dolması anlamına gelmez. | S49 |
| `AADSTS90002` | Tenant bulunamadı. | Tenant GUID ve Microsoft bulut ortamı. | Doğru şirket tenant’ını doğrulayın. | S15, S50 |
| `AADSTS53003` | Conditional Access engeli. | Entra sign-in details ve CA policy sonucu. | Yetkili cihaz/kullanıcı/politikayı inceleyin; MFA/CA’yı topluca kapatmayın. | S50, S53 |
| `AADSTS50076` | MFA gerekli. | Entra etkileşimli kullanıcı giriş akışı. | Gerekli MFA adımını tamamlayın; otomatik hesap kilitleme nedeni saymayın. | S50 |
| `50126 / AADSTS50126` | Kullanıcı adı/parola doğrulaması başarısız. | Entra giriş olayı → kullanıcı/IP/zaman/failure reason. | Tek olay saldırı kanıtı değil; eşik ve ilgili kayıtlarla değerlendirin. | S55, S57 |
| `50034 / AADSTS50034` | Kullanıcı bu dizinde bulunamadı. | Entra giriş olayı ve doğru tenant/UPN. | Yazım/tenant veya bilinmeyen hesap denemesi ayrımını yapın. | S55, S57 |
| `50053 / AADSTS50053` | Kilitlenme veya Microsoft’un riskli kaynak nedeniyle engellemesi olabilir. | Entra failure reason; yalnız kod yeterli değil. | Brute force kesinleşmiş varsaymayın; kilit nedeni ve IP/risk ayrıntısını inceleyin. | S55, S57 |
| `0 / sign-in errorCode` | Başarılı giriş durumu; arıza kodu değil. | Entra giriş olayı. | Başarıyı önceki denemeler/cihaz/risk ile değerlendirin. | S57 |

## SMTP — sağlayıcı cevabı

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `SMTP 421` | Hizmet geçici kullanılamıyor / bağlantı kapanıyor. | SMTP sağlayıcı durumu ve oturum günlüğü. | Bekleyip kontrollü tekrar; sağlayıcı kabulü belirsizse önce iz kontrolü. | S20, S21, S22 |
| `SMTP 450 / 451 / 452` | Geçici red/kaynak sorunu; metin ve enhanced status belirleyici. | Tam sağlayıcı cevabı. | Kuyruk/backoff’u izleyin; sürekli tekrar varsa sağlayıcı incelemesi. | S20, S21, S22 |
| `SMTP 530` | Kimlik doğrulama veya gerekli güvenli oturum adımı eksik. | TLS modu, port, SMTP AUTH politikası. | 587 STARTTLS / 465 TLS ve kimliği düzeltin; açık metin çözüm uygulamayın. | S20, S21, S22 |
| `SMTP 535 / 5.7.8` | Kimlik doğrulama reddi. | Kullanıcı/parola, sağlayıcının SMTP AUTH/app password politikası. | Doğru credential/politika; değerleri loglamadan doğrulayın. | S20, S21, S22 |
| `SMTP 550 / 5.1.1` | Kalıcı alıcı/adres reddi olabilir; 550 başka politika nedenleriyle de gelebilir. | Tam yanıt, alıcı ve mail trace. | Alıcı/sağlayıcı nedenini düzeltmeden aynı iletiyi tekrar göndermeyin. | S20, S21, S22 |
| `SMTP 550 / 5.7.1` | Gönderme/relay/politika reddi. | Sender, sağlayıcı yetkisi, relay ve mail politikası. | Dar gönderim yetkisini düzeltin; açık relay açmayın. | S20, S21, S22 |
| `SMTP 552` | Boyut veya depolama kotası/politika reddi olabilir. | Sağlayıcı tam cevabı ve kota. | Kota/boyut nedenini doğrulayın; tekrar etmek kotayı düzeltmez. | S20, S21, S22 |

## Hata türleri / Windows

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `NpgsqlException / PostgresException` | DB katmanı hatası; tür tek başına kök nedeni söylemez. | Varsa SQLSTATE; yoksa PG sunucu kaydı ve işlem/zaman. | Yukarıdaki SQLSTATE tablosuna geçin; yalnız türden parola/bozulma kararı vermeyin. | S06, S09, S11 |
| `HttpRequestException` | Uzak HTTP, DNS, TCP veya TLS sorunu olabilir. | Hangi hedef: Graph, NuGet/npm/OSV; ağ ve inner exception varsa. | Bileşeni ayırıp ilgili bağlantı testini çalıştırın. | S13, S19, S61 |
| `AuthenticationFailedException` | Azure.Identity token alamadı. | İlgili app/cert, Entra ve saat; varsa sağlayıcı AADSTS. | Doğru credential’ı inceleyin; bu yalnız son kullanıcı parolası hatası değildir. | S15, S49 |
| `TimeoutException` | İşlem süresinde tamamlanmadı. | DB lock/ağ/sağlayıcı ve işlem türü. | Yan etkili işlemse önce sonucu doğrulayın; salt sorguysa kök neden düzeldikten sonra tekrar. | S09, S13, S56 |
| `OperationCanceledException / TaskCanceledException` | İptal; normal kapanış veya timeout olabilir. | stoppingToken, kullanıcı iptali, timeout ve eşzamanlı günlükler. | Kapanışta normal olabilir; kabul edilmiş Graph/mail işlemi otomatik geri alınmaz. | S27, S38, S56 |
| `IOException / PathTooLongException / DirectoryNotFoundException` | Dosya/dizin/disk işlemi sorunu. | İlgili dosya yolu, boş alan, kilit ve hedef sürücü. | Aktif işi bozmadan disk/klasör/izin kontrolü; son sağlam yedeği koruyun. | S08, S29, S30 |
| `UnauthorizedAccessException / Access is denied` | OS dosya/servis yetkisi yok. | Windows hesabı, ProgramData/Program Files ACL, PFX/keys. | Doğru yerel yönetici veya servis ACL’si; Everyone Full Control vermeyin. | S29, S40, S44 |
| `CryptographicException` | DPAPI/PFX/crypto işlemi başarısız. | Hangi işlem, doğru Windows kurulumu, PFX parolası/özel anahtar ve dosya. | Yanlış parola, başka makine ve bozuk dosyayı ayırın; korumayı kaldırmayın. | S32, S33, S36, S49 |
| `JsonException / Could not parse the JSON file.` | JSON yapılandırma/veri çözümlenemedi. | İlgili dosya/yanıt ve varsa satır/byte; config sırlarını dışarı kopyalamayın. | Doğru biçim/sürümü düzeltin; tenant veya dosyayı gelişigüzel değiştirmeyin. | S17, S44, S58 |
| `SslHandshakeException / AuthenticationException` | SslHandshakeException TLS hatasıdır. Yalnız AuthenticationException yazıyorsa namespace olmadan TLS mi SMTP kimliği mi ayrılmaz. | Hata veren test: SMTP bağlantı mı authenticate mı? System.Security.Authentication ile MailKit.Security ayrımı. | Doğru zincir/modu düzeltin; cert validation bypass kullanmayın. | S19, S21, S48 |
| `SmtpCommandException / SmtpProtocolException` | SMTP sağlayıcı komutu veya protokolü reddetti/bozuldu. | Varsa SMTP sayısal/enhanced cevap; sağlayıcı trace. | SMTP tablosuna geçin; yalnız exception türünden kesin kök neden üretmeyin. | S21, S22 |
| `SocketException 10061 / Connection refused` | Windows TCP bağlantısı reddedildi. | Hedef sunucu/port, servis listener ve firewall. | Doğru servisi/portu kontrol edin; tüm firewall’ı kapatmayın. | S06, S19, S48 |
| `SocketException 11001 / No such host is known` | Windows DNS adı çözülemedi. | Host adı ve DNS/VPN. | Doğru FQDN ve DNS yolunu doğrulayın. | S19, S48 |
| `SocketException 10060` | Windows ağ bağlantısı zaman aşımı. | Ağ/firewall/sağlayıcı. | Yolu inceleyin; Windows dışındaki sayısal socket kodu farklı olabilir. | S13, S19 |
| `Windows 1060` | Belirtilen servis kurulu değil. | Doğru servis adı ve uninstall/setup geçmişi. | Güncel EXE ile mevcut DB/config’i koruyarak kurulum. | S44, S47 |
| `Windows 1053 / 1067` | Servis zamanında yanıtlamadı / beklenmedik sonlandı. | Windows Application/System ve ilk uygulama startup hatası. | Bu kod kök neden değildir; DB/cert/config/port hatasına ilerleyin. | S02, S44 |
| `Windows 1069` | Servis hesabıyla oturum açılamadı. | Servis kimliği ve yerel politikalar. | Kurulumun NT SERVICE kimliğini/politikasını doğrulayın; Domain Admin hesabıyla değiştirmeyin. | S02, S44 |

## Uygulamanın birebir mesajları

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `Acil durdurma açık.` · [kaynak](../src/SkyartGuard.Core/DetectionEngine.cs#L95) | Beklenen müdahale koruması; tek başına yazılım arızası değil. | İlgili olay/kural, emergency stop, protected users ve hesap kapsamı. | Ön izlemede gerekçeyi karşılaştırın; yalnız uygun politika ile değiştirin. | S55, S56 |
| `Hesap olay kapsamında değil.` · [kaynak](../src/SkyartGuard.Core/DetectionEngine.cs#L97) | Beklenen müdahale koruması; tek başına yazılım arızası değil. | İlgili olay/kural, emergency stop, protected users ve hesap kapsamı. | Ön izlemede gerekçeyi karşılaştırın; yalnız uygun politika ile değiştirin. | S55, S56 |
| `Korunan hesap.` · [kaynak](../src/SkyartGuard.Core/DetectionEngine.cs#L99) | Beklenen müdahale koruması; tek başına yazılım arızası değil. | İlgili olay/kural, emergency stop, protected users ve hesap kapsamı. | Ön izlemede gerekçeyi karşılaştırın; yalnız uygun politika ile değiştirin. | S55, S56 |
| `Olay kapalı.` · [kaynak](../src/SkyartGuard.Core/DetectionEngine.cs#L101) | Beklenen müdahale koruması; tek başına yazılım arızası değil. | İlgili olay/kural, emergency stop, protected users ve hesap kapsamı. | Ön izlemede gerekçeyi karşılaştırın; yalnız uygun politika ile değiştirin. | S55, S56 |
| `Otomatik müdahale için yeterli doğrulanmış sinyal yok.` · [kaynak](../src/SkyartGuard.Core/DetectionEngine.cs#L103) | Beklenen müdahale koruması; tek başına yazılım arızası değil. | İlgili olay/kural, emergency stop, protected users ve hesap kapsamı. | Ön izlemede gerekçeyi karşılaştırın; yalnız uygun politika ile değiştirin. | S55, S56 |
| `Kural gözlem modunda.` · [kaynak](../src/SkyartGuard.Core/DetectionEngine.cs#L105) | Beklenen müdahale koruması; tek başına yazılım arızası değil. | İlgili olay/kural, emergency stop, protected users ve hesap kapsamı. | Ön izlemede gerekçeyi karşılaştırın; yalnız uygun politika ile değiştirin. | S55, S56 |
| `Bağımlılık kontrol aralığı 1–168 saat olmalı.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L160) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Toplama süreleri geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L162) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Saklama veya güvenlik sınırları geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L164) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Kural sayısı veya kimlikleri geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L166) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Zamanlama sayısı veya kimlikleri geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L168) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Lisans ayarları geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L172) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S62 |
| `Özet ayarları geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L177) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S62 |
| `Kural ayarları geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L182) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Bildirim kuralı geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L186) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Alıcı e-posta adresi geçersiz.` · [kaynak](../src/SkyartGuard.Core/Models.cs#L189) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Geçerli 1–20 e-posta alıcısı belirtin.` · [kaynak](../src/SkyartGuard.Core/Operations.cs#L38) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Graph certificate configuration required.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L57) | Graph kimliği/sertifika yapılandırması eksik. | Collector/Response client ID, tenant ve özel anahtarlı PFX. | Doğru ayrı uygulama kimliğini/cert’i setup’ta tamamlayın. | S15, S49 |
| `Identity not configured.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L66) | Graph kimliği/sertifika yapılandırması eksik. | Collector/Response client ID, tenant ve özel anahtarlı PFX. | Doğru ayrı uygulama kimliğini/cert’i setup’ta tamamlayın. | S15, S49 |
| `Untrusted Graph pagination URL.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L73) | Kaynak URL/sayfalama/pencere/nesne güvenlik koşulu reddi. | İlgili stream, nextLink, mailbox object ID ve tarih aralığı. | Doğru kaynak ayarını kullanın; URL/limit korumasını kaldırmayın. | S17 |
| `Graph identity is not configured.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L76) | Graph kimliği/sertifika yapılandırması eksik. | Collector/Response client ID, tenant ve özel anahtarlı PFX. | Doğru ayrı uygulama kimliğini/cert’i setup’ta tamamlayın. | S15, S49 |
| `Graph pagination safety limit; batch not committed.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L101) | Kaynak URL/sayfalama/pencere/nesne güvenlik koşulu reddi. | İlgili stream, nextLink, mailbox object ID ve tarih aralığı. | Doğru kaynak ayarını kullanın; URL/limit korumasını kaldırmayın. | S17 |
| `Invalid collection window.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L118) | Kaynak URL/sayfalama/pencere/nesne güvenlik koşulu reddi. | İlgili stream, nextLink, mailbox object ID ve tarih aralığı. | Doğru kaynak ayarını kullanın; URL/limit korumasını kaldırmayın. | S17 |
| `Mailbox IDs must be Entra object IDs.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L138) | Kaynak URL/sayfalama/pencere/nesne güvenlik koşulu reddi. | İlgili stream, nextLink, mailbox object ID ve tarih aralığı. | Doğru kaynak ayarını kullanın; URL/limit korumasını kaldırmayın. | S17 |
| `Unknown collection stream.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L163) | Kaynak URL/sayfalama/pencere/nesne güvenlik koşulu reddi. | İlgili stream, nextLink, mailbox object ID ve tarih aralığı. | Doğru kaynak ayarını kullanın; URL/limit korumasını kaldırmayın. | S17 |
| `Demo mode cannot modify accounts.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L205) | Demo’da gerçek dış işlem bilinçli kapalı. | Demo ortamı. | Üretim testini gerçek kimlikli ayrı kurulumda yapın. | S44 |
| `Invalid user object ID.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L207) | Hedef geçerli Entra object ID değil. | Müdahale hedef hesabı. | UPN yerine doğru object ID’yi doğrulayın. | S55, S56 |
| `Demo mode does not send external notifications.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L226) | Demo’da gerçek dış işlem bilinçli kapalı. | Demo ortamı. | Üretim testini gerçek kimlikli ayrı kurulumda yapın. | S44 |
| `Sender mailbox missing.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L230) | Mail kanalı/sender eksik. | Setup Microsoft sender / bağımsız SMTP alanları. | Doğru kanalı yapılandırıp bağlantı ve gerçek mail testini ayırın. | S20, S21 |
| `Independent SMTP channel not configured.` · [kaynak](../src/SkyartGuard.Infrastructure/Connections.cs#L248) | Mail kanalı/sender eksik. | Setup Microsoft sender / bağımsız SMTP alanları. | Doğru kanalı yapılandırıp bağlantı ve gerçek mail testini ayırın. | S20, S21 |
| `Dependency catalog missing.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L14) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Metadata response too large.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L31) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Dependency catalog size invalid.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L43) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Invalid package name.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L52) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Unknown ecosystem.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L57) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Invalid latest version metadata.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L61) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Incomplete security response.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L75) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Incomplete per-package security response.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L76) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Invalid advisory identifier.` · [kaynak](../src/SkyartGuard.Infrastructure/DependencyChecker.cs#L82) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Son tarih için sorumlu belirtin.` · [kaynak](../src/SkyartGuard.Infrastructure/PgOperations.cs#L22) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Dönem YYYY-AA biçiminde olmalı.` · [kaynak](../src/SkyartGuard.Infrastructure/PgOperations.cs#L46) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S62 |
| `Önceki, mevcut veya sonraki ayı seçin.` · [kaynak](../src/SkyartGuard.Infrastructure/PgOperations.cs#L48) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S62 |
| `Kullanıcı araması çok uzun.` · [kaynak](../src/SkyartGuard.Infrastructure/PgPanelSecurity.cs#L25) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Ön izleme veri sınırını aştı. Daha kısa kural pencereleri kullanın.` · [kaynak](../src/SkyartGuard.Infrastructure/PgQueries.cs#L71) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Geçersiz teslimat durumu.` · [kaynak](../src/SkyartGuard.Infrastructure/PgQueries.cs#L78) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Alıcı araması çok uzun.` · [kaynak](../src/SkyartGuard.Infrastructure/PgQueries.cs#L79) | Girdi, kapsam veya ayar sınırı doğrulaması. | İlgili ekran/alan ve ayar sürümü. | Geçerli aralık/biçimle düzeltin; ön izleme veri sınırında pencereyi daraltın. | S58 |
| `Database migration required.` · [kaynak](../src/SkyartGuard.Infrastructure/PgStore.cs#L29) | DB şeması veya log batch doğrulaması. | Doğru DB/schema_versions ve tenant/UTC/pencere. | Migration uyumu ve geçerli batch’i kontrol edin; doğrulamayı atlamayın. | S17, S45 |
| `Invalid log batch.` · [kaynak](../src/SkyartGuard.Infrastructure/PgStore.cs#L79) | DB şeması veya log batch doğrulaması. | Doğru DB/schema_versions ve tenant/UTC/pencere. | Migration uyumu ve geçerli batch’i kontrol edin; doğrulamayı atlamayın. | S17, S45 |
| `Binary yedek için kaynak ve hedef PostgreSQL ana sürümü aynı olmalı. RC.6 yedekleri yalnız PostgreSQL 18'e alınır; sürüm geçişi DBA tarafından yapılmalıdır.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L26) | Binary backup PG major uyumsuzluğu. | Manifest PG sürümü ve hedef PG. | Aynı ana sürümlü yeni hedef; RC.6 format-1 için PG18. | S34 |
| `Migration missing.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L32) | Paket/şema uyumu veya eksik migration kaynağı. | Yedek alınan DB ve doğru paket. | Uyumlu kaynak ve sağlam paket kullanın; şemayı elle değiştirmeyin. | S34, S45 |
| `Yedek parolası en az 16 karakter olmalı.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L40) | Yedek parolası uzunluk koşulu sağlanmıyor. | Yedekleme sihirbazı. | En az 16 karakterlik güçlü parola kullanın. | S28 |
| `Yedek eksik.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L51) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Yedek boyutu geçersiz.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L84) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Yedek biçimi geçersiz.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L86) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Yedek parolası yanlış veya dosya değiştirilmiş.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L92) | Yanlış parola veya değişmiş dosya; ikisi ayırt edilemeyebilir. | Doğru dosya/parola ve bağımsız kopya. | Kasayı/hash’i doğrulayın; korumayı atlamayın. | S32, S33 |
| `Bağlantılı anahtar dizini reddedildi.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L118) | Güvenli dosya yolu/girdi koşulu reddi. | Yedek kaynağı ve arşiv yolları. | Şüpheli dosyayı ayırın; sağlam kopya kullanın. | S35 |
| `Bağlantılı yedek dosyası reddedildi.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L122) | Güvenli dosya yolu/girdi koşulu reddi. | Yedek kaynağı ve arşiv yolları. | Şüpheli dosyayı ayırın; sağlam kopya kullanın. | S35 |
| `Yedekleme için kurulu şema 5 olmalı.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L136) | Paket/şema uyumu veya eksik migration kaynağı. | Yedek alınan DB ve doğru paket. | Uyumlu kaynak ve sağlam paket kullanın; şemayı elle değiştirmeyin. | S34, S45 |
| `Hedef/rol adını küçük harf, rakam ve alt çizgiyle girin; mevcut veritabanı kullanılmaz.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L164) | Hedef adı/owner güvenlik koşulu sağlanmıyor. | Kurtarma hedefi ve schema-owner rolü. | Yeni uygun isim seçin; mevcut hedefe yazmayı zorlamayın. | S37, S40 |
| `Yedek sınırı aşıldı.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L172) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Yedek bildirimi eksik.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L173) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Yedek bildirimi büyük.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L174) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Yedek sürümü, tabloları veya şirket kimliği uyuşmuyor.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L176) | Yedek tenant, biçim, şema veya tablo listesi eşleşmiyor. | Yedek bildirimi ve hedef şirket/sürüm. | Doğru yedeği/uyumlu sürümü kullanın; manifesti elle düzenlemeyin. | S34 |
| `Tekrarlı yedek girdisi.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L177) | Güvenli dosya yolu/girdi koşulu reddi. | Yedek kaynağı ve arşiv yolları. | Şüpheli dosyayı ayırın; sağlam kopya kullanın. | S35 |
| `Yedekte beklenmeyen yol.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L180) | Güvenli dosya yolu/girdi koşulu reddi. | Yedek kaynağı ve arşiv yolları. | Şüpheli dosyayı ayırın; sağlam kopya kullanın. | S35 |
| `Yedek tablosu eksik.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L181) | Yedek eksik/geçersiz, sınır aşımı veya arşiv içerik sorunu. | Yedek dosyası/manifest, boyut ve bağımsız kopya. | Kaynağı doğrulayın; yeni sağlam kopyayla ayrı hedefte deneyin. | S28, S33, S34 |
| `Mevcut veritabanı hedef olamaz.` · [kaynak](../src/SkyartGuard.Infrastructure/Recovery.cs#L183) | Hedef adı/owner güvenlik koşulu sağlanmıyor. | Kurtarma hedefi ve schema-owner rolü. | Yeni uygun isim seçin; mevcut hedefe yazmayı zorlamayın. | S37, S40 |
| `Yeni kontrol için en az bir dakika bekleyin.` · [kaynak](../src/SkyartGuard.Service/DependencyWorker.cs#L12) | Paket kontrolü katalog/yanıt/veri veya bekleme koşulu. | Kütüphane güncelliği ekranı, NuGet/npm/OSV erişimi ve doğru paket. | Eksik taramayı temiz kabul etmeyin; rate limiti bekleyin, bozuk metadata/katalogda geliştirici incelemesi. | S61 |
| `Demo modunda gerçek e-posta gönderilmez.` · [kaynak](../src/SkyartGuard.Service/Diagnostics.cs#L56) | Mail testinde demo/kanal/bekleme koşulu. | Bağlantı test merkezi ve seçili mail kanalı. | Doğru kanalı kurun; testler arasında en az 30 saniye bekleyin. | S20, S21 |
| `Seçilen mail kanalı yapılandırılmamış.` · [kaynak](../src/SkyartGuard.Service/Diagnostics.cs#L57) | Mail testinde demo/kanal/bekleme koşulu. | Bağlantı test merkezi ve seçili mail kanalı. | Doğru kanalı kurun; testler arasında en az 30 saniye bekleyin. | S20, S21 |
| `Test e-postaları arasında en az 30 saniye bekleyin.` · [kaynak](../src/SkyartGuard.Service/Diagnostics.cs#L61) | Mail testinde demo/kanal/bekleme koşulu. | Bağlantı test merkezi ve seçili mail kanalı. | Doğru kanalı kurun; testler arasında en az 30 saniye bekleyin. | S20, S21 |
| `Kendi hesabınıza müdahale edemezsiniz.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L32) | Müdahale güvenlik/iş koşulu reddi. | Olay, kural modu, hedef hesap, cap ve aksiyon geçmişi. | Önce beklenen engel mi ayırın; korumayı sırf işlemi geçirmek için kaldırmayın. | S55, S56 |
| `Demo modunda gerçek müdahale kapalı.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L34) | Müdahale güvenlik/iş koşulu reddi. | Olay, kural modu, hedef hesap, cap ve aksiyon geçmişi. | Önce beklenen engel mi ayırın; korumayı sırf işlemi geçirmek için kaldırmayın. | S55, S56 |
| `Kural kapalı veya silinmiş.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L37) | Müdahale güvenlik/iş koşulu reddi. | Olay, kural modu, hedef hesap, cap ve aksiyon geçmişi. | Önce beklenen engel mi ayırın; korumayı sırf işlemi geçirmek için kaldırmayın. | S55, S56 |
| `Saatlik müdahale sınırı veya tekrar işlem engeli.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L41) | Müdahale güvenlik/iş koşulu reddi. | Olay, kural modu, hedef hesap, cap ve aksiyon geçmişi. | Önce beklenen engel mi ayırın; korumayı sırf işlemi geçirmek için kaldırmayın. | S55, S56 |
| `İşlem sonucu doğrulanamadı. Tekrar denemeden önce Entra'yı kontrol edin.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L54) | Uzaktaki müdahale sonucu belirsiz. | Olay → aksiyon durumu ve Entra hesabı/oturumları. | Kör tekrar yok; önce gerçek Microsoft durumunu doğrulayın. | S56 |
| `Another Skyart Guard collector owns this database.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L79) | Bu DB’nin collector lease’i başka kurulumda. | Aktif servisler ve DB lease oturumu. | Tek aktif kurulum bırakın; lock’u kör zorlamayın. | S05 |
| `Checkpoint is in the future.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L103) | Checkpoint gelecekte. | Sunucu UTC/NTP ve DB checkpoint. | Saati doğrulayın; checkpoint’i düşünmeden geriye yazmayın. | S52 |
| `Source returned records outside tenant/window.` · [kaynak](../src/SkyartGuard.Service/Monitoring.cs#L110) | Kaynak kayıtları tenant/zaman koşuluna uymuyor. | İlgili stream ve batch. | Kısmi/uyumsuz batch’i zorlamayın; kaynak eşlemesini inceleyin. | S17 |
| `DPAPI configuration requires Windows.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L28) | Windows’a bağlı korumalı ayar farklı OS’de kullanılıyor. | Çalışılan işletim sistemi ve config kaynağı. | Üretimi desteklenen Windows’ta kurun; başka hostta sırları yeniden girin. | S36 |
| `Guard:TenantId required.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L33) | Zorunlu başlangıç ayarı eksik. | EXE setup tenant ve DB alanları. | Doğru bilgileri setup’ta tamamlayın. | S44 |
| `Demo is Development-only.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L34) | Demo yalnız Development için veya bu iş demo’da kapalı. | Çalışma ortamı ve demo bayrağı. | Üretimde Demo açmayın; gerçek kimlikleri ayrı kurun. | S44 |
| `Guard:Database required.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L35) | Zorunlu başlangıç ayarı eksik. | EXE setup tenant ve DB alanları. | Doğru bilgileri setup’ta tamamlayın. | S44 |
| `Recovery requires a local Windows administrator.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L39) | Kurtarma yetkisi/parametresi eksik. | Yerel yönetici sihirbazı. | Başlat menüsündeki sihirbazla doğru yetkide çalıştırın. | S44 |
| `Missing recovery argument.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L40) | Kurtarma yetkisi/parametresi eksik. | Yerel yönetici sihirbazı. | Başlat menüsündeki sihirbazla doğru yetkide çalıştırın. | S44 |
| `Runtime rolü şema sahibi olarak kullanılamaz.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L48) | Runtime ile schema-owner/ayrıcalıklı rol ayrımı bozuk. | DB runtime ve migration rolü. | Ayrı sınırlı uygulama hesabını seçin; engeli kaldırmayın. | S11, S40 |
| `Migration resource missing.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L62) | Paket iç migration kaynağı eksik. | İndirilen paket bütünlüğü ve sürüm. | Doğru paketi yeniden doğrulayın. | S43, S45 |
| `Runtime database role must not be privileged or a member of the schema-owner role. Use the dedicated application account.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L80) | Runtime ile schema-owner/ayrıcalıklı rol ayrımı bozuk. | DB runtime ve migration rolü. | Ayrı sınırlı uygulama hesabını seçin; engeli kaldırmayın. | S11, S40 |
| `Entra web application configuration required.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L84) | Web uygulama kimliği eksik. | Setup Web Client ID/secret. | Entra Web app bilgilerini tamamlayın. | S49, S50 |
| `Geçersiz durum/not.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L192) | API girdisi/iş kuralı doğrulaması. | İlgili ekran ve kaydedilmiş ayar sürümü. | Mesajdaki girdiyi düzeltin; aynı hatalı isteği yinelemeyin. | S58 |
| `Arama çok uzun.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L193) | API girdisi/iş kuralı doğrulaması. | İlgili ekran ve kaydedilmiş ayar sürümü. | Mesajdaki girdiyi düzeltin; aynı hatalı isteği yinelemeyin. | S58 |
| `Demo modunda dış kaynaklara kontrol isteği gönderilmez.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L208) | Demo yalnız Development için veya bu iş demo’da kapalı. | Çalışma ortamı ve demo bayrağı. | Üretimde Demo açmayın; gerçek kimlikleri ayrı kurun. | S44 |
| `Önce bağımlılık kontrollerini etkinleştirin.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L208) | API girdisi/iş kuralı doğrulaması. | İlgili ekran ve kaydedilmiş ayar sürümü. | Mesajdaki girdiyi düzeltin; aynı hatalı isteği yinelemeyin. | S58 |
| `Ön izleme zamanı saklama aralığında ve geçmişte olmalı.` · [kaynak](../src/SkyartGuard.Service/Program.cs#L217) | Ön izleme zamanı geçersiz. | Tarayıcı/sunucu saati, retention ve seçilen tarih. | Geçmişte, saklama aralığındaki bir an seçin. | S52, S58 |

## Kurulum / yedek / güncelleme birebir mesajları

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `Eski uygulama/şema kurulumu reddedildi.` · [kaynak](../scripts/Setup.ps1#L18) | Paket/DB migration veya sürüm uyumu. | Migration logu ve doğru schema-owner. | Uyumlu paket/DB ile yetkili akış; manuel kolon eklemeyin. | S45 |
| `app\SkyartGuard.Service.exe bulunamadı. Önce Windows paketini indirin veya Build-Release.ps1 çalıştırın.` · [kaynak](../scripts/Setup.ps1#L21) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Önceki korumalı ayarlar okunamadı. Yanlışlıkla üzerine yazmamak için kurulum durduruldu.` · [kaynak](../scripts/Setup.ps1#L76) | Önceki DPAPI ayarı açılamıyor. | Doğru Windows kurulumu ve config. | Üzerine yazmayın; kasadaki bilgilerle kontrollü kurtarma. | S36 |
| `Windows x64 ve 64-bit PowerShell gerekli.` · [kaynak](../scripts/Setup.ps1#L81) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Bu paket Windows Server 2022 veya daha yeni desteklenen Windows sürümü gerektirir.` · [kaynak](../scripts/Setup.ps1#L83) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Kurulum diski üzerinde en az 1 GB boş alan gerekli.` · [kaynak](../scripts/Setup.ps1#L85) | Boş alan veya korumalı dizin yetkisi sorunu. | Kurulum/çalışma diski ve Windows ACL. | Alan/izin durumunu düzeltin; tek sağlam kopyayı silmeyin. | S08, S29 |
| `Veritabanı parolaları en az 16 karakter olmalı.` · [kaynak](../scripts/Setup.ps1#L87) | Credential/rol/grant veya parola biçimi koşulu. | Setup runtime/migration kimlikleri; PG kodu varsa SQLSTATE. | Doğru farklı ve güçlü kimlikleri kullanın; sırları paylaşmayın. | S11, S40 |
| `Uygulama ve migration parolaları farklı olmalı.` · [kaynak](../scripts/Setup.ps1#L88) | Credential/rol/grant veya parola biçimi koşulu. | Setup runtime/migration kimlikleri; PG kodu varsa SQLSTATE. | Doğru farklı ve güçlü kimlikleri kullanın; sırları paylaşmayın. | S11, S40 |
| `psql.exe bulunamadı.` · [kaynak](../scripts/Setup.ps1#L89) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Panel DNS adı geçersiz.` · [kaynak](../scripts/Setup.ps1#L90) | DNS/port/TLS yapılandırma koşulu. | Doğru hostname, port sahibi, PFX/zincir/saat. | Doğru ayarı düzeltin; başka prosesi veya TLS korumasını kör kaldırmayın. | S48 |
| `Panel portu 1024–65535 arasında olmalı.` · [kaynak](../scripts/Setup.ps1#L91) | DNS/port/TLS yapılandırma koşulu. | Doğru hostname, port sahibi, PFX/zincir/saat. | Doğru ayarı düzeltin; başka prosesi veya TLS korumasını kör kaldırmayın. | S48 |
| `Panel portu başka bir uygulama tarafından kullanılıyor. Başka boş port seçin.` · [kaynak](../scripts/Setup.ps1#L94) | DNS/port/TLS yapılandırma koşulu. | Doğru hostname, port sahibi, PFX/zincir/saat. | Doğru ayarı düzeltin; başka prosesi veya TLS korumasını kör kaldırmayın. | S48 |
| `Geçerli özel anahtarlı HTTPS sertifikası gerekli.` · [kaynak](../scripts/Setup.ps1#L96) | DNS/port/TLS yapılandırma koşulu. | Doğru hostname, port sahibi, PFX/zincir/saat. | Doğru ayarı düzeltin; başka prosesi veya TLS korumasını kör kaldırmayın. | S48 |
| `Yapılandırma dizini izinleri ayarlanamadı.` · [kaynak](../scripts/Setup.ps1#L100) | Boş alan veya korumalı dizin yetkisi sorunu. | Kurulum/çalışma diski ve Windows ACL. | Alan/izin durumunu düzeltin; tek sağlam kopyayı silmeyin. | S08, S29 |
| `Migration bağlantısı başarısız.` · [kaynak](../scripts/Setup.ps1#L108) | Credential/rol/grant veya parola biçimi koşulu. | Setup runtime/migration kimlikleri; PG kodu varsa SQLSTATE. | Doğru farklı ve güçlü kimlikleri kullanın; sırları paylaşmayın. | S11, S40 |
| `Tenant kimliği GUID olmalı.` · [kaynak](../scripts/Setup.ps1#L110) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Yedek dizini korunamadı.` · [kaynak](../scripts/Setup.ps1#L115) | Boş alan veya korumalı dizin yetkisi sorunu. | Kurulum/çalışma diski ve Windows ACL. | Alan/izin durumunu düzeltin; tek sağlam kopyayı silmeyin. | S08, S29 |
| `Veritabanı migration başarısız.` · [kaynak](../scripts/Setup.ps1#L133) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Uygulama tablo izinleri verilemedi.` · [kaynak](../scripts/Setup.ps1#L141) | Credential/rol/grant veya parola biçimi koşulu. | Setup runtime/migration kimlikleri; PG kodu varsa SQLSTATE. | Doğru farklı ve güçlü kimlikleri kullanın; sırları paylaşmayın. | S11, S40 |
| `Servis uygulama yolu güncellenemedi.` · [kaynak](../scripts/Setup.ps1#L147) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Servis kimliği ayarlanamadı.` · [kaynak](../scripts/Setup.ps1#L148) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Geçersiz kurulum yolu.` · [kaynak](../scripts/Recovery-Wizard.ps1#L5) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Kurulu Skyart Guard bulunamadı.` · [kaynak](../scripts/Recovery-Wizard.ps1#L13) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Kurtarma çalışma dizini korunamadı.` · [kaynak](../scripts/Recovery-Wizard.ps1#L17) | Boş alan veya korumalı dizin yetkisi sorunu. | Kurulum/çalışma diski ve Windows ACL. | Alan/izin durumunu düzeltin; tek sağlam kopyayı silmeyin. | S08, S29 |
| `İşlem iptal edildi.` · [kaynak](../scripts/Recovery-Wizard.ps1#L30) | Kullanıcı iptali. | Sihirbaz ve servis durumu. | Arıza olmak zorunda değil; iş yarım kaldıysa eski servis/sağlam kopyayı kontrol edin. | S27, S44 |
| `Var olan yedek değiştirilmez; yeni bir dosya adı seçin.` · [kaynak](../scripts/Recovery-Wizard.ps1#L54) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Geçersiz işlem parametresi.` · [kaynak](../scripts/Recovery-Wizard.ps1#L73) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Yedek oluşturuldu ancak dosya ACL koruması doğrulanamadı; dosyayı korumalı konuma taşıyın.` · [kaynak](../scripts/Recovery-Wizard.ps1#L87) | Boş alan veya korumalı dizin yetkisi sorunu. | Kurulum/çalışma diski ve Windows ACL. | Alan/izin durumunu düzeltin; tek sağlam kopyayı silmeyin. | S08, S29 |
| `Watchdog için geçerli ilk DNS adı gerekli.` · [kaynak](../scripts/Watchdog.ps1#L5) | DNS/port/TLS yapılandırma koşulu. | Doğru hostname, port sahibi, PFX/zincir/saat. | Doğru ayarı düzeltin; başka prosesi veya TLS korumasını kör kaldırmayın. | S48 |
| `Watchdog yalnız SMTP 587 STARTTLS destekler; ayrı izleme kanalını buna göre yapılandırın.` · [kaynak](../scripts/Watchdog.ps1#L15) | Watchdog özel kanal/host koşulu. | Watchdog task, ilk DNS adı ve 587 STARTTLS. | Ayrı watchdog için doğru konfigürasyonu kullanın; uygulamadaki 465 desteği burada yok. | S60, S21 |
| `Servis silinemedi; program dosyaları kaldırılmadı.` · [kaynak](../scripts/Uninstall.ps1#L10) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Parolalar en az 16 karakter ve farklı olmalı.` · [kaynak](../scripts/Initialize-Database.ps1#L9) | Credential/rol/grant veya parola biçimi koşulu. | Setup runtime/migration kimlikleri; PG kodu varsa SQLSTATE. | Doğru farklı ve güçlü kimlikleri kullanın; sırları paylaşmayın. | S11, S40 |
| `Yönetici bağlantısı başarısız.` · [kaynak](../scripts/Initialize-Database.ps1#L14) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `skyart_guard zaten var. Veri koruması için kurulum durduruldu; Setup.cmd üzerinden mevcut veritabanını kullanın.` · [kaynak](../scripts/Initialize-Database.ps1#L15) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Veritabanı oluşturulamadı. Tekrar çalıştırmadan mevcut rolleri kontrol edin.` · [kaynak](../scripts/Initialize-Database.ps1#L24) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Şema erişim ayarı başarısız.` · [kaynak](../scripts/Initialize-Database.ps1#L26) | Kurulum/kurtarma/servis önkoşulu veya yerel işlem başarısız. | Sihirbaz hata metni; ProgramData recovery operation.log/error.log veya servis kaydı. | Belirtilen önkoşulu düzeltin; mevcut DB/config/sağlam yedeği koruyun. | S44, S27 |
| `Paket manifesti geçersiz.` · [kaynak](../scripts/Verify-Package.ps1#L8) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Paket şema sürümü geçersiz.` · [kaynak](../scripts/Verify-Package.ps1#L9) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Güvenilen yayıncı sertifikası tanımlanmamış; güncelleme kapalı.` · [kaynak](../scripts/Verify-Package.ps1#L12) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Tek yayıncı imzası gerekli.` · [kaynak](../scripts/Verify-Package.ps1#L18) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `SHA256 imza özeti gerekli.` · [kaynak](../scripts/Verify-Package.ps1#L19) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Yayıncı sertifikası eşleşmiyor.` · [kaynak](../scripts/Verify-Package.ps1#L21) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Yayıncı sertifikasının süresi geçersiz.` · [kaynak](../scripts/Verify-Package.ps1#L22) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Kod imzalama sertifikası gerekli.` · [kaynak](../scripts/Verify-Package.ps1#L24) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Paket dosya sistemi bağlantısı içeriyor.` · [kaynak](../scripts/Verify-Package.ps1#L27) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Güvensiz veya yinelenen paket yolu.` · [kaynak](../scripts/Verify-Package.ps1#L32) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Paket bağlantı/dizin içeriyor.` · [kaynak](../scripts/Verify-Package.ps1#L35) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Güvensiz paket yolu.` · [kaynak](../scripts/Verify-Package.ps1#L58) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Güvensiz Windows paket yolu.` · [kaynak](../scripts/Verify-Package.ps1#L60) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `EXE ile kurulan sürümleri yeni EXE kurulumuyla güncelleyin; Windows kaldırma kaydı korunmalıdır.` · [kaynak](../scripts/Update.ps1#L4) | EXE kurulum ZIP updater ile güncellenmez. | Kurulu paket tipi ve yeni EXE. | Yeni EXE ile yükseltin; kaldırma kaydını bozmayın. | S46 |
| `Güncelleme dizini korunamadı.` · [kaynak](../scripts/Update.ps1#L12) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Paket boyutu sınırı aşıldı.` · [kaynak](../scripts/Update.ps1#L16) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Güvensiz ZIP yolu.` · [kaynak](../scripts/Update.ps1#L21) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Şema değişiyor. DB yedeği alıp yeni paketin Setup akışını kullanın; otomatik dosya güncellemesi uygulanmadı.` · [kaynak](../scripts/Update.ps1#L28) | Şema/sürüm yükseltme koruması. | Kurulu ve hedef sürüm. | DB yedeğiyle uygun setup akışı; sürüm engelini atlamayın. | S45, S46 |
| `Aynı/eski sürüm yüklenemez.` · [kaynak](../scripts/Update.ps1#L29) | Şema/sürüm yükseltme koruması. | Kurulu ve hedef sürüm. | DB yedeğiyle uygun setup akışı; sürüm engelini atlamayın. | S45, S46 |
| `HTTPS sağlık kontrolü başarısız.` · [kaynak](../scripts/Update.ps1#L55) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Güncelleme başarısız; önceki dosyalar geri yüklendi. Servis ve akış sağlığını kontrol edin.` · [kaynak](../scripts/Update.ps1#L62) | Legacy ZIP updater dosya geri dönüşü denemiş. | Güncelleme günlüğü, gerçek servis ve akış sağlığı. | Geri döndü mesajıyla yetinmeyin; DB/EXE uyumu ve P-D’yi doğrulayın. | S46 |
| `Yayıncı sertifika zinciri güvenilir değil.` · [kaynak](../scripts/Trust-Publisher.ps1#L7) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |
| `Yayıncı güven dosyası korunamadı.` · [kaynak](../scripts/Trust-Publisher.ps1#L13) | Paket bütünlüğü, imza, güven veya yol koruması. | Resmî release, SHA256, manifest ve varsa güvenilir yayıncı. | Doğrulamayı kapatmayın; sağlam doğru paket kullanın. İmzasız prerelease signed updater’a uygun değildir. | S43 |

## Günlük mesajı şablonları

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `Collection failed: {stream}: {ExceptionType} [HTTP ...]` | Toplama turu hata verdi; akış ve varsa Graph status belirleyici. | MonitoringWorker → ilgili stream; DB/Graph ayrımı. | Bu tablodaki exception/HTTP kaynağına geçin; kısmi pencereyi başarılı saymayın. | S13, S14, S15, S16, S17 |
| `Delivery queue unavailable ({Type}); next cycle will retry.` | Kuyruk DB erişimi/timeout; worker sonraki turda tekrar dener. | DeliveryWorker ve PG. | DB nedenini düzeltin; sağlayıcı kabulünden sonra kopma varsa mükerrer ihtimalini inceleyin. | S06, S09, S23 |
| `Notification failed ({Type}); queued for retry` | Mail işi hata verdi. | Teslimat ekranı → error türü → Graph/SMTP. | Kanalı düzeltin; sağlayıcı kabulünü ayrıca doğrulayın. | S20, S21, S23 |
| `Scheduled operations failed ({Type}); will retry` | Lisans/özet/atama zamanlama işi tamamlanamadı. | DeliveryWorker schedule, DB ve ayarlar. | DB/ayar sorununu çözün; kaçan dönem otomatik tam geri üretilecek varsaymayın. | S62 |
| `Panel audit could not be stored ({Type}); trace {Trace}` | API/oturum erişim kaydı DB’ye yazılamadı. | Servis trace ve DB/disk. | Eksik dönemi kaydedin; audit yokluğunu hiç istek gelmedi diye yorumlamayın. | S63 |
| `Panel access audit throttle capacity reached.` | Deny log örnekleme kapasitesi dolu. | PanelAccessRecorder, kaynak trafik ve host logu. | Trafiği/firewall’ı inceleyin; kayıt sayısı bütün denemelerin sayısı değildir. | S53, S63 |
| `Dependency check failed ({Type}); will retry` | Paket kontrolü tamamlanamadı. | DependencyWorker, Kütüphane güncelliği, NuGet/npm/OSV. | Dış erişim/yanıt sorunu; incomplete taramayı temiz kabul etmeyin. | S61 |
| `Request failed ({Type}), trace {Trace}` | API işlenirken iç hata; istemciye 503 ve traceId dönebilir. | Aynı trace, zaman ve işlem yoluyla servis kaydı. | Type’a göre bu tablodaki bileşene ilerleyin; secret içeren body/cookie kaydetmeyin. | S03, S63 |
| `İşlem tamamlanmadı. Ayrıntı: ...operation.log ve error.log.` | Yerel backup/restore çocuk süreci başarısız. | ProgramData/SkyartGuard/recovery/<iş>/operation.log ve error.log. | Asıl mesajı listede arayın; oluşturulmuş yeni hedef kalmış olabilir, kaynağı silmeyin. | S27, S38, S39, S40 |
| `Paket dosyası değişmiş: ... / Manifest dışı dosya: ...` | Hash uyuşmazlığı veya manifest dışı dosya. | Verify-Package ve indirilen paket. | Resmî sağlam paketi doğrulayın; manifest/hash’i elle düzelterek geçmeyin. | S43 |

## Durumlar — hata kodu değildir

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `Unknown / aksiyon` | Graph işleminin sonucu doğrulanamadı. | Olay → aksiyon; Entra accountEnabled/oturum durumu. | Kör tekrar yok; gerçek durumu doğrulayıp yetkili kişi sonucu kaydeder. | S56 |
| `Pending / aksiyon` | Rezervasyon var; sonuç henüz tamamlanmamış veya proses/DB kopmuş olabilir. | Aksiyon zamanı, servis ve Graph tarafı. | Başarısız varsayıp tekrar açmayın. | S56 |
| `Pending / mail` | Gönderilmeyi/yeniden denemeyi bekliyor. | Teslimat ekranı nextAttempt/attempts/error. | Kanal ve kuyruk yaşını kontrol edin. | S20, S23, S25 |
| `Failed / mail` | Kayıtlı başarısız deneme sınırına ulaşmış. | Teslimat ekranı hata türü ve sağlayıcı izi. | Neden giderilmeden toplu tekrar yok. | S20, S21 |
| `Sent / mail` | Sağlayıcı kabul etti; gelen kutusuna teslim garantisi değil. | Exchange/SMTP trace ve alıcı. | Ulaşmadıysa sağlayıcı son durumunu inceleyin. | S22 |
| `Cancelled / mail` | İş iptal edilmiş; restore/eski schedule değişimi dahil olabilir. | Audit, restore veya ayar değişikliği. | Beklenen iptali arıza sanmayın; nedenini doğrulayın. | S41, S42, S62 |
| `Paused / mail` | İş duraklatılmış; örn. lisans izleme kapalı. | Lisans global anahtarı ve schedule. | Kasıtlı mı kontrol edin; toplu SQL ile açmayın. | S62 |
| `Skipped / bağlantı testi` | Test yapılandırılmadığı veya demo olduğu için yapılmadı. | Bağlantı merkezi açıklaması. | Passed saymayın; gerekli gerçek kimliği/kanalı yapılandırın. | S15, S21 |
| `Unverified / Microsoft mail testi` | Gönderim yetkisi henüz gerçek maille doğrulanmadı. | Bağlantı merkezi → test maili. | Yetkili test alıcısına gerçek test ve gelen kutusu doğrulaması. | S22 |
| `VulnerabilityScanComplete=false / eksik rapor` | Bilinen açık taraması tamamlanmadı. | Kütüphane güncelliği errors ve son kontrol zamanı. | 0 bulgu olsa bile temiz sonucu çıkarmayın. | S61 |

## Ek kimlik ve paket uyarıları

| Kod / görülen mesaj | Anlam | Önce nereye bakılır? | İlk aksiyon / tekrar | Senaryo |
|---|---|---|---|---|
| `System.Security.Authentication.AuthenticationException` | TLS güvenli oturum doğrulaması başarısız olabilir. | Sertifika zinciri, DNS/SAN, saat ve ilgili bağlantı. | TLS doğrulamasını kapatmadan zincir/modu düzeltin. | S19, S21, S48 |
| `MailKit.Security.AuthenticationException` | SMTP kimlik doğrulaması reddedilmiş. | SMTP kullanıcı/credential ve sağlayıcı AUTH politikası. | Doğru auth/politikayı kontrol edin; token/parolayı kayda koymayın. | S21 |
| `Yayıncı sertifikası verilmedi. Bu geliştirme paketi imzasızdır; güvenilir güncelleyici kabul etmez.` | Paket üretim uyarısı; tek başına bozuk EXE anlamına gelmez. | Build/package çıktısı ve kullanılan güncelleme yolu. | Mevcut prerelease imzasızdır. Signed ZIP updater korumasını atlamayın; doğrulanmış EXE akışını kullanın. | S43, S46 |
| `Bu uygulama için atanmış bir rolünüz yok.` | Entra ticket doğrulandı ama gerekli uygulama rolü/nesne kimliği koşulu sağlanmadı. | Entra Web enterprise app assignment/roller ve kullanıcı object ID. | Yetkili kullanıcıya doğru rol; bütün personele Admin vermeyin. | S50, S53 |
| `Oturum doğrulanamadı. Yetkinizi IT ile kontrol edin.` | OIDC remote authentication başarısız; mesaj tek başına sağlayıcı kodu içermez. | Entra giriş details; Web app callback/credential ve saat. | AADSTS varsa ilgili satıra gidin; olmayan kodu tahmin etmeyin. | S49, S50, S52 |

## Bağımsız sağlık gözcüsü — RC.8

[Gözcü rehberi](WATCHDOG.md). Bunlar sağlık gösterge adları ve Windows Event Log kimlikleridir; hepsi uygulama exception kodu değildir.

| Kod | Anlam | İlk bakılacak yer | İlk aksiyon | Senaryo |
|---|---|---|---|---|
| `ServiceNotRunning` | Ana servis yok veya duruyor. | Windows hizmetleri ve startup logu. | DB/config/cert nedenini bulun; gözcü otomatik restart yapmaz. | S02, S44 |
| `HttpsUnavailable` | HTTPS/live doğrulanamadı. | Gerçek DNS, TLS, port ve servis. | Sertifika bypass yapmadan bağlantıyı düzeltin. | S19, S48 |
| `ReadinessFailed` | Live açık fakat temel ready koşulu sağlanmıyor. | DB ve toplama/checkpoint. | P-B teşhis ve ilgili kaynak hatası. | S03, S06 |
| `HeartbeatStale` | Özel sağlık dosyası yok/geçersiz/eski veya gelecekte. | HealthReporter, health klasörü ACL ve saat. | Ana servis/file yazma ve NTP durumunu kontrol edin. | S03, S52 |
| `DatabaseUnavailable` | Gözcü için DB metadata testi tamamlanamadı. | PG/uygulama logu ve health probe timeout. | SQLSTATE varsa DB tablosuna geçin; tek başına parola hatası sayılmaz. | S06, S09, S11 |
| `CollectorInactive` | Collector lease sahibi değil. | Tek aktif kurulum ve servis. | İkinci kurulum/lease durumunu doğrulayın. | S05 |
| `CollectionUnhealthy` | Toplama eskidi veya collection error var. | İlgili stream ve Graph hata durumu. | HTTP/credential/zaman aralığı hatasını ayırın. | S13, S15, S17 |
| `DetectionStale` | Analiz turu güncel değil. | MonitoringWorker ve DB. | Kayıt gelmesi tek başına analiz sağlığı değildir; log/kaynak incelemesi. | S03 |
| `DeliveryWorkerStale` | Gönderim turu iki dakikadır tamamlanmadı. | DeliveryWorker ve DB/kuyruk. | Kuyruk/proses hatasını giderin, eski iletileri kör tekrar etmeyin. | S20, S23 |
| `DeliveryUnhealthy` | Mail hata denemesi veya on dakikalık kuyruk gecikmesi. | Teslimat ekranı ve sağlayıcı trace. | Kanalı inceleyin; toparlanma eski Failed mailin teslim edildiği anlamına gelmez. | S20, S21, S23 |
| `DiskSpaceLow` | Uygulama/config disk alanı 1GB veya %5 altı. | ProgramData ve kurulum diski. | Güvenli alan artırma; PG data/WAL dosyalarını silmeyin. | S07, S08 |
| `WatchdogTest` | Yerel yöneticinin açık test bildirimi. | Test komutu ve bağımsız alıcı. | Gelen kutusunu doğrulayın; gerçek arıza veya kalıcı state değişimi değil. | S60 |
| `9101 / SkyartGuardWatchdog` | Gözcü kontrol/config/SMTP/state hatası. | Windows Application ve Task Scheduler. | Bağımsız gözcü profili/SMTP/izin kontrolü; aynı bozuk kanaldan mail beklenmez. | S60 |
| `9102 / SkyartGuardWatchdog` | Gözcü sağlayıcısı alarm/test/toparlanmayı kabul etti. | SMTP sağlayıcı izi ve alıcı. | Gelen kutusunu doğrulayın; son teslim garantisi değildir. | S22, S60 |
| `StatePersistenceFailed` | Gözcü durum dosyası yazılamadı. | Watchdog state dosyası, disk ve ACL. | İlk kontrolde alarm denenir; kalıcı cooldown yokken tekrar olabilir. Disk/izni düzeltin. | S08, S60 |

## Kapsam ve bakım

Toplam **275 karşılaştırma satırı**. Birebir uygulama/script mesajları mevcut kaynaktan çıkarılmıştır; satır bağlantıları sonraki kod değişikliklerinde kayabilir. `{Type}`, dosya adı, süre ve stream gibi alanlar dinamik olabilir. Dış kod tablosu bütün Microsoft/PostgreSQL/SMTP hata evrenini kapsamaz; bulunmayan kod için aynı bileşenin resmî başvurusuna ve gerçek açıklamasına bakılır. Linux/macOS socket ve OS hata numaraları Windows'tan farklı olabilir.

Yeni hatada kayıt şablonu: zaman+saat dilimi, sürüm, bileşen, işlem/yol, HTTP/SQLSTATE/AADSTS veya görülen metin, varsa traceId, tekrar sayısı, son değişiklik, seçilen Sxx ve sonuç. Sır ve kişisel veri içeren payload kopyalamayın. Henüz yalnız türü görünen hatalar için gerekirse sonraki düzeltmede maskeli/strukturize log eklenir; bu çalışma uygulama davranışını değiştirmez.

## Dış kodların resmî başvuruları

- [PostgreSQL 18 SQLSTATE listesi](https://www.postgresql.org/docs/18/errcodes-appendix.html)
- [Microsoft Entra AADSTS kodları](https://learn.microsoft.com/en-us/entra/identity-platform/reference-error-codes)
- [Microsoft Graph hata yanıtları](https://learn.microsoft.com/en-us/graph/errors)
- [SMTP protokol yanıtları — RFC 5321](https://www.rfc-editor.org/rfc/rfc5321)
- [SMTP enhanced status — RFC 3463](https://www.rfc-editor.org/rfc/rfc3463)

PG/Entra/Graph başvurularındaki kodlar liste hazırlanırken karşılaştırıldı. SMTP yanıtının sağlayıcı metni/enhanced code'u teşhiste belirleyicidir; yalnız üç haneli sayı her zaman kesin nedeni vermez.
