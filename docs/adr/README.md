# Mimari karar kayıtları (ADR)

Her önemli tasarım kararı bu klasörde numaralı bir dosya olarak tutulur: `0001-kisa-baslik.md`, `0002-...`. Kod ne yapıldığını gösterir; ADR neden yapıldığını, hangi alternatiflerin düşünüldüğünü ve neyin göze alındığını anlatır.

Bir karar sonradan değişirse eski ADR silinmez: durumu "Yerini NNNN aldı" yapılır ve yeni bir ADR yazılır.

## Şablon

```markdown
# NNNN. Başlık

Durum: Önerildi | Kabul edildi | Yerini NNNN aldı · Tarih: YYYY-AA-GG

## Bağlam
Hangi problemi çözüyoruz, hangi kısıtlar var (ölçek, süre, bilgi)?

## Seçenekler
- Seçenek A: artıları / eksileri
- Seçenek B: artıları / eksileri

## Karar
Ne seçildi ve neden.

## Sonuçlar
Kazandıklarımız, bedeli, yeni riskler.

## Ne zaman değiştiririz
Bu kararı hangi koşulda yeniden düşünürüz?
```

## Kayıtlar

| No | Başlık | Durum |
| --- | --- | --- |
| [0001](0001-monorepo-tek-solution.md) | Monorepo, kökte tek solution | Kabul edildi |
| [0002](0002-buildingblocks-domain-ve-infrastructure.md) | BuildingBlocks'un Domain ve Infrastructure olarak ikiye bölünmesi | Kabul edildi |
| [0003](0003-lokal-postgres-tek-container.md) | Lokal geliştirmede tek Postgres container'ı, servis başına veritabanı ve kullanıcı | Kabul edildi |
| [0004](0004-servis-sinirlari.md) | Servis sınırları: altı bounded context, altı servis | Kabul edildi |
| [0005](0005-servisler-arasi-iletisim.md) | Servisler arası iletişim: durum değişiklikleri Kafka ile, anlık okumalar REST ile | Kabul edildi |
| [0006](0006-menu-restaurant-aggregate-icinde.md) | Menü, Restaurant aggregate'inin içinde | Kabul edildi |
| [0007](0007-mediatr-12.md) | Slice içi akış için MediatR 12.x | Kabul edildi |
| [0008](0008-menu-ayri-tabloda.md) | Menü ürünleri ayrı tabloda | Kabul edildi |
| [0009](0009-aggregate-seviyesinde-optimistic-concurrency.md) | Aggregate seviyesinde optimistic concurrency | Kabul edildi |
| [0010](0010-restoran-cache-tutarliligi.md) | Restoran cache'i: Redis, değişince silme ve yedek süre | Kabul edildi |
| [0011](0011-teslimat-bolgesi-poligon.md) | Teslimat bölgesi: PostGIS poligonu | Kabul edildi |
| [0012](0012-restoran-soft-delete.md) | Restoran silme: soft delete (arşivleme) | Kabul edildi |
| [0013](0013-arama-senkronizasyonu-outbox.md) | Arama verisinin senkronizasyonu: outbox + polling | Kabul edildi |
| [0014](0014-aggregate-versiyon-sayaci.md) | Aggregate versiyonu: xmin yerine sayaç | Kabul edildi |
| [0015](0015-jwt-gateway-ve-serviste-dogrulama.md) | JWT doğrulaması: hem gateway'de hem serviste | Kabul edildi |
| [0016](0016-identity-servisi-asimetrik-imza.md) | Token üretimi: küçük bir Identity servisi, RSA ile imza | Kabul edildi |
| [0017](0017-sahiplik-kontrolu-aggregate-icinde.md) | Restoran sahipliği kontrolü aggregate'in içinde | Kabul edildi |
| [0018](0018-siparis-sagasi-provizyon-ve-ayri-saga-durumu.md) | Sipariş sagası: provizyonlu ödeme ve ayrı saga durumu | Kabul edildi |
| [0019](0019-siparis-fiyati-public-restoran-endpointinden.md) | Sipariş anında fiyat Restaurant'ın public, cache'li endpoint'inden alınır | Kabul edildi |
