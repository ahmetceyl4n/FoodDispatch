# 0017. Restoran sahipliği kontrolü aggregate'in içinde

Durum: Kabul edildi · Tarih: 2026-12-18

## Bağlam

ADR-0015 ile token gateway'de ve serviste doğrulanıyor; yetkilendirme ("bu restoranın sahibi mi?") serviste yapılacak ve bir iş kuralı olarak tanımlandı. Restoranı açan kullanıcının id'si (token'daki `sub`) restoranda `OwnerId` olarak saklanacak. Menü, fiyat, açma/kapama, arşivleme gibi yazma işlemlerinde isteği yapanın sahip olup olmadığı kontrol edilmeli. Bu kontrolün nerede duracağına karar vermemiz gerekiyor.

## Seçenekler

- **A: Handler'da.** Handler aggregate'i yükler, `restaurant.OwnerId != userId` ise 403 döner, değilse metodu çağırır. Domain metotları değişmez; ama her yazma handler'ı kontrolü hatırlamak zorunda, unutulan bir handler güvenlik açığı olur ve bunu hiçbir unit test yakalamaz.
- **B: Aggregate'te.** Yazma metotları isteği yapanın id'sini (`actorId`) alır, sahip değilse `Result.Failure(NotOwner)` döner. Kural yapı gereği her metotta var ve unit testle korunur; bedeli, her yazma metoduna bir parametre eklenmesi.

## Karar

**B: Sahiplik kontrolü aggregate'in içinde.**

- ADR-0015'te sahiplik bir iş kuralı olarak tanımlandı; iş kuralları aggregate'te durur (CLAUDE.md).
- Kontrol unutulamaz: yeni bir yazma metodu da `actorId` alır ve aynı kuralı uygular.
- Kural, diğer aggregate kuralları gibi unit testle korunur.

## Sonuçlar

- `Restaurant` aggregate'ine `OwnerId` eklenir; `Create` sahibin id'sini alır.
- Yazma metotları `actorId` alır; sahip değilse `RestaurantErrors.NotOwner` döner. `BuildingBlocks`'a `ErrorType.Forbidden` eklenir, HTTP'de 403'e çevrilir.
- Rol kontrolü ("restoran açmak için `restaurant-owner` rolü gerekir") endpoint'te kalır: o, kim olduğuna değil, hangi rolde olduğuna bakar ve aggregate'in verisine ihtiyaç duymaz.
- Mevcut restoranlar için bir sahip değeri gerekir (migration ve lokal seed verisi).

## Ne zaman değiştiririz

- Bir restoranın birden fazla yöneticisi (çalışan, şube müdürü) olursa sahiplik tek bir `OwnerId`'den bir yetki listesine dönüşür; o zaman kural yeniden tasarlanır.
- Destek ekibi gibi her restoranı yönetebilen bir admin rolü gelirse, rolün aggregate'e nasıl taşınacağı yeniden değerlendirilir.
