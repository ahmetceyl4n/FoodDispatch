# 0016. Token üretimi: küçük bir Identity servisi, RSA ile imza

Durum: Kabul edildi · Tarih: 2026-12-17

## Bağlam

Token'ları üretecek bir yer yok. Plan kimlik doğrulamayı bilerek basit tutuyor ("TicketReserve'deki JWT yapısını taşı"). TicketReserve'de tek bir API vardı; token'ı o üretiyor, ortak bir secret ile (HMAC) imzalayıp yine kendisi doğruluyordu. Burada token'ı gateway ve altı servis doğrulayacak (ADR-0015).

## Seçenekler

- **A: TicketReserve'deki gibi, HMAC ve ortak secret.** Bilinen yapı, kopyalanabilir. Ama doğrulayan her servis secret'ı tutmak zorunda; secret'ı tutan her servis token üretebilir. Servis sayısı arttıkça risk de artar.
- **B: Identity servisi, RSA ile imza.** Küçük bir servis private key ile imzalar, public key'i JWKS endpoint'inden yayınlar. Doğrulayanlar sadece public key'i bilir, kimse sahte token üretemez. Bedeli: yeni bir servis (plan dışı).
- **C: Keycloak.** Hazır kimlik sağlayıcı, gerçek OAuth/OIDC akışları. Plan dışı yeni bir teknoloji; öğrenmesi ve ayarlaması bu projenin odağına göre ağır.

## Karar

**B: Identity servisi, RSA ile imza.**

- Birden fazla doğrulayan varken simetrik anahtar her doğrulayanı aynı zamanda token üretebilen biri yapar. Asimetrik imzada üretme yetkisi tek yerde kalır.

**Kullanıcılar: Postgres + ASP.NET Identity (2026-12-17).** Seçenekler: Postgres'te gerçek tablo, ASP.NET Identity ile (A) ya da kodda sabit bir kullanıcı listesi, veritabanı yok (B). Gerekçe: gerçek bir sistemde kullanıcıların bir tabloda durması gerekir; müşteri hesap açabilmeli.

## Sonuçlar

- Yeni bir servis: `Identity`, kendi veritabanıyla (`identity`, ADR-0003'teki gibi ayrı kullanıcı). Kayıt, login ve JWKS endpoint'leri var; şifre sıfırlama, e-posta doğrulama ve refresh token yok. Roller: müşteri, restoran sahibi, kurye.
- Identity sadece giriş bilgilerini (e-posta, şifre hash'i, rol) tutar. Kullanıcıya ait iş bilgisi onu kullanan serviste durur (restoran sahipliği Restaurant'ta, adres siparişi kullanan serviste); servisleri birbirine bağlayan şey token'daki kullanıcı id'si (`sub`).
- Gateway ve servisler imza anahtarını Identity'nin JWKS endpoint'inden alır (`Authority` / metadata ile); anahtar config'e kopyalanmaz.
- Identity bir iş alanı değil, destekleyici bir servis; ADR-0004'teki altı bounded context değişmez.
- Gateway ve servisler açılışta Identity'ye ulaşamazsa token doğrulayamaz; anahtar bir kez alındıktan sonra önbellekte tutulduğu için Identity'nin sonradan kısa süre kapanması mevcut doğrulamayı durdurmaz.
- Private key bir PEM dosyasında durur (`deploy/secrets/`, commit edilmez); Compose'da secret olarak dosya şeklinde bağlanır. Token hiçbir yerde saklanmaz; süresi (60 dk) dolmadan iptal edilemez.

## Ne zaman değiştiririz

- Sosyal giriş, refresh token, token iptali ya da üçüncü taraf istemciler gerekirse Identity servisi yerine hazır bir kimlik sağlayıcıya (Keycloak, Entra ID) geçilir. Servisler JWKS ile doğruladığı için onlarda değişen sadece `Authority` adresi olur.
