# Context map

Bounded context'ler arasındaki ilişkiler (ADR-0004). Oklar upstream'den downstream'e, yani olayı yayınlayandan dinleyene doğru gider. İletişimin teknik şekli (senkron veya Kafka) ayrı bir ADR'de karara bağlanacak.

```mermaid
flowchart LR
    PSP[["Dış ödeme sağlayıcı"]]
    RES["Restaurant"]
    ORD["Ordering<br/>(saga orkestratörü)"]
    PAY["Payment"]
    MAT["CourierMatching"]
    LOC["Location"]
    TRK["Tracking"]

    RES -- "menü / fiyat (OHS + PL)" --> ORD
    RES -- "RestaurantAccepted / Rejected" --> ORD
    ORD -- "ödeme iste / iade et" --> PAY
    PAY -- "PaymentSucceeded / Failed / Refunded" --> ORD
    PSP -- "ACL" --> PAY
    ORD -- "OrderConfirmed" --> MAT
    MAT -- "CourierAssigned / OfferExpired" --> ORD
    LOC -- "CourierLocationUpdated" --> MAT
    LOC -- "CourierLocationUpdated" --> TRK
    ORD -- "CourierAssigned, OrderDelivered" --> TRK
```

| İlişki | Upstream → Downstream | Tür | Not |
| --- | --- | --- | --- |
| Menü ve fiyat | Restaurant → Ordering | Open Host Service + Published Language | Ordering, sipariş anındaki fiyatı kendi modeline kopyalar (snapshot); menü sonradan değişse de sipariş etkilenmez |
| Sipariş onayı | Restaurant → Ordering | Published Language (`Restaurant.Contracts`) | Restoran kabul veya ret olayı yayınlar |
| Ödeme | Ordering ↔ Payment | Customer / Supplier (Ordering müşteri) | Saga, Payment'tan ödeme ve iade ister; Payment sonucu olay olarak bildirir |
| Dış sağlayıcı | Sağlayıcı → Payment | Anti-Corruption Layer | Sağlayıcının modeli ve hata kodları Payment'ın diline çevrilir |
| Kurye ataması | Ordering ↔ CourierMatching | Customer / Supplier (Ordering müşteri) | Onaylanan sipariş eşleştirmeyi başlatır; atama sonucu Ordering'e döner |
| Konum | Location → CourierMatching, Tracking | Published Language | Konum akışını dinleyen iki ayrı tüketici |
| Takip | Ordering → Tracking | Conformist | Tracking hangi müşterinin hangi kuryeyi izlediğini Ordering olaylarından öğrenir; kendi modeli yok |

## Açık sorular

- **CourierMatching yakındaki kuryeleri nereden bulur?** Location, son konumları Redis GEO'da tutacak. Matching bu Redis'i doğrudan okursa "servisler birbirinin verisine erişmez" kuralı delinir. Seçenekler: Matching olayları dinleyip kendi GEO indeksini tutar, ya da Location bir "yakındaki kuryeler" API'si sunar. Adım 4'ün başında karara bağlanacak.
- **Ordering menüyü nasıl alır?** Sipariş anında Restaurant'a senkron bir çağrı mı yapar, yoksa `MenuUpdated` olaylarıyla yerel bir kopya mı tutar? Servisler arası iletişim ADR'sinde karara bağlanacak.
