# Authentication

JWT ile kimlik doğrulama: kim üretir, kim doğrular (ADR-0015, ADR-0016).

## JWT doğrulaması: gateway + servis (defense in depth) (adım 1, 2026-12-17)
- Ne: Token hem gateway'de hem her serviste doğrulanır. Gateway geçersiz isteği erkenden keser; servis de gelen isteğe körü körüne güvenmez.
- Neden kullandık: Ağın içinden servise doğrudan gelen istek de kontrol edilsin. Kimlik doğrulama (token geçerli mi?) iki yerde, yetkilendirme (bu restoranın sahibi mi?) sadece serviste, çünkü o bir iş kuralı.
- Alternatifler: Sadece gateway (basit, ama ağın içine giren her şey servise doğrudan ulaşır), sadece servis (geçersiz trafik servise kadar gelir, kullanıcı başına rate limit zorlaşır).

## Asimetrik imza: RSA ve JWKS (adım 1, 2026-12-17)
- Ne: Token private key ile imzalanır, public key ile doğrulanır. Public key, Identity servisinin JWKS endpoint'inden (`/.well-known/jwks.json`) yayınlanır; doğrulayanlar anahtarı oradan alır.
- Neden kullandık: TicketReserve'de tek API vardı, ortak secret (HMAC) yeterliydi. Burada gateway ve altı servis doğruluyor; HMAC'te secret'ı tutan her servis token da üretebilir. RSA'da üretme yetkisi sadece Identity'de kalır.
- Alternatifler: HMAC (basit, tek doğrulayan varken yeterli), Keycloak gibi hazır kimlik sağlayıcı (gerçek OIDC, ama bu proje için ağır ve plan dışı).

## Kullanıcı deposu: ASP.NET Identity, JWT ile (adım 1, 2026-12-17)
- Ne: Kullanıcı ve rol tabloları, şifre hash'leme (PBKDF2), hesap kilitleme ASP.NET Identity'den geliyor. `AddIdentityCore` kullanıldı: sadece `UserManager`/`RoleManager`; cookie oturumu yok. Login başarılıysa token'ı kendi `TokenIssuer`'ımız üretir (RS256).
- Neden kullandık: Şifre saklamak ve doğrulamak kendin yazılmayacak kadar riskli; Identity bunu hazır ve test edilmiş olarak veriyor. Identity sadece giriş bilgilerini tutar (e-posta, hash, rol); kullanıcının iş bilgisi onu kullanan serviste durur, servisleri `sub` (kullanıcı id'si) bağlar.
- Login güvenliği: Kullanıcı yok / şifre yanlış / hesap kilitli durumlarının hepsi aynı 401 ve aynı mesaj (user enumeration). 5 yanlış denemeden sonra hesap 5 dk kilitlenir (brute force). Şifre kuralı karmaşıklık değil uzunluk (en az 8, NIST 800-63B).
- Alternatifler: `MapIdentityApi` (hazır login endpoint'i; ama ürettiği token JWT değil, sadece onu üreten uygulamanın çözebildiği opak bir token; diğer servisler doğrulayamaz), kendi kullanıcı tablomuz (hash'leme ve kilitleme elle yazılır).

## Bearer token ve claim'ler (adım 1, 2026-12-17)
- Ne: JWT token'ın **formatı** (imzalı JSON), Bearer ise **gönderilme şekli** (`Authorization: Bearer ...`): token kimin elindeyse o kullanır. Claim, token'ın içindeki tek bir bilgi: kullanıcı hakkında `sub` (id), `role`, `jti` (token id); token hakkında `iss`, `aud`, `iat`, `nbf`, `exp`.
- Neden kullandık: E-posta ve şifre sadece login'de bir kez gider; sonraki isteklerde servis DB'ye gitmeden, imzaya bakarak kullanıcıyı ve rolünü bilir. E-posta ve iş verisi (OwnerId gibi) token'a konmadı: token herkesçe okunabilir, iş verisi de değişince token'da eskir.
- Alternatifler: Session (sunucuda oturum deposu; mikroserviste herkesin o depoya sorması gerekir), her istekte e-posta/şifre (Basic Auth; şifre her istekte ağda gezer, her servis şifre kontrol etmek için Identity DB'sine erişmek zorunda kalır), opak token (doğrulamak için her seferinde üreten servise sormak gerekir).

---

## Servisten servise kimlik: client credentials (adım 2, 2026-12-25)
- Ne: OAuth2 akışı. Ortada kullanıcı yokken servis kendi adına (client id + secret ile) Identity'den token alır ve çağrıda Bearer olarak gösterir. Token'daki kimlik kullanıcı değil servistir; yetki scope ile verilir (ör. `restaurant.read`).
- İki durumu ayır: **kullanıcı adına** çağrıda kullanıcının token'ı iletilir (token forwarding); **servisin kendi adına** yaptığı çağrıda (arka plan işi, saga adımı) client credentials ile alınmış servis token'ı kullanılır.
- Neden kullanmadık: servisler arası tek senkron çağrı (Ordering → Restaurant fiyat okuma) zaten public bir endpoint (ADR-0019). Geri kalan iletişim Kafka üzerinden; orada HTTP token'ı yok, güvenlik ağ ve Kafka ACL'leriyle sağlanır.
- Alternatifler: mTLS / service mesh (kimliği sertifika taşır, uygulama kodu değişmez; Kubernetes'te gelebilir). Sadece ağ izolasyonu ("iç ağdan gelen güvenilirdir"): tek başına zayıf, ağa giren her şey her servisi çağırabilir.
- Ne zaman eklenir: public olmayan ilk senkron servis çağrısında (ör. fiyatı cache'siz soran iç endpoint ya da Payment'a REST ile durum sorma).

## Mülakatta sistemi anlatmak

**30 saniyelik özet (ilk cevap):**
> Kimlik doğrulama için ayrı bir Identity servisi var. Kullanıcı e-posta ve şifreyle login oluyor; Identity şifreyi kontrol edip RS256 ile imzalı, 60 dakikalık bir JWT veriyor. Token'da kullanıcı id'si ve rolü var. İstemci token'ı her istekte `Authorization: Bearer` ile gönderiyor. Gateway ve servisler token'ı Identity'ye sormadan, public key ile kendileri doğruluyor; public key'i Identity'nin JWKS adresinden alıyorlar.

**"Biraz aç" derlerse, akış sırasıyla:**
1. Kayıt: ASP.NET Identity, şifre PBKDF2 ile hash'lenir, Postgres'te durur. Yeni kullanıcı `customer` rolü alır.
2. Login: şifre kontrolü; 5 yanlış denemede 5 dk kilit; kullanıcı yok / şifre yanlış aynı hata (user enumeration).
3. Token: `sub`, `role`, `iss`, `aud`, `exp`. E-posta yok, token herkesçe okunabilir.
4. İmza: private key sadece Identity'de; public key `/.well-known/jwks.json` adresinde.
5. Doğrulama: gateway ve servisler JWKS'i bir kez çekip önbellekte tutar; her istekte imza, süre, issuer, audience kontrolü. Yetki kararını servis verir ("sadece restoran sahibi menü ekler").

**Bilerek eksik bırakılanlar (sorulursa):** refresh token, token iptali, şifre sıfırlama, e-posta doğrulama, otomatik anahtar rotasyonu, anahtarın Key Vault'ta durması. Gerçek üründe çoğu şirket Identity'yi yazmaz, Keycloak / Auth0 / Entra ID kullanır; bizim yapı standartlara (OIDC discovery, JWKS) uygun olduğu için geçişte servislerde sadece `Authority` değişir.

---

## Mülakat soruları

**JWT doğrulaması: gateway + servis**

- "Gateway zaten doğruluyorsa servis neden tekrar doğruluyor?" Gateway atlanabilir: ağın içindeki bir saldırgan ya da yanlış ayarlanmış bir servis doğrudan çağrı yapabilir. Her servisin kendi kapısını kilitlemesi defense in depth'tir; doğrulama yerel ve ucuz (imza kontrolü, ağ çağrısı yok).
- "Yetkilendirmeyi neden gateway'de yapmıyorsunuz?" "Bu siparişin sahibi mi?" sorusunun cevabı servisin verisinde; gateway'e koymak iş kuralını servisin dışına taşır.

**Asimetrik imza: RSA ve JWKS**

- "HMAC yerine neden RSA?" HMAC'te doğrulayan ve üreten aynı secret'ı kullanır; doğrulayan her servis token üretebilir. RSA'da doğrulayanlar sadece public key'i bilir.
- "Anahtarı nasıl değiştirirsiniz (key rotation)?" JWKS birden fazla anahtar yayınlayabilir; token header'ındaki `kid` hangi anahtarla imzalandığını söyler. Yeni anahtar önce JWKS'e eklenir, sonra imzalamada kullanılır, eski token'ların süresi dolunca eski anahtar kaldırılır.

**Kullanıcı deposu: ASP.NET Identity, JWT ile**

- "Login'de 'kullanıcı bulunamadı' ile 'şifre yanlış' neden aynı hata?" Farklı olsaydı saldırgan hangi e-postaların kayıtlı olduğunu tek tek deneyerek öğrenirdi (user enumeration). Kayıt endpoint'i 409 ile bunu kısmen yine sızdırıyor; gerçek sistemde kayıt e-posta doğrulamasıyla, her durumda aynı yanıtı vererek yapılır.
- "MapIdentityApi neden kullanılmadı?" Ürettiği bearer token JWT değil; sadece Identity servisinin Data Protection anahtarıyla çözülebiliyor. Gateway ve diğer servisler doğrulayamazdı.
- "Neden Keycloak kullanmadın?" Mekanizmayı öğrenmek için kendim kurdum ama standartlara (OIDC discovery, JWKS) uygun yazdım; Keycloak'a geçişte servislerde sadece `Authority` adresi değişir.

**Bearer token ve claim'ler**

- "Neden session değil de JWT?" Session'da oturum sunucuda tutulur; mikroserviste her servisin o depoya sorması gerekir. JWT kendini taşır: servis imzaya bakarak doğrular, DB'ye gitmez. Bedeli: token süresi dolmadan iptal edilemez.
- "Bearer ne demek, token çalınırsa ne olur?" Taşıyan kullanır; sunucu token'ı kimin gösterdiğine bakmaz. Çalınırsa süresi dolana kadar (60 dk) geçerli. Önlem: HTTPS, kısa ömür; gerçek sistemde kısa access token + refresh token + iptal.
- "Token'a e-postayı ya da kullanıcının restoran id'sini neden koymadın?" Payload şifreli değil, herkes okur: kişisel veri gezmesin. İş verisi değişebilir; token'da 60 dk eski kalır. Servis ihtiyacı olanı kendi verisinden `sub` ile bulur.
- "Issuer ve audience appsettings'te açık yazıyor, sorun değil mi?" Değil; zaten her token'ın içinde açıkça yazıyorlar. Güvenliği imza sağlar. Gizli olan private key; o commit edilmiyor, Compose secret olarak bağlanıyor.

**Servisten servise kimlik: client credentials**

- "Bir servis başka bir servisi çağırırken kimliğini nasıl kanıtlar?" Kullanıcı adına çağırıyorsa kullanıcının token'ını iletir. Kendi adına çağırıyorsa client credentials ile Identity'den servis token'ı alır ve onu gösterir; karşı taraf token'ı normal JWT gibi doğrular, yetkiyi scope'tan okur. Alternatifi mTLS: kimliği sertifika taşır. Biz servisler arasında Kafka kullandığımız ve tek senkron çağrı public olduğu için henüz gerekmedi.
