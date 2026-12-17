# Skyart Guard 1.0.0-rc.6

Müdahale ön izlemesi, panel erişim kayıtları ve IT login maili; yerel yönetici için şifreli yedekleme/ayrı hedefe geri yükleme sihirbazı eklendi. Ön izleme kayıtlı veya paneldeki taslak kuralları geçmiş ana uygular; hesaplara dokunmaz. Erişim ve kurtarma ekranından giriş mail alıcıları belirlenir.

Rol/IDOR, CSRF, SQL girdileri, sahte IP header'ı, salt ön izleme ve gerçek PostgreSQL yedek/geri yükleme testleri eklendi. Üretimde ayrıcalıklı runtime DB rolü reddedilir. Graph yönlendirmeleri kapalı, API sayaçları kullanıcı/IP başına; bilinmeyen API yolları 404. Ayrıntılar `docs/SECURITY-REVIEW-2026-12-17.md` ve `docs/RECOVERY.md` içinde.

**Yükseltme:** Önce bağımsız PostgreSQL/yapılandırma yedeği alın, yeni EXE'yi çalıştırın. Şema 5 migration'ı gerekir; migration parolasını tekrar girin. Eski ayarlar korunur. İlk kurulumda lisans/DB/Entra/HTTPS hazırlığı README'dedir. Login maili varsayılan kapalıdır; IT alıcılarını girip mail kanalı ve teslimatı doğrulayın. Entra'da uygulama atamasını zorunlu tutun; cihaz uyumluluğu için lisanslı Conditional Access politikası ayrıca gerekir.

Başlat → Skyart Guard → Yedekleme ve Kurtarma: yedek parola korumalıdır, geri yükleme yalnız yeni DB oluşturur ve canlı bağlantıyı değiştirmez. Şema/tenant eşleşmeli. Başka Windows kurulumunda DPAPI sırlarını kasadan yeniden girin. Kurtarma hedefinde müdahaleler gözlem/acil durdurmada, eski kuyruk mailleri iptal durumundadır. Eski DB kabul testine kadar korunmalıdır.

Self-contained Windows x64 EXE, ZIP ve SHA256 değerleri sağlanır. Bu prerelease **imzasızdır**; gerçek Windows UI/UAC, şirket Entra/Exchange ve fiziksel sunucudaki kurtarma henüz kabul testi gerektirir. Güvenlik incelemesi bağımsız penetrasyon testi veya şirket ağı taraması değildir.
