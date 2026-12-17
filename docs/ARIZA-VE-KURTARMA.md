# Skyart Guard — Arıza, yedekleme ve kurtarma rehberi

Bu rehber Skyart'ın mevcut mimarisini esas alır: Windows Server 2022 üzerinde tek SkyartGuard servisi, PostgreSQL, Entra/Graph, HTTPS panel ve Microsoft mail / isteğe bağlı SMTP. Şirket içi AD izleme bu kapsama dahil değildir. Buradaki kapsamlı senaryo listesi her olası fiziksel olayı önceden bildiğimiz anlamına gelmez; yeni altyapı bilgileri ve tatbikat sonuçlarıyla güncellenir.

**Etiketler:** `Mevcut` kaynak kodundaki davranıştır; `Düzeltildi` bu çalışmada eklenen korumadır; `Manuel` IT/DBA adımıdır; `Karar` henüz etkinleştirilmemiş politika/altyapı önerisidir. Bir senaryonun yazılması onun fiziksel sunucuda test edildiği anlamına gelmez. Test kanıtları en sonda; kararlar [tek toplu listede](BEKLEYEN-KARARLAR.md).

## Öncelik ve ortak ilk müdahale

- **P0:** Şüpheli ele geçirilme, veri kaybı/bozulması, yanlış toplu hesap kapatma, bütün sunucunun kaybı. IT olay sorumlusu derhal atanır; müdahale yolu sınırlandırılır, kanıt ve sağlam kopya korunur. Sayısal müdahale süresi henüz SLA değildir.
- **P1:** Kayıt akışı, DB, mail veya giriş kanalı çalışmıyor; veri kaybı henüz doğrulanmadı. Akışın hangi andan beri kesik olduğu kaydedilir. Dış sağlık kontrolü gerekir.
- **P2:** Tek ekran/kural/hatırlatma bozuk, depolama/kaynak uyarısı veya planlı bakım. Ana izleme çalışıyor mu ayrıca doğrulanır.

**Olay açılışı:** saat ve saat dilimi, sunucu/sürüm, belirtiler, son başarılı toplama/checkpoint, son geçerli yedek ve son değişiklik kaydedilir. Parola, token, DPAPI çözülmüş metni veya özel anahtar olay kaydına eklenmez. Aynı olay için bir sorumlu ve bir değişiklik kaydı kullanılır.

### P-A — Güvenli duruma alma

Panel erişilebiliyorsa acil durdurmayı açın; otomatik müdahaleyi gözleme alın. Panel erişilemiyor ve yanlış işlem riski varsa yönetici PowerShell'de `Stop-Service -Name SkyartGuard` kullanın. Bu komut **toplama ve uygulama mailini de durdurur**; Entra'daki hesap erişimini kendiliğinden kapatmaz. Microsoft tarafına daha önce gönderilmiş istek geri alınmış sayılmaz. Şüpheli ele geçirilmede yalnız servis durdurmak yeterli değildir: ilgili Entra uygulama yetkilerini/kimlik bilgilerini de olay müdahalesi kapsamında sınırlandırın.

### P-B — Salt okunur teşhis

Sunucuda yönetici PowerShell; gerçek port/hostname'i kurulumdan alın, aşağıdaki örnek URL'yi körlemesine kullanmayın:

```powershell
Get-Service -Name SkyartGuard
Get-Service -Name '*postgres*'
Get-NetTCPConnection -State Listen
Get-PSDrive -PSProvider FileSystem
w32tm /query /status
Get-WinEvent -FilterHashtable @{ LogName='Application'; StartTime=(Get-Date).AddHours(-2) } -MaxEvents 100
```

`Get-WinEvent` kayıtları kurulumun logging sağlayıcısına göre değişir; Application, System, Task Scheduler ve PostgreSQL günlükleri birlikte incelenir. PFX/DPAPI dosyalarını düz metin destek kaydına eklemeyin. HTTPS'i gerçek DNS adı ve güvenilir sertifikayla kontrol edin. Sertifika hatasında doğrulamayı kapatmayın. `/health/live` yalnız proses cevabıdır. `/health/ready` güncel toplama ve DB erişimini ölçer; **mail teslimatı, her akışın veri tamlığı veya hesap müdahalesinin doğruluğu kanıtı değildir**.

Yetkili DBA oturumunda aşağıdaki sorgular salt okunurdur; bağlantı parolasını komut satırına yazmayın:

```sql
SELECT now(), current_database(), current_user;
SELECT version FROM public.schema_versions ORDER BY version DESC LIMIT 1;
SELECT stream, collected_through FROM public.checkpoints ORDER BY stream;
SELECT count(*), min(occurred_at), max(occurred_at) FROM public.signins;
SELECT status, count(*) FROM public.outbox GROUP BY status;
SELECT status, count(*) FROM public.actions GROUP BY status;
SELECT pg_size_pretty(pg_database_size(current_database()));
```

### P-C — Ayrı hedefte kurtarma

[RECOVERY.md](RECOVERY.md) adımlarını uygulayın. Şifreli dosya/parola/tenant/şema/PG ana sürümü doğrulanır; **yeni DB** oluşturulur. Kaynak canlı DB'ye yazılmaz. Kaydı yarıda kalan yeni hedef otomatik silinmez; DBA ancak kimliğini doğrulayıp başka işte kullanılmadığını belirledikten sonra temizlik kararı verir. Kurtarılan DB'de acil durdurma açık, kurallar Observe, eski Pending/Paused mailler Cancelled, eski Pending hesap işlemleri Unknown olur. Bu durum Microsoft'taki gerçek hesap durumunu geri almaz.

Geçiş için eski servis durdurulur; güncel EXE kurulumunda yeni DB seçilir ve runtime izinleri tekrar verilir. İki aktif kurulumla aynı mail/hesap işlemini yürütmeyin. Eski DB ve dosyalar kabul tamamlanana kadar korunur. Şema değişmişse eski EXE'ye kör dosya dönüşü yapılmaz; o EXE ile uyumlu DB/yapılandırma birlikte gerekir.

### P-D — Kabul ve tekrar açma

1. Doğru uygulama sürümü, DB adı, tenant ve PG ana sürümünü doğrulayın.
2. Satır sayıları/zaman aralığı/checkpoint'i yedek anıyla karşılaştırın; yedekten sonraki kayıp pencereyi yazın. Yalnız toplam sayı eşitliği tam adli doğrulama değildir.
3. Entra okuma, HTTPS/DNS, mail bağlantısı ve gerçek test mailini doğrulayın; alıcı gelen kutusu/Exchange iziyle kontrol etsin.
4. Korunan hesaplar, roller, ViewerScopes, alıcılar, lisans/özet ayarları ve acil durdurmayı inceleyin. Eski oturum anahtarlarını canlıya geri koymayın; yeniden giriş isteyin.
5. Gözlemde örnek gerçek kayıt ve güvenli test olayı görünmesini doğrulayın. Tarihsel kayıtların topluca yanlış müdahale üretmediğini ön izlemede kontrol edin.
6. Önce toplama/panel, sonra kontrollü bildirim, en son açıkça uygun bulunan otomatik müdahale açılır. Unknown/Pending işlemleri Entra kontrolü olmadan tekrar çalıştırılmaz.
7. Yeni sağlam yedek alın, olay zaman çizelgesini tamamlayın. Eski hedefin silinmesi ayrı onaylı bakım işidir.

## Yedek stratejisi ve kapsam

- `.sgbackup`: uygulama tabloları + bulunan config.dpapi/PFX/oturum anahtarı dosyaları; parola şifreli, uygulama verisi için noktasal mantıksal yedek. PostgreSQL rol/parolalarını, işletim sistemini, DNS/Entra tenant'ını veya WAL/PITR altyapısını yedeklemez.
- EXE yükseltmesinin dosya/config kopyası **DB yedeği değildir**. VM/RAID/snapshot da tek başına doğrulanmış bağımsız yedek değildir.
- Anahtar/sır kasası: backup parolası, DB migration/runtime bilgileri, Entra Web sırrı, PFX parolaları ve sertifikalar için kontrollü erişim. Yedek parolası yedekle aynı yerde tutulmaz.
- DPAPI makine/Windows bağımlıdır. Sunucu/OS kaybında dosyayı kopyalamak yeterli olmaz; sırlar yeniden girilir. Entra uygulama ayarları, rol atamaları, mail RBAC, CA, DNS/firewall ve kurulum sürümü için sır içermeyen envanter tutulur.
- Öneri: 3 kopya, 2 bağımsız depolama türü/alanı, 1 sunucu dışı, 1 offline/immutable, 0 doğrulanmamış kurtarma sonucu. Bu topoloji **henüz kurulmuş değildir**.
- RPO = kabul edilen veri kaybı penceresi; RTO = kabul edilen hizmete dönüş süresi. Günlük yedek tek başına 1 saat RPO sağlamaz. Graph yeniden toplama bazı kayıtları kurtarabilir; Microsoft saklama sınırı ve kaynak erişimi yüzünden garanti sayılmaz. RPO/RTO ve takvim karar bekliyor.
- Her yedek için kaynak DB/tenant, sürüm/şema, PG ana sürümü, UTC zaman, dosya boyutu, SHA256, kopya konumu ve son gerçek restore sonucu envantere yazılır. Hash transferi kontrol eder; şifre/HMAC ve güvenilir kopyanın yerini almaz.

## Senaryo kataloğu

### Sunucu ve servis

#### S01 — Elektrik kesintisi / sunucu tamamen kapalı (P0)

**Belirti / tespit:** Panel, DB ve aynı makinedeki watchdog birlikte kaybolur.

**Sistemin davranışı:** Mevcut: aynı sunucudaki yazılım kendi elektrik kesintisini bildiremez. Windows yeniden açılışta servis gecikmeli otomatik başlar; başarılı açılacağı garanti değildir.

**IT aksiyonu:** Önce fiziksel güç, UPS ve depolama sağlığını doğrulayın. Tekrarlı zorla aç/kapat yapmayın. Windows/PG kurtarma günlüklerini inceleyin; sağlam sistemse servisi gözlemde açın. Disk hasarında P-C kullanın.

**Kurtarma doğrulaması:** P-D; kesinti boyunca kayıt boşluğunu ve Entra kaynakta hâlâ alınabilir aralığı belgeleyin. Dış izleyici/UPS takvimi karar bekler.

#### S02 — Servis çökmesi / Windows güncellemesi sonrası açılmama (P1)

**Belirti / tespit:** Windows hizmeti Stopped, live erişilemiyor; Application/System kayıtlarında hata var.

**Sistemin davranışı:** Mevcut: SCM 60/120/300 saniye yeniden başlatma aksiyonları yapılandırılır. Düzenli kapanışın failure sayılıp sayılmadığına ve Windows davranışına bağlıdır; sonsuz/garantili yeniden başlatma varsayılmaz.

**IT aksiyonu:** P-B ile ilk hatayı bulun: config, DB, sertifika, izin ve port. Sebep giderildikten sonra bir kez kontrollü başlatın; restart döngüsünü sürekli elle tetiklemeyin.

**Kurtarma doğrulaması:** En az iki başarılı toplama turu, ready ve mail testi. Aynı kök hata tekrar ediyorsa P0/P1 kaydı açık kalır.

#### S03 — Proses açık ama izleme durmuş (P1)

**Belirti / tespit:** live 200; ready 503 veya son toplama/tespit eski, kuyruk büyüyor.

**Sistemin davranışı:** Mevcut: akış eskimesi DB erişilebiliyorsa olay/bildirim üretebilir. ready tek başına bütün fonksiyonların kanıtı değildir.

**IT aksiyonu:** Yalnız yeniden başlatmak yerine akış/checkpoint, Graph, DB ve lease durumunu ayırın. Mail/tespit göstergelerini ayrıca inceleyin. Kilit sorunuysa aktif ikinci kurulum arayın.

**Kurtarma doğrulaması:** Her etkin akış ve tespit zamanı ilerlemeli; mail test sonucu bağımsız doğrulanmalı.

#### S04 — CPU/RAM baskısı / süreç bellekten sonlandırılması (P1)

**Belirti / tespit:** Yanıtlar yavaş, OS kaynak uyarısı veya proses sonlandırma kaydı var.

**Sistemin davranışı:** Mevcut: batch toplama, indeksler ve sayfalama vardır; donanım kapasitesi/OS kill için uygulama garantisi yoktur.

**IT aksiyonu:** P-A ile otomatik müdahaleyi sınırlayın; ağır ön izlemeyi ve eşzamanlı bakım işlerini durdurun. DB sorgu/iş yükü ve disk gecikmesini ölçün. Gerekirse kaynak artırın; korumaları kaldırarak hızlandırmayın.

**Kurtarma doğrulaması:** Normal yükte iki toplama turu, sorgu gecikmesi ve bellek trendi kabul edilebilir olmalı; kapasite eşikleri karar bekler.

#### S05 — İki kopya / iki sunucu aynı veya kopyalanmış DB ile açıldı (P0)

**Belirti / tespit:** Lease hatası, yinelenen mail, iki servis veya beklenmedik Graph işlem kaydı.

**Sistemin davranışı:** Mevcut: aynı DB için advisory lease ikinci collector’ı engeller. Ayrı kopya DB’ler arasında dağıtık kilit yoktur. Düzeltildi: collector kapanışında lease sağlık bayrağı temizlenir.

**IT aksiyonu:** Tek aktif hedefi belirleyin; diğer servisleri durdurun. Restore test ortamında gerçek Graph/mail kimliklerini kullanmayın. Lease oturumunu hangi prosesin tuttuğunu DBA doğrulasın; rastgele backend öldürmeyin.

**Kurtarma doğrulaması:** Bir aktif collector; kesinti sonrası aynı hesap için yinelenen müdahale yok, kuyruğun hangi DB’den gönderildiği açık.

### PostgreSQL ve disk

#### S06 — PostgreSQL durdu / bağlantı reddediliyor (P1)

**Belirti / tespit:** DB bağlantı testi başarısız, panel 503, PG servisi durmuş.

**Sistemin davranışı:** Mevcut: DB olmadan güvenilir yeni kayıt/mail rezervasyonu yapılamaz. Collector lease bağlantısı kaybolursa host güvenli olarak durabilir. Düzeltildi: delivery kuyruğu erişim hatası kendi başına worker’ı fault etmez.

**IT aksiyonu:** Önce PG servisinin gerçek adını bulun, PG günlüğünde kök hatayı giderin. PG hazır olduktan sonra SkyartGuard’ı kontrollü açın. Bağlantı hatasını çözmek için runtime’a admin rolü vermeyin.

**Kurtarma doğrulaması:** Checkpoint son doğrulanmış kayıttan devam etmeli; aynı kaynak kaydı tekrar DB’ye eklenmemeli; P-D uygulanır.

#### S07 — Disk dolması — PG veri/WAL alanı (P0)

**Belirti / tespit:** PG disk hatası, INSERT/COMMIT başarısız, boş alan sıfıra yaklaşıyor.

**Sistemin davranışı:** Mevcut: atomik batch işleminde kayıtlar commit olmadan checkpoint ilerlemez. DB erişim/audit de bozulabilir; uygulama boş alanı kendiliğinden artırmaz.

**IT aksiyonu:** Ağır işleri durdurun, yetkili DBA ile alan açın/genişletin. PG data, WAL veya transaction dosyalarını elle silmeyin; pg_resetwal kullanmayın. Yalnız güvenli teşhis sonrası ilgisiz geçici/döküm dosyalarını yönetin.

**Kurtarma doğrulaması:** PG sağlığı, kalıcı boş alan payı ve başarılı yazma; kayıp/pending işlem durumu kontrol edilir. Şüpheli bozulmada P-C.

#### S08 — Disk dolması — uygulama/yedek çalışma alanı (P1)

**Belirti / tespit:** ZIP/şifreleme/anahtar yazımı hata verir; C: veya hedef dolu.

**Sistemin davranışı:** Düzeltildi: doğrulanmamış çıktı son yedek adına taşınmaz; normal hata iptalinde uygulamanın oluşturduğu geçici dosyalar temizlenir. Zorla proses öldürmede kalıntı olabilir.

**IT aksiyonu:** Devam eden işi belirleyin, canlı geçici dosyayı silmeyin. Güvenli biçimde yer açın veya DBA’nın farklı diskli yedek yöntemini kullanın; sihirbazın çalışma alanı ProgramData’dadır. Son eski sağlam yedeği koruyun.

**Kurtarma doğrulaması:** Yeni yedek oluşmalı ve ayrı hedefte açılmalı; .partial dosyası sağlam yedek olarak envantere alınmamalı.

#### S09 — DB kilitlenmesi / bağlantı havuzu dolması / timeout (P1)

**Belirti / tespit:** İstekler timeout, pg_stat_activity’de uzun transaction/lock wait.

**Sistemin davranışı:** Mevcut: SQL timeout ve transaction rollback uygulanır; her timeout uzaktaki işlemin yapılmadığını göstermez.

**IT aksiyonu:** DBA bloklayan transaction ve bakım işini belirlesin. Kök sebep bulunmadan tüm bağlantıları sonlandırmayın veya pool sınırını sınırsız artırmayın. Uzun snapshot/backup ve yoğun sorguları sıraya alın.

**Kurtarma doğrulaması:** Kilit kalkmış, yeni işlemler commit oluyor, açık/pending hesap işlemleri Entra ile doğrulanmış olmalı.

#### S10 — DB bozulması / disk I/O hatası (P0)

**Belirti / tespit:** PG checksum/I/O hatası veya crash recovery tamamlanamıyor.

**Sistemin davranışı:** Mevcut: uygulama bozuk PG dosyalarını onarmaz. Mantıksal yedek, yalnız alınabildiği ve doğrulandığı veri kadar güvenilirdir.

**IT aksiyonu:** P-A; diski ve PG loglarını koruyun. DBA/depolama ekibiyle teşhis edin. Çalışan tek veri kopyasında onarım denemesi yapmayın; sağlam yedekten ayrı sunucu/hedefte P-C.

**Kurtarma doğrulaması:** Kayıt kapsamı, checksum/depolama sağlığı ve P-D. Kayıp aralık açıkça raporlanır; sayı eşitliği tek başına yeterli değildir.

#### S11 — DB parolası/rolü/izinleri yanlış veya süresi değişti (P1)

**Belirti / tespit:** Authentication/permission denied; migration history veya tablolar okunamıyor.

**Sistemin davranışı:** Mevcut: üretimde ayrıcalıklı runtime rolü reddedilir. Migration ve runtime ayrı kimliktir.

**IT aksiyonu:** Doğru rol ve hedef DB’yi doğrulayın; parolayı kurulumla güncelleyin. Migration gerekiyorsa sahibi rolünü kullanın; runtime’a CREATE/owner/superuser vermeyin. PFX/DPAPI içeriğini elle metin düzenlemeyin.

**Kurtarma doğrulaması:** Runtime sınırlı haklarla başlar; ayar/okuma/kayıt çalışır; şema değiştirme veya audit silme hakkı verilmemiştir.

#### S12 — Retention/temizlik çalışmadı veya veri beklenenden hızlı büyüdü (P2)

**Belirti / tespit:** DB boyutu ve eski kayıtlar artıyor; cleanup hatası var.

**Sistemin davranışı:** Mevcut: saatlik, sınırlı parça temizliği vardır; yüksek üretim hızında bir tur bütün eski veriyi bitirmeyebilir.

**IT aksiyonu:** Saklama ayarlarını, cleanup yetkisini, üretim hızını ve disk trendini inceleyin. Yüksek miktar toplu DELETE/VACUUM FULL çalıştırmadan DBA planı yapın. Saklama sürelerini izinsiz kısaltmayın.

**Kurtarma doğrulaması:** Büyüme dengelenmeli, gerekli kayıtlar korunmalı, sorgu süreleri izlenmeli. Yedek kopyalarının ayrı saklama politikası karar bekler.

### Kaynak ve ağ

#### S13 — İnternet/Graph erişimi kesildi (P1)

**Belirti / tespit:** Graph timeout, hiçbir yeni bulut kaydı yok; panel yerelde açılabilir.

**Sistemin davranışı:** Mevcut: hata/bekleme, akış eskimesi uyarısı; başarılı kaydetme olmadan checkpoint ilerlemez. Ana mail aynı ağ/servise bağlıysa çalışmayabilir.

**IT aksiyonu:** Şirket DNS, dış HTTPS 443, proxy/firewall ve Microsoft durumunu kontrol edin. Otomatik yanıtların eski veriye dayanması riskini P-A ile sınırlayın. Alternatif haberleşmeyi uygulama dışında kullanın.

**Kurtarma doğrulaması:** Bağlantı dönünce checkpoint ve kapsanan tarih aralığı ilerlemeli; Graph saklama sınırı yüzünden alınamayan pencere ayrıca yazılmalı.

#### S14 — Graph 429 / hız sınırı (P1)

**Belirti / tespit:** GraphFailure HTTP 429; Retry-After veya gecikme görülür.

**Sistemin davranışı:** Mevcut: akış için Retry-After/PollSeconds sınırlarıyla bekleme uygulanır; kısmi sayfa sonuçları commit edilmez.

**IT aksiyonu:** Elle collect düğmesine art arda basmayın. İkinci kurulum/başka uygulama trafiğini ve poll ayarını inceleyin. Microsoft önerilen hızına uygun kademeli yük kullanın.

**Kurtarma doğrulaması:** 429 azalıp checkpoint ilerlemeli; hem olay sayıları hem veri penceresi doğrulanmalı, yalnız proses yeşil olması yetmez.

#### S15 — Graph 401/403 / Entra izinleri kaldırıldı (P1)

**Belirti / tespit:** Token/403 hatası, bazı akışlar veya mail çalışmıyor.

**Sistemin davranışı:** Mevcut: ilgili akış hata verir; eksik yetkiyi uygulama kendiliğinden genişletmez.

**IT aksiyonu:** Web/Collector/Response uygulamalarını ayırarak kontrol edin: doğru tenant/client, sertifika, consent ve mail RBAC kapsamı. Sadece gerekli izni düzeltin; Global Admin veya sınırsız Mail.Send vererek geçiştirmeyin.

**Kurtarma doğrulaması:** En az bir gerçek kayıt ve dar kapsamlı test maili; Response için üretim hesabında gelişigüzel disable testi yapılmaz.

#### S16 — Graph 5xx / Microsoft hizmet kesintisi (P1)

**Belirti / tespit:** Birden çok istemcide Microsoft hata döner; yerel DB sağlıklı.

**Sistemin davranışı:** Mevcut: kontrollü tekrar ve hata kaydı; sağlayıcının iyileşme zamanı garanti edilemez.

**IT aksiyonu:** Microsoft hizmet durumunu ve hata zamanını kaydedin. Yerel kurulumu gereksiz yeniden kurmayın. Geciken uyarılar için IT’ye mevcut bağımsız kanaldan bilgi verin.

**Kurtarma doğrulaması:** Sağlayıcı düzelince geri dolum ve mail kuyruğu incelenir; eksik döneme ait kaynak mevcudiyeti doğrulanır.

#### S17 — Sayfalama yarıda kaldı / bozuk yanıt / yanlış tenant veya zaman (P1)

**Belirti / tespit:** Bir sayfa alındıktan sonra hata; source range/tenant doğrulaması başarısız.

**Sistemin davranışı:** Mevcut: sayfalama tamamlanmadan batch commit edilmez; tenant/zaman dışı kayıtlar reddedilir.

**IT aksiyonu:** Kaynak hata türünü ve pencereyi belirleyin. Başarısız pencereyi yeniden alın; doğrulamayı kaldırmayın. Beklenmeyen nextLink/redirect veya tenant bulgusu varsa güvenlik olayı açın.

**Kurtarma doğrulaması:** Başarılı tam batch ve tekil ID’lerle tekrar kayıt engeli; checkpoint doğrulanmış son noktaya ilerler.

#### S18 — Uzun kesinti / Graph saklama süresini aşan boşluk (P0)

**Belirti / tespit:** Checkpoint çok eski, eski sorgular boş veya erişilemez; yeni kayıtlar gelebiliyor.

**Sistemin davranışı:** Mevcut: kaynak boş dönmesini, geçmişte gerçekten olay yoktu diye kesin kanıtlayamaz. Microsoft saklama süresini uygulama uzatamaz.

**IT aksiyonu:** Eksik aralığı kaynak lisansı/saklama/diğer SIEM-export kaynaklarıyla karşılaştırın. Bilinmeyen dönemi kayıpsız diye işaretlemeyin. Başka dışa aktarım varsa kontrollü veri eşleştirme planı yapın.

**Kurtarma doğrulaması:** Alınan ve kalıcı eksik dönem ayrı raporlanır. Geri dolum süresi ve kayıp kabulü karar listesine göre yönetilir.

#### S19 — DNS/proxy/TLS denetimi/firewall değişikliği (P1)

**Belirti / tespit:** Bir FQDN çözülmüyor, sertifika zinciri değişmiş veya Graph/SMTP engelli.

**Sistemin davranışı:** Mevcut: TLS/host doğrulaması başarısız bağlantıyı reddeder; Graph yönlendirmeleri kapalıdır.

**IT aksiyonu:** Hangi aşamanın bozulduğunu ayırın: DNS, TCP, TLS, kimlik, uygulama. Onaylı proxy/CA zincirini kurum politikasıyla düzeltin. Sertifika doğrulaması veya firewall’ı topluca kapatmayın.

**Kurtarma doğrulaması:** Gerçek hostname ile doğrulanan HTTPS; sabit dış kaynaklara bağlantı; Entra/Graph/mail testleri.

### Mail ve bildirim

#### S20 — Microsoft mail kanalı çalışmıyor (P1)

**Belirti / tespit:** Outbox Pending/Failed artar, Graph sendMail başarısız.

**Sistemin davranışı:** Mevcut: artan aralıklarla en fazla 8 kayıtlı başarısız deneme, sonra Failed. Sağlayıcı kabulü DB’ye yazılamazsa bu sayaç sınırı garanti değildir. Yedek SMTP’ye otomatik yönlendirme yoktur.

**IT aksiyonu:** Mail RBAC/sender/tenant/Graph durumunu kontrol edin. IT’ye bağımsız kanaldan haber verin. Kuyruğu topluca sıfırlamayın; düzelen kanalın etkisini test mailiyle doğrulayın.

**Kurtarma doğrulaması:** Test maili gelen kutusunda doğrulanır; Failed işleri yeniden bildirme kararı sorumlu tarafından, olay kimliğiyle kontrollü verilir.

#### S21 — SMTP kimliği, portu veya TLS sertifikası yanlış (P1)

**Belirti / tespit:** Backup kanal testinde TLS/auth hatası.

**Sistemin davranışı:** Mevcut: ana uygulama 587 STARTTLS / 465 TLS destekler; ayrı PowerShell watchdog yalnız 587 STARTTLS destekler. Düzeltildi: watchdog bunu açıkça denetler ve timeout sınırı vardır.

**IT aksiyonu:** Doğru sağlayıcı/port/kimlik ve güvenilir zinciri düzeltin. Watchdog için 587 sağlayın; port 25/açık metin veya sertifika bypass açmayın.

**Kurtarma doğrulaması:** Uygulama ve watchdog ayrı ayrı gerçek maille doğrulanır; tek test diğer bileşenin çalıştığını kanıtlamaz.

#### S22 — Sağlayıcı kabul etti ama alıcıya ulaşmadı (P1)

**Belirti / tespit:** Sent görünür fakat kullanıcı gelen kutusunda mail yok.

**Sistemin davranışı:** Mevcut: Sent sağlayıcı kabulünü gösterir; son gelen kutusu/okundu garantisi değildir.

**IT aksiyonu:** Exchange message trace, spam/karantina, recipient adresi, transport kuralı ve bağımsız SMTP durumunu inceleyin. Aynı maili art arda tekrar göndermeyin.

**Kurtarma doğrulaması:** Alıcı/trace ile son durum belirlenir; kritik olay için telefon gibi bağımsız yol kullanılır ve olay kaydına yazılır.

#### S23 — Mail gönderildi; DB onayı veya proses kapanışı belirsiz (P1)

**Belirti / tespit:** Sağlayıcı izi var, outbox hâlâ Pending veya işlem sırasında DB koptu.

**Sistemin davranışı:** Mevcut: exactly-once mail garantisi yoktur; yeniden denemede mükerrer mail mümkündür. Düzeltildi: queue DB hatası worker’ı kendi başına düşürmez; bu durum logda açıklanır.

**IT aksiyonu:** İleti/olay kimliği, alıcı ve zamanla sağlayıcı izini eşleştirin. Pending’i körlemesine topluca tekrar açmayın veya silmeyin; DBA ile hangi iletinin kabul edildiğini doğrulayın.

**Kurtarma doğrulaması:** Tekrarlı iletiler olay kimliğiyle ayırt edilmiş olmalı; mail kaybı/tekrar sayısı olay kaydına yazılır.

#### S24 — Yanlış alıcı / yetkisiz kişiye ayrıntı gönderimi (P0)

**Belirti / tespit:** Beklenmeyen kullanıcı mail alıyor veya yönetici kapsamı yanlış.

**Sistemin davranışı:** Mevcut: kapsamlı route bütün olay hesaplarının scope içinde olmasını ister; global olay scoped alıcıya gönderilmez. Admin yanlış kapsam tanımlayabilir.

**IT aksiyonu:** Gönderimi/ilgili route’u durdurun; kuyruktaki bekleyen ilgili iletileri DBA eşliğinde değerlendirin. Gönderilmiş mail geri alınmış varsayılmaz. Etkilenen veri ve alıcıları güvenlik olayı olarak kaydedin.

**Kurtarma doğrulaması:** Sahte/verisiz test olaylarıyla scope ve adresler yeniden doğrulanır; gerçek hassas kayıt test amacıyla dışarı gönderilmez.

#### S25 — Kuyruk taşması / bildirim fırtınası (P1)

**Belirti / tespit:** Çok sayıda Pending; sürekli aynı olay veya hatalı eşik.

**Sistemin davranışı:** Mevcut: olay cooldown/dispatch dedup, turda 30 mail sınırı vardır; genel disk/sağlayıcı kota garantisi yoktur.

**IT aksiyonu:** Kök sebep kuralını gözleme alın/ilgili bildirim route’unu kontrollü sınırlayın. Kritik olayları kaybetmeden aynı olayı tek sorumluya özetleyin. Kayıtları silerek kuyruğu gizlemeyin.

**Kurtarma doğrulaması:** Kuyruk yaşı azalmalı; örnek kritik mail teslim edilmeli; eşik değişiklikleri audit’te olmalı.

### Yedek üretimi

#### S26 — Hiç yedek yok / otomatik takvim var sanılıyor (P0)

**Belirti / tespit:** Son doğrulanmış .sgbackup ve restore kanıtı bulunamıyor.

**Sistemin davranışı:** Mevcut: sihirbaz elle çalıştırılır; uygulama kendiliğinden zamanlanmış/offsite/immutable yedek oluşturmaz.

**IT aksiyonu:** Sistem sağlıklıysa şimdi manuel yedek ve ayrı hedef restore provası yapın. EXE rollback klasörünü veya RAID’i DB yedeği saymayın. Kalıcı otomasyon kararı alınana kadar sorumlu elle kontrol eder.

**Kurtarma doğrulaması:** Şifreli dosya, ayrı kopya, kasada parola ve test restore sonucu mevcut olmalı. Otomatik takvim kararı henüz kurulmuş sayılmaz.

#### S27 — Yedek sırasında servis durdu ve iş yarıda kaldı (P1)

**Belirti / tespit:** Sihirbaz kapandı, proses öldü, elektrik kesildi; servis Stopped kalmış.

**Sistemin davranışı:** Mevcut: normal finally yolu eski Running servisini yeniden açmayı dener. Hard kill/elektrik kesintisinde finally çalışacağı garanti değildir.

**IT aksiyonu:** Aktif backup/restore prosesini ve recovery.lock sahibini belirleyin; devam eden işi bozmayın. İş sonlandıysa eski sağlam yedeği koruyup PG/servis sağlığını denetleyin ve kontrollü başlatın.

**Kurtarma doğrulaması:** Son adla yayınlanmış yeni yedeği ve P-D’yi doğrulayın. .partial dosyası başarı kanıtı değildir.

#### S28 — Şifreleme/son doğrulama hata verdi (P1)

**Belirti / tespit:** İşlem başarısız, yeni son dosya yok veya .partial kalıntısı var.

**Sistemin davranışı:** Düzeltildi: çıktı rastgele .partial adına yazılır, HMAC/parola turu doğrulanınca atomik olarak son ada taşınır; mevcut son dosya üzerine yazılmaz.

**IT aksiyonu:** Disk/izin/hata günlüğünü inceleyin; eski sağlam dosyayı koruyun. Proses bitmeden geçici dosyaya dokunmayın. Yeni adla tekrar deneyin; hata veren çıktıyı sağlam envantere eklemeyin.

**Kurtarma doğrulaması:** Ayrı hedefte gerçek açma ve kayıt kapsamı doğrulanmalı; yalnız dosyanın varlığı yeterli değildir.

#### S29 — Hedef ağ diski/USB kopması veya ACL hatası (P1)

**Belirti / tespit:** Kopyalama yarıda kaldı, hedef kayboldu, erişim reddedildi.

**Sistemin davranışı:** Mevcut: tam doğrulanmayan çıktı başarı sayılmaz. SMB/harici disk dayanıklılığı ve immutable saklama uygulama tarafından sağlanmaz.

**IT aksiyonu:** Hedefin gerçekten takılı ve doğru konum olduğunu doğrulayın. Local korumalı dosyayı bağımsız kopyaya aktarın; yer açmak için tek sağlam kopyayı silmeyin. Parolayı aynı paylaşıma koymayın.

**Kurtarma doğrulaması:** Kaynak/hedef boyut+hash aynı; hedef kopyadan decrypt/restore denemesi başarılı; ACL yetkisiz kullanıcıya kapalı.

#### S30 — Aynı ad veya aynı çalışma dizini tekrar kullanıldı (P2)

**Belirti / tespit:** Var olan yedek/staging dosyası nedeniyle işlem reddi.

**Sistemin davranışı:** Mevcut: son dosya CreateNew/Move overwrite=false ile korunur. Düzeltildi: önceden var olan backup.zip/restore.zip dosyası hata temizliğinde silinmez.

**IT aksiyonu:** Yeni dosya adı ve yeni korumalı çalışma dizini kullanın. Kilidi atlamayın; dosyanın hangi işten kaldığını belirlemeden silmeyin.

**Kurtarma doğrulaması:** Eski dosyanın hash’i korunmuş, yeni yedek bağımsız adla doğrulanmış olmalı.

#### S31 — Yedek çok eski / yanlış saat / uzun süren snapshot (P1)

**Belirti / tespit:** Dosya tarihi yeni görünse de iç manifest/checkpoint eski, backup çok uzun sürüyor.

**Sistemin davranışı:** Mevcut: tek repeatable-read snapshot tutarlılık sağlar; uzun süreli snapshot DB kaynaklarını etkileyebilir. Dosya mtime tek başına yedek anı değildir.

**IT aksiyonu:** Manifest UTC, veri zamanları, kaynak DB ve checkpoint’i karşılaştırın. Yoğun bakım ile eşzamanlı büyük backup çalıştırmayın; boyut/uzama trendine göre DBA kapasite planı yapın.

**Kurtarma doğrulaması:** Hedef RPO’ya uygun gerçek snapshot anı ve restore testi. Süre/kapasite sınırları karar listesine bağlıdır.

### Yedek kaybı ve uyumluluk

#### S32 — Yedek parolası kayıp veya yanlış (P0)

**Belirti / tespit:** HMAC/parola doğrulaması başarısız, açma yapılamıyor.

**Sistemin davranışı:** Mevcut: arka kapı/sıfırlama yoktur; dosya değiştirilmişse de aynı güvenli hata dönebilir.

**IT aksiyonu:** Kasayı ve doğru dosya-parola eşleşmesini kontrol edin. Dosyayı/başlığını değiştirmeyin. Başka doğrulanmış nesli deneyin. Kaynak çalışıyorsa yeni parolayla yeni yedek alın; kaynak yok ve başka kopya yoksa kurtarılamayabilir.

**Kurtarma doğrulaması:** En az bir doğru kopya açılır ve P-D geçer; kaybolan parola için erişim/kasa süreci düzeltilir.

#### S33 — Dosya bozuk, kesilmiş veya değiştirilmiş (P0)

**Belirti / tespit:** Boyut/hash farklı, decrypt/HMAC başarısız veya arşiv hatası.

**Sistemin davranışı:** Mevcut: bütünlük hatasında import başlamaz; doğrulamayı atlama seçeneği yoktur.

**IT aksiyonu:** Dosyayı kanıt olarak koruyun, bağımsız kopyayı ve önceki nesli karşılaştırın. Şüpheli paylaşımı izole edin; aktarımı güvenilir kaynaktan yeniden yapın.

**Kurtarma doğrulaması:** Yeni doğrulanmış dosya ayrı hedefe açılır; bozulmanın kaynağı belirlenmeden aynı hedefe güvenilmez.

#### S34 — Yanlış tenant, şema veya PostgreSQL ana sürümü (P1)

**Belirti / tespit:** Uyumluluk kontrolü restore’u reddeder.

**Sistemin davranışı:** Düzeltildi: yeni manifest kaynak PG ana sürümünü taşır ve hedef eşleşmesi DB oluşturulmadan kontrol edilir. RC.6 format-1 yalnız PG18 hedefe kabul edilir; schema/tenant kontrolü sürer.

**IT aksiyonu:** Doğru şirket ve aynı PG ana sürümlü izole hedef kurun. Sürüm geçişini DBA’nın desteklenen mantıksal migration yöntemiyle planlayın; manifesti elle değiştirerek zorlamayın.

**Kurtarma doğrulaması:** Doğru tenant, schema ve sürümde P-C/P-D. Farklı ana sürüme geçiş ayrı değişiklik kaydıdır.

#### S35 — Arşivde beklenmeyen yol / SQL ekleme denemesi (P0)

**Belirti / tespit:** Manifest, yinelenen girdi veya dosya yolu doğrulaması reddedilir.

**Sistemin davranışı:** Mevcut: sabit tablo binary COPY; yedekten SQL çalıştırılmaz. Beklenmeyen yollar ve tekrar girdileri reddedilir.

**IT aksiyonu:** Dosyayı üretimden ayırın ve kaynağını inceleyin. Arşivi elle düzeltip import etmeyin. Güvenilir önceki yedeği kullanın; parola ele geçirilmişse yeni yedek anahtarı/nesli oluşturun.

**Kurtarma doğrulaması:** Güvenilir kaynak ve temiz ayrı hedef; şüpheli dosyanın üretim üzerinde hiç çalıştırılmadığı doğrulanır.

#### S36 — Sunucu/Windows yeniden kuruldu; DPAPI açılamıyor (P0)

**Belirti / tespit:** Aynı dosyalar taşınmış olsa da config/PFX parolaları kullanılamıyor.

**Sistemin davranışı:** Mevcut: LocalMachine DPAPI yeni OS’ye dosya kopyalamayla taşınabilir kabul edilmez. Backup parolası DPAPI iç sırlarını yeni makinede otomatik açmaz.

**IT aksiyonu:** Temiz Windows/PG kurun, rolleri yeniden oluşturun; kasadaki Entra/DB/PFX/SMTP sırlarını setup’a yeniden girin. DB’yi ayrı hedefe alın. Eski oturum anahtarlarını etkinleştirmeyin.

**Kurtarma doğrulaması:** Yeni host/DNS/TLS ve yeniden giriş, Graph/mail testleri, P-D. Sır kasası yoksa ilgili sır/sertifika Entra/sağlayıcıdan yenilenir.

### Geri yükleme ve geçiş

#### S37 — Hedef DB zaten var veya yanlış hedef seçildi (P1)

**Belirti / tespit:** CREATE DATABASE reddi veya hedef adında karışıklık.

**Sistemin davranışı:** Mevcut: otomatik DROP/overwrite yok; kaynak ve aynı adminDatabase hedefi reddedilir.

**IT aksiyonu:** Yeni açık isim seçin. Var olan DB’yi boş sanıp silmeyin. DBA doğru sunucu/DB/owner eşlemesini doğrulasın; başarısız denemenin bıraktığı hedefi ayrı değerlendirip karar versin.

**Kurtarma doğrulaması:** Kaynak DB aynı, yeni hedefin kimliği ve kaydı doğru; yalnız yeni hedef test edilir.

#### S38 — DB oluşturuldu; veri aktarımı yarıda kesildi (P1)

**Belirti / tespit:** Yeni hedef var fakat işlem başarısız; elektrik/bağlantı kesilmiş.

**Sistemin davranışı:** Mevcut: migration+COPY+güvenli başlangıç bir transaction’dadır; commit olmamış veri geri alınır, oluşturulmuş DB kalabilir. Canlı hedef değiştirilmez.

**IT aksiyonu:** Yeni hedefe servis bağlamayın. Commit/restore audit marker ve tablo durumunu DBA kontrol etsin. Başka yeni isimle temiz tekrar yapın; yarım hedefe kaldığı yerden SQL eklemeyin.

**Kurtarma doğrulaması:** Tam restore ve güvenli başlangıç marker’ı; eski DB’nin değişmediği ve hedefin tek başarılı işlemden geldiği doğrulanır.

#### S39 — DB restore başarılı; yerel dosya çıkarma başarısız (P1)

**Belirti / tespit:** DB commit olmuş olabilir fakat local/PFX dosya işlemi hata verdi.

**Sistemin davranışı:** Mevcut: DB commit’i yerel dosya sistemiyle atomik değildir; sihirbaz başarısız gösterebilir. Canlı bağlantı yine otomatik değiştirilmez.

**IT aksiyonu:** Hedefi incelemeden silmeyin. DB restore marker, satırlar ve emergencyStop’u kontrol edin; disk/ACL/PFX ihtiyacını giderin. Gerekiyorsa yeni isimle tüm restore’u tekrarlayın; eksik dosyayla otomasyonu açmayın.

**Kurtarma doğrulaması:** DB ve sertifika/yapılandırma birlikte P-D geçmeli. Sadece DB’nin varlığı tamamlandı sayılmaz.

#### S40 — Owner/DB oluşturma/runtime grant yetkisi eksik (P1)

**Belirti / tespit:** CREATE/SET ROLE/grant veya başlangıçta permission denied.

**Sistemin davranışı:** Mevcut: DBA hesabı DB oluşturabilmeli ve schema-owner rolüne geçebilmeli; runtime owner olamaz. Roller ve ACL’ler app yedeğiyle taşınmaz.

**IT aksiyonu:** DBA doğru migration rolünü oluştursun/doğrulasın, yetkili kurtarmayı yapsın. EXE setup yeni hedefin runtime grant’lerini versin. Runtime’ı postgres hesabıyla değiştirerek geçiştirmeyin.

**Kurtarma doğrulaması:** Runtime kısıtlı haklarla P-D’yi geçer; schema-owner/migration parolası uygulama config’ine kalıcı yazılmaz.

#### S41 — Eski yedek yeni olayları ve ayarları kaybettiriyor (P0)

**Belirti / tespit:** Restore sonrası son olay/atama/kural, lisans yenilendi bilgisi veya audit eksik.

**Sistemin davranışı:** Mevcut: snapshot sonrası değişiklikler yedekte yoktur; Entra’dan her uygulama ayarı/audit geri üretilemez. Eski bekleyen mailler iptal edilir.

**IT aksiyonu:** RPO farkını çıkarın. Kaynak hâlâ varsa salt okunur koruyun ve DBA ile kayıt/ayar uzlaştırması planlayın. Lisans yenilemelerini satın alma kayıtlarıyla, hesap durumlarını Entra’yla kontrol edin.

**Kurtarma doğrulaması:** Eksik dönem/kayıtlar açık; yanlış eski lisans maili/aksiyon gönderilmediği ve yeni kuralların yetkili biçimde gözden geçirildiği doğrulanır.

#### S42 — Kurtarılan sistemden yanlışlıkla gerçek mail/aksiyon çıktı (P0)

**Belirti / tespit:** Test hedefi gerçek Microsoft kimlikleriyle açıldı veya iki DB aktif.

**Sistemin davranışı:** Mevcut: restore emergencyStop+Observe ve eski kuyruk iptali sağlar. Gelecekte yeni üretilen digest/lisans/güncelleme maili ayrıca oluşabilir; bütün gelecek maili kapatma garantisi yoktur.

**IT aksiyonu:** Test/ikincil servisi durdurun. Testte ayrı sandbox tenant/mail veya ağ seviyesinde çıkış engeli kullanın. Gönderilmiş mail/Graph işlemini sağlayıcıda doğrulayın; geri alındığını varsaymayın.

**Kurtarma doğrulaması:** Tek üretim yolu ve ayrı test kimlikleri; P-D. Yeni mailin hangi koşulda açılacağı sorumlu onayıyla belgelenir.

### Güncelleme ve kurulum

#### S43 — İndirme yarım veya paket/hash uyuşmuyor (P1)

**Belirti / tespit:** SHA256/paket manifest kontrolü hata veriyor.

**Sistemin davranışı:** Mevcut: paket doğrulama uyumsuz payload’ı reddeder. Güncel EXE imzasız prerelease; hash aynı güvensiz kaynaktan gelirse yayıncı kimliğini tek başına kanıtlamaz.

**IT aksiyonu:** Resmî GitHub release ve güvenilir kanal üzerinden paketi yeniden alın. Çalıştırmadan hash/kaynağı karşılaştırın. Antivirüs veya bütünlük kontrolünü kapatarak devam etmeyin.

**Kurtarma doğrulaması:** Doğru release/commit ve tutarlı dosya; imzalı yayıncı sertifikası kararı ayrıca bekler.

#### S44 — Setup kapatıldı/UAC reddedildi/yarım kurulum (P1)

**Belirti / tespit:** Dosyalar veya kaldırma kaydı var, yapılandırma tamamlanmadı; servis yok veya başlamıyor.

**Sistemin davranışı:** Mevcut: EXE yapılandırma başarı işaretini kontrol eder; Windows kayıt/dosyalarının oluşması başarılı servis kurulumu kanıtı değildir.

**IT aksiyonu:** Aynı/güncel güvenilir EXE’yi yönetici olarak yeniden açın; önceki config/PFX ve DB’yi koruyun. Hangi aşamanın bittiğini setup/servis logundan bulun; yanlışlıkla boş DB seçmeyin.

**Kurtarma doğrulaması:** Doğru config ve runtime rolüyle iki tur toplama, ready, gerçek mail; P-D.

#### S45 — Migration başarısız veya EXE/DB şeması uyuşmuyor (P0)

**Belirti / tespit:** Database migration required veya migration SQL/izin hatası.

**Sistemin davranışı:** Mevcut: migration transaction ve sürüm denetimi vardır; yeni şemaya eski EXE dosyalarını kopyalamak desteklenen rollback değildir.

**IT aksiyonu:** P-A; son migration logu, version ve doğru migration rolünü inceleyin. Başarısız transaction’ı doğrulayın. Yeni paketi düzeltip ilerlemek veya uyumlu eski DB+EXE’yi ayrı hedefe almak arasında DBA ile karar verin.

**Kurtarma doğrulaması:** Uygulama/DB/config sürüm üçlüsü uyumlu, kayıt kaybı belgeli ve P-D başarılı.

#### S46 — Yeni sürüm açıldı fakat davranış bozuk / geri dönüş (P1)

**Belirti / tespit:** Ready yeşil olabilir ama UI, mail veya analiz bozuk.

**Sistemin davranışı:** Mevcut: legacy ZIP updater aynı şemada sağlık kontrolüyle dosya dönüşü yapabilir; EXE kurulumunda bunun otomatik tam DB rollback olduğu varsayılmaz.

**IT aksiyonu:** Gözleme geçin, önceki dosya/config ve bağımsız DB yedeğini doğrulayın. Aynı şema güvenli paket düzeltmesi tercih edin; eskiye dönüşte sürüm engelini atlamayın, uyumlu testli kurtarma planı kullanın.

**Kurtarma doğrulaması:** Önceki ve sonraki örnek olay sonuçları karşılaştırılır; mail/aksiyon ve P-D. Down-grade yöntemi ayrı bakım kararıdır.

#### S47 — Kaldırma / yanlışlıkla servis silinmesi (P1)

**Belirti / tespit:** Servis, firewall/watchdog kaldırılmış; DB ve ProgramData kalmış olabilir.

**Sistemin davranışı:** Mevcut: uninstaller DB/korumalı ayarları bilerek tutar. Servisin silinmesi hassas verilerin tamamen silindiği anlamına gelmez.

**IT aksiyonu:** Aynı/güncel EXE ile mevcut config ve doğru DB’yi kullanarak yeniden kurun. Tam veri imhası isteniyorsa DBA ve güvenlik ekibi ayrı retention/yedek imha planı uygulasın.

**Kurtarma doğrulaması:** Mevcut olaylar/ayarlar korunmuş ve P-D başarılı; tam silme iddiası yedekler dahil doğrulanmadan yapılmaz.

### Güvenlik ve kimlik

#### S48 — HTTPS sertifikası bitti / yanlış hostname / port dolu (P1)

**Belirti / tespit:** Tarayıcı TLS uyarısı, bind hatası veya farklı servisten yanıt.

**Sistemin davranışı:** Mevcut: TLS ve port kontrolleri vardır; sistem otomatik boş porta kaçmaz ve TLS’i kapatmaz.

**IT aksiyonu:** Gerçek DNS/SAN, zincir, özel anahtar, servis ACL ve saati kontrol edin. Güvenilir yeni PFX’i setup’la uygulayın. Port sahibini belirleyin; rastgele prosesi öldürmeyin. Port değişirse OIDC redirect/DNS/firewall/watchdog’u birlikte güncelleyin.

**Kurtarma doğrulaması:** Gerçek isim/portta güvenilir HTTPS, Entra dönüşü ve sağlık kontrolü. Sertifika yenileme hatırlatması ayrı işletim kontrolüdür.

#### S49 — Web sırrı veya Collector/Response PFX süresi bitti (P1)

**Belirti / tespit:** Login/token/mail/response 401; PFX kullanım hatası.

**Sistemin davranışı:** Mevcut: farklı kimlikler birbirinden ayrıdır; yetki/sır otomatik yenilenmez.

**IT aksiyonu:** İlgili uygulamanın doğru credential’ını Entra’da yenileyin; izinleri genişletmeden yeni public cert/sırrı tanımlayın. Setup’ta doğru alanı değiştirin; başarılı test sonrası eski credential’ı kaldırın.

**Kurtarma doğrulaması:** Web login, Collector gerçek okuma/mail ve Response yalnız kontrollü doğrulama ayrı ayrı yapılmalı; sertifika takvimi kayda alınmalı.

#### S50 — Entra/MFA/CA kesintisi veya bütün IT yanlışlıkla dışarıda kaldı (P0)

**Belirti / tespit:** Panel girişinde Entra/CA engeli; yerel servis çalışabilir.

**Sistemin davranışı:** Mevcut: yerel arka kapı şifre veya CA bypass yoktur. Kullanıcı atama/rol gereklidir.

**IT aksiyonu:** Önceden hazırlanmış Entra acil erişim hesabı ve yetkili tenant yöneticisiyle politikayı inceleyin. Panel dışından gerekirse P-A uygulayın. Herkese Admin atayıp MFA kapatmayın.

**Kurtarma doğrulaması:** Yetkili IT yeniden girer, yetkisiz personel reddedilir, login audit/mail doğrulanır. Acil erişim sahipliği karar bekler.

#### S51 — Rol kaldırıldı ama mevcut oturum hâlâ açık (P1)

**Belirti / tespit:** Entra ataması değişti; eski cookie ile bazı işlemler sürüyor.

**Sistemin davranışı:** Mevcut: cookie ömrü 1 saat; her istekte Entra rolü tekrar sorgulanmaz. Atama iptali anlık yerel session revoke garantisi değildir.

**IT aksiyonu:** Acil durumda erişimi ağ/servis seviyesinde sınırlandırın; Entra oturum politikalarını ve etkilenen hesabı yönetin. Gerekirse kontrollü bütün panel oturumlarını geçersizleştirme planı uygulayın; tekil revocation özelliği henüz yoktur.

**Kurtarma doğrulaması:** Eski cookie erişimi ve yeni rol davranışı ayrı test edilir; bekleme penceresi olay kaydına yazılır.

#### S52 — Saat kayması / checkpoint gelecekte (P1)

**Belirti / tespit:** Token/TLS sorunları veya Checkpoint is in the future hatası.

**Sistemin davranışı:** Mevcut: gelecek checkpoint reddedilir; saat/DB verisi otomatik geriye yazılmaz. Üretim sunucusunun saat kaynağı uygulama dışıdır.

**IT aksiyonu:** NTP/DC/hipervizör ve UTC farkını doğrulayın; yerel saat görünümüyle UTC’yi karıştırmayın. Saati yetkili prosedürle düzeltin. Hâlâ yanlış checkpoint varsa DBA ile kayıt aralığı ve replay riskini inceleyip plan yapın.

**Kurtarma doğrulaması:** Gerçek UTC ile tutarlı log/checkpoint, token ve TLS; geçmiş veri yeniden tetiklenmesi P-D ön izlemesinde incelenir.

#### S53 — Yetkisiz personel / tarama / CSRF / sahte IP başlığı (P1)

**Belirti / tespit:** 401/403/429, login challenge veya başarısız doğrulama kayıtları artar.

**Sistemin davranışı:** Mevcut: rol, CSRF, rate limit; API erişim logu ve IP başına örneklenmiş deny kaydı. X-Forwarded-For güvenilmez; IP/UA fiziksel cihaz kanıtı değildir.

**IT aksiyonu:** Kaynak IP/kullanıcı/rol ve Entra loglarını ilişkilendirin. Firewall’ı IT yönetim ağına daraltın; gerekirse CA cihaz koşulu uygulayın. Tek başına UA/IP ile kişiyi veya cihazı kesin suçlamayın.

**Kurtarma doğrulaması:** Yetkili yol çalışır, yetkisiz erişim reddedilir; örnekleme yüzünden log sayısı bütün paket sayısı olarak raporlanmaz.

#### S54 — Sunucu veya kimlik bilgileri ele geçirildi / ransomware (P0)

**Belirti / tespit:** Beklenmeyen admin işlemi, dosya şifreleme, hash değişimi, anormal Graph işlemi.

**Sistemin davranışı:** Mevcut: DPAPI/ACL yerel admin veya ele geçirilmiş servis kimliğine karşı tam koruma sağlamaz; aynı hosttaki yedek de etkilenebilir.

**IT aksiyonu:** Olay müdahalesiyle hostu izole edin, kanıtı koruyun; Entra app cert/sırları, mail/DB kimlikleri ve gerekli oturumları yenileyin. Şüpheli OS üzerinde eski yedeği açmayın. Temiz hostta bağımsız eski nesilden P-C; saldırı anından önceki doğrulanmış kopyayı seçin.

**Kurtarma doğrulaması:** Temiz host/kimlikler, yetki gözden geçirmesi ve P-D; eski credential’lar ve bulaşma yolu kapatılmadan üretime dönülmez.

### Müdahale ve veri doğruluğu

#### S55 — Yanlış pozitif / çok sayıda hesap için kilitleme adayı (P0)

**Belirti / tespit:** Meşru işlem sonrası çok olay veya uygunsuz manuel/otomatik aday.

**Sistemin davranışı:** Mevcut: acil durdurma, Observe/protected list, yüksek güven ve saatlik sınır var. Başarısız denemeler tek başına otomatik kilitlemez.

**IT aksiyonu:** P-A; kural/kanıt/scope ve değişiklik audit’ini inceleyin. Meşru hesap durumunu Entra’da doğrulayın; gerçekten gerekli hesabı yetkili kişi açsın. Eşik değişikliğini önce ön izlemede deneyin.

**Kurtarma doğrulaması:** Kontrollü örnek olaylar beklenen sonucu üretir, korunan hesaplar etkilenmez; otomasyon en son tekrar açılır.

#### S56 — Hesap devre dışı kaldı fakat oturum iptali başarısız (P0)

**Belirti / tespit:** Graph ilk adımı kabul etmiş, ikinci adım hata/timeout; sonuç Unknown.

**Sistemin davranışı:** Mevcut: çok adımlı Graph işlemi dağıtık transaction değildir. Unknown/Pending tekrar engeli kör yeniden denemeyi önler.

**IT aksiyonu:** Entra’da accountEnabled ve mevcut oturum durumunu ayrı kontrol edin. Aynı işlemi tekrar tuşlamayın; gerekiyorsa eksik adımı yetkili kişi uygulasın ve sonucu olay kaydına yazsın.

**Kurtarma doğrulaması:** Hesabın ve oturumun gerçek durumu doğrulanır. DB yedeğine dönmek Graph’ta yapılanı geri almaz.

#### S57 — Grafik/olay sayısı az — veri eksik mi normal mi? (P1)

**Belirti / tespit:** Dashboard sakin ama ham akış, uygulama veya cihaz bilgileri beklenenden az.

**Sistemin davranışı:** Mevcut: bazı Entra kayıtları gecikebilir; cihaz/risk alanı her girişte bulunmaz. Başarılı boş sorgu geçmişin eksiksiz olduğunu kanıtlamaz.

**IT aksiyonu:** Doğru tenant/stream/kapsam/zamanı Entra ile karşılaştırın. Bir kontrollü gerçek girişin uçtan uca görünmesini doğrulayın. Bilinmeyen cihazı otomatik güvenilir saymayın.

**Kurtarma doğrulaması:** Örnek olayların kapsamı ve gecikmesi belgelenir; alınamayan alan/pencereler açıkça belirtilir.

#### S58 — Ayar çakışması / eşik veya alıcı yanlış kaydedildi (P2)

**Belirti / tespit:** Version conflict, kaydedilmemiş taslak veya beklenmeyen ayar davranışı.

**Sistemin davranışı:** Mevcut: optimistic version ve taslak kayıp koruması vardır. Ön izleme taslağı değerlendirir; kaydedildiği anlamına gelmez.

**IT aksiyonu:** Başka admin değişikliğini inceleyin, uzak sürümü bilinçli yükleyip taslağı karşılaştırın. Audit ile yanlış değişikliği belirleyin; sonradan değişen ayarı kör eski backup ile ezmeyin.

**Kurtarma doğrulaması:** Kaydedilmiş sürüm, doğru kapsam ve ön izleme; alıcı/kural testleri gerçek hassas veri sızdırmadan yapılır.

#### S59 — Veri tabanında yanlış silme / retention fazla kısa seçildi (P0)

**Belirti / tespit:** Gerekli eski log/incident/audit artık yok.

**Sistemin davranışı:** Mevcut: retention silme geri alınmaz; yalnız daha eski sağlam yedek veya kaynak saklama süresi yardımcı olabilir.

**IT aksiyonu:** Silme kaynağını durdurup ayarı doğru süreye alın. Canlı DB’yi dondurulmuş kopyayla koruyun; eski yedeği ayrı hedefe açıp DBA ile veri uzlaştırın. Tam DB restore yeni kayıtları kaybettirebilir.

**Kurtarma doğrulaması:** Hangi kayıtların geri geldiği/kalmadığı ve güncel verinin korunduğu belgeyle doğrulanır; backup retention ayrı belirlenir.

### Yardımcı işler ve gözetim

#### S60 — Watchdog kurulu değil / aynı host da kapalı / yanlış host seçimi (P1)

**Belirti / tespit:** Servis arızasında bağımsız uyarı gelmiyor.

**Sistemin davranışı:** RC.8: setup gözcü 1 ve geçerli SMTP 587/alıcı ile ayrı SYSTEM görevi otomatik kurar; 0 kapatır. Profil ve script ana uygulamadan ayrıdır. AllowedHosts listesinden ilk hostname seçilir. Aynı host watchdog’u bütün host kaybını algılayamaz.

**IT aksiyonu:** Görev zamanlayıcı, SYSTEM hesabı, DNS/TLS, 587 kanalı ve alıcıları kontrol edin. Dış makineden sağlık izleyicisi gereksinimini karar listesine alın; kurulu olmayan şeyi var kabul etmeyin.

**Kurtarma doğrulaması:** Servis durdurma tatbikatında uyarı alınır; tüm host kapalı testi yalnız dış izleyiciyle anlamlıdır.

#### S61 — Paket kontrolü dış kaynaklara ulaşamıyor / yeni açık bulundu (P1)

**Belirti / tespit:** Dependency raporu eksik/eski veya güvenlik bulgusu var.

**Sistemin davranışı:** Mevcut: eksik kontrol yeşil kabul edilmez; worker 5 dk hata beklemesi uygular. Otomatik runtime/paket kurmaz.

**IT aksiyonu:** NuGet/npm/OSV erişimini ve gerçek exploit koşullarını inceleyin. Güvenlik duyurusuyla etkilenen kullanım yolunu belirleyin; yamalı paketi testli EXE olarak yayınlayın. Çalışan DLL’leri tek tek değiştirmeyin.

**Kurtarma doğrulaması:** Tam yeni tarama, testli sürüm ve gömülü runtime doğrulanır; Windows/PG güncellemesi bu taramanın dışında ayrıca izlenir.

#### S62 — Lisans/özet hatırlatması gelmedi veya restore sonrası tekrar geldi (P2)

**Belirti / tespit:** Yenileme günü, global lisans anahtarı veya recipient yanlış; eski durum geri yüklendi.

**Sistemin davranışı:** Mevcut: aylık tarih ve 7/5 gün kuralları elle girilen bilgiye dayanır. Lisans kapalıysa işleri duraklatır; digest son tamamlanan dönemi işler, bütün kaçmış dönemleri garantiyle göndermez.

**IT aksiyonu:** Saat dilimi, enable, alıcı, yenilendi dönemi ve teslimat durumunu kontrol edin. Satın almayla gerçek partner sözleşmesini doğrulayın; uygulama mailini ödeme/yenileme kanıtı saymayın.

**Kurtarma doğrulaması:** Bir güvenli örnek dönem/schedule ve doğru kapsam; kaçan dönemler gerekiyorsa ayrıca yöneticiye raporlanır.

#### S63 — Panel erişim/audit yazımı bozuldu (P1)

**Belirti / tespit:** Servis audit error logu, login 503 veya erişim geçmişinde boşluk.

**Sistemin davranışı:** Mevcut: gerçek login audit/mail rezervasyonu kalıcı yazılamazsa cookie verilmez. Normal API işi sonradan audit hatasıyla geri alınamaz; deny örneklemesi ve bellek kapasite sınırı vardır.

**IT aksiyonu:** DB/disk/izin durumunu P-B ile çözün. Boş dönemi adli kayıt varmış gibi sunmayın; Entra, ağ ve sağlayıcı kayıtlarını ayrıca koruyun. Log kapasite/harici gönderim politikasını karar listesine alın.

**Kurtarma doğrulaması:** Yeni login/API kaydı ve gerekiyorsa IT maili; hangi dönemin eksik/örneklenmiş olduğu raporlanır.

#### S64 — Yedek/sır kasası tek kişiye bağlı veya kişi ulaşılamıyor (P0)

**Belirti / tespit:** Dosya var fakat parola/DBA/Entra erişimi yalnız bir kişide.

**Sistemin davranışı:** Mevcut: uygulama insan/kurum erişim sürekliliğini sağlamaz; sır sıfırlama arka kapısı yoktur.

**IT aksiyonu:** Yetkili ikinci sorumlu ve kasa acil erişim sürecini kullanın; kişisel e-posta/mesaj üzerinden sır paylaşmayın. Erişim yoksa sağlayıcı/tenant sahipliği prosedürüyle kurtarma başlatın.

**Kurtarma doğrulaması:** İki yetkili kişi izinli biçimde rehberi ve gerekli sırları erişebilir; bu erişim kayıtlı ve periyodik kontrol edilmiş olmalı.


### Ek yedek ve bildirim kontrolleri

#### S65 — Olay var ama eşleşen alıcı yok (P1)

**Belirti / tespit:** Panelde olay görünür; outbox kaydı ve mail hatası yoktur.

**Sistemin davranışı:** Mevcut: route kapalı, severity/kind/scope eşleşmiyor veya alıcı boşsa bildirim oluşmayabilir. Panel login maili ayrı IT alıcı listesidir; boşsa kapalıdır. Mail bağlantı testi, bütün route'ların doğru eşleştiğini tek başına doğrulamaz.

**IT aksiyonu:** İlgili olay için etkin route, tür, minimum önem ve hesap kapsamını inceleyin. IT'nin genel olayları alabilen yetkili kuralını, login alıcılarını ve kanalını doğrulayın. Geniş kapsamı yanlış yöneticiye açarak çözmeyin.

**Kurtarma doğrulaması:** Her kritik olay türü için hassas veri içermeyen örnekle doğru outbox/alıcı oluşumu ve son gelen kutusu doğrulanır. Daha önce gönderilmemiş kritik olay bağımsız kanaldan sorumluya bildirilir.

#### S66 — Yedek parolası değişti / eski parola ele geçirildi (P0)

**Belirti / tespit:** Yeni parola eski nesli açmıyor veya eski yedeğe/parolaya yetkisiz erişim bulundu.

**Sistemin davranışı:** Mevcut: yeni yedeğe yeni parola vermek eski dosyaları yeniden şifrelemez. Ele geçirilen eski dosyanın gizliliği sonraki parola değişimiyle geri kazanılmaz; backup içindeki uygulama sırları ayrıca risklidir.

**IT aksiyonu:** Etkilenen nesilleri ve erişimi belirleyin, kanıtı koruyun. Yeni güçlü parola ve bağımsız güvenli konumla yeni yedek alın. Gerekiyorsa Entra/PFX/DB/SMTP sırlarını ayrı yenileyin. Eski kopya silme/yeniden şifreleme işlemini retention ve kanıt saklama kararıyla yapın; tek sağlam kopyayı yok etmeyin.

**Kurtarma doğrulaması:** Yeni nesil yeni parolayla restore edilir; eski nesillerin parola eşlemesi kasada kayıtlıdır. Sır rotasyonu sonrası gerçek bağlantılar doğrulanır; silinemeyen eski kopya riski açık kalır.

#### S67 — Zorla kapanma sonrası açık geçici ZIP veya özel dosya kalıntısı (P1)

**Belirti / tespit:** ProgramData recovery dizininde eski backup.zip/restore.zip, PFX veya log dosyaları bulunur.

**Sistemin davranışı:** Mevcut: normal hata yolları kendi geçici ZIP'ini siler; hard kill/güç kesintisi finally çalıştırmayabilir. Çalışma dizini Administrators/SYSTEM ACL'li olmalıdır. Silme, fiziksel diskten güvenli imha garantisi değildir.

**IT aksiyonu:** Önce aktif proses ve kilidi kontrol edin; çalışan işe ait dosyayı silmeyin. Yetkileri doğrulayın; olay kanıtı gerekirse korumalı kopyaya alın. İş kapandıktan sonra yalnız doğru eski çalışma dizinini temizleyin. Disk şifrelemesi ve dış kopya erişimini kontrol edin.

**Kurtarma doğrulaması:** Yetkisiz standart kullanıcı kalıntıyı okuyamıyor; aktif iş bozulmadı, en az bir sağlam şifreli yedek kaldı. Veri ifşası varsa yalnız temizlik yaparak olayı kapatmayın.

#### S68 — Backup/restore ile kurulum veya ikinci iş aynı anda başlatıldı (P1)

**Belirti / tespit:** recovery.lock erişim hatası veya başka iş çalışıyor bildirimi; birden fazla yönetici penceresi.

**Sistemin davranışı:** Mevcut: sihirbazlar aynı yerel recovery.lock dosyasını exclusive açar; setup ile recovery çakışması reddedilir. Bu bütün harici DBA/antivirüs/uninstaller süreçleri için dağıtık bakım kilidi değildir.

**IT aksiyonu:** Tek iş/sorumlu belirleyin, aktif işi tamamlayın. Lock dosyasını silerek korumayı aşmayın; dosyanın varlığı değil açık handle kilittir. Harici PG bakımı, uninstall ve backup'ı aynı pencereye koymayın. Çökmeden sonra açık handle yoksa yeni iş normal açılabilir.

**Kurtarma doğrulaması:** Bir etkin bakım işi, doğru servis durumu ve P-D; kaynak DB ve son sağlam yedek değişmemiş olmalı.

## Katalog özeti

Toplam **68** senaryo. Öncelikler kurumun sayısal SLA/RPO/RTO kararı değildir.

| ID | Senaryo | Öncelik |
|---|---|---|
| S01 | Elektrik kesintisi / sunucu tamamen kapalı | P0 |
| S02 | Servis çökmesi / Windows güncellemesi sonrası açılmama | P1 |
| S03 | Proses açık ama izleme durmuş | P1 |
| S04 | CPU/RAM baskısı / süreç bellekten sonlandırılması | P1 |
| S05 | İki kopya / iki sunucu aynı veya kopyalanmış DB ile açıldı | P0 |
| S06 | PostgreSQL durdu / bağlantı reddediliyor | P1 |
| S07 | Disk dolması — PG veri/WAL alanı | P0 |
| S08 | Disk dolması — uygulama/yedek çalışma alanı | P1 |
| S09 | DB kilitlenmesi / bağlantı havuzu dolması / timeout | P1 |
| S10 | DB bozulması / disk I/O hatası | P0 |
| S11 | DB parolası/rolü/izinleri yanlış veya süresi değişti | P1 |
| S12 | Retention/temizlik çalışmadı veya veri beklenenden hızlı büyüdü | P2 |
| S13 | İnternet/Graph erişimi kesildi | P1 |
| S14 | Graph 429 / hız sınırı | P1 |
| S15 | Graph 401/403 / Entra izinleri kaldırıldı | P1 |
| S16 | Graph 5xx / Microsoft hizmet kesintisi | P1 |
| S17 | Sayfalama yarıda kaldı / bozuk yanıt / yanlış tenant veya zaman | P1 |
| S18 | Uzun kesinti / Graph saklama süresini aşan boşluk | P0 |
| S19 | DNS/proxy/TLS denetimi/firewall değişikliği | P1 |
| S20 | Microsoft mail kanalı çalışmıyor | P1 |
| S21 | SMTP kimliği, portu veya TLS sertifikası yanlış | P1 |
| S22 | Sağlayıcı kabul etti ama alıcıya ulaşmadı | P1 |
| S23 | Mail gönderildi; DB onayı veya proses kapanışı belirsiz | P1 |
| S24 | Yanlış alıcı / yetkisiz kişiye ayrıntı gönderimi | P0 |
| S25 | Kuyruk taşması / bildirim fırtınası | P1 |
| S26 | Hiç yedek yok / otomatik takvim var sanılıyor | P0 |
| S27 | Yedek sırasında servis durdu ve iş yarıda kaldı | P1 |
| S28 | Şifreleme/son doğrulama hata verdi | P1 |
| S29 | Hedef ağ diski/USB kopması veya ACL hatası | P1 |
| S30 | Aynı ad veya aynı çalışma dizini tekrar kullanıldı | P2 |
| S31 | Yedek çok eski / yanlış saat / uzun süren snapshot | P1 |
| S32 | Yedek parolası kayıp veya yanlış | P0 |
| S33 | Dosya bozuk, kesilmiş veya değiştirilmiş | P0 |
| S34 | Yanlış tenant, şema veya PostgreSQL ana sürümü | P1 |
| S35 | Arşivde beklenmeyen yol / SQL ekleme denemesi | P0 |
| S36 | Sunucu/Windows yeniden kuruldu; DPAPI açılamıyor | P0 |
| S37 | Hedef DB zaten var veya yanlış hedef seçildi | P1 |
| S38 | DB oluşturuldu; veri aktarımı yarıda kesildi | P1 |
| S39 | DB restore başarılı; yerel dosya çıkarma başarısız | P1 |
| S40 | Owner/DB oluşturma/runtime grant yetkisi eksik | P1 |
| S41 | Eski yedek yeni olayları ve ayarları kaybettiriyor | P0 |
| S42 | Kurtarılan sistemden yanlışlıkla gerçek mail/aksiyon çıktı | P0 |
| S43 | İndirme yarım veya paket/hash uyuşmuyor | P1 |
| S44 | Setup kapatıldı/UAC reddedildi/yarım kurulum | P1 |
| S45 | Migration başarısız veya EXE/DB şeması uyuşmuyor | P0 |
| S46 | Yeni sürüm açıldı fakat davranış bozuk / geri dönüş | P1 |
| S47 | Kaldırma / yanlışlıkla servis silinmesi | P1 |
| S48 | HTTPS sertifikası bitti / yanlış hostname / port dolu | P1 |
| S49 | Web sırrı veya Collector/Response PFX süresi bitti | P1 |
| S50 | Entra/MFA/CA kesintisi veya bütün IT yanlışlıkla dışarıda kaldı | P0 |
| S51 | Rol kaldırıldı ama mevcut oturum hâlâ açık | P1 |
| S52 | Saat kayması / checkpoint gelecekte | P1 |
| S53 | Yetkisiz personel / tarama / CSRF / sahte IP başlığı | P1 |
| S54 | Sunucu veya kimlik bilgileri ele geçirildi / ransomware | P0 |
| S55 | Yanlış pozitif / çok sayıda hesap için kilitleme adayı | P0 |
| S56 | Hesap devre dışı kaldı fakat oturum iptali başarısız | P0 |
| S57 | Grafik/olay sayısı az — veri eksik mi normal mi? | P1 |
| S58 | Ayar çakışması / eşik veya alıcı yanlış kaydedildi | P2 |
| S59 | Veri tabanında yanlış silme / retention fazla kısa seçildi | P0 |
| S60 | Watchdog kurulu değil / aynı host da kapalı / yanlış host seçimi | P1 |
| S61 | Paket kontrolü dış kaynaklara ulaşamıyor / yeni açık bulundu | P1 |
| S62 | Lisans/özet hatırlatması gelmedi veya restore sonrası tekrar geldi | P2 |
| S63 | Panel erişim/audit yazımı bozuldu | P1 |
| S64 | Yedek/sır kasası tek kişiye bağlı veya kişi ulaşılamıyor | P0 |
| S65 | Olay var ama eşleşen alıcı yok | P1 |
| S66 | Yedek parolası değişti / ele geçirildi | P0 |
| S67 | Açık geçici dosya kalıntıları | P1 |
| S68 | Aynı anda bakım işi çakışması | P1 |

## Tatbikat planı — üretimi bozmadan doğrulama

| Tatbikat | Ortam ve adımlar | Başarı ölçütü | Durum |
|---|---|---|---|
| T01 Normal yedek/restore | İzole DB, şifreli yedek, yeni hedef, aynı schema/PG major | Aynı kayıt kapsamı, güvenli başlangıç, eski hedef değişmedi | Otomatik testte doğrulandı |
| T02 Tahrifat/yanlış parola | İzole şifreli dosyadan farklı kopyalar | Import başlamadan hata; eski dosya korunur | Otomatik testte doğrulandı |
| T03 Aynı hedef/staging kullanımı | Önceden var olan son/work dosyası ve hedef DB | Üzerine yazma/silme yok; yarım çıktı son adla yok | Otomatik testte doğrulandı |
| T04 PG major uyumsuzluğu | Manifest format 1/2 için hedef 18/19 kombinasyonları | Uyumsuz sürüm reddedilir | Kural testi doğrulandı; gerçek PG major geçişi yapılmadı |
| T05 Delivery DB hatası | İzole fake store ile kuyruk sorgusu hatası | Worker fault etmez, mail göndermez | Otomatik testte doğrulandı |
| T06 Windows servis durdur/başlat | Test Windows sunucusu, planlı Stop-Service/Start-Service | Ready kaybı ve bağımsız uyarı; sonra iki tur toplama | Saha tatbikatı bekler |
| T07 Gerçek host kapatma | Yalnız onaylı test sunucusu, dış izleyici açık | Dış alarm, doğru açılış ve eksik pencere kaydı | Karar/pilot bekler; üretimde yapılmadı |
| T08 Disk/DB kesintisi | Yalnız izole kota diski/test DB; üretim diski doldurulmaz | Checkpoint yanlış ilerlemez, toparlanma doğrulanır | Tam fiziksel fault injection bekler |
| T09 Mail kesintisi | Sandbox sender/recipient ve izole ağ kuralı | Pending/retry/Failed, scope ve ayrı haberleşme doğrulanır | Gerçek sağlayıcı sandbox testi bekler |
| T10 Yeni Windows'a kurtarma | Temiz test host, kasa erişimi, ayrı DB ve test kimlikleri | DPAPI bağımlılığı doğru yönetilir; DNS/TLS/roller/mail doğrulanır | Saha tatbikatı bekler |
| T11 Güncelleme/geri dönüş | Yedekli izole kopya, doğru/eski/bozuk paket | Hash/şema engeli; EXE/DB uyumu; canlı etkisi yok | Paket testleri mevcut; Windows uçtan uca pilot bekler |
| T12 Entra/CA/credential değişimi | Sandbox kullanıcı/app; rollback sahibi hazır | Yetkisiz hesap reddi, yenileme sonrası gerçek uçtan uca test | Şirket tenant testleri bekler |

Tatbikattan önce üretim olmayan hedef, çıkış kimlikleri ve kaynak yedekleri doğrulanır. Zarar verici eylemler üretimde otomatik çalıştırılmaz. Sonuç formu: senaryo/T-ID, sorumlu, başlangıç/bitiş, test ortamı/sürüm, yedek ve snapshot zamanı, beklenen/gözlenen sonuç, RPO/RTO ölçümü, eksik veri penceresi, kanıt konumu ve kapatılmayan risk. Gerçek kurtarma provasından geçmemiş bir kopya “kesin kurtarılabilir” diye işaretlenmez.

## Bu çalışmada kapatılan basit sorunlar

1. **Yedek yayını:** Encrypted dosya önce benzersiz `.partial-*` adıyla yazılıp doğrulanır; son dosya adına aynı dizinde overwrite olmadan taşınır. Normal hata yolu kendi yarım dosyasını temizler. Güç kesintisi için transaction/dosya sistemi dayanıklılık garantisi ayrıca iddia edilmez.
2. **Geçici dosya sahipliği:** Hata temizliği başka bir işten kalmış `backup.zip`/`restore.zip`/doğrulama dosyasını silmez.
3. **PG ana sürümü:** Yeni manifest kaynak sürümünü taşır; binary restore öncesi hedef eşleştirilir. Eski RC.6 formatı yalnız PG18'e kabul edilir.
4. **Delivery worker:** Kuyruk okuma/yazma sırasında Npgsql/timeout gibi geçici erişim hataları worker'ı kendi başına düşürmez; sonraki 15 saniyelik turda tekrar denenir. Collector lease kaybı hâlâ güvenli host duruşuna yol açabilir; bu farklı bir korumadır.
5. **Lease bayrağı:** Collector bitişinde diğer çalışanlar için lease sağlık bayrağı false yapılır; DB kilidinin serbest kalmış olduğu halde bayrağın true kalması önlenir.
6. **Watchdog:** Çoklu AllowedHosts listesinden ilk geçerli DNS adı seçilir; 587 sınırı açık denetlenir, SMTP timeout 20 saniyedir. Uygulamadaki 465 desteği watchdog'da varmış gibi sunulmaz.
7. **UAC yolu:** Kurtarma sihirbazı PowerShell 7'den çağrılsa da yükseltme için Windows PowerShell'in sistem konumunu kullanır.

Bunlar kaynak düzeltmeleridir; şirket sunucusunda sihirbaz, ACL/UAC, SMTP ve gerçek kesinti testlerinin yapıldığı anlamına gelmez. Bu çalışmanın doğrulama sonucu [VALIDATION.md](VALIDATION.md) içinde tutulur. İşletim kararları [BEKLEYEN-KARARLAR.md](BEKLEYEN-KARARLAR.md) içinde topluca bekler.

## Elimde bir hata kodu veya mesajı varsa

Önce [274 satırlık hata karşılaştırma listesinde](HATA-KODLARI.md) kodu/metni arayın. O satırdaki kaynak ve ilk kontrol yerini eşleştirip buradaki Sxx senaryosuna dönün. Aynı HTTP kodu panel, Graph veya proxy'de farklı neden taşır; kaynak bilinmeden yalnız sayıdan karar verilmez. [CSV](HATA-KODLARI.csv) filtrelenebilir; bu dokümantasyon uygulamaya yeni hata numarası eklemez.
