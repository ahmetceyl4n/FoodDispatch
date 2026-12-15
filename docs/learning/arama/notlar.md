# Restoran araması

Elasticsearch ile arama ve verinin Postgres'ten senkronu (ADR-0013). Adım adım akış: [nasil-calisir.md](nasil-calisir.md). Senkronun altyapısı outbox: [../outbox/notlar.md](../outbox/notlar.md).

## Arama senkronu: outbox + sadece id taşıyan event (adım 1, 2026-12-15)
- Ne: Restoran değişince aggregate bir domain event üretir (`RestaurantRenamed { RestaurantId }`). Event, kayıtla aynı transaction'da outbox tablosuna yazılır. Arka plandaki indexer outbox'ı okur, restoranı Postgres'ten **güncel hâliyle** yükler, `RestaurantSearchDocument`'a çevirir ve Elasticsearch'te eskisinin üstüne yazar. Event "ne değişti"yi değil, sadece "kim değişti"yi söyler.
- Neden kullandık: Elasticsearch'teki doküman bir kopya (read model), asıl kaynak Postgres. Event yeni adı taşısaydı, sıra karışınca ya da eski bir event tekrar denenince eski ad yeniyi ezerdi. Her seferinde güncel hâli okuyunca sıra ve tekrar önemsiz olur; aynı event iki kez işlense sonuç aynı (idempotent). Aynı restorana ait event'ler gruplanıp tek sorgu atılır (ADR-0013).
- Bedel: Her event için Postgres'e bir sorgu. Indexer aynı servisin içinde olduğu için ucuz. Başka servise giden integration event'lerde bu yapılamaz (o servis bizim veritabanımızı okuyamaz); orada event veriyi kendisi taşır (adım 2).
- Alternatifler: Veriyi event'te taşımak (sıra/versiyon kontrolü gerekir); dual write (handler hem Postgres'e hem Elasticsearch'e yazar: biri başarısız olursa tutarsızlık); CDC/Debezium (Kafka gelince, adım 3'te değerlendirilecek).

## Elasticsearch ile restoran araması (adım 1, 2026-12-15)
- Ne: Elasticsearch Postgres'ten ayrı bir arama sunucusu. İçindeki `restaurants` index'i Postgres'teki restoranların aramaya yetecek kadar kopyası (read model): ad, satıştaki ürün adları, açık/arşiv durumu, konum (`geo_point`) ve teslimat bölgesi (`geo_shape`). Asıl kaynak Postgres; index silinse bile baştan doldurulabilir.
- Neden kullandık: "kofte" yazana "Köfteci"yi ve menüsünde köfte olanı bulmak, yazım hatalarını tolere etmek ve sonuçları alaka/mesafeye göre sıralamak Postgres'in güçlü olduğu iş değil. Veri outbox + indexer ile kopyalanıyor (ADR-0013).
- Türkçe analyzer: Metin hem indexlenirken hem aranırken aynı adımlardan geçer: kelimelere böl → Türkçe küçük harf (`I` → `ı`, `İ` → `i`; standart lowercase `I` → `i` yapar) → `asciifolding` (ö → o, ı → i). "KÖFTE", "Köfte", "kofte" aynı terime düşer.
- Mapping: `text` analiz edilir, kelimelere bölünür, serbest arama için (ad, ürünler). `keyword` olduğu gibi saklanır, tam eşleşme/filtre için (id). `dynamic: strict`: tanımsız alan gelirse hata; Elasticsearch tipi kendi tahmin etmez. Mapping sonradan değiştirilemez; tip değişikliği yeni index + reindex ister.
- Dikkat: Client hata durumunda exception fırlatmaz, cevap döner; `IsValidResponse` kontrol edilmezse hata sessizce geçer. Client thread-safe ve bağlantı havuzu tutar, singleton. Timeout 5 sn (varsayılan 60). Client sürümü sunucudan yeni olmamalı, ana sürüm aynı olmalı (9.5.4 / 9.5.7). Lokalde güvenlik kapalı, bulutta açık olacak. Tek node'da durum en iyi "yellow" (replica'nın konacağı ikinci node yok).
- Ne zaman ne yazılır: Index bir kez oluşturulur (yoksa, açılışta). Normal akışta sadece değişen restoranın **dokümanının tamamı** Postgres'teki güncel hâliyle yeniden yazılır (event ne değiştiğini taşımadığı için tek alan güncellenmez); diğer dokümanlara dokunulmaz. Tüm dokümanları baştan yazmak (reindex) sadece mapping değişince ya da Elasticsearch'teki veri kaybolunca, elle yapılan bir bakım işi.
- Bağımlılık çökerse: Şu an index açılışta Program.cs'te oluşturuluyor; Elasticsearch kapalıysa exception yakalanmaz ve API hiç açılmaz. Adım 4'te indexer'a (BackgroundService, tekrar denemeli) taşınacak: API çalışmaya devam eder, outbox satırları birikir, Elasticsearch gelince işlenir.
- Alternatifler: Postgres full-text search (`tsvector`, `pg_trgm`): ek altyapı yok, ama Türkçe desteği ve alaka sıralaması zayıf; plan arama için Elasticsearch'ü seçmişti.

---

## Mülakat soruları

**Arama senkronu: outbox + sadece id taşıyan event**

- "Event'te sadece id varsa indexer neden doğru veriyi yazar, sıra karışırsa ne olur?" → Indexer event'teki veriye değil, Postgres'teki güncel hâle bakar. Hangi event önce işlenirse işlensin Postgres son adı verir; sonuç her zaman doğru, tekrar işlemek zararsız.

**Elasticsearch ile restoran araması**

- "Elasticsearch çökerse sistemin geri kalanı ne olur?" → Arama yan özellik; ana iş akışı ona bağımlı olmamalı. Değişiklikler outbox'ta bekler, kaybolmaz; Elasticsearch gelince indexer işler. Sadece arama sonuçları gecikir. Index bozulursa Postgres'ten reindex edilir.
- "`text` ve `keyword` farkı ne?" → `text` analiz edilip kelimelere bölünür, "köfte" araması "Beşiktaş Köftecisi"ni bulabilir. `keyword` tek parça saklanır, sadece tam değerle eşleşir; filtre, sıralama ve id için.
