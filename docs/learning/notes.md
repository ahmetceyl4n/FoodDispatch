# Öğrenme notları

Projede öğrendiğim kavramlar, neden kullandığımız ve alternatifleri. Claude Code yeni bir kavram çıktığında buraya not ekler (`CLAUDE.md`, madde 4). Aynı kavram tekrar çıkarsa mevcut not güncellenir.

Şablon:

```markdown
## Kavram adı (adım X, tarih)
- Ne: 1-2 cümlelik sade açıklama
- Neden kullandık: bu projedeki somut gerekçe
- Alternatifler: ve neden seçilmedikleri
- Mülakat sorusu: bu konuda sorulabilecek bir soru ve kısa cevabı
```

---

## Monorepo ve mikroservis bağımsızlığı (adım 0, 2026-12-05)
- Ne: Kod organizasyonu (tek repo, tek solution) ile çalışma zamanı organizasyonu (ayrı process, image, veritabanı) birbirinden bağımsız kararlardır.
- Neden kullandık: Tek kişilik projede tek solution en az yükü getiriyor; servis sınırını solution değil, mimari testler (NetArchTest) ve servis başına CI path filtreleri koruyor.
- Alternatifler: Servis başına solution (senkron tutma yükü), BuildingBlocks'u NuGet paketi yapmak (sürümleme yükü), polyrepo (tek kişi için gereksiz).
- Mülakat sorusu: "Tek solution'daki servisler gerçekten mikroservis mi?" Evet. Mikroservisi ayrı deploy, ayrı veri ve ağ üzerinden iletişim tanımlar; solution sadece IDE ve build için bir proje listesi. Google'ın monorepo'su da binlerce bağımsız servisi barındırıyor.

## Path filtreli CI ve zorunlu kontroller (adım 0, 2026-12-05)
- Ne: Monorepo'da sadece değişen servisi build etmek için path filtresi kullanılır. Branch protection'da zorunlu olan kontrol hiç çalışmazsa PR "bekliyor" durumunda takılı kalır.
- Neden kullandık: Workflow her zaman çalışıyor; `dorny/paths-filter` ile servis job'ları gerektiğinde atlanıyor. Zorunlu kontrol tek bir `ci-passed` job'ı; atlanan job'ları başarı, başarısız olanları hata sayıyor.
- Alternatifler: GitHub'ın `on.pull_request.paths` filtresi (workflow hiç tetiklenmeyince zorunlu kontrol takılıyor), her şeyi her PR'da build etmek (servis sayısı arttıkça yavaşlar).
- Mülakat sorusu: "BuildingBlocks değişince ne olur?" Ortak klasörler her servisin filtresinde var, bu yüzden tüm servisler build ve test edilir. Ortak kod servisleri birbirine bağlar; BuildingBlocks'un küçük tutulmasının bir nedeni de bu.

## Static factory method + private constructor (adım 1, 2026-12-10)
- Ne: Nesne `new` ile değil, sınıf üzerinden çağrılan statik bir metotla (`Restaurant.Create(...)`) oluşturulur. Constructor private'tır, sadece alanları doldurur; kural kontrolünü `Create` yapar ve `Result<T>` döner.
- Neden kullandık: Constructor `Result` döndüremez, hata için tek yolu exception fırlatmaktır. Bizim kuralımız "beklenen iş hataları `Result` ile döner". Private constructor sayesinde geçersiz nesne hiç oluşamaz. `Money`, `GeoLocation` ve `Restaurant` bu deseni kullanıyor.
- Alternatifler: Public constructor + exception (beklenen hata için exception, kuralımıza aykırı ve pahalı); public constructor + ayrı `IsValid()` (kontrolü çağırmayı unutan geçersiz nesne üretir).
- Mülakat sorusu: "Neden constructor yerine `Create` metodu?" Constructor ya nesne döner ya exception fırlatır; "başarısız oldu, sebebi şu" diyemez. Factory metot doğrulayıp `Result` döner ve metoda bir isim verir (`Create`, ileride `Reopen` gibi). Private constructor ise kuralları atlayarak nesne oluşturmayı engeller.

## Girdi doğrulaması ve domain invariant'ı (adım 1, 2026-12-10)
- Ne: Girdi doğrulaması "istek düzgün mü?" diye sorar (boş isim, uzunluk, format); sadece isteğe bakar ve API katmanındaki validator'da durur. Domain invariant'ı "bu işlem mevcut duruma göre yapılabilir mi?" diye sorar (menüde aynı isimde ürün var mı, son satılabilir ürün mü); aggregate'in durumunu bilmeyi gerektirir ve aggregate'te durur.
- Neden kullandık: Boş isim gibi basit kontroller iki yerde de var; bu tekrar değil, çift koruma. Domain kontrolü zorunlu, çünkü aggregate'i endpoint dışında seed verisi, consumer'lar ve testler de çağırıyor. Validator ise kullanıcı için: aggregate'i DB'den yüklemeden erken reddeder, tüm hataları birden ve alan bazında döner.
- Alternatifler: Sadece validator (validator'ı atlayan her yoldan geçersiz veri girer); sadece domain (çalışır ama hatalar tek tek ve geç döner); durum gerektiren kuralları validator'a koymak (validator DB'ye sorgu atar, kural iki yere dağılır).
- Mülakat sorusu: "Validator varken domain'de neden tekrar kontrol ediyorsun?" Domain son savunma hattıdır ve kim çağırırsa çağırsın kendi kuralını korur; validator ise kullanıcı deneyimi içindir. Validator silinse sistem doğru kalır, domain kontrolü silinse bozulur.

## EF Core için private parametresiz constructor (adım 1, 2026-12-11)
- Ne: EF Core veritabanından okuduğu satırdan nesne kurarken ya constructor'ı kolon değerleriyle çağırır ya da boş nesne kurup alanları tek tek doldurur. Constructor bir value object parametresi alıyorsa (`MenuItem(Guid id, string name, Money price)`) EF birinci yolu kullanamaz; iki kolonu (`price_amount`, `price_currency`) birleştirip `Money` olarak geçiremez. Bu durumda parametresiz bir constructor gerekir.
- Neden kullandık: `Restaurant` (`GeoLocation` alıyor) ve `MenuItem` (`Money` alıyor) için `private` parametresiz constructor ekledik. EF private constructor'ı reflection ile çağırabiliyor, bizim kodumuz çağıramıyor. Böylece geçersiz boş nesne kurma kapısı sadece EF'e açık. Domain yine EF'e referans vermiyor.
- Alternatifler: `public` parametresiz constructor (herkes geçersiz nesne kurabilir); constructor'ı ilkel tiplerle yazmak (`decimal amount, string currency`) (EF için domain tasarımı bozulur); ayrı persistence modeli ve mapping (her aggregate için ikinci bir sınıf, bu proje için fazla yük).
- Mülakat sorusu: "Aggregate'inde neden private boş constructor var?" EF Core value object parametrelerini constructor'a bağlayamıyor; nesneyi boş kurup alanları doldurması gerekiyor. Private olduğu için kendi kodumuz kuralları atlayıp geçersiz nesne kuramıyor. Bu, domain'in EF'e verdiği tek ödün.

## Cache tutarlılığı: değişince silme + yedek süre (adım 1, 2026-12-11)
- Ne: Postgres ve Redis ayrı sistemler; ikisi tek transaction'da güncellenemez. Veri değişince cache'teki kopya silinir (asıl yöntem). Ayrıca her kopyaya Redis'e yazılırken bir ömür (TTL) verilir; silme kaçarsa (silme hata verdi, uygulama tam o anda öldü, ya da eski veriyi okuyan bir istek silmeden sonra geri yazdı) yanlış veri en fazla bu süre kadar kalır.
- Neden kullandık: Kapanmış bir restoranın açık görünmesi kabul edilemez, bu yüzden sadece süreye güvenmedik. Silme tek bir MediatR behavior'ında (`CacheInvalidationBehavior`), sadece sonuç başarılıysa çalışıyor. Redis ölürse okuma Postgres'e düşüyor, yazma başarılı dönüyor; timeout'lar 1 sn ve `FailFast` ile istekler beklemiyor (ADR-0010).
- Kim ne yapıyor:
  - Query cache'i doldurur. `GetRestaurantHandler`, `GetOrCreateAsync`'e üç şey verir: anahtar, "Redis'te yoksa böyle oku" fonksiyonu (`LoadFromDatabaseAsync`) ve süre. `GetOrCreateAsync` (BuildingBlocks) önce Redis'e bakar. Varsa döner; yoksa verilen fonksiyonla Postgres'ten okur, Redis'e yazar ve döner. Yardımcı restoranı tanımaz; neyi nasıl okuyacağını handler söyler.
  - Command cache'i boşaltır. Restoranı değiştiren 6 command `IInvalidatesCache` etiketini taşır. Etiket, command'ı `CacheKeys` property'sini yazmaya zorlar: "ben başarılı olursam şu anahtar silinsin." Silme kodu handler'larda yoktur.
  - Silmeyi behavior yapar. `CacheInvalidationBehavior` Program.cs'te MediatR'a kaydedilir. Tanımındaki `where TRequest : IInvalidatesCache` yüzünden DI onu sadece etiketli command'ların etrafına sarar; etiketsizlerde (query'ler, `CreateRestaurant`) hiç oluşturulmaz. Behavior önce `next()` ile handler'ı çalıştırır (yükle, değiştir, kaydet). Sonuç başarılıysa `CacheKeys`'i okur ve Redis'ten siler; başarısızsa veri değişmemiştir, silmez.
  - Anahtar tek yerden üretilir. Okuyan (handler) ve silen (command'ın `CacheKeys`'i) taraf anahtarı aynı `RestaurantCache.ById(id)` ile üretir. Elle yazılsaydı biri `restaurant:v1:42`, diğeri `restaurant:42` diyebilirdi; silme hiçbir şeyi silmez, hata da vermezdi.
- Neden query'de etiket yok: Query veriyi değiştirmez. Etiket olsaydı her okumadan sonra cache silinir ve cache hiçbir işe yaramazdı. Okuma yolu cache'i kullanır, yazma yolu "değişti" diye haber verir.
- Alternatifler: Sadece TTL (kod basit ama süre boyunca yanlış veri); her handler'da elle silme (unutulur); outbox ile silme (1. ve 2. durumu kapatır, outbox gelince taşınabilir); Redis'e versiyonla yazma (yarış durumunu da kapatır, şimdilik fazla).
- Mülakat sorusu: "Değişince siliyorsan TTL'e neden ihtiyaç var?" Silme kayıttan sonra ayrı bir çağrı; arada hata, çökme ya da yarış olursa kopya hiç silinmez. TTL, kopya Redis'e yazılırken verildiği için uygulama ölü olsa bile Redis onu kendisi siler; yanlış veri sonsuza kadar değil, en fazla TTL kadar yaşar.

## PostGIS ile teslimat bölgesi (adım 1, 2026-12-12)
- Ne: Restoranın konumu `Point`, teslimat bölgesi `Polygon` olarak PostGIS `geometry(…, 4326)` kolonlarında. "Bu adrese kim teslimat yapar?" = `ST_Contains(delivery_zone, kullanıcının noktası)`; bölge kolonunda GiST index var.
- Neden kullandık: Gerçek bölgeler daire değil (nehir, köprü, otoyol); bölgeler seed ile, ileride bir arayüzden çizilerek gelecek (ADR-0011). C#'ta NetTopologySuite: EF'in PostGIS desteği sadece onun üzerinden; saf geometri kütüphanesi olduğu için Domain'de serbest.
- Dikkat: NTS'de X = boylam, Y = enlem (GeoJSON da `[boylam, enlem]`). NTS şekilleri değiştirilebilir; aggregate dışarıdan gelen şeklin kopyasını saklar. `geometry` seçildi: `ST_Contains` ve GiST doğrudan çalışır; metre cinsinden mesafe gerekirse `::geography`'ye çevrilir.
- Alternatifler: Yarıçap (`ST_DWithin`): basit ama gerçekçi değil. Domain'de kendi `GeoPoint` tiplerimiz: kural daha katı, ama çeviri kodu bir şey kazandırmıyor.
- Mülakat sorusu: "GiST index poligon sorgusunu nasıl hızlandırır?" → Her şeklin çevreleyen dikdörtgenini ağaçta tutar; önce noktayı içeren dikdörtgenler bulunur (ucuz), sadece bu adaylar gerçek şekille karşılaştırılır (pahalı).
- Mülakat sorusu: "Aggregate'te kendi value object'in yerine kütüphane tipi (NTS `Point`) kullanmanın bedeli ne?" → NTS tipleri mutable. Girişte `.Copy()` alıyorum, böylece dışarıdan verilen şekil sonradan değişse aggregate etkilenmez. Getter ise içerideki nesneyi veriyor, yani `restaurant.Location.X = 99` yazılırsa kural kontrolü atlanır ve EF bunu kaydeder. Bunu bilerek açık bıraktım: aggregate'e sadece servisin kendi handler'ları dokunuyor ve hepsi sadece okuyor. Gerekirse getter `_location.Copy()` döndürür, EF de alanı doğrudan okur.

## Arama senkronu: outbox + sadece id taşıyan event (adım 1, 2026-12-15)
- Ne: Restoran değişince aggregate bir domain event üretir (`RestaurantRenamed { RestaurantId }`). Event, kayıtla aynı transaction'da outbox tablosuna yazılır. Arka plandaki indexer outbox'ı okur, restoranı Postgres'ten **güncel hâliyle** yükler, `RestaurantSearchDocument`'a çevirir ve Elasticsearch'te eskisinin üstüne yazar. Event "ne değişti"yi değil, sadece "kim değişti"yi söyler.
- Neden kullandık: Elasticsearch'teki doküman bir kopya (read model), asıl kaynak Postgres. Event yeni adı taşısaydı, sıra karışınca ya da eski bir event tekrar denenince eski ad yeniyi ezerdi. Her seferinde güncel hâli okuyunca sıra ve tekrar önemsiz olur; aynı event iki kez işlense sonuç aynı (idempotent). Aynı restorana ait event'ler gruplanıp tek sorgu atılır (ADR-0013).
- Bedel: Her event için Postgres'e bir sorgu. Indexer aynı servisin içinde olduğu için ucuz. Başka servise giden integration event'lerde bu yapılamaz (o servis bizim veritabanımızı okuyamaz); orada event veriyi kendisi taşır (adım 2).
- Alternatifler: Veriyi event'te taşımak (sıra/versiyon kontrolü gerekir); dual write (handler hem Postgres'e hem Elasticsearch'e yazar: biri başarısız olursa tutarsızlık); CDC/Debezium (Kafka gelince, adım 3'te değerlendirilecek).
- Mülakat sorusu: "Event'te sadece id varsa indexer neden doğru veriyi yazar, sıra karışırsa ne olur?" → Indexer event'teki veriye değil, Postgres'teki güncel hâle bakar. Hangi event önce işlenirse işlensin Postgres son adı verir; sonuç her zaman doğru, tekrar işlemek zararsız.

## Outbox: kayıt ve event aynı transaction'da (adım 1, 2026-12-15)
- Ne: Aggregate değişince event'i bir listeye ekler (`Raise`). `SaveChanges` sırasında `OutboxInterceptor` (BuildingBlocks) değişen aggregate'lerin event'lerini `outbox_messages` tablosuna satır olarak ekler ve listeyi temizler. Restoran satırı ile outbox satırı aynı `SaveChanges`'te, yani aynı transaction'da yazılır: ya ikisi birden kaydedilir ya hiçbiri. Event'i tablodan okuyup işleyen ayrı bir arka plan işçisi (polling, ~1 sn'de bir `WHERE processed_at IS NULL`); işlediğini `processed_at` ile işaretler.
- Neden kullandık: Postgres'e yazıp sonra Elasticsearch'e/Kafka'ya ayrıca göndermek (dual write) arada çökme olursa event'i kaybettirir. Outbox'ta event önce kendi veritabanımıza yazılır; işçi çökse bile satır orada durur, açılınca kaldığı yerden devam eder. Tablo dayanıklı bir kuyruk görevi görür. Handler'lar outbox'tan habersiz; interceptor her `SaveChanges`'te otomatik çalışır (ADR-0013).
- Dikkat: Garanti "en az bir kez": işçi Elasticsearch'e yazıp `processed_at`'i işaretleyemeden çökerse event tekrar işlenir. Bu yüzden tüketici idempotent olmalı. `occurred_at` üzerinde `processed_at IS NULL` filtreli (partial) index var; sorgu sadece işlenmemiş satırlara bakar. İleride ikinci bir okuyucu (Kafka'ya yayınlayan işçi) gelirse tek `processed_at` kolonu yetmez (adım 2 kararı).
- Alternatifler: Dual write (basit ama tutarsızlık); CDC/Debezium (veritabanı log'unu okur, polling gecikmesi yok ama Kafka Connect altyapısı ister; Kafka gelince değerlendirilecek).
- Mülakat sorusu: "Restoranı kaydettin, event'i göndermeden uygulama çöktü. Ne olur?" → Event zaten restoranla aynı transaction'da outbox tablosuna yazıldı. Uygulama açılınca işçi işlenmemiş satırı bulur ve gönderir. Kayıt var ama event yok durumu oluşamaz; olabilecek tek şey event'in iki kez işlenmesi, o yüzden tüketici idempotent.

## Domain event ve integration event (adım 1, 2026-12-15)
- Ne: Domain event servisin içinde kalır; aggregate üretir, `*.Domain`'de durur, domain tipleri taşıyabilir ve serbestçe değişebilir (`RestaurantRenamed`). Integration event servisler arasında gider; `*.Contracts`'ta durur, sadece primitif tipler taşır ve versiyonlanır, çünkü başka bir servis ona bağımlıdır.
- Neden kullandık: Domain event'i doğrudan dışarı açarsak iç modeldeki her değişiklik diğer servisleri kırar. Şu an sadece domain event var (indexer servis içinde); integration event'ler adım 2'de, domain event'ten çevrilerek gelecek.
- Fark: Domain event sadece id taşıyabilir, çünkü servis içindeki tüketici güncel veriyi kendi veritabanından okuyabilir. Integration event'i tüketen servis bizim veritabanımıza erişemez (mimari kural), bu yüzden ihtiyaç duyduğu veriyi event'in kendisi taşır.
- Alternatifler: Tek tip event (iç ve dış aynı): basit ama iç model değişikliği dışarıya sızar, servisler birbirine kilitlenir.
- Mülakat sorusu: "Domain event'i neden doğrudan Kafka'ya göndermiyorsun?" → Domain event iç modelin parçası, her refactor'da değişebilir. Dışarıya kararlı ve versiyonlanmış bir sözleşme (Contracts) açıyorum; iç değişiklik başka servisleri kırmıyor.

## Elasticsearch ile restoran araması (adım 1, 2026-12-15)
- Ne: Elasticsearch Postgres'ten ayrı bir arama sunucusu. İçindeki `restaurants` index'i Postgres'teki restoranların aramaya yetecek kadar kopyası (read model): ad, satıştaki ürün adları, açık/arşiv durumu, konum (`geo_point`) ve teslimat bölgesi (`geo_shape`). Asıl kaynak Postgres; index silinse bile baştan doldurulabilir.
- Neden kullandık: "kofte" yazana "Köfteci"yi ve menüsünde köfte olanı bulmak, yazım hatalarını tolere etmek ve sonuçları alaka/mesafeye göre sıralamak Postgres'in güçlü olduğu iş değil. Veri outbox + indexer ile kopyalanıyor (ADR-0013).
- Türkçe analyzer: Metin hem indexlenirken hem aranırken aynı adımlardan geçer: kelimelere böl → Türkçe küçük harf (`I` → `ı`, `İ` → `i`; standart lowercase `I` → `i` yapar) → `asciifolding` (ö → o, ı → i). "KÖFTE", "Köfte", "kofte" aynı terime düşer.
- Mapping: `text` analiz edilir, kelimelere bölünür, serbest arama için (ad, ürünler). `keyword` olduğu gibi saklanır, tam eşleşme/filtre için (id). `dynamic: strict`: tanımsız alan gelirse hata; Elasticsearch tipi kendi tahmin etmez. Mapping sonradan değiştirilemez; tip değişikliği yeni index + reindex ister.
- Dikkat: Client hata durumunda exception fırlatmaz, cevap döner; `IsValidResponse` kontrol edilmezse hata sessizce geçer. Client thread-safe ve bağlantı havuzu tutar, singleton. Timeout 5 sn (varsayılan 60). Client sürümü sunucudan yeni olmamalı, ana sürüm aynı olmalı (9.5.4 / 9.5.7). Lokalde güvenlik kapalı, bulutta açık olacak. Tek node'da durum en iyi "yellow" (replica'nın konacağı ikinci node yok).
- Bağımlılık çökerse: Şu an index açılışta Program.cs'te oluşturuluyor; Elasticsearch kapalıysa exception yakalanmaz ve API hiç açılmaz. Adım 4'te indexer'a (BackgroundService, tekrar denemeli) taşınacak: API çalışmaya devam eder, outbox satırları birikir, Elasticsearch gelince işlenir.
- Alternatifler: Postgres full-text search (`tsvector`, `pg_trgm`): ek altyapı yok, ama Türkçe desteği ve alaka sıralaması zayıf; plan arama için Elasticsearch'ü seçmişti.
- Mülakat sorusu: "Elasticsearch çökerse sistemin geri kalanı ne olur?" → Arama yan özellik; ana iş akışı ona bağımlı olmamalı. Değişiklikler outbox'ta bekler, kaybolmaz; Elasticsearch gelince indexer işler. Sadece arama sonuçları gecikir. Index bozulursa Postgres'ten reindex edilir.
- Mülakat sorusu: "`text` ve `keyword` farkı ne?" → `text` analiz edilip kelimelere bölünür, "köfte" araması "Beşiktaş Köftecisi"ni bulabilir. `keyword` tek parça saklanır, sadece tam değerle eşleşir; filtre, sıralama ve id için.
