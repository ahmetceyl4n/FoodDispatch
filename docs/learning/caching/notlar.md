# Caching

Restoran okumalarında Redis cache ve tutarlılığı (ADR-0010).

## Cache-aside ve cache invalidation (TTL yedekli) (adım 1, 2026-12-11)
- Ne: Postgres ve Redis ayrı sistemler; ikisi tek transaction'da güncellenemez. Veri değişince cache'teki kopya silinir (asıl yöntem). Ayrıca her kopyaya Redis'e yazılırken bir ömür (TTL) verilir; silme kaçarsa (silme hata verdi, uygulama tam o anda öldü, ya da eski veriyi okuyan bir istek silmeden sonra geri yazdı) yanlış veri en fazla bu süre kadar kalır.
- Neden kullandık: Kapanmış bir restoranın açık görünmesi kabul edilemez, bu yüzden sadece süreye güvenmedik. Silme tek bir MediatR behavior'ında (`CacheInvalidationBehavior`), sadece sonuç başarılıysa çalışıyor. Redis ölürse okuma Postgres'e düşüyor, yazma başarılı dönüyor; timeout'lar 1 sn ve `FailFast` ile istekler beklemiyor (ADR-0010).
- Kim ne yapıyor:
  - Query cache'i doldurur. `GetRestaurantHandler`, `GetOrCreateAsync`'e üç şey verir: anahtar, "Redis'te yoksa böyle oku" fonksiyonu (`LoadFromDatabaseAsync`) ve süre. `GetOrCreateAsync` (BuildingBlocks) önce Redis'e bakar. Varsa döner; yoksa verilen fonksiyonla Postgres'ten okur, Redis'e yazar ve döner. Yardımcı restoranı tanımaz; neyi nasıl okuyacağını handler söyler.
  - Command cache'i boşaltır. Restoranı değiştiren command'lar (`CreateRestaurant` hariç hepsi) `IInvalidatesCache` etiketini taşır. Etiket, command'ı `CacheKeys` property'sini yazmaya zorlar: "ben başarılı olursam şu anahtar silinsin." Silme kodu handler'larda yoktur.
  - Silmeyi behavior yapar. `CacheInvalidationBehavior` Program.cs'te MediatR'a kaydedilir. Tanımındaki `where TRequest : IInvalidatesCache` yüzünden DI onu sadece etiketli command'ların etrafına sarar; etiketsizlerde (query'ler, `CreateRestaurant`) hiç oluşturulmaz. Behavior önce `next()` ile handler'ı çalıştırır (yükle, değiştir, kaydet). Sonuç başarılıysa `CacheKeys`'i okur ve Redis'ten siler; başarısızsa veri değişmemiştir, silmez.
  - Anahtar tek yerden üretilir. Okuyan (handler) ve silen (command'ın `CacheKeys`'i) taraf anahtarı aynı `RestaurantCache.ById(id)` ile üretir. Elle yazılsaydı biri `restaurant:v1:42`, diğeri `restaurant:42` diyebilirdi; silme hiçbir şeyi silmez, hata da vermezdi.
- Neden query'de etiket yok: Query veriyi değiştirmez. Etiket olsaydı her okumadan sonra cache silinir ve cache hiçbir işe yaramazdı. Okuma yolu cache'i kullanır, yazma yolu "değişti" diye haber verir.
- Alternatifler: Sadece TTL (kod basit ama süre boyunca yanlış veri); her handler'da elle silme (unutulur); outbox ile silme (1. ve 2. durumu kapatır, outbox gelince taşınabilir); Redis'e versiyonla yazma (yarış durumunu da kapatır, şimdilik fazla).

## Yük testi ve Little's Law (adım 1, 2026-12-18)
- Ne: k6 ile aynı test iki kez koşuldu (cache'li, Redis'e ulaşılamayan cache'siz); mutlak sayılar değil aradaki oran anlamlı. Kapalı döngüde (sabit sayıda kullanıcı, her biri cevabı alınca hemen yeni istek atar) Little's Law geçerli: ortalama süre ≈ kullanıcı sayısı / saniyedeki istek. Sistem yarı hızla istek işlerse her istek iki kat uzun sürer.
- Neden önemli oldu: Gateway eklenince cache'li yol 23.315 → 11.749 istek/sn, 2,0 → 4,1 ms oldu (50/11.749 ≈ 4,3 ms); cache'siz yol neredeyse hiç değişmedi. Sebep gateway'in kendi maliyeti değil, CPU darboğazı: k6, gateway, API, Redis ve Postgres aynı makinede; her istek artık iki .NET sürecinde CPU harcıyor, sıra uzuyor. Redis cevabı çok hızlı olduğu için darboğaz gateway'e kaydı; Postgres'in yavaşlığı ise bu farkı örtüyor. Cache'in kazandırdığı mutlak süre (~7 ms) aynı kaldı, oran 5 kattan 2,8 kata düştü.
- Ders: Aynı makinedeki yük testi göreli karşılaştırma için anlamlı, ürün ortamındaki mutlak sayıları söylemez. Gerçekte gateway kendi pod'larında çalışır, eklediği gecikme 1 ms'nin altında kalır, throughput yetmezse kopya sayısı artırılır. Sonuçlar: `tests/load/README.md`.

---

## Mülakat soruları

**Cache-aside ve cache invalidation (TTL yedekli)**

- "Değişince siliyorsan TTL'e neden ihtiyaç var?" Silme kayıttan sonra ayrı bir çağrı; arada hata, çökme ya da yarış olursa kopya hiç silinmez. TTL, kopya Redis'e yazılırken verildiği için uygulama ölü olsa bile Redis onu kendisi siler; yanlış veri sonsuza kadar değil, en fazla TTL kadar yaşar.

**Yük testi ve Little's Law**

- "Cache ekledin, ne kadar hızlandı?" Aynı makinede k6 ile cache'li ve cache'siz koşuyu karşılaştırdım: gateway üzerinden ~2,8 kat (p95 19,9 → 7,7 ms). Mutlak sayılar lokal makineye bağlı; anlamlı olan oran.
- "Gateway ekleyince cache'li yolun hızı neden yarıya indi?" Little's Law: 50 sabit kullanıcıda süre = 50 / throughput. Makine CPU sınırındaydı; her istek artık iki süreçte CPU harcadığı için throughput yarıya indi, süre de iki katına çıktı. Darboğaz CPU; ürün ortamında gateway ayrı makinede olur ve bu etki büyük ölçüde kaybolur.
- "Kullanıcı sayısını artırınca süre neden uzuyor?" Sistem kapasitesinin sınırına gelince throughput artmaz; Little's Law'a göre fazla kullanıcı sadece sırada bekleyen istek demektir, yani süre uzar.
