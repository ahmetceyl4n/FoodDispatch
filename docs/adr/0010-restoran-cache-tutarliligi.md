# 0010. Restoran cache'i: Redis, değişince silme ve yedek süre

Durum: Kabul edildi · Tarih: 2026-12-11

## Bağlam

Restoran verisi çok okunur, az değişir. Plan, Adım 1'in bitmesi için restoranların cache'ten hızlı dönmesini istiyor. Cache'teki kopyanın asıl veriden (Postgres) farklı kalması ise sorun: kapanmış bir restoran açık görünürse kullanıcı sipariş vermeye çalışır.

Postgres ile Redis iki ayrı sistem olduğu için ikisini aynı transaction içinde güncelleyemeyiz. Kayıttan sonraki silme üç durumda kaçabilir:
1. Silme hata verir (Redis'e o an ulaşılamaz).
2. Kaydetme ile silme arasında uygulama kapanır.
3. Yarış durumu: bir okuma, yazmadan önce eski veriyi okur ve silmeden sonra cache'e geri yazar.

## Seçenekler

- **A: Değişince sil.** Veri değişince yazan istek cache'teki kopyayı siler.
- **B: Sadece süre.** Her kopyanın kısa bir ömrü olur, kimse silmez.
- **C: İkisi birden.** Asıl yöntem silme, süre de silmenin kaçtığı durumlar için yedek.

## Karar

C seçildi:

- **Cache Redis'te tutulur,** uygulama belleğinde değil. Birden çok kopya çalıştığında hepsi aynı cache'i görsün diye.
- **Veri değişince kopya hemen silinir.** Gerekçe: kapanmış bir restoranın açık görünmesi kabul edilemez.
- **Yedek süre 10 dakika (± rastgelelik).** Silme kaçarsa yanlış veri en fazla bu kadar kalır. Rastgelelik, aynı anda yazılan kayıtların süresinin aynı anda dolmasını önler.
- **Redis timeout'ları kısa tutulur (~1 sn).** Redis ölünce her istek uzun süre beklemesin.
- **Redis çökerse okuma Postgres'ten devam eder.** Site yavaşlar ama çalışır.
- **Redis çökerse yazma başarılı döner ve uyarı loglanır.** Veri Postgres'e kaydedilmiştir; yanlış kalan kopyayı süre düzeltir.
- **Silme tek bir MediatR behavior'ında yapılır,** handler'larda değil. Unutma riski kalmaz; outbox gelince değişecek tek yer burası olur.
- **Şimdilik sadece tek restoran (`GET /restaurants/{id}`) cache'lenir.** Restoran listesi konuma göre değişeceği için teslimat bölgesi (PostGIS) ile birlikte ele alınacak.

## Sonuçlar

- Okumaların çoğu Postgres'e gitmez.
- 1. ve 2. durumda yanlış veri en fazla 10 dakika kalabilir; 3. durum (yarış) da aynı sınırla düzelir.
- Kayıttan sonra Redis'e ek bir silme çağrısı yapılır.
- Cache'lenen veri şekli değişirse eski kayıtlar okunamaz. Bu yüzden anahtara bir sürüm eklenir (`v1`).

## Ne zaman değiştiririz

- Outbox geldiğinde (Adım 2): silme işi outbox'a taşınabilir, böylece 1. ve 2. durum kapanır. Behavior içindeki çağrı değişir, geri kalanı aynı kalır.
- 10 dakikalık yanlış veri bile kabul edilemez hale gelirse: Redis'e yazarken versiyon kontrolü yapılır (3. durum için).
- Restoran listesi ve arama cache'lenmeye başladığında bu karar onlar için ayrıca değerlendirilir.
