# 0006. Menü, Restaurant aggregate'inin içinde

Durum: Kabul edildi · Tarih: 2026-12-10

## Bağlam
Restoran context'inde restoran ve menü var. Bazı kurallar ikisini birlikte ilgilendiriyor: satılabilir ürünü olmayan restoran açılamaz; restoran açıkken satıştaki son ürün kapatılamaz. Planda menü seed verisiyle sabit ve nadiren değişiyor. Listeleme ve arama gibi okumalar aggregate'i yüklemeden doğrudan sorguyla yapılacak.

## Seçenekler
- **A. Menü aggregate'in içinde (`Restaurant` → `MenuItem` entity'leri):** restoran ve menü kuralları tek yerde, tek transaction'da korunur. Açma/kapama için tüm menü yüklenir; menü düzenlemesi ile açma/kapama aynı anda olursa concurrency çakışması yaşanır.
- **B. Menü ayrı aggregate:** küçük aggregate'ler, birbirini kilitlemeyen değişiklikler. Restoran ile menü arasındaki kural aggregate dışına (handler veya eventual consistency) taşınır.

## Karar
A seçildi. Menü şu an projede kritik bir alan değil; basit model yeterli.

## Sonuçlar
- "Küçük aggregate tasarla" önerisi bilerek esnetildi. Bedeli sadece nadir yazma işlemlerinde ödeniyor.
- `Open()` ve `Close()` idempotenttir: zaten açık restoranı açmak hata değildir.
- Menü değişiklikleri `MenuUpdated` domain event'i üretir (cache temizliği, ileride arama senkronizasyonu).

## Ne zaman değiştiririz
Menüler büyür (yüzlerce ürün), sık düzenlenir veya menü düzenlemesi ile açma/kapama arasındaki concurrency çakışmaları ölçülebilir hale gelirse menü ayrı bir aggregate'e taşınır.
