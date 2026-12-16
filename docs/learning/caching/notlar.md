# Caching

Restoran okumalarında Redis cache ve tutarlılığı (ADR-0010).

## Cache-aside ve cache invalidation (TTL yedekli) (adım 1, 2026-12-11)
- Ne: Postgres ve Redis ayrı sistemler; ikisi tek transaction'da güncellenemez. Veri değişince cache'teki kopya silinir (asıl yöntem). Ayrıca her kopyaya Redis'e yazılırken bir ömür (TTL) verilir; silme kaçarsa (silme hata verdi, uygulama tam o anda öldü, ya da eski veriyi okuyan bir istek silmeden sonra geri yazdı) yanlış veri en fazla bu süre kadar kalır.
- Neden kullandık: Kapanmış bir restoranın açık görünmesi kabul edilemez, bu yüzden sadece süreye güvenmedik. Silme tek bir MediatR behavior'ında (`CacheInvalidationBehavior`), sadece sonuç başarılıysa çalışıyor. Redis ölürse okuma Postgres'e düşüyor, yazma başarılı dönüyor; timeout'lar 1 sn ve `FailFast` ile istekler beklemiyor (ADR-0010).
- Kim ne yapıyor:
  - Query cache'i doldurur. `GetRestaurantHandler`, `GetOrCreateAsync`'e üç şey verir: anahtar, "Redis'te yoksa böyle oku" fonksiyonu (`LoadFromDatabaseAsync`) ve süre. `GetOrCreateAsync` (BuildingBlocks) önce Redis'e bakar. Varsa döner; yoksa verilen fonksiyonla Postgres'ten okur, Redis'e yazar ve döner. Yardımcı restoranı tanımaz; neyi nasıl okuyacağını handler söyler.
  - Command cache'i boşaltır. Restoranı değiştiren 6 command `IInvalidatesCache` etiketini taşır. Etiket, command'ı `CacheKeys` property'sini yazmaya zorlar: "ben başarılı olursam şu anahtar silinsin." Silme kodu handler'larda yoktur.
  - Silmeyi behavior yapar. `CacheInvalidationBehavior` Program.cs'te MediatR'a kaydedilir. Tanımındaki `where TRequest : IInvalidatesCache` yüzünden DI onu sadece etiketli command'ların etrafına sarar; etiketsizlerde (query'ler, `CreateRestaurant`) hiç oluşturulmaz. Behavior önce `next()` ile handler'ı çalıştırır (yükle, değiştir, kaydet). Sonuç başarılıysa `CacheKeys`'i okur ve Redis'ten siler; başarısızsa veri değişmemiştir, silmez.
  - Anahtar tek yerden üretilir. Okuyan (handler) ve silen (command'ın `CacheKeys`'i) taraf anahtarı aynı `RestaurantCache.ById(id)` ile üretir. Elle yazılsaydı biri `restaurant:v1:42`, diğeri `restaurant:42` diyebilirdi; silme hiçbir şeyi silmez, hata da vermezdi.
- Neden query'de etiket yok: Query veriyi değiştirmez. Etiket olsaydı her okumadan sonra cache silinir ve cache hiçbir işe yaramazdı. Okuma yolu cache'i kullanır, yazma yolu "değişti" diye haber verir.
- Alternatifler: Sadece TTL (kod basit ama süre boyunca yanlış veri); her handler'da elle silme (unutulur); outbox ile silme (1. ve 2. durumu kapatır, outbox gelince taşınabilir); Redis'e versiyonla yazma (yarış durumunu da kapatır, şimdilik fazla).

---

## Mülakat soruları

**Cache-aside ve cache invalidation (TTL yedekli)**

- "Değişince siliyorsan TTL'e neden ihtiyaç var?" Silme kayıttan sonra ayrı bir çağrı; arada hata, çökme ya da yarış olursa kopya hiç silinmez. TTL, kopya Redis'e yazılırken verildiği için uygulama ölü olsa bile Redis onu kendisi siler; yanlış veri sonsuza kadar değil, en fazla TTL kadar yaşar.
