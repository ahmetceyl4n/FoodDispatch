# Kafka (sipariş sagasının mesajlaşması)

Saga adımları Kafka üzerinden gider (ADR-0005, ADR-0018). Kafka Aşama 3'te gelecekti, saga için Aşama 2'ye alındı.

## Kafka'nın parçaları (adım 2, 2026-12-21)
- Ne: Benzetme bir arşiv binası:
  - **Broker** bina, yani Kafka sunucusu.
  - **Topic** bir dolap (`payment.commands`).
  - **Partition** dolabın çekmeceleri. Hepsi aynı işi yapar, yük paralel işlensin diye ayrılır (süpermarket kasaları gibi). Partition sayısı topic oluşturulurken verilen bir ayar.
  - **Offset** çekmecedeki kâğıdın sıra numarası.
  - **Key** kâğıdın hangi çekmeceye gideceğini belirler; aynı key her zaman aynı partition'a gider.
  - **Consumer group** bir servis:
    - Grubun içindeki kopyalar partition'ları paylaşır, her mesajı grupta tek bir kopya işler.
    - Farklı gruplar (örneğin CourierMatching ve Tracking) her mesajın kendi kopyasını alır ve kendi offset'ini tutar.
- Sıra sadece bir partition'ın içinde garanti edilir, partition'lar arasında yoktur.
- Partition sayısı ölçeklenmenin üst sınırıdır: 3 partition varsa 4. kopya boşta bekler.
- RabbitMQ'dan farkları:
  - Mesaj okununca silinmez, süre dolana kadar kalır (retention).
  - Hazır gecikmeli tekrar ve DLQ yok, retry topic'leri elle kurulur.
- Neden kullandık: ADR-0005 durum değişikliklerini ve saga adımlarını Kafka'ya verdi. İkinci bir broker (RabbitMQ) işletmemek için Kafka doğrudan Aşama 2'de geldi.
- Paket: Confluent.Kafka. .NET'te fiilen standart; KafkaFlow, Silverback ve MassTransit'in Kafka desteği de bunun üzerine kurulu. MassTransit kullanılmadı, çünkü saga elle yazılıyor.

## Key ile sıra ve onu bozan üç durum (adım 2, 2026-12-21)
- Ne: Key = `orderId`. Bir siparişin bütün mesajları aynı partition'a, oradan gruptaki tek bir kopyaya gider. O kopya mesajları sırayla işlediği için aynı sipariş üzerinde iki kopya yarışamaz; "Capture", "Authorize"dan önce işlenmez.
- Sıra sadece bir siparişin kendi mesajları için gerekli. order-42 ile order-77'nin birbirine göre sırası önemli değil.
- Garantiyi bozan üç durum ve çözümleri:
  1. **Consumer'ın içeride paralel işlemesi:** Partition'dan alınan mesajlar aynı anda işlenirse (`Task.WhenAll`) sıra kaybolur. Çözüm: Bir partition içinde mesajlar tek tek işlenir.
  2. **Rebalance:** Pod eklenince ya da çökünce partition'lar yeniden dağıtılır. Offset'i commit edilmemiş mesajlar yeni sahibine tekrar gelir. Sıra bozulmaz, ama mesaj iki kez işlenebilir. Çözüm: inbox.
  3. **Producer'ın tekrar denemesi:** Gönderim timeout olunca producer tekrar gönderir. Mesaj çiftlenebilir, sıra kayabilir. Çözüm: `EnableIdempotence = true`. Confluent.Kafka'da varsayılanı kapalı.
- Özet: Key sıra garantisi verir, ama bu garanti "en az bir kez" (at-least-once) teslimatla birlikte gelir. Tekrarlar her zaman mümkündür, bu yüzden inbox şart.

## Competing consumers: SKIP LOCKED'dan consumer group'a (adım 2, 2026-12-21)
- Ne: Aynı işi paylaşan okuyucuların aynı mesajı işlememesi.
  - Aşama 1'de outbox'ta bunu `FOR UPDATE SKIP LOCKED` ile biz çözdük.
  - Kafka'da consumer group hazır çözüyor: her partition gruptaki tek bir kopyaya verilir.
- Aşama 1'deki ders burada da geçerli, iş bölüşümü tek başına yetmez:
  - Outbox'ta kilit satırı koruyordu, restoranı değil. Aynı restoranın iki satırı iki pod'a düşüp eski veri yeniyi ezebiliyordu. Bunu Elasticsearch'te versiyonla çözdük.
  - Kafka'da aynı sorunu key çözüyor: aynı restoranın ya da siparişin mesajları zaten aynı kopyaya gider.
  - Tekrar gelen mesaj sorunu iki tarafta da kalıyor. Outbox'ta çözümü idempotent yazmaydı (versiyon), Kafka'da inbox.
- Özet: Consumer group "aynı anda iki kişi işlemesin" sorununu çözer, inbox "aynı mesaj iki kez gelirse sonuç değişmesin" sorununu.
- Fark: Aşama 1'de event'ler thin'di ("restoran 5 değişti"), indexer güncel hâli kendi veritabanından okuyordu. Servisler arasında bu yapılamaz. Payment, Ordering'in veritabanını okuyamaz; `AuthorizePayment` tutarı ve sipariş id'sini kendisi taşır.

## Mülakat soruları

**Kafka'nın parçaları**
- "Partition sayısını neye göre seçersin?" → Partition paralelliğin üst sınırı: bir gruptaki kopya sayısı partition sayısını geçerse fazlası boşta bekler. Beklenen en yüksek consumer sayısına göre seçilir. Sonradan artırılabilir, ama artırınca key → partition eşleşmesi değişir ve geçiş sırasında sıra bozulabilir.
- "Consumer group ile partition arasındaki ilişki ne?" → Grup bir servisi temsil eder. Grubun içinde her partition tek bir kopyaya verilir, mesajlar paylaşılır. Farklı gruplar her mesajı ayrı ayrı alır.
- "Kafka ile RabbitMQ farkı?" → Kafka mesajı okununca silmez, consumer offset'ini ilerletir. Bu sayede yeni bir servis geçmiş mesajları baştan okuyabilir. RabbitMQ'da mesaj işlenince silinir, ama gecikmeli tekrar ve DLQ gibi özellikler hazır gelir.

**Key ile sıra**
- "Kafka sıra garantisi veriyor mu?" → Sadece bir partition'ın içinde. Sırası önemli mesajlara aynı key verilir (bizde `orderId`), böylece hepsi aynı partition'a gider.
- "Aynı key kullanıyorsun, yine de sıra nasıl bozulabilir?" → Consumer mesajları içeride paralel işlerse, ya da producer idempotence kapalıyken tekrar denerse. Rebalance'ta ise sıra bozulmaz ama mesaj tekrar gelir.
- "Kafka exactly-once mı?" → Varsayılan at-least-once. Kafka'nın transaction özelliği sadece Kafka'dan okuyup Kafka'ya yazmayı kapsar; bizim veritabanımızı kapsamaz. Bu yüzden tüketicide inbox ile idempotency sağlanır.

**Competing consumers**
- "Consumer group varken neden inbox gerekiyor?" → Consumer group aynı anda iki kopyanın işlemesini engeller. Ama kopya işi bitirip offset'i commit etmeden çökerse mesaj tekrar gelir. Inbox, işlenen mesajın id'sini iş ile aynı transaction'da kaydeder ve tekrar geleni atlar.
