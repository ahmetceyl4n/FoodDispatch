# 0014. Aggregate versiyonu: xmin yerine sayaç

Durum: Kabul edildi · Tarih: 2026-12-15

## Bağlam
ADR-0009'da optimistic concurrency için Postgres'in `xmin` sistem kolonunu kullandık. Arama index'i (ADR-0013) birden fazla indexer kopyasıyla güncellendiğinde aynı restoranın iki farklı outbox satırı iki farklı kopyaya düşebilir; yavaş kalan kopya Elasticsearch'e eski veriyi yeniden sonra yazarak onu ezebilir. Bunu önlemek için dokümanı versiyonla yazmak (Elasticsearch `version_type=external`) gerekir. Bunun için her değişiklikte artan ve hiç küçülmeyen bir sayı lazım. `xmin` bu değil: değişikliği yapan transaction'ın numarasıdır; önce başlayıp sonra commit eden transaction daha küçük numara bırakabilir ve 32 bit olduğu için başa dönebilir.

## Seçenekler
- **1. İkisi ayrı:** Concurrency için `xmin` kalır, Elasticsearch için ayrı bir sayaç kolonu eklenir.
- **2. Tek sayaç:** `xmin` kaldırılır; kökte bir `version` sayacı her değişiklikte 1 artar ve hem concurrency token'ı hem Elasticsearch versiyonu olur.
- **3. Event zamanı:** Elasticsearch versiyonu olarak outbox satırının `occurred_at` değeri kullanılır; şema değişmez ama sıra uygulama sunucularının saatine bağlı kalır.

## Karar
2 seçildi. Gerekçeler:
- Aynı iş için iki versiyon olması kafa karıştırır.
- Tek bir sayaç hem concurrency hem Elasticsearch için yeterli.
- `xmin` güvenilir değil: her zaman artmıyor ve başa dönebiliyor.

## Sonuçlar
- `restaurants.version` (`bigint`) kolonu eklenir; EF'te concurrency token'dır (`UPDATE ... WHERE version = @eski`).
- `AggregateVersionInterceptor` aggregate'in herhangi bir parçası değiştiğinde kökün sayacını 1 artırır; yeni aggregate 1 ile başlar. ADR-0009'daki "kök her seferinde güncellenir" kuralı aynen geçerlidir, sadece değişen şey artık sayaçtır.
- Indexer dokümanı bu versiyonla yazar; Elasticsearch elindekinden eski ya da aynı versiyonu reddeder. Aynı versiyonun reddi (tekrar işlenen event) başarı sayılır.
- Sayacı veritabanı değil uygulama artırır: veritabanına uygulamayı atlayarak elle yazılırsa sayaç artmaz.

## Ne zaman değiştiririz
Uygulama dışından (script, başka araç) `restaurants` tablosuna yazan bir süreç olursa sayacı bir trigger'la veritabanında artırmak düşünülür.
