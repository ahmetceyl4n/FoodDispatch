# Concurrency (eşzamanlılık ve tutarlılık)

Aynı aggregate'i aynı anda değiştiren iki işlemin birbirini ezmemesi: aggregate versiyonu (ADR-0009, ADR-0014).

## Optimistic concurrency: aggregate version (adım 1, 2026-12-15)
- Ne: Versiyon aggregate başına tektir ve kökte durur (`restaurants.version`); `MenuItem`'ın kendi versiyonu yoktur. `AggregateVersionInterceptor` her `SaveChanges`'te ChangeTracker'a bakar; bir şey değiştiyse root'ları **tipinden** bulur (`e.Entity is IAggregateRoot`: Restaurant evet, MenuItem hayır) ve sayaçlarını 1 artırır. Sadece menü ürünü değişse bile kökün sayacı artar; EF `UPDATE restaurants SET version = 8 WHERE version = 7` çalıştırır.
- Neden kullandık: Menü ayrı tabloda (ADR-0008). Kök satır güncellenmezse menüdeki değişiklik eşzamanlı ikinci kaydı yakalamaz (ADR-0009) ve arama dokümanının versiyonu artmaz (ADR-0014). Tek sayaç hem concurrency token hem Elasticsearch versiyonu.
- Dikkat: Interceptor "bu MenuItem hangi restorana ait" diye bakmaz, takip edilen tüm root'ları artırır; "bir SaveChanges'ta tek aggregate" kuralına dayanır. Sayacı uygulama artırır; veritabanına elle yazan bir script sayacı artırmaz.
- Tuzak (sadece okunan aggregate): Interceptor `SaveChanges`'te takip edilen **her** root'a bakar, neyin değiştiğine değil. Indexer restoranı normal yükleyip sadece okusa, sonra outbox satırını `MarkProcessed` ile güncelleyip `SaveChanges` çağırsa: "bir şey değişti" (outbox) → "takip edilen root var" (restoran) → restoranın versiyonu boşuna artar. Sonuç: o anda restoranı düzenleyen kullanıcı kimseyle çakışmadığı hâlde 409 alır; her değişiklikten ~1 sn sonra tekrar olur. Çözüm: sadece okunan veriyi `AsNoTracking()` ile yükle; EF takip etmez, interceptor görmez. Genel kural: `SaveChanges` interceptor'ları bağlamdaki tüm takip edilen nesnelere uygulanır; okuma amaçlı yüklemeler takip dışı olmalı.

## Version token: optimistic concurrency + external versioning (adım 1, 2026-12-16)
- Tanım: `RestaurantConfiguration` → `builder.Property<long>("Version").IsConcurrencyToken()`. Shadow property: tabloda var, `Restaurant` sınıfında yok; domain'in haberi olmaz. `IsConcurrencyToken` EF'e "UPDATE'te bunu WHERE'e ekle" der.
- Artırma: `AggregateVersionInterceptor` → her `SaveChanges`'te `OriginalValue + 1`.
- İş 1, concurrency (iki kullanıcı çakışmasın): EF otomatik yapar. `UPDATE ... SET version = 8 WHERE id = 5 AND version = 7` → 0 satır → `DbUpdateConcurrencyException` → `ConcurrencyExceptionHandler` → 409. Test: `AggregateConcurrencyTests`.
- İş 2, Elasticsearch (eski veri yeniyi ezmesin): indexer (`IndexRestaurantAsync`) ve reindex (`FillFromDatabaseAsync`) versiyonu `EF.Property<long>(r, "Version")` ile okuyup dokümanla birlikte `version_type=external` olarak gönderir. Elasticsearch gelen versiyon elindekinden büyük değilse 409 ile reddeder. Neden gerekli: [../elasticsearch/notlar.md](../elasticsearch/notlar.md) → "Out-of-order writes: SKIP LOCKED ve external versioning".
- `EF.Property` neden: Shadow property sınıfta olmadığı için `r.Version` yazılamaz; LINQ içinde böyle erişilir.
- Bu versiyonu index versiyonuyla (`restaurants_v1`) karıştırma: o kodda elle değiştirilen bir sabit, sadece mapping değişince artar ve reindex tetikler.

---

## Mülakat soruları

**Optimistic concurrency: aggregate version**

- "Aggregate'in iç entity'si değişince concurrency nasıl korunur?" → Versiyon kökte tutulur; iç parça değişince interceptor kökün versiyonunu da artırır. Böylece aggregate'e yapılan her değişiklik kök satırda `WHERE version = @eski` kontrolünden geçer; aynı anda ikinci kayıt çakışma alır.
- "Hiçbir şeyi değiştirmeyen bir arka plan işi kullanıcılara 409 aldırıyor. Neden olabilir?" → İş, aggregate'i takip edilen şekilde yükleyip aynı DbContext'te başka bir şeyi kaydediyor; versiyon interceptor'ı takip edilen root'un versiyonunu artırıyor. Okuma `AsNoTracking` ile yapılmalı.
