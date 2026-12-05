# Güvenlik

Üretimde gözlem modu ve acil durdurma ile başlayın. Private key, client secret, gerçek log veya parola GitHub issue/commit'ine konmamalıdır. Şirketin özel güvenlik bildirim kanalını kullanın.

Sunucu tarafı OIDC tenant doğrulaması, rol politikası, cookie/CSRF ve kaynak kapsamı kontrolleri vardır. Bildirim alıcısı müdahale yetkisi elde etmez. Kaynak kimliği/cihaz alanları güvenilmez girdi kabul edilir. Parametreli SQL, sabit Graph host doğrulaması, TLS ve istek boyutu sınırları kullanılır.

Uygulama DB kullanıcısı şema sahibi veya superuser olmamalı. DPAPI ve dosya ACL'leri işletim sistemi yöneticilerine karşı güvenlik sınırı oluşturmaz. Sertifikalar ve web client secret süreleri izlenmelidir.

Doğrulanmamış entegrasyonlar ve kapasite sınırları README'de listelenir. Güvenlik taramasının temiz olması ürünün açık içermediğinin garantisi değildir.
