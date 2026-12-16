# Geospatial (konum ve coğrafi sorgular)

PostGIS, NetTopologySuite ve teslimat bölgesi (ADR-0011).

## Geospatial sorgular: PostGIS ve point-in-polygon (adım 1, 2026-12-12)
- Ne: Restoranın konumu `Point`, teslimat bölgesi `Polygon` olarak PostGIS `geometry(…, 4326)` kolonlarında. "Bu adrese kim teslimat yapar?" = `ST_Contains(delivery_zone, kullanıcının noktası)`; bölge kolonunda GiST index var.
- Neden kullandık: Gerçek bölgeler daire değil (nehir, köprü, otoyol); bölgeler seed ile, ileride bir arayüzden çizilerek gelecek (ADR-0011). C#'ta NetTopologySuite: EF'in PostGIS desteği sadece onun üzerinden; saf geometri kütüphanesi olduğu için Domain'de serbest.
- Dikkat: NTS'de X = boylam, Y = enlem (GeoJSON da `[boylam, enlem]`). NTS şekilleri değiştirilebilir; aggregate dışarıdan gelen şeklin kopyasını saklar. `geometry` seçildi: `ST_Contains` ve GiST doğrudan çalışır; metre cinsinden mesafe gerekirse `::geography`'ye çevrilir.
- Alternatifler: Yarıçap (`ST_DWithin`): basit ama gerçekçi değil. Domain'de kendi `GeoPoint` tiplerimiz: kural daha katı, ama çeviri kodu bir şey kazandırmıyor.

---

## Mülakat soruları

**Geospatial sorgular: PostGIS ve point-in-polygon**

- "GiST index poligon sorgusunu nasıl hızlandırır?" → Her şeklin çevreleyen dikdörtgenini ağaçta tutar; önce noktayı içeren dikdörtgenler bulunur (ucuz), sadece bu adaylar gerçek şekille karşılaştırılır (pahalı).
- "Aggregate'te kendi value object'in yerine kütüphane tipi (NTS `Point`) kullanmanın bedeli ne?" → NTS tipleri mutable. Girişte `.Copy()` alıyorum, böylece dışarıdan verilen şekil sonradan değişse aggregate etkilenmez. Getter ise içerideki nesneyi veriyor, yani `restaurant.Location.X = 99` yazılırsa kural kontrolü atlanır ve EF bunu kaydeder. Bunu bilerek açık bıraktım: aggregate'e sadece servisin kendi handler'ları dokunuyor ve hepsi sadece okuyor. Gerekirse getter `_location.Copy()` döndürür, EF de alanı doğrudan okur.
