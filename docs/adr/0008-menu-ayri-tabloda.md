# 0008. Menü ürünleri ayrı tabloda

Durum: Kabul edildi · Tarih: 2026-12-11

## Bağlam
Menü, `Restaurant` aggregate'inin içinde (ADR-0006). Aggregate'i Postgres'e kaydederken menünün nasıl tutulacağına karar vermek gerekiyor. Menüler küçük (onlarca ürün); ileride listeleme, sipariş sırasında fiyat sorma ve raporlama gibi okumalar ürün bazında sorgu gerektirecek.

## Seçenekler
- **A. Ayrı `menu_items` tablosu:** `restaurants` ve `menu_items` tabloları arasında foreign key. Ürün bazında SQL sorgusu ve index kolay. Aggregate yüklenirken JOIN gerekir.
- **B. `restaurants` tablosunda `menu jsonb` kolonu:** Aggregate tek satırda, JOIN yok. Ürün bazında sorgu, index ve raporlama zorlaşır.

## Karar
A seçildi. Daha mantıklı bulundu.

## Sonuçlar
- EF Core'da `MenuItem`, `Restaurant`'a ait bir koleksiyon olarak eşlenir; `_menu` alanı üzerinden doldurulur. Restoran silinince ürünleri de silinir.
- `Money` ayrı bir tablo değil, `menu_items` tablosunda iki kolondur (`price_amount`, `price_currency`).
- Aggregate her yüklendiğinde menüsüyle birlikte yüklenir (JOIN).

## Ne zaman değiştiririz
Menüler yüzlerce ürüne çıkar ve aggregate yükleme maliyeti ölçülebilir hale gelirse, önce menünün ayrı bir aggregate olması (ADR-0006) yeniden düşünülür.
