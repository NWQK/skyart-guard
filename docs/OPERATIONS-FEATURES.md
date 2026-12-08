# Bağlantılar, sorumluluk, özetler ve lisans hatırlatmaları

## Bağlantı test merkezi

Yalnızca Skyart.Admin erişir. PostgreSQL SELECT 1, Graph sign-ins / etkinse directory audit okuması, ayrı müdahale kimliğinin token alması ve yedek SMTP TLS/auth/NOOP kontrol edilir. Hesap kapatma veya oturum iptali yapılmaz. Token alınması müdahale izinlerinin doğrulandığı anlamına gelmez. SMTP testinin geçmesi teslimat kanıtı değildir. Gerçek test maili ayrı düğmeyle, açıkça yazılan alıcıya gönderilir; 30 saniye sınırı vardır. Sağlayıcının kabulü gösterilir, gelen kutusu kullanıcı tarafından kontrol edilir. Inbox rules izinleri bu merkezde test edilmez; akış sağlığı ve gerçek kaynak kontrolü ayrıca yapılmalıdır.

Demo yalnızca yerel DB testini yapar; gerçek mail göndermez. Hata cevaplarında token, connection string, sunucu yanıt gövdesi veya sır gösterilmez. Testler audit'e yazılır.

## Olay sorumlusu ve gecikme

Admin / Analyst olay detayından sorumlu e-postası ve Türkiye saatiyle son tarih atar. Atama e-postası asıl Microsoft kanalından gönderilir; mesaj olay kimliği ve tarih içerir, hesap/kanıt içermez. E-posta adresi atamak panel rolü veya erişim hakkı vermez. Son tarih boş bırakılabilir. Atamayı kaldırmak için sorumlu ve tarihi temizleyin.

Özetler ve lisanslar sayfasında gecikme alıcıları ve asıl/yedek kanal seçilir. Çözülmemiş olayın son tarihi geçince her atama için tek gecikme bildirimi oluşturulur. Yeniden atama yeni bir takip başlatır. Sonraki log eşleşmeleri sorumlu bilgisini silmez. Çözümde veya yeniden atamada bekleyen eski gecikme mesajları iptal edilir. Sağlayıcıya zaten iletilmiş ya da gönderimi başlamış mesajlar geri çağrılamaz.

## Günlük / haftalık yönetici özeti

Admin her özet için alıcıları, günlük/haftalık sıklığı, saat 0–23, haftalık günü, hesap nesne kimliklerini ve olay türlerini belirler. Saat dilimi Europe/Istanbul'dur; sunucunun yerel saatinden bağımsızdır. Boş hesap/tür kapsamı tümünü ifade eder. Hesap kapsamı varsa bir olayın bütün hesapları bu kapsamda olmalıdır; karma hesaplı veya hesapsız genel olaylar scoped özete girmez.

Günlük önceki 24 saat, haftalık önceki 7 gündür; seçilen saat/günde biter. Olaylar **son görülme zamanı** ile sayılır. Özet anındaki durum kullanılır, geçmiş durumun anlık görüntüsü değildir. Asıl kanalda sayılar ve en fazla 10 öncelikli olayın türü/kimliği bulunur; yedek kanalda yalnız sayılar bulunur. Kesintiden sonra sadece son tamamlanmış dönem hazırlanır; eski bekleyen dönemler iptal edilir. Ayar ilk açıldığında da son tamamlanan dönem hazırlanır. Aynı özet/dönem/alıcı/kanal kalıcı olarak tekilleştirilir.

## Aylık lisans hatırlatması

Microsoft/partner bitiş tarihi otomatik okunmaz. Admin lisans adını, ayın yenileme gününü (1–31), satın alma alıcılarını ve kanalı girer. Örneğin 31, Şubat'ta 28/29 olur. Gün hesabı Türkiye takvimine göre yapılır. Her dönem 7 ve 5 gün önce hatırlatma üretilir. Servis kapalı kaldıysa yenileme gününe kadar yalnız ulaşılmış en yakın eşik gönderilir; 5 gün eşiğine gelindiğinde gönderilmemiş 7 gün mesajı iptal edilir. Yenileme tarihi geçmiş dönemler için geriye dönük mail yığını üretilmez.

Ayarları kaydettikten sonra ilgili dönem (YYYY-AA) için **Bu dönem yenilendi** seçilir. Bu yalnızca kullanıcının elle beyanıdır; ödeme, partner veya Microsoft doğrulaması değildir. Mevcut, önceki veya sonraki ay işaretlenebilir. İşaret ve audit kalıcıdır; o dönemin kalan/bekleyen hatırlatmaları durur. Bu sürümde yanlış yenilendi beyanını geri alma ekranı yoktur. Sonraki ay normal hatırlatmalar devam eder.

## Teslimat ve yükseltme

Planlı işlemler 15 saniyede bir değerlendirilir; tek collector lease sahibi çalışır. İleti ve tekilleştirme anahtarı aynı DB transaction'ında yazılır. Yeniden başlatma tekrar üretmez. Kuyruk mevcut retry / failed mekanizmasını kullanır. Uzak mail sağlayıcısı ile DB arasında dağıtık transaction yoktur: sağlayıcı kabulünden sonra process çökerse yeniden gönderim olabilir; uçtan uca tam bir kez teslim garantisi verilmez. Tekilleştirme anahtarları küçük bir kalıcı geçmiş olarak saklanır, rutin 30 günlük outbox temizliği bunları kaldırmaz.

Şema sürümü 3 gerekir. Önce DB yedeği alın, servisi durdurun ve yeni paketin Setup'ını çalıştırın. Setup migration hesabıyla 001, 002 ve 003'ü idempotent uygular, runtime rolüne dispatch_keys ve license_renewals izinlerini ekler. Eski ayarlar yeni boş listelerle yüklenir; kendiliğinden alıcı veya hatırlatma açılmaz. Kurulum sihirbazı önceki sırları otomatik doldurmaz; kurumsal kasadan girilir. Gerçek Entra/mail ve Windows servis doğrulamaları şirket ortamında yapılmalıdır.


## RC.3: teslimat görünümü, takvim ve ayar taslakları

Yalnız yöneticilere açık Bildirim teslimatları ekranı durum/alıcı/kanal filtresi ve sayfalama sunar. Mesaj gövdesini göstermez. Sent, sağlayıcının kabulüdür; okunma veya gelen kutusu teslim kanıtı değildir. Eski satırlarda kabul zamanı tutulmadığından boş görünebilir. Pending için sonraki deneme, Failed için son hata türü gösterilir.

Lisans takvimi seçilen aya ait yenileme ve 7/5 gün öncesini gösterir; kısa aylar otomatik son güne çekilir. Genel LicenseMonitoringEnabled anahtarı varsayılan kapalıdır. Kapatıldığında bekleyen lisans mesajları Paused durumuna geçer. Açıldığında halen geçerli dönemin/en yakın eşiğin gönderilmemiş mesajı devam eder; geçmiş tarihlerden mail yığını oluşturulmaz. Gönderime zaten başlamış ileti geri çağrılamaz. Takvimdeki tarih elle girilmiştir, Microsoft lisans geçerliliği kanıtı değildir.

Kaydedilmemiş ayarlar görünür uyarıyla korunur. Sekme geçişi/çıkış/sayfayı kapatma uyarılır; arka plan yenilemesi taslağı ezmez. Değişiklikler geri alınabilir veya sunucudaki son sürüm açık onayla yüklenebilir. Eşzamanlı oturum çakışmaları sürüm kontrolüyle reddedilir. Taslaklar tarayıcı depolamasına yazılmaz; tarayıcı çökmesinde kurtarma garantisi yoktur.

## RC.3: analiz performansı

Analiz sorgusu tenant, etkin kuralın zaman aralığı ve olay türünü PostgreSQL'de seçer. Cihaz geçmişinde aktif hesaplar için kullanıcı/cihaz başına son başarılı gözlem alınır; bir aylık bütün ham kayıtlar belleğe aktarılmaz. Tenant/zaman ve cihaz geçmişi indeksleri eklendi. Cihaz geçmişinin eski davranışla eşdeğerliği entegrasyon testinde kontrol edilir: 10.000 tarihsel gözlem tek geçmiş satırına iner. Yoğun yakın zaman pencerelerinde ilgili ham kayıtlar halen bellekte analiz edilir; bu bir sınırsız ölçek/kapasite garantisi değildir. Daha büyük kurulumlarda SQL agregasyonu ve gerçek iş yükü testi eklenmelidir.

Güncelleme ve imza modeli için [UPDATES.md](UPDATES.md).
