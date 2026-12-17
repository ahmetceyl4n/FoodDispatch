# 0015. JWT doğrulaması: hem gateway'de hem serviste

Durum: Kabul edildi · Tarih: 2026-12-17

## Bağlam

Aşama 1'de servislerin önüne YARP ile bir API gateway geliyor (plan: "yük dengeleme, JWT, rate limit, WebSocket"). Şu an hiçbir serviste kimlik doğrulama yok. İleride altı servis olacak ve hepsi aynı token'ı kabul edecek. Token'ın nerede doğrulanacağına karar vermemiz gerekiyor.

## Seçenekler

- **A: Sadece gateway'de.** Gateway token'ı doğrular, servisler gelen her isteğe güvenir. En basit seçenek; ama ağın içine giren her şey servislere doğrudan ulaşır ve servisler kullanıcı bilgisini (claim) ancak gateway'in eklediği header'lardan alabilir.
- **B: Gateway'de ve her serviste.** Gateway token'ın geçerli olup olmadığına bakar, servis de token'ı kendisi tekrar doğrular. Ağın içinden gelen istekler de kontrol edilir (defense in depth); bedeli, her serviste aynı auth ayarının tekrar etmesi.
- **C: Sadece serviste.** Gateway token'a bakmadan iletir. Gateway sade kalır; ama geçersiz trafik servislere kadar ulaşır ve kullanıcı başına rate limit zorlaşır.

## Karar

**B: Gateway'de ve her serviste.**

- Ağın içinden gelen istekler de doğrulanır; tek bir katmana güvenilmez.
- İşler ikiye ayrılır: **kimlik doğrulama** (authentication: geçerli bir token var mı?) gateway'de ve serviste, **yetkilendirme** (authorization: "bu restoranın sahibi mi?") sadece serviste. Yetkilendirme bir iş kuralıdır, gateway'e girmez.

## Sonuçlar

- Gateway, geçersiz ya da süresi dolmuş token'ı servise göndermeden 401 ile reddeder. Token'sız erişilebilen yollar (ör. restoran listesi ve arama) gateway'de açıkça anonim olarak işaretlenir.
- Servisler JWT bearer doğrulamasını kendileri de yapar. Ayar her serviste aynı olacağı için ortak kayıt kodu BuildingBlocks'a girer (iş kuralı içermez).
- Gateway, `Authorization` header'ını servise olduğu gibi iletir; servis kullanıcı bilgisini kendi doğruladığı token'dan okur, gateway'in eklediği bir header'a güvenmez.
- Servisler dışarıya kapanır: Compose'da sadece gateway'in portu açık kalır.

## Ne zaman değiştiririz

- Servisler arası çağrılar artıp her birinde token doğrulamak ölçülebilir bir maliyete dönüşürse ya da bir service mesh (mTLS) gelirse, servis içi doğrulama yeniden değerlendirilir.
