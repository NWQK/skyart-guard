# Skyart Guard 1.0.0-rc.8

Login gerektirmeyen bağımsız yerel sağlık gözcüsü eklendi. Setup'ta gözcü=1 (yeni kurulum varsayılanı) ve bağımsız SMTP 587/alıcı bilgileriyle SYSTEM scheduled task otomatik kurulur. Gözcü=0 açıkça kapatır. Eksik kanal açıkken sessizce çalışıyor sayılmaz; setup doğrulaması hata verir.

Ana uygulama/DB/Entra login'i olmadan ayrı korumalı script ve DPAPI SMTP profili üzerinden servis, HTTPS/ready, özel heartbeat, toplama/analiz, bildirim çalışanı/kuyruğu ve uygulama disk alanı izlenir. Dakika başı; boot için 3 dakika grace; iki başarısız örnek sonrası alarm, aynı nedenle saatte bir hatırlatma ve toparlanma maili. Task/SMTP bozulursa yerel Event Log 9101/9102 ve görev sonucu incelenir. Mail exactly-once veya inbox garantisi değildir; kendi kanalının ya da tüm host/ağın kaybı farklı makine/kanal gerektirir.

Ayrıntılı kurulum, kodlar, gerçek test maili komutu ve pilot: docs/WATCHDOG.md. Eski elle kayıtlı görev yeni setup ile bağımsız ProgramData kopyasına güncellenir; profil/parola kasadan doğrulanmalıdır. Uygulama backup'ı bu makineye bağlı profili taşınabilir yapmaz; yeni hostta setup yeniden üretir.

DB şeması 5 değişmedi. EXE yükseltmesinden önce sağlam DB/config yedeği alın. Gerçek Windows SYSTEM/UAC/ACL ve SMTP pilotu yapılmadan her arızada bildirim garanti edilmiş sayılmaz. Bu EXE imzasız prerelease'dir. Dış izleyici makinesi ve bağımsız kanal kararları K06/K07 hâlâ bekler. Otomatik hesap/DB düzeltmesi veya uygulama maili için genel otomatik kanal failover eklenmedi.
