# Doğrulama kaydı — 15 Aralık 2026

Bu sürüm Linux geliştirme ortamında .NET SDK 11.0.101, Node 24 ve izole PostgreSQL 18.7 ile kontrol edildi.

- Release derlemesi: başarılı, 0 uyarı / 0 hata.
- .NET testleri: 38 başarılı. Eşik/zaman/hesap ayrımı, cihaz kimliği eksikliği, scoped bildirim, korunan hesap, acil durdurma, rollback/checkpoint atomikliği, optimistic settings concurrency ve sınırlı DB rolü kontrolleri.
- 50.000 giriş kaydı batch ile saklandı; aynı 50.000 kayıt tekrar gönderildiğinde 0 yeni kayıt yazıldı. Bu bir kapasite/SLA garantisi veya eşzamanlı yük testi değildir.
- Playwright: 5 senaryo başarılı. Anonim API erişimi, CSRF, yerel demo girişi, kural/bildirim ekranları, ayar kaydı, audit ve mobil taşma kontrolü.
- Yeni operasyon testleri: kısa ay/şubat, yıl geçişi ve Türkiye gece yarısı; günlük/haftalık dönem; scoped özet; kalıcı tekilleştirme; eski hatırlatma iptali; yenilendi beyanı; atama bilgisinin korunması ve gecikme tekilleştirmesi.
- React TypeScript/Vite production build: başarılı.
- NuGet transitif ve npm paket taraması: tarama anında bilinen açık bulunmadı.
- Windows x64 self-contained publish: başarılı.
- PowerShell betikleri PowerShell parser kontrolünden geçti.

## Henüz ortam üzerinde doğrulanmayanlar

Windows Server servis kurulumu/UAC/WPF/DPAPI/ACL/firewall; gerçek tenant'ın OIDC rolleri ve Graph izinleri; SMTP/Graph mail teslimi; gerçek cihaz verileri; P2 risk sinyalleri ve Entra müdahalesi. Windows üzerinde kurulmadan ve ayrı test hesaplarında entegrasyon kontrolleri tamamlanmadan genel şirket kullanımı açılmamalı.

![Demo paneli](images/dashboard-demo.png)

RC.4: lisans genel anahtarıyla kuyruk durdurma/devam ve teslimat filtreleri; 10.000 geçmiş kaydın tek cihaz gözlemine indirilmesi ve tespit eşdeğerliği test edildi. Paket testleri: değişmiş/ekstra dosya, imzasız güncelleme reddi, SemVer RC sırası ve güvensiz Windows yolları. Gerçek sertifika ile imzalı güncelleme/otomatik geri dönüş Windows ortamında henüz doğrulanmadı.


RC.4 yeni doğrulamaları: xUnit v3/MTP altında 38 test; paket güncellik kontrolünde başarısız/aşırı büyük/eksik yanıtın güvenli sayılmaması; 120 bileşen için gerçek NuGet/npm/OSV sorgusunda 0 kaynak hatası ve 0 güvenlik eşleşmesi. Bu zaman damgasındaki sonuçtur, sonraki duyurular için garanti değildir. İlk canlı kontrol .NET 11.0.1 ortamında yapıldı; Windows runtime'ı ayrıca yayımlanan pakette doğrulanır. Kaynakların ulaşılabilirliği şirket ağında farklı olabilir.
