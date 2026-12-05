# Yerel demo ve test

Gerçek Graph kimlik bilgisi gerekmez. PostgreSQL gerekir; izole bir geliştirme veritabanı kullanın. Üretim veritabanında test çalıştırmayın.

## Demo

1. PostgreSQL'de ayrı bir geliştirme veritabanı hazırlayın.
2. `dotnet dev-certs https --trust` ile yerel geliştirme sertifikası hazırlayın. Windows/macOS'ta güven ilişkisini kurun; Linux'ta tarayıcı güvenini ayrıca yapılandırmak gerekebilir.
3. User Secrets veya ortam değişkenleriyle şu anahtarları verin; parolaları repoya yazmayın:

```
ASPNETCORE_ENVIRONMENT=Development
Guard__Demo=true
Guard__TenantId=11111111-1111-4111-8111-111111111111
Guard__DirectoryAuditEnabled=false
Guard__Database=(yalnızca geliştirme bağlantısı)
ASPNETCORE_URLS=https://localhost:7443
```

4. `dotnet run --project src/SkyartGuard.Service --no-launch-profile -- --migrate`
5. `npm ci --prefix web` ve `npm run build --prefix web`.
6. `dotnet run --project src/SkyartGuard.Service --no-launch-profile`.
7. `https://localhost:7443` adresinde Yerel demo oturumunu aç. Demo girişi yalnızca loopback'ten kabul edilir; prod ortamda etkinleştirilemez. Demo'da mail işleri gönderilmez; gerçek hesap müdahalesi bloklanır.

İlk çalışma varsayılan olarak 60 dakika geriye bakar; catch-up sırasında ilk birkaç turdaki eski örnek olaylar güncel tespit penceresine girmeyebilir. Sonra güncel örnekler gelir. Panelden toplama sıklığını en az 10 saniye yapıp Şimdi kontrol et kullanılabilir.

Vite dev proxy'sindeki `secure:false` yalnızca yerel self-signed geliştirme HTTPS içindir. Üretim derlemesinde proxy yoktur; React aynı ASP.NET Core origin'inden sunulur.

## Test

- Kural testleri: `dotnet test --filter FullyQualifiedName~EngineTests`.
- PostgreSQL entegrasyonu: izole, migrate edilmiş DB bağlantısını `SKYART_TEST_DATABASE` ile verip `dotnet test` çalıştırın. Değişken yoksa entegrasyon testi bilinçli olarak başarısız olur; test yanlışlıkla başarılı sayılmaz.
- Tarayıcı: demo sunucusu açıkken `cd web; npx playwright install chromium; npx playwright test`. Linux'ta sistem Chromium'u için `CHROMIUM_PATH` verilebilir. Varsayılan yol `/usr/bin/chromium`.
- Güvenlik taraması: `dotnet list SkyartGuard.slnx package --vulnerable --include-transitive` ve `npm audit --prefix web`.

CI, PostgreSQL servis container'ı ile entegrasyon testlerini çalıştırır. Gerçek Entra tenant'ı ve SMTP sağlayıcısı CI'da kullanılmaz.
