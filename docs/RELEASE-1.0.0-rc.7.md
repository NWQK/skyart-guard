# Skyart Guard 1.0.0-rc.7

68 arıza/yedekleme/kurtarma senaryosu, her senaryo için belirti–mevcut davranış–IT aksiyonu–kabul ölçütü, ortak salt okunur teşhis komutları ve 12 tatbikat planı eklendi: `docs/ARIZA-VE-KURTARMA.md`. RPO/RTO, otomatik/offsite yedek, parola kasası, dış sağlık izleyicisi ve mail failover dahil 14 işletim kararı `docs/BEKLEYEN-KARARLAR.md` içinde topluca bekler; otomatik etkinleştirilmedi.

Kaynak düzeltmeleri:
- Şifreli yedek önce benzersiz .partial adına yazılır, dosya flush/doğrulama sonrası son ada overwrite olmadan taşınır. Hata temizliği önceki staging dosyalarını silmez.
- Yeni manifest biçimi 2 kaynak PostgreSQL ana sürümünü kaydeder; binary restore aynı ana sürüm ister. RC.6 biçim-1 yedekleri yalnız PG18 hedefe kabul edilir. DB şeması **5 olarak kalır**.
- Delivery kuyruğu erişim/timeout hatası worker'ı tek başına düşürmez; collector bitişinde lease sağlık bayrağı temizlenir. Mail için exactly-once garantisi eklenmiş değildir.
- Watchdog çoklu hostname seçimi ve SMTP 587/timeout denetimi; recovery UAC yükseltmesi için Windows PowerShell sistem yolu düzeltildi.

52 backend testi başarılı; tam PostgreSQL yedek/restore, staging/son dosyayı koruma, doğrulanmamış dosyayı yayınlamama, iptal ve PG sürüm kontrolleri dahil. Paket bütünlüğü ve PowerShell helper/sözdizimi testleri geçti. Üretim sunucusunda elektrik/disk kesintisi, WPF/UAC veya gerçek Entra/SMTP testi yapılmadı; rehberde bunlar açıkça pilot olarak ayrıldı.

EXE ile kurulu sürümü yeni EXE ile yükseltin. Önce bağımsız sağlam DB/config yedeği alın; migration parolası saklanmadığı için setup'ta tekrar girilir. Mevcut ayarlar korunur. Bu prerelease imzasızdır; yayıncı imzası varmış gibi kabul etmeyin. Yalnız sihirbaz bulunması otomatik/offsite yedek veya bütün sunucu kaybına alarm kurulduğu anlamına gelmez.
