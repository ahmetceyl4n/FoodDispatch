# Authentication: Identity servisi ve JWT (nasıl çalışır)

İlgili kararlar: ADR-0015 (JWT hem gateway'de hem serviste doğrulanır), ADR-0016 (Identity servisi, RSA imza, Postgres + ASP.NET Identity). Kavramlar ve mülakat soruları: [notlar.md](notlar.md).

## Büyük resim

```
 İstemci                Gateway (YARP)              Identity.Api                     Postgres (identity DB)
   │  POST /auth/login     │                            │                                  │
   │──────────────────────▶│── /auth/** route'u ───────▶│ şifreyi kontrol et ─────────────▶│ users, roles, user_roles
   │                       │                            │ token üret, private key ile imzala
   │◀────────── { accessToken: "eyJ..." } ──────────────│
   │
   │  GET /restaurants/... (Authorization: Bearer eyJ...)
   │──────────────────────▶│ token'ı public key ile doğrula ──▶ Restaurant.Api (o da doğrular)   ← 3. adım
                           │        ▲
                           └────────┴── public key'i bir kez alır: Identity'nin /.well-known/jwks.json adresi
```

**Tek akış, baştan sona (önce bunu oku):**

| # | Ne oluyor | Nerede |
| --- | --- | --- |
| 1 | Kullanıcı e-posta + şifreyle login olur | `Identity: LoginHandler` |
| 2 | Şifre doğruysa token üretilir, private key ile imzalanır | `Identity: TokenIssuer` |
| 3 | İstemci her istekte token'ı `Authorization: Bearer ...` ile gönderir | İstemci |
| 4 | Gateway route'a bakar: GET ise token istemez, yazma ise ister | `Gateway: appsettings.json` |
| 5 | Gateway token'ı doğrular (public key'i Identity'nin JWKS adresinden bir kez alır) | `Gateway: Program.cs` |
| 6 | Servis token'ı tekrar doğrular, sonra rol kontrolü yapar | `Restaurant: Program.cs`, endpoint |
| 7 | Sahiplik kontrolünü aggregate yapar (ADR-0017) | `Restaurant.Domain` |

**Fallback policy:** Endpoint hakkında hiçbir kural yazılmamışsa uygulanan varsayılan kural. Bizde "token gerekir". Açık olması gereken yerler `AllowAnonymous` (serviste) ya da `"AuthorizationPolicy": "anonymous"` (gateway'de) ile işaretlenir. Böylece korumayı unutmak açık kapı değil, 401 olur.

Identity iki iş yapar: **kullanıcıyı tanır** (kayıt, login) ve **token imzalar**. Token'ı doğrulamak Identity'nin işi değil; doğrulayan herkes public key ile kendisi yapar, Identity'ye her istekte sormaz.

---

## Önce JWT'yi hatırlayalım

Token üç parçadır, aralarında nokta var: `header.payload.signature`. İlk iki parça sadece base64url ile kodlanmış JSON, **şifreli değil**; herkes açıp okuyabilir. Güvenliği imza sağlar.

```
header   {"alg":"RS256","kid":"Xb3...","typ":"JWT"}       ← hangi algoritma, hangi anahtar
payload  {"sub":"8f1c...","role":"customer","jti":"...",  ← kim, hangi rolde
          "iss":"fooddispatch-identity","aud":"fooddispatch-api",
          "iat":1765962000,"nbf":1765962000,"exp":1765965600}  ← kim üretti, kimin için, ne zaman bitiyor
signature  RSA-SHA256( header + "." + payload, private key )
```

Doğrulayan taraf şunları kontrol eder:
1. **İmza:** header ve payload'ı public key ile kontrol eder. Bir bit değişse imza tutmaz; private key olmadan yeni imza da üretilemez.
2. **`exp` / `nbf`:** süresi dolmuş mu, henüz geçerli mi?
3. **`iss`:** token'ı bizim Identity mi üretmiş?
4. **`aud`:** token bizim API için mi üretilmiş?

**TicketReserve'den farkı:**

| | TicketReserve | FoodDispatch |
| --- | --- | --- |
| İmza | HS256: tek bir ortak secret, üreten de doğrulayan da aynı secret'ı bilir | RS256: private key sadece Identity'de, doğrulayanlar public key'i bilir |
| Anahtarın doğrulayana ulaşması | Secret config'te, her yerde aynı | Doğrulayan, JWKS adresinden public key'i kendisi alır |
| Claim adları | `ClaimTypes.Role` gibi uzun URI'ler | Kısa JWT adları: `sub`, `role` |
| Token üreten sınıf | `JwtSecurityTokenHandler` (eski) | `JsonWebTokenHandler` (yeni, daha hızlı) |
| Kim üretir | Aynı API | Ayrı Identity servisi |

---

## Sıfırdan yazsaydık: sıra

Her adım bir öncekinin üstüne kurulur. Kodu okurken de bu sırayla git.

| # | Ne | Dosya | Neden bu sırada |
| --- | --- | --- | --- |
| 1 | Proje ve paketler | [Identity.Api.csproj](../../../src/Services/Identity/Identity.Api/Identity.Api.csproj) | Her şeyin temeli |
| 2 | Roller | [Roles.cs](../../../src/Services/Identity/Identity.Api/Roles.cs) | Hem seed hem kayıt hem token kullanıyor |
| 3 | Veritabanı modeli | [UsersDbContext.cs](../../../src/Services/Identity/Identity.Api/Infrastructure/Persistence/UsersDbContext.cs) | Kullanıcı nerede duracak |
| 4 | DI kaydı: Identity | [Program.cs](../../../src/Services/Identity/Identity.Api/Program.cs) (satır 12–33) | `UserManager`'ın çalışması için |
| 5 | Migration | `Infrastructure/Persistence/Migrations/` (`dotnet ef migrations add`) | Tablolar oluşsun |
| 6 | Kayıt slice'ı | [Features/Register/](../../../src/Services/Identity/Identity.Api/Features/Register/) | Önce kullanıcı olsun ki login olabilsin |
| 7 | Anahtar | [SigningKey.cs](../../../src/Services/Identity/Identity.Api/Infrastructure/Tokens/SigningKey.cs) + [JwtOptions.cs](../../../src/Services/Identity/Identity.Api/Infrastructure/Tokens/JwtOptions.cs) | Token imzalamak için anahtar lazım |
| 8 | Token üretici | [TokenIssuer.cs](../../../src/Services/Identity/Identity.Api/Infrastructure/Tokens/TokenIssuer.cs) | Anahtarı kullanır |
| 9 | Login slice'ı | [Features/Login/](../../../src/Services/Identity/Identity.Api/Features/Login/) | Kullanıcıyı ve token üreticiyi birleştirir |
| 10 | Discovery + JWKS | [DiscoveryEndpoints.cs](../../../src/Services/Identity/Identity.Api/Features/Discovery/DiscoveryEndpoints.cs) | Doğrulayanlar public key'i bulsun |
| 11 | Seed | [IdentitySeeder.cs](../../../src/Services/Identity/Identity.Api/Infrastructure/Persistence/IdentitySeeder.cs) | Roller ve test hesapları |
| 12 | Testler | [AuthTests.cs](../../../tests/Identity/Identity.IntegrationTests/AuthTests.cs) | Kayıt → login → token doğrulanıyor mu |
| 13 | Deploy | `deploy/` (DB script'i, Compose, secret), gateway route'u, CI | Servisi sisteme bağla |

---

## Neden Domain projesi yok?

Restoran servisinde üç proje var: `Restaurant.Domain` (aggregate'ler ve iş kuralları: "menüsü boş restoran açılamaz" gibi), `Restaurant.Api`, `Restaurant.Contracts`. Domain projesi **bizim yazdığımız iş kuralları** için var.

Identity'de bizim yazdığımız iş kuralı yok. Kullanıcı sınıfı (`IdentityUser`) ASP.NET Identity'nin hazır sınıfı. Şifre hash'leme, e-posta benzersizliği ve kilitleme kuralları da onun içinde. Bu sınıf EF Core'a bağlı bir altyapı paketinden geliyor; Domain projesine koysaydık "Domain altyapı paketine referans vermez" kuralını (NetArchTest) bozardık. Koyacak başka bir şey de olmadığı için boş bir proje olurdu.

Kural şu: Domain projesi, **korunması gereken iş kuralları varsa** açılır. Kurye eşleştirme ya da sipariş servisinde olacak; Identity'de ve gateway'de yok.

---

## Senaryo 1: Uygulama açılıyor

**① DI kayıtları ([Program.cs](../../../src/Services/Identity/Identity.Api/Program.cs))**
```csharp
builder.Services.AddDbContext<UsersDbContext>(...)          // Postgres bağlantısı
builder.Services.AddIdentityCore<IdentityUser<Guid>>(...)   // UserManager: kullanıcı oluştur, şifre kontrol et
    .AddRoles<IdentityRole<Guid>>()                         // RoleManager: roller
    .AddEntityFrameworkStores<UsersDbContext>();            // bunları Postgres'te tut
builder.Services.AddSingleton(sp => new SigningKey(path));  // anahtar: tek örnek
builder.Services.AddSingleton<TokenIssuer>();
```
`AddIdentity` değil `AddIdentityCore`: `AddIdentity` cookie ile oturum açmayı da getirir. Bizde oturum yok, kimlik token'la taşınıyor.

**② Anahtar yükleniyor: `app.Services.GetRequiredService<SigningKey>()`**

[SigningKey.cs](../../../src/Services/Identity/Identity.Api/Infrastructure/Tokens/SigningKey.cs) PEM dosyasını okur. Dosya yoksa uygulama **açılmaz** (fail fast): sorun ilk login'de değil, deploy anında görünsün.
```csharp
_rsa.ImportFromPem(File.ReadAllText(pemPath));                  // private + public key
var keyId = Base64UrlEncoder.Encode(publicKey.ComputeJwkThumbprint()); // kid: public key'in parmak izi
PublicJwk   = ...ConvertFromRSASecurityKey(publicKey);          // yayınlanacak kısım: sadece n, e
Credentials = new SigningCredentials(new RsaSecurityKey(_rsa) { KeyId = keyId }, RsaSha256); // imzalanacak kısım
```
Tek bir sınıfın iki yüzü var: `Credentials` imzalamak için (private), `PublicJwk` yayınlamak için (public).

**③ Migration ve roller**
`MigrateAsync()` tabloları oluşturur. `SeedRolesAsync` üç rolü (customer, restaurant-owner, courier) yoksa ekler; roller her ortamda gerekli. Lokalde `SeedOnStartup` açıksa üç test hesabı da oluşur.

---

## Senaryo 2: Müşteri kayıt oluyor

```
POST /auth/register  { "email": "ali@x.com", "password": "uzun-bir-sifre" }
```

**① Gateway:** `/auth/**` route'u eşleşir, istek Identity'ye gider ([gateway appsettings.json](../../../src/Gateway/Gateway.Api/appsettings.json)).

**② Endpoint → MediatR → ValidationBehavior:** [RegisterValidator](../../../src/Services/Identity/Identity.Api/Features/Register/RegisterValidator.cs) e-postanın biçimine bakar. Hatalıysa handler'a hiç gidilmez, 400 döner.

**③ [RegisterHandler](../../../src/Services/Identity/Identity.Api/Features/Register/RegisterHandler.cs)**
```csharp
var created = await users.CreateAsync(user, command.Password);  // şifre kuralı + e-posta benzersiz mi + hash'le + INSERT users
if (!created.Succeeded) return Result.Failure<Guid>(ToError(created)); // aynı e-posta → 409, kısa şifre → 400
await users.AddToRoleAsync(user, Roles.Customer);               // INSERT user_roles
return Result.Success(user.Id);                                 // 201 { id }
```
Şifre **hiçbir zaman** düz metin olarak yazılmaz. `CreateAsync` onu PBKDF2 ile, rastgele bir salt ekleyerek hash'ler; tabloda `password_hash` kolonu var. Rol her zaman `customer`: kayıt olan biri kendini restoran sahibi yapamaz.

**Postgres'te ne oldu:**
```
users       id=8f1c... | email=ali@x.com | password_hash=AQAAAA... | access_failed_count=0
user_roles  user_id=8f1c... | role_id=(customer)
```

---

## Senaryo 3: Müşteri giriş yapıyor

```
POST /auth/login  { "email": "ali@x.com", "password": "uzun-bir-sifre" }
```

İsteğin dosya dosya yolculuğu:

```
İstemci
 │ POST localhost:5100/auth/login
 ▼
① Gateway.Api/appsettings.json         "/auth/{**catch-all}" → identity cluster'ı → http://identity-api:8080/auth/login
 ▼
② Identity.Api/Program.cs              app.MapIdentityEndpoints() açılışta yolları kaydetmişti
 ▼
③ Features/AuthEndpoints.cs            MapGroup("/auth") + MapLogin()  →  "/auth/login"
 ▼
④ Features/Login/LoginEndpoint.cs      JSON body → LoginCommand(Email, Password); sender.Send(command)
 ▼
⑤ BuildingBlocks/.../ValidationBehavior.cs   MediatR handler'dan önce bunu çalıştırır
 │   └─ Features/Login/LoginValidator.cs     Email ve Password boş mu? Boşsa → Result.Failure(ValidationError), handler'a gidilmez
 ▼
⑥ Features/Login/LoginHandler.cs       UserManager ile kullanıcı, kilit, şifre kontrolü (aşağıda)
 │   └─ UserManager → UsersDbContext → Postgres (users, user_roles)
 ▼
⑦ Infrastructure/Tokens/TokenIssuer.cs claim'ler + imza (aşağıda)
 │   └─ SigningKey.Credentials (açılışta PEM'den okunmuştu)
 ▼
⑥ LoginHandler'a geri döner            Result.Success(new LoginResponse(token, "Bearer", 3600))
 ▼
④ LoginEndpoint'e geri döner           başarılı → Results.Ok(...) → 200 JSON
                                       başarısız → result.ToProblem() (BuildingBlocks/.../ResultExtensions.cs)
                                                  ErrorType.Unauthorized → 401, Validation → 400
```

**① [LoginHandler](../../../src/Services/Identity/Identity.Api/Features/Login/LoginHandler.cs): kullanıcıyı tanı**
```csharp
var user = await users.FindByEmailAsync(command.Email);    // yoksa → 401
if (await users.IsLockedOutAsync(user)) → 401               // kilitliyse → 401
if (!await users.CheckPasswordAsync(user, password))        // gelen şifreyi aynı salt ile hash'le, karşılaştır
{
    await users.AccessFailedAsync(user);                    // access_failed_count++ ; 5 olunca 5 dk kilit
    → 401
}
await users.ResetAccessFailedCountAsync(user);              // doğru şifre: sayaç sıfırlanır
```
Üç başarısız durumun hepsi **aynı** 401'i ve aynı mesajı döner. Farklı olsaydı saldırgan "bu e-posta kayıtlı mı?" sorusunun cevabını öğrenirdi.

**② [TokenIssuer](../../../src/Services/Identity/Identity.Api/Infrastructure/Tokens/TokenIssuer.cs): token üret**
```csharp
var claims = new Dictionary<string, object>
{
    ["sub"]  = userId,           // kim: diğer servisler kullanıcıyı bununla tanır (Order.CustomerId, Restaurant.OwnerId)
    ["jti"]  = Guid.NewGuid(),   // bu token'ın kimliği
    ["role"] = roles,            // yetki kararları için
};
_handler.CreateToken(new SecurityTokenDescriptor
{
    Issuer = "fooddispatch-identity",  Audience = "fooddispatch-api",
    IssuedAt = now, NotBefore = now, Expires = now + 60 dk,
    Claims = claims,
    SigningCredentials = signingKey.Credentials,   // private key ile RS256
});
```
E-posta token'a bilerek konmadı: token herkes tarafından okunabilir, servislerin e-postaya ihtiyacı yok.

**③ Yanıt**
```json
{ "accessToken": "eyJhbGciOiJSUzI1NiIs...", "tokenType": "Bearer", "expiresIn": 3600 }
```
Token **hiçbir yerde saklanmaz**. İstemci saklar, her istekte `Authorization: Bearer eyJ...` header'ı ile gönderir.

---

## Senaryo 4: Doğrulayan taraf public key'i buluyor (3. adımda devreye girecek)

Gateway ve restoran servisi açılışta Identity'nin adresini (`Authority`) bilecek. İlk token geldiğinde:

**① Discovery:** `GET http://identity-api:8080/.well-known/openid-configuration`
```json
{ "issuer": "fooddispatch-identity", "jwks_uri": "http://identity-api:8080/.well-known/jwks.json", ... }
```

**② JWKS:** `GET .../.well-known/jwks.json`
```json
{ "keys": [ { "kty": "RSA", "use": "sig", "alg": "RS256", "kid": "Xb3...", "n": "...", "e": "AQAB" } ] }
```
`n` ve `e` RSA public key'inin iki sayısı. Private kısım burada yok.

**③ Doğrulama:** Token header'ındaki `kid`'e bakar, JWKS'ten o anahtarı seçer, imzayı ve `iss`/`aud`/`exp`'i kontrol eder. Anahtar **önbellekte** tutulur; her istekte Identity'ye gidilmez. Identity kısa süre kapansa bile doğrulama devam eder.

Bu iki adresin gateway'de route'u yok: dışarıdan erişilmesine gerek yok, sadece iç ağdan okunur.

---

## Senaryo 5: Bir şeyler ters gidiyor

| Durum | Ne olur | Nerede |
| --- | --- | --- |
| Anahtar dosyası yok | Uygulama açılmaz, log'da dosya yolu yazar | `SigningKey` constructor'ı |
| Aynı e-postayla ikinci kayıt | 409 `Identity.EmailTaken` | `RegisterHandler.ToError` |
| Şifre 8 karakterden kısa | 400, hata `Password` alanında | `RegisterHandler.ToError` |
| Yanlış şifre / olmayan e-posta | Aynı 401 `Identity.InvalidCredentials` | `LoginHandler` |
| 5 kez yanlış şifre | 5 dk boyunca doğru şifre de 401 | `AccessFailedAsync` + `IsLockedOutAsync` |
| Token'ı başka bir anahtarla imzalamak | İmza tutmaz, doğrulama başarısız | Test: `Token_signed_with_another_key_is_rejected` |
| Anahtar dosyası değiştirildi | Eski token'ların hepsi geçersiz (JWKS'te tek anahtar var) | Key rotation yapılmıyor |
| Token çalındı | Süresi (60 dk) dolana kadar geçerli; iptal yolu yok | Refresh token ve iptal listesi yok (ADR-0016) |

---

## Kod haritası

| Dosya | Sorumluluk |
| --- | --- |
| `Program.cs` | DI kayıtları, Identity ayarları (şifre, kilit), açılışta anahtar + migration + seed |
| `Roles.cs` | Üç rolün adı; token ve yetkilendirme aynı metinleri kullanır |
| `Infrastructure/Persistence/UsersDbContext.cs` | ASP.NET Identity tabloları, kısa adlarla |
| `Infrastructure/Persistence/IdentitySeeder.cs` | Roller (her ortam), test hesapları (lokal) |
| `Infrastructure/Tokens/SigningKey.cs` | PEM'den RSA anahtarı; imza için `Credentials`, yayın için `PublicJwk` |
| `Infrastructure/Tokens/TokenIssuer.cs` | Claim'leri koyar, token'ı imzalar |
| `Infrastructure/Tokens/JwtOptions.cs` | Issuer, audience, süre, anahtar yolu |
| `Features/Register/` | Kayıt: müşteri hesabı açar |
| `Features/Login/` | Şifre kontrolü, kilit, token |
| `Features/Discovery/` | `/.well-known/openid-configuration` ve `jwks.json` |
| `BuildingBlocks.Domain/Error.cs` | `ErrorType.Unauthorized` → 401 |

---

## Kendin dene (Compose)

```bash
# Kayıt
curl -i -X POST localhost:5100/auth/register -H "Content-Type: application/json" \
  -d '{"email":"ali@x.com","password":"uzun-bir-sifre"}'

# Login → token
curl -s -X POST localhost:5100/auth/login -H "Content-Type: application/json" \
  -d '{"email":"ali@x.com","password":"uzun-bir-sifre"}'

# Token'ın payload'ını oku (ikinci parça; şifreli değil, sadece base64url):
#   PowerShell: $t="eyJ..."; $p=$t.Split('.')[1].Replace('-','+').Replace('_','/'); $p+= '=' * ((4-$p.Length%4)%4); [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($p))

# Postgres'te kullanıcı ve şifre hash'i
docker compose -f deploy/docker-compose.yml exec postgres psql -U postgres -d identity \
  -c "select email, left(password_hash, 20), access_failed_count, lockout_end from users;"
```
