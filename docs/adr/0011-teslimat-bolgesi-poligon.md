# 0011. Teslimat bölgesi: PostGIS poligonu

Durum: Kabul edildi · Tarih: 2026-12-12

## Bağlam

Restoran listesi kullanıcının konumuna göre filtrelenecek: "bu adrese teslimat yapan açık restoranlar". Bunun için her restoranın bir teslimat bölgesi olmalı. Plan bu soruyu açık bırakmıştı (plan.md, "Teslimat bölgesi: PostGIS poligonu mu, basit yarıçap mı?").

Hangisi seçilirse seçilsin restoranın bir konum noktası olacak; mesafeye göre sıralama ve ileride kurye eşleştirme bu noktayı kullanır. Karar bölgenin şekliyle ilgili.

Projede şu an arayüz yok; restoranları API ile oluşturuyoruz.

## Seçenekler

- **A: Yarıçap.** Konum + yarıçap (ör. 5 km), sorgu `ST_DWithin`. Çok basit; ama gerçek engelleri (nehir, köprü, otoyol) bilmez, daire her yöne eşit uzanır.
- **B: Poligon.** Bölge köşe noktalarıyla GeoJSON olarak gelir, sorgu `ST_Contains`. Gerçek bölge şekli ifade edilebilir; girdinin geçerli poligon olduğunu kontrol etmek gerekir.
- **C: Yarıçap girdisi, poligon saklama.** API yarıçap alır, kayıtta `ST_Buffer` ile daire şeklinde poligona çevrilir. Girdi basit kalır; bugün sadece daire ifade edilebilir.

## Karar

**B: Poligon.**

- Yarıçap gerçekçi değil: nehri, köprüyü, otoyolu bilmez; karşı yakaya da teslimat yapıyormuş gibi görünür. Gerçek platformlar bölgeyi şekil olarak tanımlar.
- Bölgeyi bugün kimse elle çizmeyecek; gerekli konumlar ve bölgeler seed verisiyle verilecek.
- İleride projeye basit bir arayüz eklenebilir. O zaman haritada çizilen bölge aynı GeoJSON olarak aynı API'ye gelir; saklama ve sorgu değişmez.

## Sonuçlar

- Restoranın bir konum noktası (`Point`) ve bir teslimat bölgesi (`Polygon`) olur; ikisi de SRID 4326 (GPS koordinatları). Önceki `GeoLocation` (iki `double` kolon) kaldırılır; aynı veritabanında iki ayrı konum modeli olmaz.
- Domain, NetTopologySuite tiplerini doğrudan kullanır. NTS veritabanına bağlanmayan saf bir geometri kütüphanesi; Domain'in altyapı paketi yasağına girmez. EF Core'un PostGIS desteği de sadece NTS üzerinden çalışır.
- Postgres'e PostGIS eklentisi gerekir: Compose'daki ve testlerdeki Postgres imajı PostGIS'li imajla değişir.
- Girdi doğrulaması gerekir: halka kapalı mı, kendini kesiyor mu, koordinatlar geçerli aralıkta mı.
- Bölge kolonu üzerinde GiST index olur; "bu nokta hangi bölgelerin içinde" sorgusu tüm tabloyu taramaz.
- Seed verisi elle yazılmış ya da kodla üretilmiş poligonlar içerir.

## Ne zaman değiştiririz

- Bir restoranın birden fazla bölgesi ya da bölgeye göre farklı teslimat ücreti gerekirse: tek poligon yerine `MultiPolygon` veya ayrı bir bölge tablosu.
- Restoran sayısı büyüyüp konum sorgusu Postgres'i zorlarsa: bölge eşleşmesini önceden hesaplayan bir yapı (ör. geohash/H3 hücreleri) düşünülür.
