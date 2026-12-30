# Skyart Guard

Yerel sunucuda çalışan Microsoft 365 erken uyarı ve inceleme sistemi. .NET 11, React/TypeScript ve PostgreSQL. Windows Server 2022'ye doğrudan servis kurulumu hedeflenir. Active Directory kurulumu gerekmez; mümkünse domain controller üzerinde çalıştırmayın.

## Kolay başlangıç — ilk kez kuracaklar

Bu program bir Windows sunucusuna kurulur; diğer kullanıcılar paneli tarayıcıdan açar. Bilgisayarlara tek tek servis kurulmaz.

| İşlem | Kim hazırlamalı? |
|---|---|
| PostgreSQL ve iki DB hesabı | IT / veritabanı yöneticisi |
| Şirket içi panel adresi, DNS ve güvenilir HTTPS sertifikası | IT / ağ yöneticisi |
| Entra Web/Collector kayıtları, sertifika ve rol/izinler | Yetkili Entra yöneticisi |
| Mail gönderici kutusu ve dar Exchange mail kapsamı | Exchange yöneticisi |
| Hazır bilgilerle EXE ekranını doldurmak | Sunucuda yerel yönetici yetkili kurulum sorumlusu |

Hazırlıklar tamamlandıysa:

1. [Releases](https://github.com/NWQK/skyart-guard/releases) bölümünden **SkyartGuard-Setup-1.0.0-rc.9.exe** ve SHA256 dosyasını indirin; kaynağını/hash'i doğrulayın. `Source code.zip` kurulum değildir.
2. EXE'yi açıp yönetici iznini onaylayın. Kurulum ve ardından bağlantı bilgilerini isteyen yapılandırma penceresi açılır.
3. İlk kurulumda aşağıdaki ayrıntılı rehberdeki bilgileri girin. Yükseltmede aynı makinenin eski ayarları otomatik gelir; **migration parolası yeniden girilir**.
4. Panel adresini tarayıcıda açın, IT hesabınızla girin ve bağlantı/mail testlerini yapın. İlk pilotta gözlem modu ve acil durdurma açık kalır.
5. Silmek için **Windows Ayarlar → Uygulamalar → Yüklü uygulamalar → Skyart Guard → Kaldır** veya Başlat menüsündeki **Skyart Guard Kaldır** öğesini kullanın.

EXE, PostgreSQL'i otomatik kurmaz; DNS/sertifika veya Entra yetkilerini kendisi üretip onaylamaz. Bu konulara tamamen yabancı bir kişinin IT desteği olmadan güvenli kurulum yapabileceği varsayılmamalıdır. Yapılandırma penceresi kapatılır veya hata oluşursa son ekran bunu belirtir; EXE yeniden çalıştırılabilir. Sessiz/sıfır etkileşimli dağıtım bu sürümde desteklenmez.

Kaldırıcı servisi, uygulama firewall kuralını, SkyartGuardWatchdog görevini ve program dosyalarını kaldırır. **PostgreSQL/veritabanı, ProgramData'daki şifreli ayarlar, sertifikalar ve veri yedekleri korunur.** Bunları silmek ayrı ve bilinçli bir veri imha işlemidir. [EXE kurulum/yükseltme rehberi](docs/EXE-INSTALLER.md).

## İçerik

- Etkileşimli ve etkileşimsiz kullanıcı girişlerini Graph üzerinden toplama; sayfalama, örtüşmeli zaman dilimleri ve kalıcı kontrol noktası.
- Tenant + kaynak kimliği ile tekrar ayıklama; Npgsql batch işlemleri; kayıtlar ve kontrol noktası tek transaction içinde.
- Hesap bazında başarısız deneme, IP üzerinden farklı hesaplara deneme, şirket geneli yoğunluk, başarısızlık sonrası başarı, cihaz sayısı, alışılmadık cihaz, belirli dizin değişiklikleri ve isteğe bağlı gelen kutusu yönlendirme kuralı kontrolleri.
- Panelden eşik, süre, önem seviyesi, istisnalar, hesap bazlı özel kural kopyaları, müdahale modu, alıcı kapsamları ve saklama süresi yönetimi.
- Olay birleştirme, kullanıcı zaman çizelgesi, inceleme durumu/notları, denetim ve müdahale geçmişi.
- Graph mail ve bağımsız SMTP kanalı; kalıcı outbox, sınırlı yeniden deneme, kapsam denetimi.
- Entra OIDC giriş; güvenli HttpOnly cookie; CSRF, rol denetimi, CSP, istek sınırları. React'a Graph token'ı veya veritabanı parolası verilmez.
- Gözlem / yetkili onayı / koşullu otomatik müdahale; acil durdurma, korunan hesaplar, saatlik sınır, belirsiz işlemi otomatik tekrarlamama.
- Windows kurulum ekranı, DPAPI yapılandırması, sanal servis hesabı, HTTPS ve yerel ağ firewall kuralı.

## Adım adım kurulum — Windows Server 2022

Bu bölüm mevcut **RC.8** paketinin gerçek setup alanlarına göre hazırlanmıştır. Önce PostgreSQL, DNS/HTTPS ve Entra bilgilerini hazırlayın; sonra setup'ı doldurun. Entra işlemlerini daha sonra yapmak isterseniz dosyalar ve DB önceden hazırlanabilir, ancak eksik Entra alanlarıyla servis başlatılmaz. RC.5 ile aynı makinedeki korumalı ayarlar otomatik doldurulur; migration parolası saklanmadığından yeniden girilir.

Kurulum sırası: **paket → DNS/HTTPS ve port → PostgreSQL → Entra Web → Collector → mail kapsamı → isteğe bağlı müdahale/SMTP → setup → bağlantı testleri**.

Hızlı bölüm bağlantıları: [Adres ve port](#3-panel-adresini-ve-portunu-seçin) · [PostgreSQL](#4-postgresqli-ve-uygulama-veritabanını-hazırlayın) · [Web uygulaması](#6-panel-giriş-uygulamasını-oluşturun--skyart-guard-web) · [Collector](#7-log--mail-uygulamasını-oluşturun--skyart-guard-collector) · [Mail yetkisi](#8-ana-mail-gönderimini-tek-posta-kutusuyla-sınırlayın) · [Setup alanları](#11-setupı-doldurun--alan-eşleştirmesi) · [İlk testler](#12-ilk-açılış-ve-zorunlu-bağlantı-testleri).

### 1. Kurulumdan önce hazır olacaklar

| Gereken | Nereden / neden? |
|---|---|
| Windows Server 2022 x64 ve yerel yönetici erişimi | Servis, firewall ve korumalı ayarların kurulumu |
| PostgreSQL 18 ve `psql.exe` | Setup PostgreSQL'i kendisi indirmez veya kurmaz |
| Panel DNS adı ve sabit yerel sunucu IP'si | İstemciler paneli aynı adla açmalı |
| Özel anahtarlı, geçerli HTTPS `.pfx` ve parolası | Sertifikanın SAN alanı panel DNS adını kapsamalı; istemciler sertifika zincirine güvenmeli |
| Microsoft Entra tenant kimliği | Bütün uygulamalar aynı şirket tenant'ında olacak |
| Entra uygulama kaydı / yönetici onayı verebilen hesap | Uygulama yöneticinin parolasıyla çalışmaz; bu hesap yalnızca kurulum işlemleri içindir |
| Exchange Online'da gönderici posta kutusu ve yetkili Exchange yöneticisi | Ana bildirim kanalı için; isteğe bağlı SMTP bundan ayrıdır |
| Güçlü, birbirinden farklı DB parolaları ve sertifika parolaları | Şirket parola kasasında saklanır; GitHub'a, ekran görüntüsüne veya sohbete gönderilmez |

Sunucuda ayrıca .NET SDK, Node.js, npm veya IIS kurmak gerekmiyor: Windows paketi .NET runtime'ını ve derlenmiş paneli içerir. PostgreSQL ayrı kurulur. Active Directory zorunlu değildir. Mümkünse domain controller yerine ayrı bir sunucu/VM kullanın.

Entra yönetici ekranına erişebilmek, sign-in log API'si ve risk verileri için gereken lisansların bulunduğunu tek başına göstermez. Microsoft'un tenant'ınıza uygun lisans koşullarını doğrulayın; bazı risk alanları P2 gerektirebilir.

### 2. Doğru paketi indirin ve klasörleri ayırın

1. Önce [GitHub Releases](https://github.com/NWQK/skyart-guard/releases) bölümündeki **v1.0.0-rc.9** prerelease'in Windows ZIP ve SHA256SUMS dosyalarını tercih edin. Yayın tamamlanmamışsa veya build artifact'i gerekiyorsa [GitHub → Actions → Windows package](https://github.com/NWQK/skyart-guard/actions/workflows/release.yml) sayfasına girin.
2. Başarılı çalışmayı açın. **Artifacts → SkyartGuard-Windows** dosyasını indirin. GitHub oturumu gerekebilir; artifact saklama süresi dolmuşsa yeni paketleme çalışması gerekir.
3. Artifact arşivini, ardından içindeki `SkyartGuard-...-win-x64.zip` dosyasını açın. Setup'ı ZIP içinden çalıştırmayın.
4. Örneğin `C:\SkyartGuard-Paket` altında şu yapıyı görmelisiniz:

```text
C:\SkyartGuard-Paket\
  app\SkyartGuard.Service.exe
  scripts\Setup.cmd
  scripts\Setup.ps1
  scripts\Initialize-Database.ps1
  scripts\Verify-Package.ps1
  docs\
  package-manifest.json
  README.md
```

**Code → Download ZIP hazır kurulum değil, kaynak koddur.** Sertifika/parola/ek dosyaları paket klasörüne koymayın; paket doğrulaması manifest dışındaki dosyaları reddeder. Örneğin sertifikalar için ayrı, erişimi sınırlı `C:\SkyartGuard-Secrets` kullanın.

RC.4 geliştirme paketi **imzasızdır**. Setup SHA256 dosya bütünlüğünü kontrol eder; bu yayıncı kimliği doğrulaması değildir. İmzalı paket ve güvenilir güncelleyici için [güncelleme rehberini](docs/UPDATES.md) okuyun. Yalnızca kaynağını doğruladığınız paketi çalıştırın.

### 3. Panel adresini ve portunu seçin

Bu rehberde `guard.skyart.local` **yalnızca örnek şirket içi DNS adıdır**. Mevcut şirket domaininizin adı olduğu varsayılmaz. Gerçek adı şirketin DNS yapısına ve sertifikasına göre seçin. Sahibi olduğunuz `skyart.com` altında `guard.skyart.com` da kullanılabilir; yalnızca iç DNS'te yerel IP'ye yönlenmesi paneli internete açmaz. `.local` için genel bir sertifika otoritesinden sertifika beklemeyin; kurumsal CA ve istemci güveni gerekir. Public sertifika kullanacaksanız sahibi olduğunuz gerçek domain adını seçin.

| Örnek değer | Anlamı |
|---|---|
| `guard.skyart.local` | Seçilecek panel adı; kendi gerçek adınızla değiştirin |
| `192.168.10.20` | Örnek sunucu yerel IP'si; gerçek IP'nizle değiştirin |
| `7443` | Varsayılan panel HTTPS portu; setup'ta değiştirilebilir |
| `https://guard.skyart.local:7443` | Tarayıcıdan açılacak örnek adres |
| `https://guard.skyart.local:7443/signin-oidc` | Entra Web uygulamasına yazılacak örnek dönüş adresi |

1. İç DNS yöneticiniz panel adı için sunucunun yerel IP'sine giden **A kaydı** oluştursun. DNS için Active Directory şart değildir; mevcut DNS sunucusu kullanılabilir. Tek cihazda hosts kaydı yalnızca geçici test çözümüdür.
2. Kurumsal CA'nızdan veya seçtiğiniz gerçek domaine uygun sertifika sağlayıcısından, bu DNS adını SAN alanında içeren **Server Authentication** sertifikası alın. DNS adını HTTPS sertifikası olmadan sadece IP ile değiştirmek isim uyuşmazlığı oluşturabilir.
3. Windows sertifika deposundaki uygun sertifika için `certlm.msc → Personal / Kişisel → Certificates / Sertifikalar → ilgili sertifika → All Tasks / Tüm Görevler → Export / Dışa aktar` yolunu kullanın. Özel anahtarı dışa aktarabiliyorsanız **Yes, export the private key → PFX → güçlü parola** seçin. Anahtar dışa aktarılamıyorsa CA/sertifika yöneticinizden setup'a uygun PFX temin edin.
4. PFX'i paket klasörünün dışında saklayın. Kurumsal CA kullanılıyorsa istemcilerin, güvenilir kaynaktan doğruladığınız kök/ara CA sertifikalarına güvenmesi gerekir. Rastgele bir sertifikayı Trusted Root'a eklemeyin; doğrulamayı kapatmayın.
5. İstemciden DNS'i, sunucuda port kullanımını kontrol edin:

```powershell
Resolve-DnsName guard.skyart.local
Get-NetTCPConnection -LocalPort 7443 -State Listen -ErrorAction SilentlyContinue
```

Port zaten doluysa hangi uygulamanın kullandığını inceleyin; mevcut servisi rastgele durdurmayın. Başka boş port seçebilirsiniz. **Program otomatik boş port seçmez.** Setup `1024–65535` aralığını kabul eder; seçilen portun kullanılabilirliğini ayrıca kontrol edin. Panel adı için yalnızca hostname girilir: başına `https://` veya sonuna port/yol yazılmaz. Port ayrı alandadır.

Örneğin `8443` seçerseniz tarayıcı adresi `https://guard.skyart.local:8443`, Entra dönüş adresi `https://guard.skyart.local:8443/signin-oidc` olmalıdır. Panel adresi, TLS adı ve Entra dönüş adresi birbiriyle uyumlu olmalıdır.

### 4. PostgreSQL'i ve uygulama veritabanını hazırlayın

1. PostgreSQL 18'i [resmî Windows indirme sayfasından](https://www.postgresql.org/download/windows/) kurun. **Server ve Command Line Tools (`psql.exe`)** gerekli; pgAdmin isteğe bağlıdır. Kurulumda belirlediğiniz `postgres` yönetici parolasını kasaya kaydedin.
2. Aynı sunucudaysa PostgreSQL yalnız loopback (`localhost`) dinlesin. `pg_hba.conf` içindeki ilgili TCP kuralları `127.0.0.1/32` ve `::1/128` için `scram-sha-256` kullansın; `trust` veya `0.0.0.0/0` açmayın. Varsayılan DB portu `5432`'dir; panel portundan ayrıdır.
3. Windows Services'te PostgreSQL servisinin çalıştığını kontrol edin. `psql.exe` yolunu doğrulayın:

```powershell
& 'C:\Program Files\PostgreSQL\18\bin\psql.exe' --version
Get-Service '*postgres*'
```

4. **Yeni ve bu uygulamaya ayrılmış DB** için yönetici PowerShell açıp çalıştırın:

```powershell
Set-Location 'C:\SkyartGuard-Paket'
.\scripts\Initialize-Database.ps1 -Psql 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
```

Bu PowerShell oturumunda betik çalıştırma kurum politikasıyla engelleniyorsa imzalı/onaylı betik dağıtım sürecini kullanın; makinenin execution policy'sini kalıcı olarak gevşetmeyin.

5. Sorulan alanlara PostgreSQL yönetici kullanıcı adı/parolasını, ardından **en az 16 karakter ve birbirinden farklı** iki yeni parola girin. Betik şu yapıyı oluşturur:

| Oluşturulan | Setup'ta kullanılacağı alan |
|---|---|
| `skyart_guard` | Veritabanı adı |
| `skyart_guard_app` | Uygulama kullanıcısı |
| Bu hesap için verdiğiniz parola | Uygulama parolası |
| `skyart_guard_migrator` | Migration kullanıcısı |
| Bu hesap için verdiğiniz diğer parola | Migration parolası |

`postgres` yönetici hesabını uygulama kullanıcısı yapmayın. Betik mevcut `skyart_guard` veritabanını görünce veri koruması için durur. Yeniden kurulumda DB'yi silmeyin; var olan hesaplarla Setup kullanın. Önceki başarısız denemeden roller kalmışsa betiği tekrar tekrar çalıştırmadan DBA ile kontrol edin. Ayrıntılar: [PostgreSQL rehberi](docs/DATABASE.md).

### 5. Entra'da tenant kimliğini alın

1. [Microsoft Entra yönetim merkezini](https://entra.microsoft.com/) açın ve doğru şirket dizinine geçin.
2. **Entra ID → Overview / Genel bakış → Tenant ID / Kiracı kimliği** değerini kopyalayın. Arayüz sürümüne göre menü adı **Identity / Kimlik** altında görünebilir.
3. Bu GUID setup'taki **Tenant kimliği (GUID)** alanına girilecek.

Access token'ı elle üretmeyin veya herhangi birine göndermeyin. Uygulama kendi kimliğiyle token alır ve SDK üzerinden yeniler.

### 6. Panel giriş uygulamasını oluşturun — `Skyart Guard Web`

1. **Entra ID → App registrations / Uygulama kayıtları → New registration / Yeni kayıt** yoluna girin.
2. Ad: `Skyart Guard Web`.
3. Supported account types: **Accounts in this organizational directory only / Yalnızca bu kuruluş dizinindeki hesaplar**.
4. Redirect URI platformu: **Web**. Seçtiğiniz gerçek ad/port ile örneğin `https://guard.skyart.local:7443/signin-oidc` yazın ve kaydedin. Sondaki yol tam olarak `/signin-oidc` olmalı.
5. **Overview → Application (client) ID / Uygulama (istemci) kimliği** değerini alın. Setup'taki **Web giriş uygulamasının client kimliği** alanına gireceksiniz. **Object ID ile karıştırmayın.**
6. **Authentication / Kimlik doğrulama** bölümünde Web dönüş adresini kontrol edin. Implicit access/ID token grant ve public-client flow açmayın; uygulama Authorization Code + PKCE kullanır.
7. **Certificates & secrets / Sertifikalar ve gizli diziler → Client secrets → New client secret** yoluyla şirket politikasına uygun kısa süreli bir sır oluşturun. **Value / Değer** alanını hemen kasaya alın; daha sonra tekrar gösterilmez. **Secret ID değil, Value** setup'taki **Web giriş uygulamasının client secret değeri** alanına yazılır. Son kullanma tarihi için bakım kaydı oluşturun.
8. Bu Web uygulamasına log okuma, mail gönderme veya hesap kapatma application izinleri vermeyin. Panel oturumu `openid` ve `profile` kapsamlarını kullanır; Graph yetkileri ayrı uygulamadadır.

#### 6.1. Panel rollerini tanımlayın

`Skyart Guard Web → App roles / Uygulama rolleri → Create app role` altında şu dört rolü tek tek oluşturun. Allowed member types: **Users/Groups**, Enabled: **Yes**. Value alanları aşağıdakiyle birebir aynı olmalı:

| Display name örneği | Value | Yetki |
|---|---|---|
| Skyart Yönetici | `Skyart.Admin` | Ayarlar, alıcılar, denetim ve izin verilen müdahaleler |
| Skyart Analist | `Skyart.Analyst` | Tüm olayları inceleme, durum/not ve sorumlu güncelleme |
| Skyart Görüntüleyici | `Skyart.Viewer` | Tüm olayları/kayıtları salt okunur görme |
| Skyart Kapsamlı Görüntüleyici | `Skyart.ScopedViewer` | Yalnız ayrıca tanımlanmış hesap kapsamını görme |

Description alanına tablodaki açıklamayı yazabilirsiniz. Ardından:

1. **Entra ID → Enterprise applications / Kurumsal uygulamalar → Skyart Guard Web → Properties / Özellikler** ekranında **Assignment required? / Atama gerekli mi? = Yes** yapın ve kaydedin.
2. **Users and groups / Kullanıcılar ve gruplar → Add user/group**: ilk IT yöneticinizi seçin, **Skyart.Admin** rolünü atayın. Kullanıcı kendine Entra Global Administrator rolü vermek zorunda değildir; buradaki rol uygulama içi roldür.
3. İlk pilotta sadece IT yöneticisini atayın. İkinci bir test hesabıyla rol ayrımını doğrulayın. Rol değişikliklerinden sonra panelden çıkıp yeniden giriş yapın; eski cookie'de eski rol kalabilir.
4. Şirketin MFA / Conditional Access politikasını bu panel oturumuna uygun uygulayın. Bir gruba atama kullanılacaksa ilgili lisans ve grup atama koşullarını ayrıca doğrulayın.

`Skyart.ScopedViewer` için hedef kullanıcı GUID listesi ayrıca `ViewerScopes` yapılandırmasında bulunmalıdır. RC.4 setup'ında bu liste için alan yoktur; kapsam yapılandırılmadan bu rolü kullanmayın. Aynı kişiye `Skyart.Viewer` da verirseniz bütün kayıtları görür. Yöneticiye bildirim maili göndermek, ona kendiliğinden panel rolü vermez. Ayrıntılar: [Entra rehberi](docs/ENTRA.md).

### 7. Log / mail uygulamasını oluşturun — `Skyart Guard Collector`

1. **App registrations → New registration**: ad `Skyart Guard Collector`, account type **single tenant**. Redirect URI boş bırakılır.
2. **Application (client) ID** değerini kasaya not edin. Bu, setup'taki **Log okuma uygulamasının client kimliği** değeridir.
3. **API permissions / API izinleri → Add a permission → Microsoft Graph → Application permissions** seçin. **Delegated permissions seçmeyin.**
4. `AuditLog.Read.All` ekleyin.
5. Yetkili yöneticiyle **Grant admin consent for … / Yönetici onayı ver** işlemini yapın; onay durumu başarılı görünmeli.
6. Collector'a `Directory.ReadWrite.All`, `User.ReadWrite.All` veya Global Administrator gibi geniş yetkiler vermeyin. Giriş/dizin loglarını okuma için yazma izni gerekmez.

#### 7.1. Collector sertifikasını hazırlayın ve public kısmını Entra'ya yükleyin

Collector, client secret yerine özel anahtarlı uygulama sertifikası kullanır. Bu sertifika **panelin HTTPS sertifikasından ayrıdır**. Entra'ya public `.cer` yüklenir; private-key içeren `.pfx` setup'a verilir.

Sunucuda yönetici PowerShell'de, paket klasörünün dışında korumalı dizin oluşturun:

```powershell
$secretDir = 'C:\SkyartGuard-Secrets'
New-Item -ItemType Directory -Force $secretDir | Out-Null
icacls.exe $secretDir /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F'
if ($LASTEXITCODE -ne 0) { throw 'Sertifika dizini korunamadı.' }

$collectorCert = New-SelfSignedCertificate `
    -Type Custom `
    -Subject 'CN=SkyartGuard-Collector' `
    -FriendlyName 'Skyart Guard Collector' `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 `
    -KeySpec Signature -KeyUsage DigitalSignature -KeyExportPolicy Exportable `
    -NotAfter (Get-Date).AddMonths(12)

$pfxPassword = Read-Host 'Collector PFX için güçlü parola' -AsSecureString
Export-PfxCertificate -Cert $collectorCert `
    -FilePath "$secretDir\collector.pfx" -Password $pfxPassword | Out-Null
Export-Certificate -Cert $collectorCert `
    -FilePath "$secretDir\collector.cer" | Out-Null
```

Bu self-signed sertifika uygulamanın Entra'daki kimliğine yüklenir; HTTPS için kullanılmaz ve istemcilerin Trusted Root deposuna eklenmez. Şirketin sertifika üretim politikası farklıysa ona uyun. Süre bitmeden yenileme planlayın; PFX parolasını kasaya kaydedin.

1. **Skyart Guard Collector → Certificates & secrets → Certificates → Upload certificate** bölümüne `C:\SkyartGuard-Secrets\collector.cer` dosyasını yükleyin.
2. Parmak izi ve geçerlilik tarihini kontrol edin.
3. Setup'taki **Graph uygulama sertifikası .pfx yolu** alanına `C:\SkyartGuard-Secrets\collector.pfx` girin; **Graph PFX parolası** alanına bu dosya için seçtiğiniz parolayı yazın.
4. PFX veya özel anahtarı Entra'ya, GitHub'a veya sohbete yüklemeyin.

### 8. Ana mail gönderimini tek posta kutusuyla sınırlayın

Önce Exchange Online'da kullanabileceğiniz gerçek bir gönderici posta kutusu belirleyin; örneğin **`skyart-guard@skyart.com` yalnızca örnektir, var olduğu varsayılmaz**. Kullanıcı mailbox'ı ise gerekli Exchange lisansı bulunmalı; shared mailbox kullanılacaksa Microsoft'un lisans/limit koşullarını sağlayın. Panel kullanıcılarının adresleri ile gönderici mailbox aynı olmak zorunda değildir.

Önerilen yöntem **Exchange Online Application RBAC** ile Collector'a sadece bu mailbox için `Application Mail.Send` vermektir. Bu yöntem Graph `sendMail` çağrısını destekler.

**Önemli:** Exchange RBAC ile Entra'daki application mail izinleri **birbirine eklenir**. RBAC kapsamı oluşturup aynı Collector'da Entra üzerinden tenant genelinde `Mail.Send` bırakmak kısıtlama sağlamaz. Aşağıdaki RBAC yönteminde Collector'ın Entra API permissions ekranına ayrıca tenant genelinde `Mail.Send` eklemeyin. Önceden verdiyseniz yetkili yöneticiyle o uygulamanın mevcut onaylarını/grant'larını da kontrol ederek kaldırın; yalnızca RBAC testinin başarılı olması geniş Entra izninin bulunmadığını kanıtlamaz. `AuditLog.Read.All` log okuma için kalır.

1. **Entra ID → Enterprise applications → Skyart Guard Collector → Overview** ekranından **Object ID** alın. Bu **service principal object ID**'dir; **App registrations ekranındaki Object ID değildir**. Application/client ID ise Collector kaydındaki client ID ile aynıdır.
2. Exchange yöneticisinin onaylı PowerShell ortamında Exchange Online modülünü hazırlayın ve bağlanın:

```powershell
# Modül zaten onaylı ortamda kuruluysa yeniden kurmanız gerekmez.
Install-Module ExchangeOnlineManagement -Scope CurrentUser
Import-Module ExchangeOnlineManagement
Connect-ExchangeOnline
```

3. Aşağıdaki yer tutucuları gerçek değerlerle değiştirin. GUID'ler secret değildir; yine de şirket içi yapılandırma kaydı olarak yönetin. İlk kurulum için örnek komutlar:

```powershell
$collectorClientId = 'COLLECTOR-APPLICATION-CLIENT-ID'
$collectorSpObjectId = 'ENTERPRISE-APPLICATION-OBJECT-ID'
$senderAddress = 'GERCEK-GONDERICI@skyart.com'

New-ServicePrincipal -AppId $collectorClientId `
    -ObjectId $collectorSpObjectId -DisplayName 'Skyart Guard Collector'

$sender = Get-EXOMailbox -Identity $senderAddress -Properties ExternalDirectoryObjectId
if (-not $sender.ExternalDirectoryObjectId) { throw 'Gönderici mailbox kimliği bulunamadı.' }
$senderObjectId = $sender.ExternalDirectoryObjectId

New-ManagementScope -Name 'SkyartGuard-Sender' `
    -RecipientRestrictionFilter "ExternalDirectoryObjectId -eq '$senderObjectId'"

# Kapsamın yalnız seçtiğiniz göndericiyi içerdiğini kontrol edin.
Get-Recipient -RecipientPreviewFilter (Get-ManagementScope 'SkyartGuard-Sender').RecipientFilter |
    Select-Object DisplayName, PrimarySmtpAddress

New-ManagementRoleAssignment -Name 'SkyartGuard-MailSend' `
    -App $collectorSpObjectId -Role 'Application Mail.Send' `
    -CustomResourceScope 'SkyartGuard-Sender'

Test-ServicePrincipalAuthorization -Identity $collectorSpObjectId -Resource $senderAddress
# Aşağıdaki alanı başka bir GERÇEK test mailbox adresiyle değiştirin.
Test-ServicePrincipalAuthorization -Identity $collectorSpObjectId -Resource 'KAPSAM-DISI-TEST@skyart.com'
```

Gönderici için `Application Mail.Send` kapsamında **InScope = True**, kapsam dışı test mailbox için **False** beklenir. Komutlar mailbox adına mail göndermez; yetki kontrolü yapar. Aynı isimle servis principal/scope/assignment zaten varsa körlemesine tekrar oluşturmayın; mevcut ayarı kontrol edin. Yetki yayılımı anlık olmayabilir. `Test-ServicePrincipalAuthorization` Entra'daki bağımsız geniş grant'ları test etmediği için, grant kontrolüne ek olarak gerçek gönderim testini yapın.

4. Setup'taki **IT bildirimlerinin gönderileceği mailbox** alanına `$senderAddress` değerini yazın. Alanın anlamı **FROM / gönderici mailbox**'tır; **IT alıcı adresi değildir**. Paneldeki bildirim alıcılarını ayrıca tanımlayacaksınız. Aynı Collector kimliği hem log okur hem Graph mail gönderir; ayrı bir mail client ID alanı yoktur.

Alternatif olarak kurumunuz mevcut Application Access Policy düzeni kullanıyorsa Graph application `Mail.Send` + doğrulanmış dar mailbox politikası yöntemi Exchange yöneticisi tarafından yönetilebilir. RBAC ile eski yöntemi farkında olmadan birleştirmeyin; yeni kurulum için Microsoft'un güncel RBAC rehberini tercih edin.

### 9. Müdahale uygulaması — ilk pilotta isteğe bağlı

İlk kurulumda gözlem/log/mail için bunu boş bırakabilirsiniz. Hesap kapatma ve oturum iptali istendiğinde ayrı `Skyart Guard Response` uygulaması oluşturun:

1. **App registrations → New registration**: single tenant, redirect URI yok.
2. **API permissions → Microsoft Graph → Application permissions** altında:

| İzin | Kullanım |
|---|---|
| `User.RevokeSessions.All` | Oturumları iptal etme |
| `User.EnableDisableAccount.All` + `User.Read.All` | Hesap etkinliğini değiştirme |

3. Yetkili yöneticiyle **Grant admin consent** verin. Hesap kapatma akışı oturumları da iptal ettiğinden bu özellik için `User.RevokeSessions.All` da gerekir.
4. Collector'dan **ayrı sertifika** üretin. Bölüm 7.1'deki komutları `CN=SkyartGuard-Response`, `$responseCert`, `response.pfx` ve `response.cer` adlarıyla tekrarlayın; Collector sertifikasının dosyalarını ezmeyin. Public `response.cer` dosyasını Response uygulamasına yükleyin.
5. Response Application/client ID, `response.pfx` yolu ve onun parolasını setup'taki üç **Müdahale…** alanına girin.
6. Hedef hesabın Entra yönetici rolüne göre ek dizin rolü gerekebilir. Bunun için uygulamaya doğrudan Global Administrator atamayın; Microsoft'un güncel user-update kısıtlarıyla hedef hesabı birlikte değerlendirin.
7. Panelde korunan/acil erişim hesaplarının Object ID'lerini ekleyin. İlk testler sıradan, ayrı bir test hesabında ve manuel/onay modunda yapılmalı. Acil durdurma açıkken müdahale yapılmaz; ileride test için açılırsa sonuçtan sonra yeniden kapatın.

Bu kurulum yalnızca giriş sayısına bakıp şirketin bütün hesaplarını otomatik kilitleyecek şekilde kullanılmamalıdır. Aktif access token'lar uygulama/CAE davranışına göre hemen geçersizleşmeyebilir. `Unknown` sonuçlu müdahaleyi Entra'da doğrulamadan tekrar denemeyin.

### 10. Bağımsız SMTP — isteğe bağlı yedek kanal

SMTP, Graph mailin yerine otomatik geçen failover değildir; panelden ayrı kanal olarak seçilir. Şirket tenant'ından bağımsız bir sağlayıcı/relay tercih edilmesi, Microsoft tarafındaki sorunda yedek kanalın bağımsız kalmasını sağlar.

| Setup alanı | Girilecek bilgi |
|---|---|
| SMTP sunucusu | Sağlayıcınızın bildirdiği hostname |
| SMTP TLS portu | `587` STARTTLS veya `465` implicit TLS |
| SMTP kullanıcı adı | Sağlayıcının istediği hesap adı; relay politikasına göre boş olabilir |
| SMTP parolası / uygulama parolası | Sağlayıcı izin veriyorsa uygulama parolası veya relay kimlik bilgisi |
| Yedek gönderici adresi | Sağlayıcının bu hesap/relay için izin verdiği FROM adresi |
| Servis kesintisi yedek alıcıları | Ayrı watchdog'un kullanacağı virgülle ayrılmış adresler |

Mevcut SMTP kodu kullanıcı/parola veya izinli relay kullanır; OAuth SMTP akışı bu sürümde yoktur. Gmail/Outlook/Microsoft 365 hesabınızın bu yöntemi desteklediğini doğrulayın. Çalıştırmak için MFA'yı veya tenant genelinde güvenlik politikalarını gevşetmeyin. Watchdog betiği `587 STARTTLS` için hazırlanmıştır; onu da kullanacaksanız bu portu seçin.

**RC.8:** Setup’taki `Bağımsız sağlık gözcüsü = 1` (varsayılan) ve geçerli bağımsız SMTP 587/alıcı bilgileriyle SYSTEM görevi otomatik kurulur. `0` seçilirse kesinti gözcüsü kapalıdır. Bu alan panel olay route’u oluşturmaz. [Gözcü kurulumu, kontroller ve test](docs/WATCHDOG.md). Fiziksel sunucu tamamen kapanırsa aynı sunucudaki gözcü de çalışamaz; dış izleyici hâlâ gerekir.

### 11. Setup'ı doldurun — alan eşleştirmesi

`scripts\Setup.cmd` çalıştırın ve UAC yönetici iznini onaylayın. Kaynağını doğrulamadığınız veya içeriği değiştirilmiş paketlerde UAC onayı vermeyin.

| Setup'taki etiket | Girilecek değer / kaynağı |
|---|---|
| Adres (aynı sunucuda 127.0.0.1) | PostgreSQL hostname; aynı makinede `127.0.0.1` |
| Port (PostgreSQL bölümünde) | DB portu; varsayılan `5432` |
| Veritabanı adı | `skyart_guard` |
| Uygulama kullanıcısı / parolası | `skyart_guard_app` ve bölüm 4'te seçilen parola |
| Migration kullanıcısı / parolası | `skyart_guard_migrator` ve diğer parola |
| psql.exe yolu | Örneğin `C:\Program Files\PostgreSQL\18\bin\psql.exe` |
| Panel DNS adı (TLS sertifikasındaki ad) | Seçtiğiniz gerçek hostname; `https://`, port ve yol eklemeyin |
| HTTPS portu | Seçtiğiniz boş port; varsayılan `7443` |
| Panel TLS sertifikası .pfx dosyası | Panel DNS adını kapsayan, paket dışındaki özel anahtarlı PFX |
| TLS PFX parolası | Bu HTTPS PFX'in parolası |
| Tenant kimliği (GUID) | Entra Overview'daki Tenant ID |
| Log okuma uygulamasının client kimliği | **Skyart Guard Collector** Application/client ID |
| Graph uygulama sertifikası .pfx yolu | `C:\SkyartGuard-Secrets\collector.pfx` |
| Graph PFX parolası | Collector PFX parolası |
| Web giriş uygulamasının client kimliği | **Skyart Guard Web** Application/client ID |
| Web giriş uygulamasının client secret değeri | Web secret **Value**; Secret ID değil |
| Müdahale uygulaması client kimliği | İsteğe bağlı **Skyart Guard Response** Application/client ID |
| Müdahale sertifikası .pfx yolu / parolası | Response PFX; ilk pilotta üç müdahale alanı da boş bırakılabilir |
| IT bildirimlerinin gönderileceği mailbox | Graph **FROM / gönderici** posta kutusu; alıcı panelde seçilir |
| Bağımsız yedek kanal alanları | Bölüm 10'daki SMTP bilgileri; kullanılmayacaksa kullanıcı/host/parola/gönderici/alıcılar boş kalabilir, varsayılan port kalabilir |

**Bağlantıyı doğrula ve kur** düğmesine basınca setup:

- Migration DB bağlantısını kontrol eder; mevcut kurulum varsa dosya/ayar yedeği oluşturup servisi durdurur.
- Uygulama dosyalarını `%ProgramFiles%\SkyartGuard` altına kopyalar; migration'ları uygular ve runtime DB izinlerini verir. PostgreSQL yedeği almış sayılmaz.
- Ayarları `%ProgramData%\SkyartGuard\config.dpapi` içine makineye bağlı DPAPI ile yazar; migration parolası kalıcı ayara yazılmaz.
- PFX'leri korumalı veri dizinine kopyalar; `NT SERVICE\SkyartGuard` servis hesabına gereken dosya erişimini verir.
- `SkyartGuard` Windows servisini ve yeniden başlatma politikasını oluşturur.
- Seçtiğiniz **panel portunu**, yalnız Domain/Private profillerinde **LocalSubnet** için firewall'da açar. PostgreSQL'i internete açmaz.
- Web client ID/secret ve Collector client ID/PFX alanları doluysa servisi başlatmayı dener. Alanların dolu olması, Entra izinlerinin veya mail tesliminin doğrulandığı anlamına gelmez.

**Tenant GUID, DB ve HTTPS PFX temel kurulum için yine gereklidir.** Entra'yı sonraya bırakıyorsanız Tenant ID'yi yine hazırlayın; Web/Collector kimlikleri eksik olduğunda servis başlatılmaz. Sonra aynı güncel paketin setup'ını **bütün alanlarla** yeniden çalıştırın. RC.5 önceki ayarları otomatik okur; kaynak PFX yolu ProgramData'daki mevcut dosyaysa aynı dosyaya tekrar kopyalama yapılmaz. Migration parolasını tekrar girin.

### 12. İlk açılış ve zorunlu bağlantı testleri

1. Sunucuda:

```powershell
Get-Service SkyartGuard
Get-NetTCPConnection -LocalPort 7443 -State Listen -ErrorAction SilentlyContinue
```

2. İstemciden; adı/portu kendi değerinizle değiştirin:

```powershell
Resolve-DnsName guard.skyart.local
Test-NetConnection guard.skyart.local -Port 7443
Invoke-WebRequest 'https://guard.skyart.local:7443/health/live' -UseBasicParsing
Invoke-WebRequest 'https://guard.skyart.local:7443/health/ready' -UseBasicParsing
```

`live`, process'in yanıt verdiğini; `ready`, DB erişimi ve etkin akışların yakın zamanda toplandığını gösterir. İlk açılışta `ready` henüz hazır olmayabilir. Sağlık adresinin 200 dönmesi Entra oturumu ve mail testinin yerine geçmez. HTTPS hatasında sertifika doğrulamasını atlayan parametre kullanmayın.

3. Tarayıcıda paneli **tam DNS adı + seçilen portla** açın. Şirket hesabınızla oturum açın. İlk IT hesabına `Skyart.Admin` atandığından emin olun.
4. **Bağlantı testleri → Bağlantıları test et**: PostgreSQL ve Graph log okuma sonuçlarını kontrol edin. Müdahale kimliği testi yalnız token almayı dener; hesap kapatma yetkisini test etmez. SMTP testi mail göndermez; TLS/varsa kimlik doğrulama testidir.
5. Aynı sayfada **Gerçek test e-postası** alanına kontrolünüzdeki bir alıcıyı girin; önce Microsoft kanalını deneyin, sonra yapılandırdıysanız yedek SMTP'yi seçin. Sağlayıcının kabulünü ve alıcının gelen kutusunu ayrıca doğrulayın.
6. **Bildirimler** bölümünde gerçek IT alıcı kuralını oluşturun; hesap kapsamını, olay türlerini, minimum önem seviyesini ve kanalı seçip **Değişiklikleri kaydet** deyin. **Alıcılar varsayılan boştur.** Gönderici mailbox'ını setup'a yazmak IT'ye otomatik bildirim kuralı oluşturmaz.
7. **Bildirim teslimatları** ekranında gerçek olay bildirimlerini inceleyin. `Sağlayıcı kabul etti`, okunma/gelen kutusuna teslim garantisi değildir. Bağlantı merkezinin anlık test maili doğrudan gönderilir ve audit'e yazılır; normal outbox listesinde görünmek zorunda değildir.
8. **Özetler ve lisanslar** bölümünde günlük/haftalık özet alıcılarını ve saatlerini ekleyin. Lisans adı/yenileme günü/satın alma alıcılarını girin; **Lisans takibini ve hatırlatmalarını etkinleştir** anahtarını açıp kaydedin. RC.4'te lisans takibi başlangıçta kapalıdır. Tarihler elle girilir; gerçek partner bitişi otomatik doğrulanmaz.
9. **Sistem ve güvenlik** bölümünde korunan hesapları, saklama sürelerini ve müdahale sınırını kontrol edin. İlk pilotta **acil durdurma açık, bütün kurallar Observe/gözlem modunda** kalsın.
10. Sıradan bir test hesabıyla kontrollü başarısız giriş yapın; kaydın ve doğru bildirimin geldiğini doğrulayın. Microsoft logları gecikmeli gelebilir. Gerçek şirket kullanıcılarını bilerek kilitleyecek testler yapmayın.

### 13. Ağ, sertifika ve izin sorunlarını ayırın

| Belirti | Önce kontrol edin |
|---|---|
| Panel hiç açılmıyor | Servis Running mi, DNS doğru IP mi, seçilen port dinleniyor mu, istemci izinli subnet'te mi? |
| Sertifika uyarısı | SAN/DNS adı eşleşiyor mu, süre geçerli mi, istemcide güvenilir zincir var mı? |
| `AADSTS50011` | Web Redirect URI'de HTTPS + ad + port + `/signin-oidc` tam eşleşiyor mu? |
| Kullanıcı atanmamış hatası | Enterprise application → Users and groups ataması var mı? |
| Giriş var, API 403 | Doğru `Skyart.*` app role atandı mı, yeni oturum açıldı mı? |
| `invalid_client` / secret hatası | Web client ID doğru uygulamadan mı, Secret ID yerine Value girildi mi, sırın süresi doldu mu? |
| Sertifika ile token alınamıyor | Collector `.cer` doğru uygulamaya yüklendi mi, PFX onun özel anahtarını içeriyor mu, parola/süre doğru mu? |
| Graph log okuma 403 | Application `AuditLog.Read.All`, admin consent ve ilgili lisans koşulları doğru mu? |
| Graph mail 403 | Gönderici mailbox, Exchange service principal Object ID, `Application Mail.Send` kapsamı ve yetki yayılımı kontrol edildi mi? |
| Normal olay için mail yok | Panelde etkin alıcı kuralı var mı, önem/hesap kapsamı olayı kapsıyor mu, cooldown devrede mi? |
| SMTP başarısız | Sağlayıcının sunucu/port/TLS ve auth politikası, kullanıcı adı/uygulama parolası/izinli FROM doğru mu? |
| DB hata / permission denied | Runtime ve migrator hesapları karıştı mı, migration uygulandı mı, setup tablo izinlerini verebildi mi? |
| Port değişikliğinden sonra giriş bozuldu | Setup portu, Entra Web redirect URI ve tarayıcı adresi birlikte güncellendi mi? |

Setup x64/Windows build, en az 1 GB boş disk, panel portu çakışması ve HTTPS sertifikası tarihlerini kontrol eder; bütün Entra/mail/ağ gereksinimlerini doğruladığı anlamına gelmez. Bir kurulumu başarısız oldu diye tekrar tekrar çalıştırmadan hata mesajını inceleyin. PostgreSQL verilerini silmeyin ve TLS/MFA/firewall kontrollerini devre dışı bırakmayın. Servisin kalıcı log sağlayıcısı, DB yedekleme/geri yükleme ve bağımsız watchdog kabul testinin parçasıdır.

### 14. İsteğe bağlı gelişmiş özellikler ve yenileme

- **Inbox rule kontrolü:** RC.4 setup'ı `InboxRulesEnabled=false` ve boş `MailboxIds` yazar; panelde bu connector'u açan alan yoktur. `MailboxSettings.Read` application yetkisini dar mailbox kapsamıyla hazırlamak tek başına taramayı başlatmaz. Guard yapılandırmasında ilgili alanlar korumalı biçimde ayrıca düzenlenmelidir; bu ileri adım tamamlanmadıysa özelliği aktif kabul etmeyin. [Entra rehberi](docs/ENTRA.md).
- **ScopedViewer:** `ViewerScopes` haritası ayrıca yapılandırılmadan sadece rolü atamayın; setup yeniden çalıştırıldığında bu ileri ayarları otomatik koruduğunu varsaymayın.
- **Sır / sertifika yenileme:** Web client secret, Collector/Response sertifikası ve HTTPS sertifikasının sürelerini kasada takip edin. Entra'ya yeni public sertifikayı yükleyip yeni PFX/parolayla setup'ı yeniden tamamlayın; log/mail testinden sonra eski credential'ı kontrollü kaldırın. Eskiyi önce silerek çalışan kurulumu kesmeyin.
- **Port veya DNS değişikliği:** İç DNS, HTTPS sertifikası, setup alanları ve Web redirect URI birlikte güncellenir. Bu sürümde çalışan servisin portunu panelden değiştirme alanı yoktur.
- **Güncelleme:** DB yedeği alın; [UPDATES.md](docs/UPDATES.md) rehberini uygulayın. Aynı uygulama dosyası yedeği DB yedeği değildir. İmzalı güncelleyici için gerçek yayıncı sertifikası ve Windows kabul testi gereklidir.

### Resmî başvuru kaynakları

- [Entra uygulama kaydı](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app)
- [App roles oluşturma ve kullanıcılara atama](https://learn.microsoft.com/en-us/entra/identity-platform/howto-add-app-roles-in-apps)
- [Uygulama sertifikası / client credentials](https://learn.microsoft.com/en-us/entra/identity-platform/certificate-credentials)
- [Graph sign-in logları ve izinler](https://learn.microsoft.com/en-us/graph/api/signin-list)
- [Exchange Online Application RBAC ve izinlerin toplamsal davranışı](https://learn.microsoft.com/en-us/exchange/permissions-exo/application-rbac)
- [Graph oturum iptali](https://learn.microsoft.com/en-us/graph/api/user-revokesigninsessions)
- [Graph kullanıcı güncelleme](https://learn.microsoft.com/en-us/graph/api/user-update)


## Geliştirme

.NET SDK `global.json` sürümü, Node 22.12+ (Node 24 önerilir), PostgreSQL 18 gerekir.

```bash
npm ci --prefix web
npm run build --prefix web
dotnet restore SkyartGuard.slnx --locked-mode
dotnet build SkyartGuard.slnx
```

Yerel demo için `docs/DEVELOPMENT.md` belgesini izleyin. Demo yalnızca Development ortamında ve loopback oturum açılışıyla çalışır; dışarı mail göndermez ve hesaplara müdahale edemez. Üretimde demo oturumu yoktur.

```powershell
# Windows dağıtımını yeniden üretir; self-contained .NET runtime dahildir.
.\scripts\Build-Release.ps1 -Version 1.0.0-rc.4
```

## Yapı

```
src/SkyartGuard.Core             Modeller, kurallar, güvenlik ve bildirim politikası
src/SkyartGuard.Infrastructure   PostgreSQL, Graph, SMTP ve dış bağlantılar
src/SkyartGuard.Service          API, Entra oturumu, Worker, DI ve Windows servisi
web                             React paneli ve tarayıcı kontrolleri
database                        Şema migration'ı
scripts                         Windows kurulum, güncelleme, kaldırma ve watchdog
tests/SkyartGuard.Tests          Kural ve gerçek PostgreSQL testleri
```

## Önemli sınırlar

- Bu teslim bir **release candidate**'dır. Graph/Entra, gerçek mail teslimi ve Windows servis kurulumu şirket ortamında henüz doğrulanmamıştır. Çalışan demo, gerçek Microsoft entegrasyonunun doğrulandığı anlamına gelmez.
- Giriş loglarının Microsoft tarafındaki gecikmesi nedeniyle anlık engelleme garantisi vermez. Giriş anındaki koruma için Entra politikaları ayrıca kullanılmalıdır. Yalnızca başarısız denemeler otomatik hesap kapatmaya yetmez.
- Otomatik müdahale yalnızca `SuccessAfterFailures` tespitinde Graph'ın `high` risk sinyaliyle yüksek güven işaretlendiğinde mümkündür; P2 risk verisi gerektirebilir. Diğer tespitler bildirim veya yönetici onayıyla müdahale sağlar.
- Tanınmayan cihaz kimliğine sahip loglardan kesin cihaz sayısı çıkarmayız. Cihaz sayısı aktif oturum sayısı değildir. Yeni cihaz kontrolü önceki başarılı giriş geçmişine dayanır; IT onayı veya cihazı güvenilir ilan etme akışı yoktur.
- Dizin denetimi bilinen İngilizce aktivite adı ailelerini filtreler; tenant üzerinde örnek olaylarla doğrulayın. Gelen kutusu kuralı kontrolü yalnızca yapılandırılan mailbox'ları tarar. Exchange transport kuralları ve mailbox-level SMTP forwarding bu connector kapsamında değildir.
- Tek collector instance desteklenir. PostgreSQL advisory lock ikinci instance'ı durdurur. Çok sunuculu yüksek erişilebilirlik bu sürümün kapsamında değildir.
- Mail teslimi at-least-once davranır: sağlayıcı mesajı kabul ettikten hemen sonra process kesilirse nadiren tekrar teslim olabilir; exactly-once mail garantisi yoktur.
- Bildirimler anlık önem filtresi ve cooldown ile yönlendirilir. Günlük/haftalık özetler panelden ayrıca yapılandırılır. Scoped alıcı, çok hesaplı olayda yalnızca bütün hesapları kapsamındaysa mail alır; veri sızıntısını önlemek için kısmi olay özeti oluşturulmaz.
- Saklama temizliği saatlik, sınırlı gruplar hâlindedir; yoğun birikimde tam silinme gecikebilir. Yedeklerin saklama politikası ayrıdır. Silinmiş Entra kayıtları uygulama tarafından geri getirilemez.
- PostgreSQL erişilemezse DB tabanlı outbox da kullanılamaz. Bağımsız Windows watchdog setup’ta açık ve SMTP 587 ile yapılandırılmış olmalıdır (`docs/WATCHDOG.md`).
- DPAPI sunucu yöneticisine karşı koruma sağlamaz; yönetici ve servis güvenliği şarttır. RC.4 geliştirme paketi imzasızdır; yayıncı sertifikası sağlandığında imzalı paket üretimi desteklenir.

Marka logosu şirketin talebiyle [resmi Skyart sitesinden](https://www.skyart.com/) alınmıştır. Kaynak: `https://www.skyart.com/cdn/Delivery/Public/Theme/default/dist/assets/images/logo.svg`.

## Operasyon özellikleri

Bağlantı test merkezi, olay sorumlusu/son tarih ve gecikme bildirimi, kapsamlı günlük/haftalık yönetici özetleri, elle tanımlanan aylık lisans yenileme gününe 7 ve 5 gün kala satın alma hatırlatmaları eklendi. Detaylar ve yükseltme: [operasyon özellikleri](docs/OPERATIONS-FEATURES.md).

RC.4: teslimat geçmişi ve filtreler, lisans takvimi/genel kapatma anahtarı, ayar taslak koruması, SQL ile daraltılan analiz ve doğrulanmış paket güncelleme altyapısı. [Güncelleme rehberi](docs/UPDATES.md). Kod imzalama sertifikası henüz tanımlanmadığı için dağıtılan RC.4 geliştirme paketi imzasızdır.


## RC.4 — bağımlılık bakımı ve periyodik kontrol

Yeni paket .NET 11.0.1 runtime içerir; SDK 11.0.101 ile üretilir. Kütüphaneler son kararlı doğrudan sürümlerine taşındı; Legacy xUnit 2 yerine xUnit v3 / Microsoft.Testing.Platform kullanılır. Test komutu: `dotnet test --solution SkyartGuard.slnx`. Dolaylı paketler üst kütüphanelerin desteklediği aralıklarda çözülür; sırf en büyük numara için bütün transitive major sürümler zorla geçersiz kılınmaz. Güvenlik düzeltmesi için Microsoft.Bcl.Cryptography 11.0.1 ayrıca sabitlenmiştir.

Yönetici panelindeki **Kütüphane güncelliği** sayfası kontrol aralığı (varsayılan 24 saat), manuel kontrol, kurulu/son sürümler, kaynak hataları ve güvenlik eşleşmelerini gösterir. Gerçek güvenlik eşleşmeleri etkin IT alıcı kurallarına göre olay/bildirim üretir; program kendi DLL'lerini otomatik değiştirmez. [Periyodik kontrol rehberi](docs/DEPENDENCY-MONITOR.md).

RC.3'ten RC.4'e DB şeması 3 → 4 değişir. Önce yedek alın; yeni paketin **Setup.cmd** akışını kullanın. Eski dosya güncelleyicisiyle şema değişikliğini atlamayın. [RC.4 sürüm notları](docs/RELEASE-1.0.0-rc.4.md) · [Bugünkü şirket pilotu kabul listesi](docs/PILOT-CHECKLIST.md).

RC.5: EXE kurulum, Windows kaldırma kaydı/başlat menüsü kaldırıcısı ve eski korumalı ayarları otomatik doldurma. Aynı makinedeki DB kuralları/alıcılar korunur; migration parolası kasadan yeniden girilir. EXE kurulumunu yeni EXE ile yükseltin.

## Müdahale ön izlemesi, panel erişimi ve yedekleme (RC.6)

**Erişim ve kurtarma** ekranı yalnız Admin içindir. Ön izleme, ekrandaki ayar taslağını geçmiş bir ana uygular; hesapları, olayları ve mail kuyruğunu değiştirmez. Çalıştırma denetim geçmişine yazılır. Acil durdurma, korunan hesap, gözlem/otomatik koşulları ve kendi hesabına müdahale engelini gösterir. Saatlik rezervasyon ve gerçek Graph yetkisi işlem anında ayrıca kontrol edilir. En fazla 100.000 kanıt kaydı ve 30 saniye işlem sınırı vardır; aşılırsa kısmi sonuçla güvenli görünmek yerine hata döner. Pencereleri daraltın. Eksik/henüz Graph'tan gelmemiş veriler bu ön izlemeye dahil olmaz.

Panel giriş/çıkış ve API erişimleri IP, tarayıcı beyanı, kullanıcı/oturum kimliği ve sonuçla kaydedilir. **IT giriş bildirimi** alıcılarını girip üstten Kaydet seçin; her başarılı giriş için mail kuyruğa alınır. Varsayılan alıcı boştur. Teslimatı Bildirim teslimatları ve mail sistemiyle ayrıca doğrulayın. Yetkisiz talepler IP başına dakikada bir örneklenir; parola/token/query/body loglanmaz. IP/UA gerçek cihaz kimliği kanıtı değildir ve istemcinin işletim sistemi logları toplanmaz.

Entra Enterprise applications → Web uygulaması → Properties → **Assignment required? Yes** yapın; yalnız seçilen kullanıcı/gruplara Skyart rollerini atayın. Personelin Entra hesabı olması tek başına panel yetkisi vermez. MFA ve yönetilen/uyumlu cihaz şartı için uygun Entra P1/P2 lisansıyla Conditional Access gerekir. Önce pilot/report-only ve acil erişim planıyla doğrulayın. TCP erişimini de daraltmak için Windows Firewall kuralını IT VLAN/IP'lerine sınırlayın; varsayılan LocalSubnet tüm şirket cihazlarını dışlamaz.

Sunucuda **Başlat → Skyart Guard → Yedekleme ve Kurtarma** yerel yönetici sihirbazını açar. Şifreli yedek oluşturur; geri yükleme yalnız ayrı bir DB'ye yapılır. Canlı DB üzerine yazılmaz ve uygulama otomatik yeni DB'ye geçirilmez. DPAPI sırları başka Windows kurulumunda yeniden girilir. **[Adım adım yedek/kurtarma](docs/RECOVERY.md)** ve **[güvenlik incelemesi](docs/SECURITY-REVIEW-2026-12-17.md)** belgelerini okuyun. Güncellemeden önce, yeni özellik henüz kurulu değilken mevcut PostgreSQL yedekleme yönteminizi kullanın.

## Arıza ve kurtarma işletim rehberi

[68 senaryolu ayrıntılı rehber](docs/ARIZA-VE-KURTARMA.md): her durumda belirti, mevcut otomatik davranış, IT aksiyonu ve kurtarma kabulü; ortak teşhis komutları ve üretimi bozmayan tatbikat planı. Otomatik/offsite yedek takvimi, RPO/RTO, dış sağlık izleyicisi ve kanal failover henüz kurulmuş sayılmaz. Bunlar [toplu bekleyen kararlar](docs/BEKLEYEN-KARARLAR.md) içinde önerileriyle listelenir.

## Hata kodunu veya mesajını nerede arayacağım?

[Hata kodu/mesajı karşılaştırma listesi](docs/HATA-KODLARI.md) mevcut uygulama mesajları, HTTP, PostgreSQL SQLSTATE, Entra/AADSTS, Graph ve SMTP için **275 satır** içerir. Kod/metni Ctrl+F ile arayın; kaynak, ilk bakılacak yer, ilk aksiyon ve ilgili Sxx kurtarma senaryosu aynı satırdadır. [Excel için CSV](docs/HATA-KODLARI.csv) de bulunur. Bu bir başvuru belgesidir; yeni uygulama hata kodları veya otomatik düzeltme eklenmemiştir. Yalnız exception türü görünüyorsa ayrıntılı sağlayıcı kodu varmış gibi yorumlamayın.

## Login gerektirmeyen sağlık gözcüsü (RC.8)

[Bağımsız watchdog rehberi](docs/WATCHDOG.md): ana servis, ana config veya DB bozulsa da ayrı korumalı SMTP profiliyle SYSTEM görevi çalışabilir. Dakika başı kontrol; boot için 3 dk grace, iki başarısız örnek sonrası alarm, aynı sorun için saatte bir hatırlatma ve toparlanma maili. Servis/HTTPS/heartbeat, toplama/analiz, mail çalışanı/kuyruğu ve uygulama disk alanı kontrol edilir. Bu yaklaşım her olası arızayı ya da mail teslimini garanti etmez; tam host/ağ/gözcü kaybı için başka makineden izleme gerekir. Kurulum sonrası SYSTEM görevi ve gerçek mail pilotta doğrulanmalıdır.

## API ve kurulum güvenlik incelemesi (RC.9)

[Yöntem/yol bazında güvenlik raporu](docs/API-GUVENLIK-INCELEMESI.md) 29 yolu, 22 API uç noktası için rol/CSRF testlerini, düzeltilen kurulum güven sınırını ve kalan ortam kontrollerini açıklar. Daybreak erişim engeli nedeniyle Daybreak taraması tamamlanmış sayılmaz.
