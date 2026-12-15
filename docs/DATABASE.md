# PostgreSQL

PostgreSQL 18, UTF-8. Zamanlar `timestamptz`, uygulama UTC gönderir. `signins(tenant,id)` birincil anahtar; kullanıcı/tarih indeksleri vardır. Her 250 kayıtta Npgsql batch gönderilir; bütün kaynak dilimi ve checkpoint aynı transaction'dadır. Kaynak sayfalaması tamamlanmazsa checkpoint ilerlemez.

Uygulama kimliği superuser / createdb / createrole / replication yetkisi taşımamalı. Migration hesabı veritabanı sahibi olabilir; serviste onun parolası saklanmaz.

Migration:

```
SKYART_MIGRATION_DATABASE = (migration kullanıcısı bağlantısı; geçici ortam değişkeni)
SkyartGuard.Service.exe --migrate
```

`Guard:TenantId` ve `Guard:Database` temel yapılandırması da mevcut olmalı. Windows sihirbazı bunu yapar. RC.4, 001/002/003/004 migration kaynaklarını uygular ve şema sürümü 4 bekler. Migration'lar tekrar çalıştırıldığında mevcut tabloları silmez; tablo veya sütun değişikliklerini eski migration dosyasını elle değiştirerek yapmayın. Yeni şema değişikliklerini ayrıca sürümleyin.

Uygulama rolüne (rol adı örneği):

```sql
GRANT USAGE ON SCHEMA public TO skyart_guard_app;
GRANT SELECT ON schema_versions TO skyart_guard_app;
GRANT SELECT, INSERT ON signins, audit TO skyart_guard_app;
GRANT SELECT, INSERT, UPDATE ON configuration, checkpoints, incidents, actions, outbox, dispatch_keys, license_renewals, dependency_health TO skyart_guard_app;
GRANT EXECUTE ON FUNCTION guard_cleanup(integer,integer) TO skyart_guard_app;
```

Temizlik dar kapsamlı SECURITY DEFINER fonksiyonuyla yapılır; uygulama hesabına ham log veya audit üzerinde DELETE verilmez. Fonksiyon `search_path` sabitlenmiştir; girdi sürelerine alt/üst sınır uygulanır; tur başına tablo başına en fazla 2000 satır siler. Denetim kayıtları kriptografik WORM değildir; DB sahibine karşı değiştirilemezlik garantisi yoktur.

Aynı sunucu için loopback ve SCRAM; farklı sunucu için `SSL Mode=VerifyFull` ve güvenilir sertifika. Bağlantı hatalarında TLS doğrulamasını kapatmayın. Migration öncesi yedek alın. Düzenli `pg_dump -Fc` ve ayrı ortamda geri yükleme denemesi yapın; parola komut satırına konmamalı. Yedekleri erişim kontrollü, şifreli ortamda saklayın.

50 kullanıcı için başlangıçta partition zorunlu değildir. RC.4, tenant/zaman/olay filtrelerini SQL'de uygular ve cihaz geçmişinde kullanıcı/cihaz başına son gözlemi seçer; bir aylık bütün ham geçmişi belleğe almaz. İlgili yakın zaman pencerelerinin kayıtları halen bellekte değerlendirilir; hacim büyüdüğünde ek SQL agregasyonları ve kalıcı özet tablolar değerlendirilmelidir. Sorgu planı ve bellek tüketimini gerçek hacimle ölçmeden kapasite garantisi vermeyin.
