# EXE kurulum, yükseltme ve kaldırma

RC.6, Inno Setup ile üretilen `SkyartGuard-Setup-1.0.0-rc.6.exe` içerir. EXE, mevcut doğrulanmış uygulama paketini kendi geçici dizinine açar ve yönetici olarak WPF yapılandırma sihirbazını başlatır. Kullanıcının CMD/PowerShell dosyası açması gerekmez. Tek sunucu kurulumu için tasarlanır; PostgreSQL, DNS/HTTPS, Entra ve mail hazırlıkları README'deki gibi gereklidir. Sıfır etkileşimli/sessiz kurulum desteklenmez.

## Ayar taşıma

Aynı Windows makinesinin `ProgramData\SkyartGuard\config.dpapi` dosyası DPAPI ile okunur. DB bağlantısı, panel adı/portu/TLS sertifikası, uygulama kimlikleri, mevcut sırlar ve SMTP alanları otomatik doldurulur. Sırlar PasswordBox alanında kalır; düz metin dosyası/log oluşturulmaz. Önceki ayar okunamazsa üzerine yazmak yerine işlem durur.

Migration parolası hiçbir sürümde kalıcı saklanmaz; tekrar girilmelidir. RC.5 bundan sonraki kurulumlar için yalnız migration kullanıcı adını ve psql yolunu da saklar. Daha eski özel migrator kullanıcı adını sihirbazda kontrol edin. Panel kuralları, alıcılar, olaylar, lisans ve özet ayarları DB'de kalır. Gelişmiş ViewerScopes, inbox rule mailbox listesi ve directory audit bayrağı korunur. Geçerli eski sertifika kendi ProgramData yolundaysa aynı dosyaya tekrar kopyalanmaz.

DPAPI başka Windows makinesine dosya kopyalayarak taşınamaz. Sertifika/sır süresi bittiyse eski ayarın gelmesi onu geçerli yapmaz; yenilenmelidir. Şema değişikliğinde DB yedeği ve kabul testi yine gereklidir.

## Yükseltme

Yeni EXE sürümünü çalıştırın; önceden kaldırmayın. Sabit Inno AppId ve Program Files\SkyartGuard dizini kullanılır; Windows'ta ayrı ayrı sürüm kayıtları birikmez. Servis yolu yeni uygulamaya bağlanır. Hedef dizin güvenlik için sabittir; `/DIR` ile sistem köküne kurulum engellenir.

Yapılandırma iptal edilirse EXE'nin son ekranı bunu belirtir; başarılı/çalışır servis olarak kabul etmeyin. Kaldırma kaydı hazır kalır ve EXE tekrar çalıştırılabilir. DB/yapılandırma değişiklikleri Windows installer rollback'iyle otomatik geri alınmaz. Yükseltmeden önceki yedek ve test adımları önemlidir.

## Kaldırma

Windows → Ayarlar → Uygulamalar → Yüklü uygulamalar → Skyart Guard → Kaldır veya Başlat → Skyart Guard → Skyart Guard Kaldır. Yerel yönetici izni gerekir.

Kaldırıcı önce servis/firewall/watchdog temizliğini çalıştırır. Bu aşama başarısızsa program dosyalarını silmeden durur. Başarılıysa uygulama dizini ve Windows kaldırma kaydı silinir. Program Files uygulama dizinine kişisel belge/veri koymayın; bu dizin uygulamaya aittir.

**Korunanlar:** PostgreSQL kurulumu ve veritabanları; ProgramData'daki config.dpapi, PFX sertifikaları, oturum anahtarları ve yedekler; Entra uygulama kayıtları ve izinleri. Bunlar ayrı yönetim/veri imha işlemidir. Kaldırma Entra izinlerini otomatik geri çekmez; uygulamadan vazgeçildiyse yetkili yönetici credential ve izinleri ayrıca kaldırmalıdır.

## Doğrulama sınırları

CI'da EXE derleme ve saf ayar eşleştirme/koruma testleri yapılır. Windows Server 2022'de ilk kurulum → eski ayarlarla yükseltme → yeniden başlatma → kaldırma → verinin korunduğunu doğrulama kabul testi gerekir. EXE/ZIP geliştirme sürümleri yayıncı sertifikası verilmedikçe imzasızdır. EXE dosya uzantısı tek başına imza veya güvenlik garantisi değildir.
