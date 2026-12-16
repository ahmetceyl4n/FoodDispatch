# Elasticsearch: senkron ve arama (nasıl çalışır)

İlgili kararlar: ADR-0013 (outbox + polling, reindex), ADR-0014 (versiyon sayacı). Kavramlar ve mülakat soruları: [notlar.md](notlar.md) (Elasticsearch, sadece id taşıyan event), [../outbox/notlar.md](../outbox/notlar.md) (outbox, SKIP LOCKED, hata türleri), [../concurrency/notlar.md](../concurrency/notlar.md) (aggregate versiyonu, AsNoTracking tuzağı).

## Büyük resim

```
                    ┌──────────────── Restaurant.Api (tek process) ────────────────┐
 HTTP isteği ──────▶│ Endpoint → Handler → Aggregate → SaveChanges                 │
                    │                                   │ interceptor'lar           │
                    │                                   ▼                           │
                    │                     Postgres: restaurants + outbox_messages   │
                    │                                   ▲                           │
                    │  RestaurantSearchIndexer (arka plan, saniyede bir) ───────────┼──▶ Elasticsearch
                    └───────────────────────────────────────────────────────────────┘     restaurants (alias)
                                                                                             └▶ restaurants_v1
```

İki ayrı iş var ve birbirini hiç çağırmaz. Sol taraf (HTTP) **yazar**, sağ taraf (indexer) **okuyup Elasticsearch'e taşır**. Aralarındaki tek bağ `outbox_messages` tablosu.

---

## Senaryo 1: Uygulama açılıyor

**① `Program.cs`**
```csharp
builder.Services.AddRestaurantSearch(builder.Configuration);   // ElasticsearchClient'ı DI'ya koy
builder.Services.AddHostedService<RestaurantSearchIndexer>();  // "açılınca bunu arka planda başlat"
...
await app.RunAsync();   // API istek almaya başlar; AYNI ANDA indexer'ın ExecuteAsync'i başlar
```

**② `RestaurantSearchIndexer.ExecuteAsync`: döngünün ilk turu**
```csharp
if (!_indexReady)                            // ilk tur: henüz hazır değil
{
    await EnsureIndexAsync(stoppingToken);   // → ③
    _indexReady = true;                      // bir daha sorulmaz
}
```

**③ `ElasticsearchIndexInitializer.EnsureCurrentIndexAsync`**
```csharp
var current = RestaurantSearchIndex.CurrentName;   // "restaurants_v1"
// "restaurants" alias'ı "restaurants_v1"i gösteriyor mu?
if (aliasReady.Exists) return;                     // ✔ NORMAL AÇILIŞ: buradan çık, ⑤'e git
```
Tek bir HTTP isteği. Açılışların neredeyse hepsi burada biter. Index ilk kez kuruluyorsa, mapping değiştiyse ya da veri kaybolduysa ④'e geçilir.

**④ Hazırlama (sadece gerekirse)**
```csharp
if (!exists.Exists) Create(...);   // 1. "restaurants_v1"i mapping'iyle oluştur
FillFromDatabaseAsync(...);        // 2. Postgres'teki tüm restoranları 500'erli oku → bulk yaz (versiyonlu)
SwapAliasAsync(...);               // 3. alias'ı v1'e çevir, eski index'leri sil (tek atomik işlem)
```
- Alias ancak doldurma **bittikten sonra** çevrilir. O ana kadar arama eski, dolu index'ten okur.
- Doldurma 500'erli sayfalarla yapılır (keyset: `WHERE id > son_id`, OFFSET değil). Her sayfa tek bulk isteğiyle gider.
- Yarıda kesilirse bir sonraki açılışta tekrar çalışır. Yazılmış dokümanlar aynı versiyonla geldiği için 409 alır, bu başarı sayılır.

**⑤ Normal çalışma.** Döngü her turda `ProcessBatchAsync`'i çağırır (Senaryo 3). ④ bitene kadar outbox işlenmez, gelen değişiklikler outbox'ta bekler ve kaybolmaz.

---

## Senaryo 2: Kullanıcı restoranın adını değiştiriyor

```
PUT /restaurants/5/details   { "name": "Köfteci Ali" }
```

**① Endpoint → Handler (vertical slice)**
```csharp
var restaurant = await db.Restaurants.FirstAsync(r => r.Id == 5);   // TAKİP EDİLİYOR (değiştireceğiz)
restaurant.Rename("Köfteci Ali");
await db.SaveChangesAsync();
```

**② Aggregate: `Restaurant.Rename`**
```csharp
Name = name;
Raise(new RestaurantRenamed(Id, DateTimeOffset.UtcNow));   // event bellekteki listeye eklendi
```
Event henüz hiçbir yere gitmedi, restoran nesnesinin içindeki bir listede duruyor.

**③ `SaveChangesAsync`: interceptor'lar sırayla çalışıyor** (Program.cs'teki sıra)

*③a. `OutboxInterceptor`*
```csharp
// Event'i olan aggregate'leri bul → her event'i bir OutboxMessage satırına çevir → listeyi boşalt
context.Set<OutboxMessage>().AddRange(messages);   // { Type: "RestaurantRenamed", Content: {"RestaurantId":"5",...} }
aggregate.ClearDomainEvents();
```

*③b. `AggregateVersionInterceptor`*
```csharp
// Takip edilen root'u TİPİNDEN bul (is IAggregateRoot) → versiyonu 7 → 8
version.CurrentValue = (long)version.OriginalValue! + 1;
```

**④ EF tek bir transaction'da gönderir**
```sql
BEGIN;
UPDATE restaurants SET name = 'Köfteci Ali', version = 8 WHERE id = 5 AND version = 7;
INSERT INTO outbox_messages (...) VALUES (..., 'RestaurantRenamed', '{"RestaurantId":"5"}', ...);
COMMIT;
```
Ya ikisi birden kaydedilir ya hiçbiri. Kullanıcıya `204` döner. **Elasticsearch'e dokunulmadı**, HTTP isteği onu hiç beklemiyor.

---

## Senaryo 3: Indexer değişikliği taşıyor (~1 sn sonra)

**① `ExecuteAsync`:** `Task.Delay(1 sn)` bitti, `ProcessBatchAsync` çağrılır.

**② `ProcessBatchAsync`: bir tur**
```csharp
await using var scope = scopeFactory.CreateAsyncScope();                     // yeni scope
var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();    // yeni DbContext (indexer singleton)

await using var tx = await db.Database.BeginTransactionAsync(ct);            // BEGIN
var messages = await db.LockNextBatchAsync(50, 5, ct);
//   SELECT * FROM outbox_messages WHERE processed_at IS NULL AND attempt_count < 5
//   ORDER BY occurred_at LIMIT 50 FOR UPDATE SKIP LOCKED
//   → 1 satır: RestaurantRenamed { RestaurantId: 5 }

foreach (var group in messages.GroupBy(RestaurantIdOf))   // JSON'dan RestaurantId → grup: 5
{
    var error = await IndexRestaurantAsync(db, group.Key, ct);   // → ③
    ...
}
```

**③ `IndexRestaurantAsync(5)`**
```csharp
var row = await db.Restaurants.AsNoTracking()          // takip ETME (yoksa versiyon interceptor'ı artırır)
    .Where(r => r.Id == 5)
    .Select(r => new { Restaurant = r, Version = EF.Property<long>(r, "Version") })
    .SingleOrDefaultAsync(ct);
//   → Postgres'teki GÜNCEL hâl: "Köfteci Ali", version 8

var document = RestaurantSearchDocument.From(row.Restaurant);   // aggregate → arama dokümanı
await elastic.IndexAsync(document, "restaurants_v1", id: 5, i => i.Version(8).VersionType(External));
//   Elasticsearch: elimde v7 var, 8 daha yeni → yaz ✔
return null;   // hata yok
```
Event'te sadece id var. Veri her zaman Postgres'ten güncel hâliyle okunur, bu yüzden sıra ve tekrar sorun olmaz.

**④ Tura dönüş**
```csharp
message.MarkProcessed(DateTimeOffset.UtcNow);   // processed_at = şimdi
await db.SaveChangesAsync(ct);                  // UPDATE outbox_messages SET processed_at = ...
await tx.CommitAsync(ct);                       // COMMIT → kilit bırakıldı
return 1;
```
Interceptor'lar burada da çalışır, ama hiçbir şey yapmaz: event'li bir aggregate yok ve (`AsNoTracking` sayesinde) takip edilen bir root da yok.

**⑤ Döngü:** 1 satır < 50, `Task.Delay(1 sn)`, yeni tur. Tam 50 satır gelseydi beklemeden devam edilirdi.

Arama: `restaurants` (alias) → `restaurants_v1` → id 5 → "Köfteci Ali".

---

## Senaryo 4: Bir şeyler ters gidiyor

**4a. Elasticsearch kapalı**
```csharp
await elastic.IndexAsync(...)                     // cevap yok → status null
throw new ElasticsearchUnavailableException(...)  // fırlat
```
1. Exception `ProcessBatchAsync`'ten çıkar. `MarkProcessed` ile `Commit`'e hiç gelinmez.
2. `await using var tx` dispose edilir, yani ROLLBACK. Kilit bırakılır, satır `processed_at IS NULL` kalır, `attempt_count` artmaz.
3. `ExecuteAsync`'teki `catch`: log yazılır, 10 sn beklenir. Sonra 20 → 40 → 60 sn (exponential backoff).
4. Elasticsearch geri gelince aynı satır tekrar alınır ve işlenir. Hiçbir şey kaybolmaz.
5. Bu sürede API çalışmaya devam eder, HTTP tarafı Elasticsearch'i beklemez.

**4b. Aynı event iki kez işleniyor** (Elasticsearch'e yazıldı, commit'ten önce çöktü)
```csharp
await elastic.IndexAsync(..., Version(8) ...)   // Elasticsearch: bende zaten 8 var → 409
if (status == 409) return null;                 // başarı say
```
Doğru veri zaten orada, satır `processed` olarak işaretlenir.

**4c. Satıra özgü hata** (örn. Elasticsearch dokümanı reddetti, 400)
```csharp
return response.DebugInformation;   // hata mesajı
message.MarkFailed(error);          // attempt_count 0 → 1, error yazıldı
```
Commit edilir, sonraki turlarda tekrar denenir. 5. denemeden sonra `attempt_count < 5` koşulu yüzünden sorgu bu satırı artık almaz (zehirli mesaj). Satır silinmez, `error` kolonundan incelenir.

**4d. Mapping değişti** (örn. dokümana `cuisine` alanı eklendi)
1. `RestaurantSearchIndex.Version = 2` yapılır ve deploy edilir.
2. Açılışta Senaryo 1, ③: alias `restaurants_v2`'yi göstermiyor, ④'e geçilir.
3. `restaurants_v2` oluşturulur ve doldurulur. Bu sırada arama hâlâ v1'den okur.
4. Alias v2'ye çevrilir, v1 silinir. Kesinti yok.

**4e. İki indexer aynı anda çalışıyor** (Kubernetes'te 2 kopya)
- `SKIP LOCKED`: aynı satırı iki indexer almaz, her biri farklı satırlar işler.
- Aynı restoranın iki farklı satırı iki indexer'a düşerse ve yavaş olan eski hâli sonra yazmaya çalışırsa: versiyonu düşük olduğu için Elasticsearch 409 ile reddeder. En yeni veri kazanır.

---

## Senaryo 5: Kullanıcı arama yapıyor

`GET /restaurants/search?q=kofte&lat=40.99&lng=29.03`. Postgres'e hiç gidilmez, sadece Elasticsearch okunur.

1. **Endpoint** (`SearchRestaurantsEndpoint`): URL → `SearchRestaurantsQuery`. `lat`/`lng` zorunlu (yoksa 400), `page` 1, `pageSize` 20 varsayılan.
2. **Validator** (`ValidationBehavior` handler'dan önce): konum sınırları, sayfa ≤ 50, ilk 10.000 sonuç. Uymazsa 400, handler çağrılmaz.
3. **Handler** (`SearchRestaurantsHandler`) tek sorgu kurar, **alias'a** (`restaurants`) gönderir:
```
filter:  isOpen = true, isArchived = false, deliveryZone ∋ (29.03, 40.99)   ← ele (evet/hayır)
should:  ad uyuyor → 3 puan, menü uyuyor → 1 puan; en az biri uymalı        ← puanla
         "uyuyor" = fuzzy (yazım hatası) VEYA önek ("kofte" → "koftecisi")
sort:    puan ↓, eşitse mesafe ↑         (q boşsa: sadece mesafe)
_source: id, name, location             (poligon gelmesin)
```
4. **Cevap:** `IsValidResponse` değilse → 503 (Elasticsearch yok / index henüz yok) ya da 500 (sorgu hatalı). Geçerliyse her sonuç için mesafe (`Wgs84.DistanceMeters`) hesaplanır, `{ items, total, page, pageSize }` döner.

Dikkat: indexer'ın yazdığı değişiklik aramada ~1 sn sonra görünür (near real-time, refresh).

---

## Kod haritası

| Dosya | Ne zaman çalışır | Görevi |
| --- | --- | --- |
| `Restaurant.Domain/.../Restaurant.cs` | HTTP isteğinde | Değişikliği yapar, event'i listeye ekler |
| `BuildingBlocks/.../OutboxInterceptor.cs` | Her `SaveChanges`'te | Event'leri outbox satırına çevirir |
| `BuildingBlocks/.../AggregateVersionInterceptor.cs` | Her `SaveChanges`'te | Değişen aggregate'in root versiyonunu +1 yapar |
| `BuildingBlocks/.../OutboxQueries.cs` | Her indexer turunda | Satırları `SKIP LOCKED` ile kilitleyerek alır |
| `Restaurant.Api/Infrastructure/Search/RestaurantSearchIndexer.cs` | Arka planda, sürekli | Döngü (backoff), tur (transaction, gruplama), tek restoranı versiyonla yazma |
| `.../Search/ElasticsearchIndexInitializer.cs` | Açılışta bir kez | Index hazır mı → değilse oluştur, doldur, alias'ı çevir |
| `.../Search/RestaurantSearchDocument.cs` | Yazmadan önce | Aggregate'i arama dokümanına çevirir |
| `.../Search/RestaurantSearchIndex.cs` | Index oluşturulurken | Adlar (alias, sürüm), Türkçe analyzer, mapping |
| `Restaurant.Api/Features/SearchRestaurants/*` | Arama isteğinde | Doğrulama, Elasticsearch sorgusu (filter + sabit puan + mesafe), 503/500 ayrımı |

## Kendin dene (Compose)

```bash
# Outbox'ta bekleyen ya da hatalı satırlar
docker compose -f deploy/docker-compose.yml exec postgres psql -U postgres -d restaurant \
  -c "select type, processed_at, attempt_count, error from outbox_messages order by occurred_at desc limit 5"

# Elasticsearch: alias hangi index'i gösteriyor, kaç doküman var
curl -s "localhost:9200/_cat/aliases?v"
curl -s "localhost:9200/_cat/indices/restaurants*?v"

# Elasticsearch kapalıyken değişiklik yap → outbox'ta bekleyen satırı gör → aç → işlendiğini izle
docker compose -f deploy/docker-compose.yml stop elasticsearch
docker compose -f deploy/docker-compose.yml start elasticsearch
```
