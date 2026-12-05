# Doğrulama kaydı — 5 Aralık 2026

Bu sürüm Linux geliştirme ortamında .NET SDK 10.0.404, Node 24 ve izole PostgreSQL 18.7 ile kontrol edildi.

- Release derlemesi: başarılı, 0 uyarı / 0 hata.
- .NET testleri: 20 başarılı. Eşik/zaman/hesap ayrımı, cihaz kimliği eksikliği, scoped bildirim, korunan hesap, acil durdurma, rollback/checkpoint atomikliği, optimistic settings concurrency ve sınırlı DB rolü kontrolleri.
- 50.000 giriş kaydı batch ile saklandı; aynı 50.000 kayıt tekrar gönderildiğinde 0 yeni kayıt yazıldı. Bu bir kapasite/SLA garantisi veya eşzamanlı yük testi değildir.
- Playwright: 2 senaryo başarılı. Anonim API erişimi, CSRF, yerel demo girişi, kural/bildirim ekranları, ayar kaydı, audit ve mobil taşma kontrolü.
- React TypeScript/Vite production build: başarılı.
- NuGet transitif ve npm paket taraması: tarama anında bilinen açık bulunmadı.
- Windows x64 self-contained publish: başarılı.
- Beş PowerShell betiği PowerShell parser kontrolünden geçti.

## Henüz ortam üzerinde doğrulanmayanlar

Windows Server servis kurulumu/UAC/WPF/DPAPI/ACL/firewall; gerçek tenant'ın OIDC rolleri ve Graph izinleri; SMTP/Graph mail teslimi; gerçek cihaz verileri; P2 risk sinyalleri ve Entra müdahalesi. Windows üzerinde kurulmadan ve ayrı test hesaplarında entegrasyon kontrolleri tamamlanmadan genel şirket kullanımı açılmamalı.

![Demo paneli](images/dashboard-demo.png)
