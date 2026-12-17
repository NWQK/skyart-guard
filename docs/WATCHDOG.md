# Oturum açılmadan bağımsız sağlık bildirimi — RC.8

Yerel gözcü ana SkyartGuard servisinden ayrı bir Windows Görev Zamanlayıcı işidir. **SYSTEM** hesabıyla açılışta ve dakikada bir çalışır; Windows kullanıcı girişi veya panel oturumu istemez. Ana uygulama/DB/Entra oturumu üzerinden mail kuyruğuna girmez: bağımsız SMTP 587 STARTTLS kanalını kullanır.

## Kurulum

1. Güncel EXE setup'ta **Bağımsız sağlık gözcüsü = 1** seçin (yeni kurulum varsayılanı). Yalnız hazırlık veya bu kanalı kurmamak için açıkça `0` seçilebilir. Mevcut açık/kapalı ayarı sonraki setup'ta doldurulur.
2. Bağımsız SMTP hostname, **587**, uygun kullanıcı/uygulama parolası veya izinli relay, sender ve **servis kesintisi yedek alıcıları** alanlarını doldurun. Bunlar paneldeki olay route'ları veya login alıcıları değildir. Gözcü açıkken eksik bilgi/465 setup'ta açık hata verir. Ana uygulamanın 465 TLS desteği bu PowerShell gözcüsünde yoktur.
3. Microsoft kesintisinde de haber alabilmek için Microsoft 365 dışı bir sağlayıcı ve en az bir bağımsız alıcı değerlendirin. Sender dışarıda olsa bile alıcı yalnız kesintideki M365 mailbox'ı ise bildirim ulaşmayabilir. Şirket interneti tamamen kesikse bu kanaldan da gönderim yapılamayabilir.
4. Setup sağlık klasörüne servis için Modify izni verir; gözcü klasörünü yalnız Administrators/SYSTEM için korur. Ana config'ten yalnız hedef URL, bağımsız SMTP bilgisi ve alıcıları içeren ayrı DPAPI profil üretir. DB/Entra credential'ları bu profile kopyalanmaz.
5. Setup `SkyartGuardWatchdog` görevini SYSTEM/ServiceAccount/Highest olarak kaydeder. Zamanlama dakikada bir + startup; overlap IgnoreNew; çalışma bütçesi 55 saniye. Sistemin gerçek task kayıt ve zamanlaması pilotta doğrulanmalıdır.

Dosyalar:

- `%ProgramData%\SkyartGuard\watchdog\Watchdog.ps1` ve `Watchdog-Policy.ps1`: Program Files'tan ayrı, korumalı gözcü kopyası.
- Aynı dizinde `config.dpapi`: ana config'ten ayrı, makineye bağlı SMTP profili.
- `run.lock`: setup sırasında oluşturulan boş kilit dosyası; diskin sonradan dolması ilk kilit dosyasının oluşturulmasına bağımlı kalmasın diye önceden hazırlanır.
- `state.json`: debounce/son başarılı alarm ve toparlanma durumu; sır/kullanıcı logu içermez.
- `%ProgramData%\SkyartGuard\health\snapshot.json`: ana servis 30 saniyede bir yalnız sağlık boolean'ları/zamanı yazar. Hesap, mail gövdesi, token veya parola içermez; HTTP üzerinden servis edilmez.

Ana `config.dpapi` bozulsa, DB çalışmasa veya Program Files uygulama dosyası kaybolsa da gözcünün kendi kopyası ve SMTP profili sağlamsa yerel alarm yolu çalışabilir. Tüm OS, disk veya gözcü profilinin de kaybolması bu korumanın dışındadır. Profile değişiklikleri setup üzerinden yapılır; DB kapalıyken panel ayarı bağımlılığı yoktur.

## Kontroller ve kodlar

| Kontrol | Gözcü kodu | Anlam |
|---|---|---|
| Windows servis | `ServiceNotRunning` | Servis yok/durmuş; ana uygulama hiç başlamamış olabilir. |
| Gerçek DNS ile TLS + /health/live | `HttpsUnavailable` | Proses, DNS, TLS veya ağ yolu yanıt vermiyor. Redirect/sertifika bypass yoktur. |
| /health/ready | `ReadinessFailed` | DB/son toplama hazır değil; live açık olması yeterli değil. |
| Sağlık dosyası | `HeartbeatStale` | Yok/geçersiz veya 2 dakikadan eski ya da 1 dakikadan fazla gelecekte. |
| DB metadata sorgusu | `DatabaseUnavailable` | Sağlık için DB okunamadı/timeout; bu kod yalnız parola hatası demek değil. |
| Collector | `CollectorInactive` | Ana collector lease sahibi olarak çalışmıyor. |
| Toplama | `CollectionUnhealthy` | Son toplama eski veya kaydedilmiş collection error var. |
| Analiz | `DetectionStale` | Son tespit turu saklı StaleAfterMinutes eşiğini aşmış. |
| Bildirim çalışanı | `DeliveryWorkerStale` | Son tamamlanan gönderim turu 2 dakikadan eski. |
| Kuyruk/gönderim | `DeliveryUnhealthy` | Pending en az 10 dakika bekliyor veya son 1 saatte Pending/Failed üzerinde kayıtlı mail hata denemesi var. |
| Uygulama/config diski | `DiskSpaceLow` | ProgramData/kurulum diskinde boş alan 1 GB altında veya %5 altında. Uzak/başka PG diski envanteri otomatik bulunmaz. |
| Gözcü durum yazımı | `StatePersistenceFailed` | Debounce/cooldown dosyası yazılamadı. Sayaçta sessiz kalmak yerine ilk kontrolde alarm denenir; kalıcı yazım yokken tekrarlı bildirim olabilir. |
| Açık kullanıcı testi | `WatchdogTest` | Yerel yöneticinin -TestNotification testi; gerçek arıza/kalıcı state değişikliği değildir. |

Mail ilk hata denemesi outbox'a yazılınca gösterge oluşabilir; sadece 8 denemenin bitmesi beklenmez. Yeni problem görülene kadar bilinmeyen SMTP/Graph gönderim yetkisini kusursuz önceden sınayan bir test değildir. Hiç gönderim yapılmadıysa yanlış mail yetkisi ilk kullanımda fark edilebilir.

## Bildirim zamanlaması

- Windows açılışından sonra **3 dakika grace**. Kısa boot gecikmesi nedeniyle alarmı azaltır. WMI boot zamanı okunamazsa grace ile sonsuza kadar susmak yerine kontrol sürer ve yerel olay yazılır.
- Grace sonrası **iki ardışık başarısız örnek**: görevin çalıştığı varsayımıyla yeni engelin fark edilmesi genelde 1–2 dakika + HTTP/SMTP süreleri. Bu anlık/garantili teslim SLA'sı değildir.
- Aynı neden sürerse **60 dakikada bir** hatırlatma; farklı neden eklenirse cooldown beklenmeden yeni alarm adayı.
- Sağlıklı örnek sonrasında bir **toparlanma bildirimi**. Gösterge normalleşmesi, eski Failed mailin teslim edildiği veya bilinmeyen Graph aksiyonunun geri alındığı anlamına gelmez. Son bir saatlik hata penceresi zamanla düşebilir; geçmiş işler ayrıca incelenir.
- Gözcünün state dosyası yazılamazsa grace/iki-örnek bekleyişi yerine `StatePersistenceFailed` ile doğrudan bildirim denenir. Disk/ACL sorunu düzelene kadar kalıcı cooldown garanti edilemez; tekrarlı mail olabilir.
- SMTP başarısızsa gönderilmiş işaretlenmez, sonraki dakika yeniden denenir. SMTP sağlayıcısı kabul edip state yazımı başarısızsa mükerrer bildirim olabilir; exactly-once garantisi yoktur.
- Kendi config/SMTP/state/görev hatasında yerel Application kaydı: kaynak `SkyartGuardWatchdog`, **9101** (hata), **9102** (sağlayıcı kabulü/bilgi). Task sonucu da izlenir. Gözcünün kendi mail yolu bozuksa aynı yolun arızasını emaille bildireceği garanti edilemez.

## Pilot doğrulaması — gerçek mail gerekir

Yönetici PowerShell'de salt okunur kontrol:

```powershell
Get-ScheduledTask -TaskName SkyartGuardWatchdog
Get-ScheduledTaskInfo -TaskName SkyartGuardWatchdog
Get-Service -Name SkyartGuard
```

Yerel yönetici olarak ayrı kanalı açıkça test etmek için (gerçek alıcılara test maili gönderir):

```powershell
& "$env:ProgramData\SkyartGuard\watchdog\Watchdog.ps1" -TestNotification
```

Test mailini alıcının gelen kutusu/sağlayıcı iziyle doğrulayın. Bu manuel test oturum yetkilerini kullanır; **SYSTEM görevinin** sertifika güveni ve ağı ayrıca doğrulanmalı. CA yalnız kullanıcının mağazasında değil, gerekiyorsa Local Computer Trusted Root'ta kurum politikasına uygun olmalıdır; TLS bypass yapılmaz.

Onaylı test/bakım penceresinde: SkyartGuard'ı durdurun, görev turunu bekleyin, arıza mailini kontrol edin; servisi tekrar açıp gerçek toplama/analiz/queue göstergeleri düzeldikten sonra toparlanma mailini kontrol edin. Kayıt toplama durdurmanın üretim etkisi vardır; bu çalışmada şirket sunucusunda otomatik uygulanmadı. Giriş yapmadan yeniden başlatma testi de ayrı pilot adımıdır.

Normal görev tek arızalı örnekte mail göndermez; test beklerken bu debounce/grace sürelerini dikkate alın. Görev logon gerektirmemeli; bir kullanıcı desktop oturumu altında çalışacak şekilde değiştirilmemeli. Gözcü otomatik restart, hesap açma/kapama, DB düzeltme, retention azaltma veya kör retry yapmaz.

## Bakım / kurtarma / dış izleme

Setup'ta `0` seçmek yerel görevi durdurup kaldırır; uninstaller görevi durdurur/kaldırır, ProgramData sırlarını bilinçli olarak korur. Başka Windows kurulumuna geçişte DPAPI profilini kopyalayarak açmayı beklemeyin; yeni host setup'ında kasa bilgilerinden yeniden oluşturun. Ana uygulama yedeği bağımsız gözcü profilinin taşınabilir yedeği değildir; profil zaten setup'ta yeniden üretilebilir.

Gözcü görevini engelleyen GPO, tüm host/OS/güç kaybı, aynı diskin bozulması, ağın tamamen kesilmesi veya SMTP+alıcı kesintisi için **başka cihaz/altyapıda dış izleyici ve bağımsız kanal** gerekir. Bu makine/kanal henüz kullanıcı tarafından belirlenmedi; K06/K07 kararları sürer. Bu sürüm internete panel açmaz veya sizden habersiz dış servise heartbeat/şirket verisi göndermez.
