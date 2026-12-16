# Elasticsearch (restoran araması)

Elasticsearch ile arama ve verinin Postgres'ten senkronu (ADR-0013). Adım adım akış: [nasil-calisir.md](nasil-calisir.md). Senkronun altyapısı outbox: [../outbox/notlar.md](../outbox/notlar.md).

## Thin events ve read model senkronu (adım 1, 2026-12-15)
- Ne: Restoran değişince aggregate bir domain event üretir (`RestaurantRenamed { RestaurantId }`). Event, kayıtla aynı transaction'da outbox tablosuna yazılır. Arka plandaki indexer outbox'ı okur, restoranı Postgres'ten **güncel hâliyle** yükler, `RestaurantSearchDocument`'a çevirir ve Elasticsearch'te eskisinin üstüne yazar. Event "ne değişti"yi değil, sadece "kim değişti"yi söyler.
- Neden kullandık: Elasticsearch'teki doküman bir kopya (read model), asıl kaynak Postgres. Event yeni adı taşısaydı, sıra karışınca ya da eski bir event tekrar denenince eski ad yeniyi ezerdi. Her seferinde güncel hâli okuyunca sıra ve tekrar önemsiz olur; aynı event iki kez işlense sonuç aynı (idempotent). Aynı restorana ait event'ler gruplanıp tek sorgu atılır (ADR-0013).
- Bedel: Her event için Postgres'e bir sorgu. Indexer aynı servisin içinde olduğu için ucuz. Başka servise giden integration event'lerde bu yapılamaz (o servis bizim veritabanımızı okuyamaz); orada event veriyi kendisi taşır (adım 2).
- Alternatifler: Veriyi event'te taşımak (sıra/versiyon kontrolü gerekir); dual write (handler hem Postgres'e hem Elasticsearch'e yazar: biri başarısız olursa tutarsızlık); CDC/Debezium (Kafka gelince, adım 3'te değerlendirilecek).

## Elasticsearch: analyzer, mapping, read model (adım 1, 2026-12-15)
- Ne: Elasticsearch Postgres'ten ayrı bir arama sunucusu. İçindeki `restaurants` index'i Postgres'teki restoranların aramaya yetecek kadar kopyası (read model): ad, satıştaki ürün adları, açık/arşiv durumu, konum (`geo_point`) ve teslimat bölgesi (`geo_shape`). Asıl kaynak Postgres; index silinse bile baştan doldurulabilir.
- Neden kullandık: "kofte" yazana "Köfteci"yi ve menüsünde köfte olanı bulmak, yazım hatalarını tolere etmek ve sonuçları alaka/mesafeye göre sıralamak Postgres'in güçlü olduğu iş değil. Veri outbox + indexer ile kopyalanıyor (ADR-0013).
- Türkçe analyzer: Metin hem indexlenirken hem aranırken aynı adımlardan geçer: kelimelere böl → Türkçe küçük harf (`I` → `ı`, `İ` → `i`; standart lowercase `I` → `i` yapar) → `asciifolding` (ö → o, ı → i). "KÖFTE", "Köfte", "kofte" aynı terime düşer.
- Mapping: `text` analiz edilir, kelimelere bölünür, serbest arama için (ad, ürünler). `keyword` olduğu gibi saklanır, tam eşleşme/filtre için (id). `dynamic: strict`: tanımsız alan gelirse hata; Elasticsearch tipi kendi tahmin etmez. Mapping sonradan değiştirilemez; tip değişikliği yeni index + reindex ister.
- Dikkat: Client hata durumunda exception fırlatmaz, cevap döner; `IsValidResponse` kontrol edilmezse hata sessizce geçer. Client thread-safe ve bağlantı havuzu tutar, singleton. Timeout 5 sn (varsayılan 60). Client sürümü sunucudan yeni olmamalı, ana sürüm aynı olmalı (9.5.4 / 9.5.7). Lokalde güvenlik kapalı, bulutta açık olacak. Tek node'da durum en iyi "yellow" (replica'nın konacağı ikinci node yok).
- Ne zaman ne yazılır: Index bir kez oluşturulur (yoksa, açılışta). Normal akışta sadece değişen restoranın **dokümanının tamamı** Postgres'teki güncel hâliyle yeniden yazılır (event ne değiştiğini taşımadığı için tek alan güncellenmez); diğer dokümanlara dokunulmaz. Tüm dokümanları baştan yazmak (reindex) sadece mapping değişince (geliştirici `RestaurantSearchIndex.Version`'ı artırır) ya da index kaybolunca olur; indexer açılışta bunu kendisi algılayıp yapar (ADR-0013, akış: [nasil-calisir.md](nasil-calisir.md)).
- Bağımlılık çökerse: Index'i hazırlama işi Program.cs'ten indexer'a (BackgroundService) taşındı. Elasticsearch kapalıysa API çalışmaya devam eder, outbox satırları birikir; indexer artan aralıklarla (10 → 20 → 40 → 60 sn) tekrar dener, Elasticsearch gelince işler. (İlk hâlinde index Program.cs'te açılışta oluşturuluyordu; Elasticsearch kapalıysa API hiç açılmıyordu.)
- Alternatifler: Postgres full-text search (`tsvector`, `pg_trgm`): ek altyapı yok, ama Türkçe desteği ve alaka sıralaması zayıf; plan arama için Elasticsearch'ü seçmişti.

## Out-of-order writes: SKIP LOCKED ve external versioning (adım 1, 2026-12-16)
- Kısaca:
  - **Kilit (outbox'ta):** Birden fazla indexer aynı anda çalışabilsin ve işi bölüşsün diye var. Her outbox satırını tek bir indexer alır; aynı satır iki kez işlenmez.
  - **Versiyon (Elasticsearch'te):** Elasticsearch gelen dokümanın versiyonunu elindekiyle karşılaştırır. Gelen daha büyükse yazar, değilse 409 ile reddeder. Hangi indexer önce ya da sonra gelirse gelsin, en yeni veri kalır.
  - İkisi farklı sorunları çözer, biri diğerinin yerine geçmez.
- Neden kilit yetmez: Kilit **satıra** konur, **restorana** değil. Restorandaki her değişiklik ayrı bir outbox satırı üretir. 101'i kilitlemek, `restaurants` tablosundaki restoran 5'i kilitlemez; restoran değişmeye devam eder ve pod'lar onu farklı anlarda okuyup farklı versiyonlar görebilir.
- Örnek (2 pod, restoran 5 "Köfteci", v7):
  1. Ali adı "Köfteci Ali" yapar → `restaurants`: v8, outbox: satır 101 (restaurant_id=5).
  2. Ayşe menüye "Ayran" ekler → `restaurants`: v9, outbox: satır 102 (restaurant_id=5).
  3. Pod A 101'i kilitler; Pod B 101'i atlar, 102'yi kilitler. Satırlar farklı, kilitler birbirine engel değil.
  4. Pod A restoranı 2. adımdan önce okumuştu (v8, Ayran yok). Pod B sonra okudu (v9, Ayran var).
  5. Pod B Elasticsearch'e v9'u yazar. Pod A yavaş kalmıştı, **sonra** v8'i yazar.
  - Versiyonsuz: Ayran Elasticsearch'te kaybolur; Postgres'te var, aramada yok. Hata da vermez; başka değişiklik gelene kadar öyle kalır.
  - Versiyonlu: Elasticsearch "elimde 9 var, 8 eski" der, 409 döner. Biz 409'u başarı sayarız (elde zaten daha yeni veri var).
- Tek pod'da neden pek olmaz: Indexer aynı batch'e düşen aynı restoranın satırlarını `GroupBy` ile tek işleme indirir. Bu sadece bir pod'un kendi batch'i için geçerli; pod'lar arasında koruma versiyondur. Aynı yarış reindex'te de olur: yeni pod `Fill`'de v8'i okurken eski pod'un indexer'ı v9'u yazmış olabilir.
- Alternatif: Kilidi restoran bazında almak (`pg_advisory_xact_lock(restaurant_id)`). Çalışır ama ekstra kilit, bekleme ve karmaşıklık. Versiyon zaten elimizde (ADR-0014) ve karşılaştırmayı Elasticsearch kendisi yapıyor (`version_type=external`).
- Test: `RestaurantSearchIndexingTests`: Elasticsearch'e doğrudan versiyon 100 yazılır, sonra v1'lik outbox satırı işlenir; doküman ezilmez, satır başarılı sayılır.

---

## Mülakat soruları

**Thin events ve read model senkronu**

- "Event'te sadece id varsa indexer neden doğru veriyi yazar, sıra karışırsa ne olur?" → Indexer event'teki veriye değil, Postgres'teki güncel hâle bakar. Hangi event önce işlenirse işlensin Postgres son adı verir; sonuç her zaman doğru, tekrar işlemek zararsız.

**Elasticsearch: analyzer, mapping, read model**

- "Elasticsearch çökerse sistemin geri kalanı ne olur?" → Arama yan özellik; ana iş akışı ona bağımlı olmamalı. Değişiklikler outbox'ta bekler, kaybolmaz; Elasticsearch gelince indexer işler. Sadece arama sonuçları gecikir. Index bozulursa Postgres'ten reindex edilir.
- "`text` ve `keyword` farkı ne?" → `text` analiz edilip kelimelere bölünür, "köfte" araması "Beşiktaş Köftecisi"ni bulabilir. `keyword` tek parça saklanır, sadece tam değerle eşleşir; filtre, sıralama ve id için.

**Out-of-order writes: SKIP LOCKED ve external versioning**

- "Outbox'ı SKIP LOCKED ile okuyorsun, aynı satır iki kez işlenmiyor. Elasticsearch'e neden ayrıca versiyon gönderiyorsun?" → Kilit satırı korur, dokümanı değil. Aynı restoranın iki değişikliği iki ayrı satırdır; iki pod bunları aynı anda alıp aynı dokümana yazabilir. Restoranı farklı anlarda okudukları için yavaş kalan eski veriyi sonra yazabilir. Versiyonla Elasticsearch eskiyi 409 ile reddeder, en yeni kalır.
- "Event'te sadece id var, indexer güncel hâli okuyor, yani idempotent. Bu yetmez mi?" → Okuma ile yazma arasında boşluk var. Güncel hâli okumak "okuduğum an" için doğru; yazma Elasticsearch'e vardığında daha yeni bir yazma çoktan gelmiş olabilir. Idempotentlik tekrarı çözer, sıralamayı versiyon çözer.
