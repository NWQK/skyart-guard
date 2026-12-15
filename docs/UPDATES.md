> RC.5 ve sonrası EXE ile kurulduysa güncelleme için **yeni EXE** çalıştırılır. Aynı uygulama kimliği Windows kaldırma kaydını korur. Eski korumalı ayarlar otomatik yüklenir; migration parolası yeniden girilir. Aşağıdaki dosya güncelleyicisi yalnız ZIP kurulumları içindir ve EXE kurulumu gördüğünde durur.

# Doğrulanmış paketler ve kontrollü güncelleme

## RC.4'e geçiş

Şema sürümü 4 gerekir. PostgreSQL yedeği alın ve geri yükleme prosedürünü hazır tutun. Servisi durdurup RC.4 paketinin `scripts/Setup.cmd` akışını kullanın; sırlar sihirbazda yeniden girilir. Migration'lar idempotent uygulanır. Büyük tablolarda yeni indeks oluşturma bakım penceresi gerektirir. RC.3'ten ilk yükseltme için dosya güncelleyicisini kullanmayın: şema değişikliğini özellikle reddeder.

RC.4'te lisans takibi varsayılan olarak kapalıdır. Panelde takvimi ve alıcıları kontrol edip genel anahtarı açın ve ayarları kaydedin. Bu anahtar kapalıyken güvenlik bildirimleri ve yönetici özetleri devam eder.

## Paket doğrulaması

Her pakette sürüm, DB şeması ve bütün dosyaların SHA256 özetlerini içeren `package-manifest.json` bulunur. Ekstra dosyalar, değişen dosyalar, dizin kaçışı, Windows dosya adı takma yolları ve dosya sistemi bağlantıları reddedilir. SHA256 tek başına yayıncı kimliğini doğrulamaz.

Kod imzalama sertifikası verilirse build PowerShell kurulum betiklerini Authenticode ile imzalar; manifest için SHA256 CMS detached `package-manifest.p7s` üretir. Özel anahtar repoya veya pakete koyulmaz. GitHub'da hazır bir imzalama sertifikası tanımlı değildir. Mevcut RC.4 paketi **imzasız geliştirme paketidir**; güvenilir güncelleyici bu paketi kabul etmez. İlk kurulumu kaynağı kontrol edilerek yönetici yapar; kendiliğinden internetten güncelleme indirilmez.

Aşağıdaki rc.5, sonraki aynı-şema sürümü için örnektir; yeni sürüm notları hazırlanmalıdır. İmzalı sürüm oluşturmak için şirketin güvenilir zincire sahip, Code Signing EKU içeren sertifikasını güvenli build makinesinin `CurrentUser\My` deposuna kurun:

```powershell
.\scripts\Build-Release.ps1 -Version 1.0.0-rc.5 -SigningCertificateThumbprint 'SERTIFIKA_PARMAK_IZI'
```

Sertifika özel anahtarını şirket kasasında/HSM'de tutun. Bu uygulama sertifika satın almaz ve güvenilir yayıncı kimliği uydurmaz. Bu sürümde imza zaman damgası yoktur; sertifika süresi geçtikten sonra paket doğrulaması başarısız olur, yeni geçerli sertifikayla paket yeniden imzalanmalıdır.

## Yayıncıyı sabitleme ve güncelleme

RC.4 kurulumundan sonra yöneticinin önceden doğruladığı yayıncı `.cer` dosyasıyla:

```powershell
& 'C:\Program Files\SkyartGuard\scripts\Trust-Publisher.ps1' -CertificatePath 'D:\KurumsalKasa\skyart-publisher.cer'
& 'C:\Program Files\SkyartGuard\scripts\Update.ps1' -PackagePath 'D:\Paketler\SkyartGuard-1.0.0-rc.5-win-x64.zip'
```

**Güncelleyiciyi mevcut kurulumdan çalıştırın; yeni ZIP içindeki kopyasını çalıştırmayın.** Yayıncı parmak izi yönetici korumalı ProgramData dosyasına yazılır. Güvenilen yayıncı zinciri, Code Signing EKU, sertifika geçerliliği, imza, SHA256 dosya bütünlüğü ve sürüm artışı kontrol edilir. Aynı/eski sürüm ve DB şeması değiştiren dosya güncellemesi reddedilir. RC numaraları sayısal karşılaştırılır; rc.10, rc.3'ten yenidir. Sertifika yenilendiğinde yayıncı sabitlemesi ayrıca yönetici tarafından değiştirilir.

Servis durdurulmadan önce mevcut dosyaların yedeği alınır. Sadece uygulama dosyaları değiştirilir; DPAPI ayarları, sertifikalar ve DB korunur. Servis açıldıktan sonra panelin gerçek HTTPS sertifikası doğrulanarak `/health/ready` kontrol edilir. Başarısızlıkta önceki dosyalar geri yüklenir ve servis tekrar açılır. DB değişmediği için bu geri dönüş DB geri alma işlemi değildir. Başarılı güncellemeden sonra panel oturumu, bütün log akışları ve mail teslimini ayrıca kontrol edin. `ProgramData\SkyartGuard\updates` altındaki eski paket/yedekleri bakım politikasıyla temizleyin.

Windows servis durdurma/başlatma, ACL, DPAPI, gerçek yayıncı sertifikası zinciri ve gerçek TLS sağlık kontrolü Windows Server ortamında ayrıca kabul testinden geçirilmelidir. Linux'ta paket bütünlüğü, imzasız paketin reddi, sürüm sırası ve yol kontrolleri test edilmiştir.
