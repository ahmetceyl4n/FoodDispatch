# 0018. Sipariş sagası: provizyonlu ödeme ve ayrı saga durumu

Durum: Kabul edildi · Tarih: 2026-12-21

## Bağlam

Sipariş vermek üç servisi kesiyor: Ordering siparişi tutar, Payment parayı alır, Restaurant siparişi kabul ya da reddeder. Bunlar tek bir veritabanı transaction'ına sığmaz. Bu yüzden adımları bir saga yönetecek, adımlardan biri düşerse önceki adımlar telafi edilecek.

Saga'nın orchestration olması ve yöneticinin Ordering olması `docs/plan.md`'de zaten belirlenmişti. Claude'un gerekçesi şu: Süreç siparişin yaşam döngüsü, sonucu da Ordering'in verisi. Payment ve Restaurant akıştan habersiz kalır, sadece kendi yeteneklerini sunar. Mesajlar ADR-0005'e göre Kafka üzerinden gider.

Bu ADR iki şeye karar veriyor: adımların sırası ve saga'nın durumunun nerede tutulacağı.

## Seçenekler

**Adımların sırası:**

- **A: Önce ödeme, sonra restoran.** Para çekilir; restoran reddederse iade edilir. Basit, ama müşteri iadeyi günlerce bekleyebilir.
- **B: Önce restoran, sonra ödeme.** İade gerekmez. Ama ödeme düşerse restoran yemeğe başlamış olabilir, bunun telafisi yoktur.
- **C: Provizyon → restoran → tahsilat.** Tutar kartta bloke edilir. Restoran kabul edince tahsil edilir, reddederse bloke kaldırılır. A'ya göre bir adım (tahsilat) ve bir uç durum (tahsilat başarısız olursa) fazla.

**Saga'nın durumu:**

- **A: Order aggregate'inin içinde.** Order'ın durumu saga'nın durumu olur. Az kod, ama timeout ve "hangi adımdayız" gibi süreç detayları Order'a karışır.
- **B: Ayrı bir `OrderSaga` (Ordering servisinde).** Saga adım, timeout ve deneme bilgisini tutar. Order sadece iş kurallarını tutar. İkisi aynı veritabanında, aynı transaction'da güncellenir.

## Karar

**Sıra için C: provizyon → restoran → tahsilat.**

- Daha gerçekçi.
- İki tarafı da mağdur etmez: restoran parası alınmamış bir sipariş için çalışmaz, reddedilen siparişte de müşterinin parası çekilmediği için iade beklemez.

**Saga durumu için B: ayrı bir `OrderSaga`.**

- Order bir aggregate root ve sadece iş kurallarını tutmalı. Süreç takibi ayrı durmalı.

**Tahsilat başarısız olursa: sipariş onaylanır, tahsilat arkada tekrar denenir.**

Seçenekler:
- **A:** Sipariş onaylanır, tahsilat arkada tekrar denenir.
- **B:** Tahsilat bitene kadar sipariş bekletilir, olmazsa iptal edilir.
- **C:** Sipariş hemen iptal edilir.

A seçildi:
- Para provizyonla zaten bloke edildi. Tahsilatın başarısız olması sağlayıcının sorunu, restoranın ya da müşterinin değil.
- İptal edilirse restoranın hazırlamaya başladığı yemek çöpe gider ve müşteri siparişini alamaz.

**Mesajlaşma: saga içinde komut, sonucu olay.**

Seçenekler: orkestratör komut gönderir ve cevaplar olay olarak döner (A), ya da sadece olaylar kullanılır (B).

A seçildi:
- Orchestration'ı seçtiğimiz için A'yı kullanmak zorundayız. B ile akışın kontrolü Payment'a ve Restaurant'a dağılır, yani choreography'ye dönüşür.
- Saga'nın sonucu (`OrderConfirmed`, `OrderCancelled`) olay olarak yayınlanır. Kurye eşleştirme (Aşama 4) ve canlı takip (Aşama 5) bunları dinler; Ordering onları tanımaz.

## Sonuçlar

- Her servisin bir komut topic'i ve bir olay topic'i olur: `payment.commands`, `payment.events`, `restaurant.commands`, `restaurant.events`, `ordering.events`. Mesaj key'i `orderId`'dir; bir siparişin bütün mesajları aynı partition'a gider ve sırası korunur.
- Komutun şemasını alıcı belirler: `AuthorizePayment` `Payment.Contracts`'ta durur, Ordering bu projeye referans verir.

- Akış şöyle:
  1. Sipariş verilir.
  2. Payment'tan provizyon istenir. Başarısız olursa sipariş iptal edilir; para çekilmediği için telafi gerekmez.
  3. Restoran onayı beklenir. Ret gelirse ya da cevap süresinde gelmezse provizyon kaldırılır (void) ve sipariş iptal edilir.
  4. Restoran kabul ederse sipariş onaylanır ve tahsilat (capture) istenir.
  5. Tahsilat başarısız olursa sipariş etkilenmez. Geçici hatalar iki katmanda tekrar denenir: önce Polly saniyeler içinde, olmazsa saga dakikalar boyunca artan aralıklarla. Kalıcı hatada ödeme "tahsil edilemedi" olarak işaretlenir ve alarm üretilir. Bunun otomatik bir telafisi yok, gerçek bir sistemde operasyon ekibine düşer. Sağlayıcı blokenin süresi (genelde 7 gün) dolana kadar ayağa kalkmazsa parayı platform kaybeder.
- `Payment` aggregate'inin durumları: provizyon alındı, tahsil edildi, bloke kaldırıldı, iade edildi. Tahsilattan sonra iptal edilen siparişler için (örneğin Aşama 4'te kurye bulunamazsa) iade yine gerekir.
- Sahte ödeme sağlayıcısı provizyon, tahsilat, bloke kaldırma ve iade işlemlerini destekler.
- Siparişin onayı iki adımı bekler: provizyon ve restoranın cevabı. Provizyonu bir makine (banka) verir, normalde 1-2 saniye sürer; timeout 30 sn. Restoranın cevabını bir insan verir, dakikalar sürebilir; timeout 5 dk, süre dolarsa ret sayılır. Süreler config'den okunur, testlerde kısaltılır. Tahsilat siparişi bekletmez, ama saga onun tekrar denemelerini takip eder.
- `OrderSaga` Ordering.Api içinde durur. Olayları dinleyip komut göndermek altyapı işi, Domain'e girmez.
- `docs/plan.md`'de Aşama 2'nin "bitti sayılır" kriteri provizyonu kapsayacak şekilde güncellenir.

## Ne zaman değiştiririz

- Kapıda ödeme ya da cüzdan bakiyesi gibi provizyon desteklemeyen ödeme yöntemleri eklenirse, o yöntemler için A ya da B akışı ayrıca tanımlanır.
- Süreç birçok servise yayılır ve doğal bir sahibi kalmazsa, orkestratör ayrı bir servise taşınır.
