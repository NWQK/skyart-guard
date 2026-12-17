# Şifreli yedekleme ve kontrollü kurtarma

Başlat → Skyart Guard → **Yedekleme ve Kurtarma**. Windows yönetici hesabıyla sunucuda çalıştırın. Araç web API üzerinden yönetici parolası almaz. PostgreSQL sunucusunun ayrıca kurulu ve ulaşılabilir olması gerekir. Bu sürümün şifreleme zarfı 1, yeni veri bildirimi biçimi 2, veritabanı şeması 5'tir; başka şemalar bilinçli olarak reddedilir. Binary COPY için kaynak/hedef PostgreSQL ana sürümü eşleşmelidir; yeni yedekler kaynak sürümünü kaydeder. RC.6 format-1 yedekleri yalnız PostgreSQL 18 hedefe kabul edilir.

## Yedek oluşturma

1. Kurulum/güncelleme/kaldırma işlemi yürütmeyin; araç aynı anda ikinci kurtarma veya kurulum işlemini kilitler.
2. **Şifreli yedek oluştur** seçin. En az 16 karakterlik, benzersiz bir parola belirleyip doğrulayın. Parolayı yedekten ayrı bir parola kasasına kaydedin. Parola sıfırlama/arka kapı yoktur.
3. Yeni bir `.sgbackup` dosya adı seçin. Mevcut dosyanın üzerine yazılmaz.
4. Çalışan SkyartGuard servisi kısa süre durur. PostgreSQL açık kalır. Sabit uygulama tabloları tek `REPEATABLE READ` anlık görüntüsünden, akış halinde alınır; tüm kayıtlar belleğe yüklenmez. DPAPI yapılandırması, varsa üç PFX dosyası ve `keys/*.xml` de alınır. Native PostgreSQL kümesi, WAL/PITR, işletim sistemi ve diğer uygulamalar bu yedeğe dahil değildir.
5. AES-256-CBC + HMAC-SHA256 ile şifreleme/doğrulama yapılır. Anahtar PBKDF2-SHA256, 600.000 tur, rastgele salt/IV ile türetilir. Dosya önce `.partial-*` adıyla yazılır; doğrulama turu bitince son ada overwrite olmadan taşınır. Son dosya adı doğrulanmamış bir yeni çıktıyı temsil etmez. Açık geçici dosyalar yalnız Administrators/SYSTEM erişimli çalışma dizininde tutulup silinir; diskten güvenli fiziksel silme iddiası yoktur. Disk şifrelemesi/BitLocker önerilir. Servis önce çalışıyorsa hata durumunda da yeniden başlatılmaya çalışılır; başlatılamazsa uyarı gösterilir.
6. Şifreli dosyaya Administrators/SYSTEM ACL uygulanır. Parola veya yedeği kaynak koduna/GitHub'a yüklemeyin. Sunucu dışına, erişimi sınırlı yedek konumuna kopyalayın ve dosyanın gerçekten kopyalandığını doğrulayın.

Yedekleme, kaynak DB'nin SELECT yetkisine sahip mevcut runtime bağlantısını kullanır. Kaynak DB sahibi parolası yedek dosyasına eklenmez. Büyük veride yeterli boş disk gereklidir: çalışma alanı için sıkıştırılmış açık ZIP + doğrulama ZIP'i, ayrıca şifreli çıktı payını planlayın. Varsayılan en fazla 100 GB şifreli/açılmış veri desteklenir. Daha büyük kurulumda DBA tarafından PostgreSQL yedekleme altyapısı kullanılmalıdır.

## Ayrı hedefe geri yükleme

1. **Yedeği ayrı veritabanına geri yükle** seçin, dosyayı ve parolasını verin. Yeni bir hedef adı girin. Mevcut DB adına yazılmaz, otomatik DROP yapılmaz.
2. Mevcut migration/şema sahibi rolünü doğrulayın. Veritabanı oluşturabilen ve bu role geçebilen PostgreSQL DBA hesabını girin. Parola yalnız çocuk kurtarma sürecine aktarılır; kalıcı ayara veya komut satırına yazılmaz. Yerel yönetici süreç belleğini okuyabilir; bu araç Windows yönetici hesabına karşı koruma sağlamaz.
3. Önce HMAC/parola doğrulanır. Şirket kimliği, şema, tablo listesi, yinelenen girdiler ve dosya yolları kontrol edilir. Yedekten SQL/komut çalıştırılmaz. Uygulamadaki migration'lar ve sabit tablolar için PostgreSQL binary COPY kullanılır. Tüm hedef veri aktarımı tek transaction'dadır.
4. Başarılı hedefte **acil durdurma açık**, bütün kurallar **Observe**, eski Pending/Paused mailler **Cancelled**, sonucu belirsiz eski Pending müdahaleler **Unknown** olur. Önceden gönderilmiş mail/Graph işlemleri geri alınmaz. Bilinmeyen müdahaleyi Entra'da kontrol etmeden tekrarlamayın.
5. İşlem canlı servisi, mevcut DB'yi ve etkin yapılandırmayı değiştirmez. Yeni hedef başarısız olsa bile eski DB korunur. Başarısız yeni DB kalabilir; DBA logu inceleyip gerekiyorsa yalnız o yeni hedefi kaldırabilir.
6. Yerel dosyalar korumalı `%ProgramData%\SkyartGuard\recovery\<kimlik>\local` dizinine çıkar. **DPAPI aynı Windows kurulumu/makine bağımlıdır.** Başka sunucu/OS kurulumunda Entra/SMTP/DB/PFX parolalarını kasadan yeniden girin; DPAPI dosyasının tek başına taşınabilir yedek olduğunu varsaymayın. Eski oturum anahtarlarını etkin `keys` klasörüne kopyalamayın: kurtarma sırasında oturumları yeniden açtırın.
7. Doğru sürüm EXE kurulumunu çalıştırın. Hedef DB adını yeni kurtarma DB'siyle değiştirin, migration rolü/parolasını verin; runtime izinleri tekrar tanımlanır. PFX dosyalarını gerekirse `local` dizininden seçin, HTTPS/DNS adını doğrulayın. İzinler backup'a dahil edilmez; yeni hedefte yeniden verilir.
8. Bağlantı testleri, kayıt sayıları, en son checkpoint, korunan hesaplar, alıcılar, rol kapsamları ve teslimat ekranını kontrol edin. Önce gözlemde çalıştırın. Yeni olay/özet maili, takvim veya güncelleme uyarısı ileride yeniden üretilebilir; eski kuyruğun iptali bütün gelecekteki bildirimleri kapatmaz. Otomatik müdahaleyi ve alıcıları ancak incelemeden sonra yeniden etkinleştirin.
9. Eski DB'yi kabul testi bitene kadar tutun. Geri dönüş gerekirse önce servisi durdurup önceki DB'yi EXE kurulumunda seçin. Yeni hedefte oluşan kayıtlarla farkın uzlaştırılması DBA sorumluluğundadır.

İzole PostgreSQL testinde gerçek yedek/geri yükleme, kayıt sayısı, güvenli başlangıç ve mevcut hedefin reddi doğrulanır. Windows WPF/UAC, gerçek büyük yedek, elektrik kesilmesi/disk dolması ve şirket sunucusundaki uçtan uca kurtarma pilotta ayrıca denenmelidir. Ayrıntılı [68 arıza/kurtarma senaryosu ve tatbikat planı](ARIZA-VE-KURTARMA.md) hazırdır; [işletim kararları](BEKLEYEN-KARARLAR.md) birlikte netleştirilecektir.
