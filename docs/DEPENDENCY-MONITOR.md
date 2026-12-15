# Periyodik kütüphane güncelliği ve güvenlik kontrolü

RC.4, üretim backend'inin NuGet kilitleri ve panelin npm kilidinden üretilen gömülü paket kataloğunu kullanır. Doğrudan/dolaylı paketler, panel build/test bağımlılıkları ve çalışan .NET/ASP.NET runtime sürümü görünür. Test projesinin xUnit gibi sadece backend geliştirme bağımlılıkları uygulama kataloğuna dahil değildir; bunlar CI'da denetlenir. Katalog üretim komutu: `node scripts/Generate-DependencyCatalog.mjs`. Paketleme bunu otomatik çalıştırır.

Panelde **Kütüphane güncelliği** sayfasını Admin açar. Kontroller varsayılan açık, aralık 24 saattir; 1–168 saat arasında ayarlanır veya kapatılır. Kaydet düğmesi diğer ayarlar gibi sürüm/taslak koruması kullanır. “Şimdi kontrol et” mevcut collector lease sahibine iş kuyruğu açar; dakikada en fazla bir manuel istek alınır. Sonuç DB'de saklanır, servis yeniden başlasa da görülebilir. Tek collector çalışır; hiçbir kontrol paketi indirip yüklemez ve çalışan EXE/DLL'leri değiştirmez.

## Veri ve kaynaklar

- NuGet sürümleri: `https://api.nuget.org/v3-flatcontainer/.../index.json`.
- npm son kararlı etiketi: `https://registry.npmjs.org/.../latest`.
- Güvenlik eşleşmeleri: `https://api.osv.dev/v1/querybatch`.
- Dışarı yalnız paket ekosistemi, adı ve sürümü gönderilir. Kullanıcı/log/posta içeriği, tenant sırrı, token veya DB bağlantısı gönderilmez.
- Sabit HTTPS hostları kullanılır, yönlendirme izlenmez. Yanıt boyutu, paket sayısı, paralellik ve süre sınırları vardır. Yeni ağ çıkışları için bu üç hostname'in TCP 443 erişimini şirket politikasına göre tanımlayın.

Sürüm etiketiyle bilinen güvenlik açığı eşleşmesi farklı sonuçlardır. Daha yeni major sürüm bulunması otomatik geçiş gerektirmez. OSV eşleşmesi gerçek sunucuda exploit'in çalıştığı kanıtı değildir. Build/test paketleri üretimde yüklenmeyebilir; tabloda kullanım ayrımı gösterilir. OSV kapsamı tüm üretici duyurularını veya Windows/PostgreSQL güncellemelerini garanti etmez.

## Bildirim

Tamamlanan güvenlik sorgusunda etkilenen paket bulunursa `SecurityUpdate` türünde, kullanıcı hesabı içermeyen bir olay üretilir. OSV batch API bu uygulamada ayrıntılı CVSS çözümlemesi yapmadığı için önem derecesi Unknown gösterilir; olay ihtiyatlı olarak **High** yönlendirilir. Bu gerçek CVSS puanı veya bütün bulguların High olduğu iddiası değildir. Advisory ID, paket sürümü ve OSV bağlantısı bulunur.

IT için etkin, minimum High veya daha düşük, tüm hesaplara açık bir bildirim alıcı kuralı gerekir. Olay türü filtresi varsa **Bağımlılık güvenlik uyarısı** dahil olmalı. Hesap kapsamı belirli kullanıcılarla sınırlı alıcılar, hesapsız sistem olayını almaz. Tekilleştirme ve 24 saat cooldown uygulanır; mevcut outbox/SMTP/Graph gönderim altyapısı kullanılır. Yalnız sürüm eskiliği için mail fırtınası üretilmez. Düzeltilen paketin eski olayı kendiliğinden kapatılmaz; IT doğrulayıp kapatır.

## Arıza ve demo

Kaynak erişim hatası, eksik/bozuk sonuç veya zaman aşımı “güvenli” sayılmaz. Güvenlik sorgusu eksikse panel bunu açıkça belirtir. Eski raporun zamanı görünür; kapalı kontrol güncel tarama yapıldığı anlamına gelmez. Sistem dışı hata olursa iş yeniden denenir; koleksiyonun normal işini ayrı worker yürütür. Demo modunda gerçek kaynak sorgusu ve bildirim yapılmaz. Gerçek mail teslimi tenant üzerinde ayrıca doğrulanmalıdır.

Güncellemeler için: bağımlılığı değiştir → kilitleri/kataloğu üret → test/tarama → Windows self-contained publish → runtime ve manifest doğrulaması → kontrollü kurulum. [Güncelleme rehberi](UPDATES.md).
