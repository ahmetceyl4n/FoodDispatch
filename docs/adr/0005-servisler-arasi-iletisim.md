# 0005. Servisler arası iletişim: durum değişiklikleri Kafka ile, anlık okumalar REST ile

Durum: Kabul edildi · Tarih: 2026-12-10

## Bağlam
Altı servis (ADR-0004) birbirine olay ve istek gönderecek. Plan, konum ve sipariş olayları için Kafka'yı belirlemiş. Belirlenmesi gereken, hangi etkileşimin senkron, hangisinin asenkron olacağı. Kritik örnek: Ordering, sipariş anında ürün fiyatını Restaurant'tan öğrenmeli.

## Seçenekler
- **A. Her şey asenkron (Kafka):** Ordering menünün yerel bir kopyasını olaylarla tutar. Restaurant çökse de sipariş alınır, ama kopya gecikebilir ve eski fiyatla sipariş oluşabilir.
- **B. Karma:** durum değişiklikleri ve saga adımları Kafka ile, anlık cevap gereken okumalar senkron. Fiyat her zaman güncel, ama Restaurant erişilemezse sipariş verilemez.
- **C. Her şey senkron (HTTP):** en basiti, ama bir servisin yavaşlığı zincire yayılır ve saga ile telafi adımları zorlaşır.

## Karar
B seçildi (Claude'un önerisi kabul edildi). Senkron çağrılar REST ile yapılır; sayıları bir ya da iki olacağı için gRPC'nin getirdiği proto araç zinciri gereksiz görüldü.

## Sonuçlar
- Saga adımları, atama ve konum olayları Kafka üzerinden, outbox ile yayınlanır; tüketiciler idempotenttir.
- Ordering sipariş anında fiyatı Restaurant'a REST ile sorar ve sipariş anındaki fiyatı kendi modeline kopyalar (snapshot).
- Restaurant erişilemezse sipariş verilemez. Bu çağrı Polly ile (timeout, retry, circuit breaker) korunur.
- `*.Contracts` içindeki olaylar artık servisler arası bir API sözleşmesi; bir alanın silinmesi tüketicileri kırar (adım 5'te contract testleri).

## Ne zaman değiştiririz
Restaurant'ın erişilemezliği sipariş kaybına yol açacak sıklığa ulaşırsa A'ya (yerel kopya) geçilir. Senkron çağrı sayısı artar veya gecikme kritik hale gelirse gRPC yeniden değerlendirilir.
