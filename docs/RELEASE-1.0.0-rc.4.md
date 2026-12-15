# Skyart Guard 1.0.0-rc.4

Microsoft 365 erken uyarı uygulamasının güvenlik ve bağımlılık bakım sürümü; **pilot / prerelease**.

## Değişiklikler

- Platform .NET 11.0.1 / SDK 11.0.101'e taşındı. OpenIdConnect, WindowsServices ve ProtectedData 11.0.1; Microsoft.Bcl.Cryptography açık düzeltmesi açıkça 11.0.1'e sabitlendi. Eski 10.0.2 dolaylı kriptografi paketi artık çözülmüyor.
- Npgsql 11.0.0, MailKit 5.1.0, TypeScript 7.0.2, Vite 8.4.3, React Vite eklentisi 6.3.1, Lucide 1.92.0, Playwright 1.66.0, Vitest 5.1.2 ve React tip paketleri güncellendi. React/React DOM 19.3.1 güncel sürümde kaldı.
- Legacy xUnit 2 ve kullanılmayan VSTest/collector paketleri yerine xUnit v3 4.0.4 / Microsoft.Testing.Platform kullanılıyor.
- Yönetici panelinde periyodik bağımlılık sürümü/güvenlik kontrolü; aralık, manuel istek, kaynak hata gösterimi ve güvenlik eşleşmesi için IT alıcılarına olay yönlendirmesi eklendi. Otomatik paket yükleme yoktur.
- Setup'ta x64/Windows build, boş disk alanı, port çakışması ve sertifikanın başlangıç tarihi kontrolü eklendi.
- Şema sürümü 4: son bağımlılık kontrolü için `dependency_health` tablosu.

## Kurulum / yükseltme

1. RC.4 ZIP'i açın, SHA256SUMS.txt ile hash'i kontrol edin. Kaynak kod ZIP'ini hazır kurulum sanmayın.
2. PostgreSQL ve korumalı yapılandırmayı yedekleyin.
3. Şema değiştiğinden RC.3 dosya güncelleyicisiyle geçmeyin; **yeni paketin scripts/Setup.cmd** akışını tüm alanları yeniden girerek çalıştırın. Mevcut veritabanını yeniden oluşturmayın/silmeyin.
4. Gözlem modu ve acil durdurmayı açık tutun. [Pilot kabul listesi](https://github.com/NWQK/skyart-guard/blob/main/docs/PILOT-CHECKLIST.md) ile ilerleyin.

Paket self-contained .NET 11 runtime içerir; ayrıca .NET/Node.js kurmak gerekmez. PostgreSQL önceden kurulu olmalıdır. Üretim kod imzalama sertifikası verilmediği için bu geliştirme paketi **imzasızdır**; SHA256 yayıncı kimliği doğrulaması değildir. Gerçek Entra, Graph/SMTP mail teslimi ve Windows Server servis/rollback davranışı şirket ortamında kabul testinden geçirilmelidir. Bu sürümün test sonuçları gerçek tenant entegrasyonunun doğrulandığı anlamına gelmez.
