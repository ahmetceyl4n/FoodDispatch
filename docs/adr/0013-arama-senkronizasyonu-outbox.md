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

## Sonuçlar

- Restoran aggregate'i değişiklikleri domain event olarak üretir; event'ler aynı transaction'da outbox tablosuna yazılır.
- Event'ler sadece haber verir (`RestaurantId`, `OccurredAt`), veri taşımaz. Indexer restoranı Postgres'ten güncel hâliyle yükleyip dokümanı baştan yazar. Böylece aynı restoranın birden fazla event'i tek sorgu ve tek yazmayla işlenebilir; tekrar işlenen event sonucu değiştirmez ve sıra karışması sorun olmaz.
- Restoran servisi içinde bir arka plan işi outbox'ı okuyup Elasticsearch'i günceller. Bu iş idempotent olmalı: aynı event iki kez işlenirse sonuç değişmemeli.
- Değişiklik aramaya polling aralığı kadar gecikmeyle (yaklaşık 1–2 saniye) yansır.
- Index'i Postgres'ten sıfırdan dolduran bir tam reindex işlemi gerekir: bir event kaçırılırsa veya mapping değişirse kullanılır.

## Ne zaman değiştiririz

- Adım 3'te Kafka geldiğinde: outbox'ı okuyan arka plan işinin yerine Debezium'un outbox desteği (Outbox Event Router) değerlendirilir. Event'ler ve outbox tablosu aynı kalır.
