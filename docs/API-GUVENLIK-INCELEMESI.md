# API ve yerel kurulum güvenlik incelemesi · rc.9

## Kapsam ve sınır

İncelenen kaynak: Core, Infrastructure, Service, React paneli, SQL migration/izinleri, kurulum/güncelleme/kurtarma ve SYSTEM sağlık gözcüsü. Aşağıdaki 29 yöntem-yol kaydı kaynak üzerinden tek tek incelendi. 22 API uç noktası için rol/kimlik doğrulama/CSRF matrisi EndpointDataSource'tan otomatik üretilen HTTP istekleriyle sınanır; yeni rota eklenmesi envanter kontrolünü de etkiler.

Aktif HTTP testleri WebApplicationFactory ve izole PostgreSQL üzerindedir; üretim kimliği değil yalnız test derlemesindeki kimlik doğrulama kullanılır. OIDC rol kabul/ret olayı ayrıca sınanır. Bu, gerçek Entra tokenı, tenant Conditional Access veya üretim sertifikası doğrulaması değildir. Şirket sunucusuna/ağına yönelik port taraması ya da gerçek hesap kapatma/e-posta gönderimi yapılmadı.

Daybreak bootstrap `access: denied`, `isEligibleWorkspace: false` döndürdü. Uygulamayı açma isteği verildi; görünümün açıldığı doğrulanmadı. Daybreak taraması başlatılmadı, Daybreak bulgusu/temiz raporu yoktur. Kaynak ve test incelemesi bundan bağımsızdır.

## Düzeltilen bulgular

| Bulgu | Ön koşul / etki | Düzeltme / doğrulama |
|---|---|---|
| Yerel kurulum durumu güven sınırı | Ayrıcalıksız kullanıcı ilk kurulumdan önce ProgramData/SkyartGuard dizinini ve makine-DPAPI dosyasını oluşturabiliyorsa kurulum bu ayarları önceden okuyordu. Önceki PsqlPath gibi çalıştırılabilir yolun yönetici kurulumuna taşınması koşullu yerel yetki yükseltme riski oluşturuyordu. LocalMachine DPAPI bir dosyanın kaynağını doğrulamaz. | Dosyalar okunmadan önce kök/dosya sahibi yalnız SYSTEM/Administrators, yazma izni yalnız bu kimlikler ve üst dizinler dahil bağlantısız yol zorunlu. Kurulum tekrar yazmadan önce yeniden doğrular; yeni kök klasör zorla benimsenmez. Windows testi kullanıcı-yazılabilir ACL, farklı sahip ve junction yolunu reddetmeyi sınar. Tam saldırı zinciriyle yönetici komut çalıştırma testi yapılmadı. |
| Bozuk ayarın kalıcı hizmet bozulmasına yol açması | Admin ayar API'sinde örneğin protectedUserIds=null eski doğrulamadan geçebiliyor, daha sonraki müdahale değerlendirmesini bozabiliyordu. Başka null alanlar genel 503'e düşüyordu. Anonim yetki yükseltme değildir. | Tüm listeler, öğeler, kapsam alanları, adlar, kimlikler ve sayısal sınırlar kayıttan önce doğrulanır. HTTP 400 + ayar sürümü/içeriği değişmezliği ve iç içe bozuk veri regresyonları. |
| Null olay notu ve gelecekteki yöntem kapsaması | Null not genel 503; CSRF filtresi yalnız mevcut POST/PUT/DELETE yöntemlerini açıkça sayıyordu. Mevcut PATCH uç noktası yoktu. | Null not 400; CSRF güvenli yöntemlerin dışındaki tüm API yöntemlerine uygulanır. Gelecekteki PATCH için önleyici sertleştirmedir, mevcut PATCH açığı iddiası değildir. |

## Yöntem / yol envanteri

Read: Admin, Analyst, Viewer veya ScopedViewer. Analyze: Admin veya Analyst. Admin: yalnız Admin. ScopedViewer olaylarda tüm kullanıcıları kendi kapsamına ait olan kayıtları görebilir; kapsam dışındaki tekil olay 404 döner. Logs için kapsam içi kullanıcı filtresi zorunludur. Bu kontroller SQL parametrelerinden ve arayüzde buton gizlenmesinden bağımsız sunucu kontrolleridir.

| Yöntem | Yol | Politika | CSRF |
|---|---|---|---|
| GET | /health/live | Anonim/özel kontrol | Salt okuma / oturum başlatma |
| GET | /health/ready | Anonim/özel kontrol | Salt okuma / oturum başlatma |
| GET | /auth/info | Anonim/özel kontrol | Salt okuma / oturum başlatma |
| GET | /auth/login | Anonim/özel kontrol | Salt okuma / oturum başlatma |
| GET | /auth/csrf | Anonim/özel kontrol | Salt okuma / oturum başlatma |
| POST | /auth/demo | Anonim/özel kontrol | Gerekli |
| POST | /auth/logout | Read | Gerekli |
| GET | /api/dashboard | Read | Salt okuma / oturum başlatma |
| GET | /api/incidents | Read | Salt okuma / oturum başlatma |
| GET | /api/incidents/{id:guid} | Read | Salt okuma / oturum başlatma |
| PUT | /api/incidents/{id:guid} | Analyze | Gerekli |
| GET | /api/logs | Read | Salt okuma / oturum başlatma |
| GET | /api/settings | Admin | Salt okuma / oturum başlatma |
| PUT | /api/settings | Admin | Gerekli |
| GET | /api/deliveries | Admin | Salt okuma / oturum başlatma |
| GET | /api/audit | Admin | Salt okuma / oturum başlatma |
| GET | /api/actions | Admin | Salt okuma / oturum başlatma |
| POST | /api/incidents/{id:guid}/respond | Admin | Gerekli |
| POST | /api/collect | Admin | Gerekli |
| GET | /api/system | Admin | Salt okuma / oturum başlatma |
| PUT | /api/incidents/{id:guid}/assignment | Analyze | Gerekli |
| GET | /api/licenses/renewals | Admin | Salt okuma / oturum başlatma |
| POST | /api/licenses/{id:guid}/renew | Admin | Gerekli |
| POST | /api/connections/test | Admin | Gerekli |
| POST | /api/connections/mail | Admin | Gerekli |
| GET | /api/dependencies | Admin | Salt okuma / oturum başlatma |
| POST | /api/dependencies/check | Admin | Gerekli |
| GET | /api/panel-access | Admin | Salt okuma / oturum başlatma |
| POST | /api/response/preview | Admin | Gerekli |

GET /auth/login kimlik sağlayıcısına oturum açmayı başlatır; mevcut kullanıcı yetkisini genişletmez. /auth/demo yalnız Development + Demo + loopback + CSRF ile kullanılabilir; üretimde Demo başlangıcı reddedilir. Sağlık yolları sınırlı durum bilgisi verir; ayrıntılı operasyon bilgileri yetkili API'dedir. /signin-oidc middleware callback'i nonce/state/PKCE ve sabit tenant doğrulaması kullanır; düz bir uygulama MapPost yolu değildir.

## Diğer inceleme alanları

- SQL erişimleri: istek verileri parametreli. Dinamik sorgu parçaları sabit koddan gelir. Restore CREATE DATABASE/SET ROLE kimlikleri sıkı karakter regex'iyle sınırlıdır; yedekten SQL çalıştırılmaz. SQL metni örnekleri veri olarak denenir.
- Yetki/IDOR: anonim ve düşük roller matrisi; ScopedViewer kapsam dışı tekil olay ve logs reddi; müdahalede olay kapsamı, korunan/kendi hesabı, acil durdurma, gözlem modu ve saatlik sınır. Ön izleme gerçek action/outbox/incident üretmez.
- Tarayıcı: güvenli HttpOnly cookie, CSRF, no-store, CSP, frame engeli, nosniff; React metin kaçışları. Üretim kaynakta dangerouslySetInnerHTML/eval/istemci token deposu kullanılmaz. Forwarded-IP başlığı güvenilir kabul edilmez. CORS genel açılmaz.
- Ağ: Graph yalnız HTTPS graph.microsoft.com:443, yönlendirme kapalı; SMTP zorunlu TLS; bağımlılık sorguları sabit izinli servisler. Test gönderimi yalnız Admin ve hız sınırı. TLS doğrulamasını devre dışı bırakan üretim callback'i bulunmadı.
- Veri/yedek: doğrulanmış şifreli arşiv, boyut/yol/tekrar kontrolü, yeni hedef DB, eski mail/action dondurma; imza zorunlu ZIP updater. İmzasız EXE prerelease yayıncı doğrulaması sağlamaz; SHA256 kaynağı doğrulamaz.
- Yetkiler: uygulama DB rolünde superuser/DDL/owner reddi; servis sanal hesap; ayrı Entra okuma/müdahale kimlikleri; watchdog SYSTEM profili yalnız gerekli SMTP/sağlık ayarlarını içerir. Panelden işletim sistemi komutu, SQL veya yedek geri yükleme endpoint'i açılmaz.
- Kullanılabilirlik: istek boyutu 128 KiB, rol/IP hız sınırları, sayfalama/filtreler, preview zaman/kayıt/eşzamanlılık sınırı, Graph sayfa sınırı. Bunlar büyük hacimli DoS'a karşı mutlak koruma değildir.

## Kalan operasyon sınırları

Üretimde Entra uygulama ataması/izinleri/MFA, SMTP relay izinleri, DNS/TLS zinciri, firewall, Windows servis/task ACL'leri ve fiziksel sunucu pilotta kontrol edilmelidir. Sunucu tamamen kapanırsa veya bağımsız SMTP de bozulursa yerel gözcü bildirim gönderemez; dış heartbeat gerekir. Acil durdurma daha önce Graph'a gönderilmiş isteği geri alamaz. Cookie rolleri oturum süresi boyunca önbelleklidir (en fazla 1 saat); Entra'daki rol kaldırma mevcut cookie'yi anında iptal etmez. Sürekli anlık erişim iptali gerekiyorsa ayrı oturum revokasyonu tasarımı gerekir.

Bu çalışma tüm olası zafiyetlerin yokluğunu kanıtlamaz. Daybreak yapılmadı; gerçek tenant/paketlerin gelecekteki açıkları için otomatik bağımlılık kontrolü ve periyodik tekrar gerekir.

## Doğrulama sonucu

- Backend: 57 başarılı, 0 başarısız, 0 atlanan.
- Tarayıcı: 6 Playwright akışı başarılı; gerçek izole Kestrel HTTPS üzerinden CSRF, cookie oturumu, 128 KiB sınırı, demo ağ engeli, ön izleme ve erişim ekranı dahil.
- Frontend production build ve PowerShell paket/ayar/gözcü testleri başarılı.
- NuGet transitif ve npm bütün bağımlılıklar: sorgu sırasında bilinen güvenlik bildirimi 0. Bu, bilinmeyen açık bulunmadığını veya her paketin her anda güncel kalacağını garanti etmez.
- Windows'a özgü sahiplik/ACL/junction regresyonları Windows release iş akışındadır. İnteraktif UAC/WPF ve şirket ortamı pilotu ayrıca gereklidir.
