# 0019. Sipariş anında fiyat Restaurant'ın public, cache'li endpoint'inden alınır

Durum: Kabul edildi · Tarih: 2026-12-25

## Bağlam

ADR-0005'e göre Ordering sipariş anında ürün fiyatını Restaurant'a REST ile sorar ve siparişe kopyalar (snapshot). Belirlenmesi gereken, bu çağrının hangi endpoint'e gideceği.

Restaurant'ta `GET /restaurants/{id}` zaten var: menüyü fiyatlarla, restoranın açık olup olmadığını ve ürünlerin satışta olup olmadığını dönüyor. Bu endpoint anonim ve Redis'te cache'li (ADR-0010). Fiyat değişince cache silinir; silme kaçarsa (Redis'e ulaşılamaması, kaydetme ile silme arasında çökme, yarış durumu) kopya en fazla 10 dakika (TTL) eski kalabilir.

## Seçenekler

- **A. Mevcut public endpoint:** Restaurant'ta ek kod yok, kimlik doğrulama gerekmez, cache sayesinde yük düşük. Silme kaçarsa sipariş en fazla 10 dakika eski fiyatla alınabilir.
- **B. Yeni, cache'siz iç endpoint:** Fiyat her zaman güncel. Bedeli: Restaurant'ta yeni endpoint, servisten servise kimlik doğrulama (client credentials), her siparişte bir veritabanı sorgusu. Silme kaçtığında müşteri ekranda eski fiyatı görüp yeni fiyattan ödeyebilir.
- **C. B + beklenen fiyat kontrolü:** İstemci gördüğü fiyatları da gönderir; güncel fiyat farklıysa sipariş reddedilir ("fiyat değişti", 409). Ne müşteri ne restoran zarar görür. Bedeli: B'nin hepsi ve istemcide ek bir akış.

## Karar

A seçildi. Eski fiyatla sipariş alınması sadece cache silmesi kaçtığında olur; bu çok nadir ve 10 dakikayla sınırlı.

Claude'un ek gerekçesi (kabul edildi): müşteri menüyü de aynı cache'ten görüyor. Eski fiyat göründüyse müşteri o fiyatı görüp sipariş vermiştir; siparişin aynı fiyattan alınması müşteri açısından tutarlıdır. B'de "ekranda 100 TL, kesilen 110 TL" durumu oluşabilirdi.

## Sonuçlar

- Restaurant'ta değişiklik yok; servisten servise kimlik doğrulama gerekmiyor (client credentials ihtiyaç doğana kadar ertelendi).
- Restoranın var olması, arşivlenmemiş ve açık olması, ürünlerin o restorana ait ve satışta olması Ordering'deki handler'da kontrol edilir. Bu veriler başka servisten geldiği için Order aggregate'inde kontrol edilemez.
- Restaurant erişilemezse sipariş verilemez (ADR-0005); çağrı timeout ile korunur.
- Nadir eski fiyat durumunda fark müşteriye yansıtılmaz; gösterilen fiyat geçerlidir.

## Ne zaman değiştiririz

- Restoranlardan eski fiyat şikayeti gelirse C'ye geçilir.
- Public olmayan ilk senkron servis çağrısı gerektiğinde client credentials ayrı bir ADR ile eklenir.
