# Skyart Guard 1.0.0-rc.5

- Yeni **EXE kurulum**: `SkyartGuard-Setup-1.0.0-rc.5.exe`. Mevcut uygulama paketini ve yapılandırma sihirbazını içerir.
- Windows Uygulamalar ve Başlat menüsünde **kaldırıcı**. Servis/firewall/watchdog/program dosyaları kaldırılır; PostgreSQL, veri ve korumalı ayarlar korunur.
- Yükseltmede eski DPAPI ayarlarının otomatik doldurulması. Migration parolası yeniden istenir; kalıcı saklanmaz.
- ViewerScopes, directory/inbox rule ileri ayarları ve DB'deki panel ayarları korunur. Aynı PFX dosyasına tekrar kopyalama engeli giderildi.
- Sabit uygulama kimliği ile sonraki EXE'ler yükseltme olarak kullanılabilir. EXE kurulumunu ZIP dosya güncelleyicisiyle değiştirmek kaldırma kaydını bozabileceğinden engellenir.

Şema sürümü 4 (.NET 11.0.1) korunur. Önce DB/ayar yedeği alın; hazır kurulum dosyasını indirin, `Source code.zip` kullanmayın. EXE PostgreSQL veya Entra/DNS/HTTPS hazırlığını otomatik yapmaz. Kapsamlı README ve kolay başlangıç tablosunu izleyin.

Bu sürüm imzasız pilot/prerelease'tir. CI'da derleme ve ayar koruma testleri geçmesi, gerçek Windows Server'da UAC/WPF/servis/kaldırma ve şirket Entra/mail akışlarının doğrulandığı anlamına gelmez. İlk gerçek kurulumu gözlem modu ve acil durdurma açıkken kabul listesiyle yapın.
