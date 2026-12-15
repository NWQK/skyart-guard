# Entra bağlantısı ve izin özeti

Ekran yolları, sertifika komutları ve setup alan eşleştirmesi için önce [README adım adım kurulum rehberini](../README.md#5-entrada-tenant-kimliğini-alın) kullanın.

Global Administrator hesabını uygulamada kullanmayın. Üç ayrı single-tenant uygulama kaydı kullanın. Entra yönetici erişimi, gerekli log/risk lisansına sahip olunduğunu tek başına kanıtlamaz. Tenant'ta P1/P2 ve ilgili API lisans koşullarını doğrulayın.

## 1. Panel giriş uygulaması (Web)

- Web redirect URI: `https://PANEL-DNS-ADI:7443/signin-oidc`.
- Implicit grant açmayın. Authorization Code + PKCE kullanılır.
- Ayrı client secret oluşturun ve yalnızca kurulum ekranına girin. Son kullanma tarihini izleyin.
- App roles (user/group assignment): `Skyart.Admin`, `Skyart.Analyst`, `Skyart.Viewer`, `Skyart.ScopedViewer`.
- Enterprise Application üzerinde **Assignment required = Yes**. İlk IT yöneticisine `Skyart.Admin` atayın. MFA/Conditional Access politikasını uygulayın; acil erişim hesaplarını planlı yönetin.
- Admin: kurallar, alıcılar, güvenlik ayarları, müdahale ve denetim. Analyst: tüm olayları inceleme/durum değiştirme. Viewer: tüm kayıtları salt okunur görme. ScopedViewer: yalnızca yapılandırılan kullanıcı kimlikleri.
- ScopedViewer için kurulum yapılandırmasına `ViewerScopes:ENTRA-USER-OBJECT-ID: ["TARGET-USER-ID"]` eklenir (yazım: gerçek Entra object ID). Bu yapılandırma UI üzerinden henüz düzenlenmez. `Skyart.Viewer` rolünü aynı kullanıcıya da atarsanız tüm kapsam açılır; scoped kullanıcıya yalnızca ScopedViewer verin.
- Yöneticilerin mail alması, panel veya müdahale yetkisi vermez.

## 2. Collector / mail uygulaması

- Application permission `AuditLog.Read.All`: kullanıcı sign-in ve directory audit kayıtları.
- Sertifika oluşturun; yalnızca public sertifikayı Entra'ya yükleyin. Private key içeren PFX'i setup üzerinden verin. Collector ve web uygulamalarının kimliklerini karıştırmayın.
- Bildirim gönderimi için önerilen yöntem Exchange Online Application RBAC ile sadece gönderici mailbox kapsamında `Application Mail.Send` atamaktır; README'de tam komutlar bulunur. Bu yöntemde Entra üzerinden ayrıca tenant genelinde application `Mail.Send` vermeyin. Entra grant'ları ve Exchange RBAC yetkileri toplamsaldır; dar RBAC kapsamı mevcut geniş Entra iznini kısıtlamaz. Var olan application `Mail.Send` yöntemi kullanılacaksa uygun dar Application Access Policy ve gerçek kapsam dışı erişim testi gerekir.
- İsteğe bağlı inbox rule kontrolü için `MailboxSettings.Read` yetkisini yalnız izlenecek mailbox'larla sınırlayın; RBAC yöntemi seçilirse `Application MailboxSettings.Read` ve dar kapsam kullanın, ayrıca tenant genelinde Entra mail izni vererek kapsamı delmeyin. `Guard:InboxRulesEnabled=true`, `Guard:MailboxIds=[object IDs]`. MailboxIds boşsa hiçbir mailbox taranmaz.
- Admin consent verin. Önce salt okunur toplama ve gerçek kayıtlarda field coverage kontrolü yapın.
- Graph sign-in endpoint v1.0; interactiveUser ve nonInteractiveUser olayları toplanır. Workload/service principal/managed identity girişleri ayrı kapsamdır, bu sürüm bunları kullanıcı olaylarıyla karıştırmaz.

## 3. Müdahale uygulaması — isteğe bağlı ve ayrı

- Oturum iptali: `User.RevokeSessions.All`.
- Hesap etkinliğini değiştirme: `User.EnableDisableAccount.All` ve gerekli okuma izni `User.Read.All`. Ayrı application identity / sertifika kullanın.
- Hedef hesabın rolüne ve Entra kısıtlarına göre ek dizin rolü gerekebilir. Geniş rol vermeden önce Microsoft'un güncel izin belgesine göre doğrulayın. Korunan/acil erişim hesaplarını uygulama ayarına ekleyin.
- Test hesabında önce onaylı oturum iptali, ardından hesap kapatma akışını deneyin. Mevcut access token'ların etkisi uygulama/CAE davranışına göre gecikebilir.
- Acil durdurma açıkken hiçbir uygulama müdahalesi yapılmaz. Devam eden uzak çağrı geri alınamaz. `Unknown` sonuçlar otomatik tekrarlanmaz; Entra'da kontrol edin. Otomatik hesap geri açma yoktur.

## Bağlantı doğrulaması

1. Loglar sayfalama ve tenant kimliğiyle geliyor mu?
2. Bir başarısız test girişi koduyla doğru kaydediliyor mu?
3. Cihaz kimliği hangi istemcilerde mevcut?
4. Graph mail test alıcısına ulaşıyor mu?
5. Bağımsız SMTP alıcısına TLS ile ulaşıyor mu?
6. Admin olmayan kullanıcı settings ve response API'lerinde 403 alıyor mu?
7. Gerçek şirket verisiyle eşik ve yanlış alarm oranlarını gözlemleyin; sonra onay modunu açın.

Exchange RBAC ile Entra grant'larının birlikte davranışı: [resmî Application RBAC belgesi](https://learn.microsoft.com/en-us/exchange/permissions-exo/application-rbac).

Resmi kaynaklar: [Graph sign-ins](https://learn.microsoft.com/en-us/graph/api/signin-list), [Revoke sessions](https://learn.microsoft.com/en-us/graph/api/user-revokesigninsessions), [Update user](https://learn.microsoft.com/en-us/graph/api/user-update), [Inbox rules](https://learn.microsoft.com/en-us/graph/api/mailfolder-list-messagerules).
