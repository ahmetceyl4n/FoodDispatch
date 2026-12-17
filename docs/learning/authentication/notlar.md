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

---

## Mülakat soruları

**JWT doğrulaması: gateway + servis**

- "Gateway zaten doğruluyorsa servis neden tekrar doğruluyor?" Gateway atlanabilir: ağın içindeki bir saldırgan ya da yanlış ayarlanmış bir servis doğrudan çağrı yapabilir. Her servisin kendi kapısını kilitlemesi defense in depth'tir; doğrulama yerel ve ucuz (imza kontrolü, ağ çağrısı yok).
- "Yetkilendirmeyi neden gateway'de yapmıyorsunuz?" "Bu siparişin sahibi mi?" sorusunun cevabı servisin verisinde; gateway'e koymak iş kuralını servisin dışına taşır.

**Asimetrik imza: RSA ve JWKS**

- "HMAC yerine neden RSA?" HMAC'te doğrulayan ve üreten aynı secret'ı kullanır; doğrulayan her servis token üretebilir. RSA'da doğrulayanlar sadece public key'i bilir.
- "Anahtarı nasıl değiştirirsiniz (key rotation)?" JWKS birden fazla anahtar yayınlayabilir; token header'ındaki `kid` hangi anahtarla imzalandığını söyler. Yeni anahtar önce JWKS'e eklenir, sonra imzalamada kullanılır, eski token'ların süresi dolunca eski anahtar kaldırılır.
