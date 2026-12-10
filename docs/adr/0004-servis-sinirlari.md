# 0004. Servis sınırları: altı bounded context, altı servis

Durum: Kabul edildi · Tarih: 2026-12-10

## Bağlam
Sistem; sipariş, ödeme, restoran, kurye eşleştirme, konum ve canlı takip alanlarından oluşuyor. Kapasite hesabına göre yazma yükünün %99'undan fazlası kurye konumundan geliyor (ortalama 2.500, tepe 5.000 mesaj/sn); sipariş tarafı tepe anda ~60 sipariş/sn. Konum ve Canlı takip context'lerinde aggregate yok, ikisi de veri akışı işliyor.

## Seçenekler
- **A. Altı servis (plan.md):** Konum ve Canlı takip ayrı. Her biri kendi yük profiline göre ölçeklenir. Bir servis daha yönetmek gerekir.
- **B. Beş servis, Konum ve Canlı takip birleşik:** daha az deploy ve CI yükü, ama iki farklı ölçeklenme profili tek pod'da kalır.
- **C. Modüler monolit:** gerçek bir başlangıçta en düşük riskli seçenek, ama projenin öğrenme amacı olan dağıtık sistem problemleri ortaya çıkmaz.

## Karar
A seçildi (Claude'un önerisi kabul edildi). Konum servisi Kafka tüketici gecikmesine göre, Canlı takip servisi WebSocket bağlantı sayısına göre ölçeklenir.

## Sonuçlar
- Servisler: Ordering, Payment, Restaurant, CourierMatching, Location, Tracking. İlişkiler `docs/context-map.md` dosyasında.
- Konum yazma yolu, müşteri bağlantılarındaki patlamadan etkilenmez.
- Her servisin kendi veritabanı, Contracts projesi, CI job'ı ve ileride Helm chart'ı olur; operasyon yükü buna göre artar.

## Ne zaman değiştiririz
Canlı takip ile Konum servisinin her değişikliği birlikte deploy edilmek zorunda kalıyorsa (sınır yanlış çizilmiş demektir) veya ölçüm iki servisin yük profilinin benzer olduğunu gösterirse B'ye geçilir.
