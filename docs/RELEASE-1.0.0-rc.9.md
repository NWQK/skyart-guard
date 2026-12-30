# Skyart Guard 1.0.0-rc.9

Güvenlik incelemesi ve kurulum güven sınırı düzeltmeleri. Veritabanı şeması değişmez (5).

- Kurulum, güncelleme ve kurtarma mevcut ProgramData durumunu okumadan önce dosya/dizin sahibi, yazma ACL'leri ve üst dizinlerdeki reparse/junction bağlantılarını doğrular. Kullanıcı tarafından hazırlanmış makine-DPAPI ayarı güvenilir kurulum ayarı olarak benimsenmez.
- Ayar API'si null listeleri/öğeleri, bozuk kapsamları, null adları ve geçersiz güvenlik sınırlarını kaydetmeden reddeder. Null olay notu 400 döndürür.
- API CSRF kontrolü güvenli GET/HEAD/OPTIONS dışındaki bütün yöntemleri kapsar; ileride eklenecek PATCH için de koruma geçerlidir.
- Kayıtlı 22 API uç noktası için otomatik anonim erişim, rol ve CSRF matrisi; bozuk ayarlar için kalıcılık kontrolü; Windows ACL/sahiplik/junction regresyonları eklendi.

Ayrıntılar: [API güvenlik incelemesi](API-GUVENLIK-INCELEMESI.md). Daybreak erişimi reddedildiğinden Daybreak taraması yapılmış sayılmaz. Gerçek Entra/SMTP, şirket ağı ve interaktif Windows kurulum pilotu ayrıca doğrulanmalıdır.

EXE yönetici olarak çalıştırılır; mevcut korumalı ayarlar korunur, migration parolası yeniden girilir. Güvenilmeyen dosya sahipliği/ACL tespitinde kurulum durur: dizini herkese yazılabilir yapmayın; yetkili Windows yöneticisi dosyanın kaynağını araştırıp mevcut ayarları koruyarak izinleri düzeltmelidir. Bu sürüm de kod imzası bulunmayan prerelease'tir.
