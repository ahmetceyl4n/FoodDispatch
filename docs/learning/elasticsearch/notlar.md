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

## Index alias ve zero-downtime reindex (adım 1, 2026-12-16)
- Ne: Alias, gerçek bir index'i gösteren takma ad. `restaurants` (alias) → `restaurants_v1` (gerçek index). Arama her zaman `restaurants` adını sorar; Elasticsearch arkasındaki index'e gider. Indexer ise doğrudan gerçek index'e (`CurrentName`) yazar.
- Neden kullandık: Mapping değişince yeni index (v2) oluşturulup Postgres'ten doldurulur. Bu sırada alias hâlâ dolu v1'i gösterir; doldurma bitince tek bir `POST /_aliases` isteğiyle alias v2'ye çevrilir ve v1 silinir. Arama hiçbir an boş ya da yarım dönmez. Arama `restaurants_v1` yazsaydı v1 silinince çökerdi; `restaurants_v2` yazsaydı doldurma sırasında yarım sonuç görürdü.
- Dikkat: Alias ile gerçek index aynı adı taşıyamaz; bu yüzden eski düz `restaurants` index'i silindi. Kodda `RestaurantSearchIndex.Alias` sabiti `"restaurants"` ile aynı şey; sabit sadece adın tek yerde durması için.
- İki ayrı "versiyon": Doküman versiyonu (`restaurants.version`, Postgres) her değişiklikte otomatik artar, aynı index'teki dokümanı günceller. Index versiyonu (`RestaurantSearchIndex.Version`, `_v1`) kodda elle değiştirilen bir sabit; sadece mapping değişince artırılır ve reindex tetikler. Program index versiyonunu hiçbir zaman kendisi artırmaz.

## Arama sorgusu: filter, scoring, önek ve near real-time (adım 1, 2026-12-16)
- Ne: `GET /restaurants/search?q=&lat=&lng=` tek bir `bool` sorgusu atar. **filter** "listeye girer mi?" sorusunu evet/hayır cevaplar (açık mı, arşivsiz mi, teslimat bölgesi kullanıcının noktasını kapsıyor mu). **should** "ne kadar uyuyor?" puanını verir: adı uyarsa 3, menüsü uyarsa 1 (`constant_score`); `minimum_should_match: 1` ile hiçbiri uymayan elenir. Sıralama: önce puan, eşitse mesafe. `q` boşsa puanlama yok, sadece mesafe.
- Filter ile scoring farkı: Filter puan hesaplamaz, bu yüzden hızlıdır ve Elasticsearch sonucunu cache'leyebilir. Puanın anlamı olmayan koşullar (açık/kapalı, bölge) filter'a, "ne kadar iyi uyuyor" sorusu should/must'a yazılır.
- Kelimeler bütün saklanır: "Beşiktaş Köftecisi" index'e `besiktas`, `koftecisi` olarak girer. "kofte" araması `koftecisi` ile tam eşleşmez; fuzzy de yakalamaz (4 harf fark, AUTO en fazla 2'ye izin verir). Çözüm: sorguya önek araması (`match_bool_prefix`) eklemek. Alternatif: index'te edge n-gram analyzer (mapping değişikliği → index v2 + reindex; daha hızlı ama index büyür).
- BM25 tuzağı: Elasticsearch'ün varsayılan puanı (BM25) kelimenin bütün index'te ne kadar nadir olduğuna da bakar. Başka restoranlar eklenince puanlar kayar; testte "adı uyan önce" kuralı ara sıra bozuldu. Ad/menü katsayısı (`name^3`) bunu garanti etmez. Kural kesinse puanı `constant_score` ile sabitle: adı uyan 3, menüsü uyan 1, ikisi 4. Böylece "eşitse yakın" da gerçekten çalışır (BM25'in küsuratlı puanlarında eşitlik neredeyse hiç olmaz).
- Near real-time: Yazılan doküman `GET _doc/id` ile hemen okunur, ama aramada ancak bir sonraki refresh'ten sonra (varsayılan ~1 sn) görünür. Testler arama yapmadan önce `Indices.RefreshAsync` çağırır. Üretimde refresh'i her yazmadan sonra zorlamak pahalıdır; 1 sn gecikme kabul edilir.
- Hatalar: Client exception fırlatmaz, `IsValidResponse` kontrol edilir. Cevap yok / 429 / 5xx / 404 (index henüz yok, ilk açılışta dolduruluyor) → 503 (`ErrorType.Unavailable`). Diğer 4xx sorguyu bizim yanlış kurduğumuz anlamına gelir → 500 + error log. Postgres'e düşme (fallback) yok: arama yan özellik, ikinci arama yolu yazmaya değmez.
- Sayfalama: `from`/`size`; en fazla 50 sonuç/sayfa ve ilk 10.000 sonuç (Elasticsearch'ün `max_result_window` sınırı). Daha derin sayfalama gerekirse `search_after`.
- Konum zorunlu, kullanıcı kimliği gerekmez: sonuç sadece "ne arandı" ve "nerede arandı"ya bağlı. Konum GPS'ten, haritadan ya da kayıtlı adresten gelebilir; API için hepsi `lat`/`lng`.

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

**Index alias ve zero-downtime reindex**

- "Elasticsearch'te mapping'i kesintisiz nasıl değiştirirsin?" → Mapping yerinde değişmez. Yeni index (v2) oluşturulur, kaynaktan doldurulur; arama bu sırada alias üzerinden eski index'i okur. Doldurma bitince alias tek atomik `_aliases` isteğiyle yeni index'e çevrilir, eskisi silinir. Uygulama hep alias adını kullandığı için hiçbir şey fark etmez.

**Arama sorgusu: filter, scoring, önek ve near real-time**

- "Filter ile query (scoring) farkı ne?" → Filter evet/hayır der, puan hesaplamaz; hızlıdır ve cache'lenir. Query "ne kadar uyuyor"u puanlar. Açık/kapalı, bölge gibi koşullar filter'a; metin eşleşmesi puanlamaya yazılır.
- "Kullanıcı 'kofte' yazıyor, 'Köftecisi' bulunmuyor. Neden?" → Analyzer metni kelimelere böler ve kelimeler bütün saklanır; `kofte` ile `koftecisi` farklı terimlerdir. Önek araması (`match_bool_prefix`) ya da index'te edge n-gram gerekir.
- "Arama sonuçlarının sırası neden bazen değişiyor?" → BM25 puanı kelimenin index genelindeki sıklığına bağlıdır; veri değişince puanlar kayar. Sıralama kuralı kesinse `constant_score` gibi sabit puan ya da açık bir sort kullanılır.
- "Kaydettim ama aramada çıkmıyor, neden?" → Elasticsearch near real-time: doküman ancak refresh'ten sonra (~1 sn) aramada görünür. GET ile id'den okuma ise hemen görür.
