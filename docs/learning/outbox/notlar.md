# Outbox ve event'ler

Veritabanı değişikliği ile event'in aynı transaction'da yazılması, outbox'ı okuyan işçiler ve event türleri (ADR-0013, ADR-0014). Arama senkronu bunun ilk kullanıcısı; uçtan uca akış için [../arama/nasil-calisir.md](../arama/nasil-calisir.md) (Senaryo 2–4). Adım 2'de sipariş event'leri de aynı mekanizmayla Kafka'ya gidecek.

## Outbox: kayıt ve event aynı transaction'da (adım 1, 2026-12-15)
- Ne: Aggregate değişince event'i bir listeye ekler (`Raise`). `SaveChanges` sırasında `OutboxInterceptor` (BuildingBlocks) değişen aggregate'lerin event'lerini `outbox_messages` tablosuna satır olarak ekler ve listeyi temizler. Restoran satırı ile outbox satırı aynı `SaveChanges`'te, yani aynı transaction'da yazılır: ya ikisi birden kaydedilir ya hiçbiri. Event'i tablodan okuyup işleyen ayrı bir arka plan işçisi (polling, ~1 sn'de bir `WHERE processed_at IS NULL`); işlediğini `processed_at` ile işaretler.
- Neden kullandık: Postgres'e yazıp sonra Elasticsearch'e/Kafka'ya ayrıca göndermek (dual write) arada çökme olursa event'i kaybettirir. Outbox'ta event önce kendi veritabanımıza yazılır; işçi çökse bile satır orada durur, açılınca kaldığı yerden devam eder. Tablo dayanıklı bir kuyruk görevi görür. Handler'lar outbox'tan habersiz; interceptor her `SaveChanges`'te otomatik çalışır (ADR-0013).
- Dikkat: Garanti "en az bir kez": işçi Elasticsearch'e yazıp `processed_at`'i işaretleyemeden çökerse event tekrar işlenir. Bu yüzden tüketici idempotent olmalı. `occurred_at` üzerinde `processed_at IS NULL` filtreli (partial) index var; sorgu sadece işlenmemiş satırlara bakar. İleride ikinci bir okuyucu (Kafka'ya yayınlayan işçi) gelirse tek `processed_at` kolonu yetmez (adım 2 kararı).
- Okuma: `LockNextBatchAsync` (BuildingBlocks, her okuyucu için aynı) `FOR UPDATE SKIP LOCKED` ile 50 satır alır. Akış: transaction aç → satırları kilitle → işle → `MarkProcessed`/`MarkFailed` → `SaveChanges` → commit (kilit bırakılır). Transaction dışında çağrılırsa kilit sorgu bitince biter ve `SKIP LOCKED` işe yaramaz. İşçi ortada çökerse Postgres transaction'ı geri alır, kilitler bırakılır, satırlar `processed_at IS NULL` kaldığı için sonraki turda tekrar alınır. Sorgu ham SQL (LINQ karşılığı yok); `FromSql($"...{x}")` süslü parantezleri SQL parametresine çevirir. `FromSqlRaw` ile aynı interpolasyon string birleştirme olur ve SQL injection açar. İşçi ölmez de takılırsa bağlantı kopmaz, kilitler bırakılmaz; bu yüzden Elasticsearch isteklerinde timeout ve her turda süre sınırı var.
- Hata türleri (retry edilebilir / edilemez): Hedefin HTTP cevabına göre ayrılır. Cevap yok, 429, 5xx → sistem sorunu: tur iptal, transaction geri alınır, `attempt_count` artmaz, backoff ile beklenir. 400 gibi diğer 4xx → bu satırın verisi sorunlu: `MarkFailed`, 5 denemeden sonra bırakılır (zehirli mesaj). 409 (Elasticsearch'te aynı ya da daha yeni versiyon var) → hata değil başarı: tekrar işlenen event ya da başka işçi daha yenisini yazmış. Ayrılmasaydı Elasticsearch kısa süre kapalı kalınca bütün satırlar zehirli sayılır, ya da her tekrar işlenen event 409 yüzünden zehirli olurdu.
- Polling maliyeti: Saniyede bir sorgu, partial index sadece işlenmemiş satırları tuttuğu ve çoğu zaman boş olduğu için 1 ms altında biter; tablo büyüse de değişmez. Tur tam dolu (50) gelirse beklemeden yeni tura geçilir, birikmiş satırlar hızlı erir. Hedef (Elasticsearch) kapalıyken **exponential backoff**: her başarısız denemede bekleme ikiye katlanır (10 → 20 → 40 → 60 sn, 60'ta sabit), başarı gelince 10 sn'ye döner; amaç yükten çok log kirliliğini ve boşuna denemeyi azaltmak. Çok sayıda servis/kopya poll ederse alternatif Postgres `LISTEN/NOTIFY` (yeni satır gelince haber verir) ya da Debezium.
- Alternatifler: Dual write (basit ama tutarsızlık); CDC/Debezium (veritabanı log'unu okur, polling gecikmesi yok ama Kafka Connect altyapısı ister; Kafka gelince değerlendirilecek).

## Domain event ve integration event (adım 1, 2026-12-15)
- Ne: Domain event servisin içinde kalır; aggregate üretir, `*.Domain`'de durur, domain tipleri taşıyabilir ve serbestçe değişebilir (`RestaurantRenamed`). Integration event servisler arasında gider; `*.Contracts`'ta durur, sadece primitif tipler taşır ve versiyonlanır, çünkü başka bir servis ona bağımlıdır.
- Neden kullandık: Domain event'i doğrudan dışarı açarsak iç modeldeki her değişiklik diğer servisleri kırar. Şu an sadece domain event var (indexer servis içinde); integration event'ler adım 2'de, domain event'ten çevrilerek gelecek.
- Fark: Domain event sadece id taşıyabilir, çünkü servis içindeki tüketici güncel veriyi kendi veritabanından okuyabilir. Integration event'i tüketen servis bizim veritabanımıza erişemez (mimari kural), bu yüzden ihtiyaç duyduğu veriyi event'in kendisi taşır.
- Alternatifler: Tek tip event (iç ve dış aynı): basit ama iç model değişikliği dışarıya sızar, servisler birbirine kilitlenir.

## Birden fazla outbox okuyucusu: SKIP LOCKED ve versiyonla yazma (adım 1, 2026-12-15)
- Ne: İki ayrı sorun, iki ayrı araç. `FOR UPDATE SKIP LOCKED` iş bölüşümünü çözer: okuyucu aldığı satırları kilitler, diğeri kilitli satırları atlayıp sıradakileri alır; aynı outbox **satırı** iki kez işlenmez. Versiyonla yazma yazma sırasını çözer: doküman aggregate versiyonuyla gönderilir (Elasticsearch `version_type=external`), Elasticsearch elindekinden eski ya da aynı versiyonu reddeder; eski veri yeniyi ezemez.
- Neden ikisi birden: `SKIP LOCKED` satır seviyesinde çalışır. Aynı restoranın iki farklı satırı iki farklı okuyucuya düşebilir; yavaş kalan okuyucu eski hâli sonra yazarsa Elasticsearch'te "en son yazan kazanır". Versiyon, "en yeni veri kazanır"a çevirir. Aynı versiyonun reddi (tekrar işlenen event) hata değil başarı sayılır.
- Neden şimdi: Bugün tek kopya var, ama sorun olduğunda görünmüyor (yanlış ad kalır, log'da hata yok). Görünmeyen hatayı sonraya bırakmak "önce ölç" kuralına uymaz.
- Alternatifler: Tek indexer kopyası (ölçeklenmez); event zamanını (`occurred_at`) versiyon yapmak (sunucu saatleri farklıysa sıra bozulur); `xmin` (artması garanti değil, ADR-0014).

---

## Mülakat soruları

**Outbox: kayıt ve event aynı transaction'da**

- "Restoranı kaydettin, event'i göndermeden uygulama çöktü. Ne olur?" → Event zaten restoranla aynı transaction'da outbox tablosuna yazıldı. Uygulama açılınca işçi işlenmemiş satırı bulur ve gönderir. Kayıt var ama event yok durumu oluşamaz; olabilecek tek şey event'in iki kez işlenmesi, o yüzden tüketici idempotent.
- "Outbox'tan satırları alıp işlerken işçi çökerse ne olur?" → Satırları açık bir transaction içinde kilitleyerek alıyorum; çökünce transaction commit edilmeden kopar, Postgres geri alır ve kilitleri bırakır. Satırlar işlenmemiş göründüğü için sonraki turda tekrar alınır; Elasticsearch'e yazılmış olsa bile tekrar yazmak zararsız (idempotent, versiyonla yazma).
- "Polling veritabanını yormaz mı?" → Boş tabloya index'li sorgu çok ucuz; saniyede bir sorgu Postgres için önemsiz. Hedef kapalıyken exponential backoff ile deneme seyrekleşir. Ölçek büyürse LISTEN/NOTIFY ya da CDC'ye geçilir.

**Domain event ve integration event**

- "Domain event'i neden doğrudan Kafka'ya göndermiyorsun?" → Domain event iç modelin parçası, her refactor'da değişebilir. Dışarıya kararlı ve versiyonlanmış bir sözleşme (Contracts) açıyorum; iç değişiklik başka servisleri kırmıyor.

**Birden fazla outbox okuyucusu: SKIP LOCKED ve versiyonla yazma**

- "Outbox'ı iki işçi aynı anda okursa ne olur? `SKIP LOCKED` yetmez mi?" → `SKIP LOCKED` aynı satırı iki işçinin almasını engeller. Ama aynı kayda ait iki farklı satır farklı işçilere düşebilir ve yavaş olan eski veriyi en son yazabilir. Bunu hedefte versiyon kontrolüyle kapatıyorum: hedef eski versiyonu reddeder.
