# 0013. Arama verisinin senkronizasyonu: outbox + polling

Durum: Kabul edildi · Tarih: 2026-12-13

## Bağlam

Restoran araması Elasticsearch ile yapılacak (plan, 0001). Ana kayıt Postgres'te kalıyor; Elasticsearch sadece arama için bir kopya. Restoran oluşturulduğunda, adı veya menüsü değiştiğinde, açılıp kapandığında ya da arşivlendiğinde bu değişikliğin Elasticsearch'e de yansıması gerekiyor.

## Seçenekler

- **A: Outbox + polling.** Handler kaydederken aynı transaction'da outbox tablosuna bir event yazar. Arka plandaki bir iş tabloyu belli aralıklarla okur ve Elasticsearch'i günceller.
- **B: CDC (Debezium).** Debezium Postgres'in değişiklik günlüğünü (WAL) okur, Kafka üzerinden Elasticsearch'e aktarır. Uygulamaya neredeyse hiç kod yazılmaz; ama Debezium, Kafka ve Kafka Connect gerekir ve tablo yapısı tüketiciye sızar.
- **C: Dual write.** Handler `SaveChanges`'ten sonra doğrudan Elasticsearch'e yazar. En basiti; ama Elasticsearch'e yazma düşerse kayıt Postgres'te olur, aramada olmaz.
- **Karma: Outbox + Debezium.** Uygulama event'i outbox'a yazar, tabloyu polling yerine Debezium okur.

## Karar

**A: Outbox + polling.**

- Outbox daha mantıklı.
- Şimdilik polling ile devam ediyoruz; karma yaklaşımı Kafka geldiğinde değerlendiririz.

**Reindex (2026-12-15): otomatik, açılışta (C) + alias ile geçiş (Y).** Seçenekler: admin endpoint'i (A), komut satırı (B), otomatik açılışta (C); geçiş için sil ve baştan doldur (X) ya da alias (Y). Konuşurken öne sürülen ve kabul edilen gerekçeler:
- İlk yükleme, mapping değişikliği ve veri kaybı aynı yoldan, kendiliğinden çözülür; kimsenin hatırlayıp elle çalıştırması gerekmez.
- Alias ile geçişte arama hiçbir an boş dönmez; Elasticsearch'te mapping değiştirmenin standart yolu.
- EF migration'ıyla aynı mantık: kodun beklediği sürüm belli, geride kalan index güncellenir.

## Sonuçlar

- Restoran aggregate'i değişiklikleri domain event olarak üretir; event'ler aynı transaction'da outbox tablosuna yazılır.
- Event'ler sadece haber verir (`RestaurantId`, `OccurredAt`), veri taşımaz. Indexer restoranı Postgres'ten güncel hâliyle yükleyip dokümanı baştan yazar. Böylece aynı restoranın birden fazla event'i tek sorgu ve tek yazmayla işlenebilir; tekrar işlenen event sonucu değiştirmez ve sıra karışması sorun olmaz.
- Restoran servisi içinde bir arka plan işi outbox'ı okuyup Elasticsearch'i günceller. Bu iş idempotent olmalı: aynı event iki kez işlenirse sonuç değişmemeli.
- Değişiklik aramaya polling aralığı kadar gecikmeyle (yaklaşık 1–2 saniye) yansır.
- Reindex otomatik ve kesintisiz: index adı sürüm taşır (`restaurants_v1`), arama `restaurants` alias'ından okur. Indexer açılırken alias kodun beklediği index'i göstermiyorsa index'i oluşturur, Postgres'ten 500'erli sayfalarla versiyonlu doldurur ve alias'ı tek atomik işlemle çevirir; eski index silinir. İlk yükleme, mapping değişikliği (sürüm artırılır) ve veri kaybı aynı yoldan çözülür. Doldurma bitene kadar outbox işlenmez; yarıda kalan doldurma güvenle tekrarlanır.
- Zehirli mesaj: satırın kendisinden kaynaklanan hata `attempt_count`'u artırır; 5 denemeden sonra satır sorguya girmez, silinmez, `error` kolonundan incelenir. Elasticsearch tamamen kapalıysa sayaç artmaz, indexer bekleyip tekrar dener.
- Birden fazla indexer kopyası: satırlar `FOR UPDATE SKIP LOCKED` ile alınır, aynı satırı iki kopya almaz. Aynı restoranın farklı satırları farklı kopyalara düşebileceği için doküman aggregate versiyonuyla yazılır, eski veri yeniyi ezemez (ADR-0014).

## Ne zaman değiştiririz

- Kubernetes'te yeni sürüm yayınlanırken eski ve yeni pod birlikte çalışırsa eski pod'un indexer'ı değişiklikleri eski index'e yazıp işlenmiş sayabilir; yeni index bunları kaçırabilir. O adımda indexer ayrı ve tek kopyalı bir deployment'a alınır ya da yayın sırasında eski indexer durdurulur.
- Adım 3'te Kafka geldiğinde: outbox'ı okuyan arka plan işinin yerine Debezium'un outbox desteği (Outbox Event Router) değerlendirilir. Event'ler ve outbox tablosu aynı kalır.
