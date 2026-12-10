# 0002. BuildingBlocks'un Domain ve Infrastructure olarak ikiye bölünmesi

Durum: Kabul edildi · Tarih: 2026-12-05

## Bağlam
Servislerin `*.Domain` projeleri ortak tipleri (`Result`, aggregate taban sınıfı, domain event arayüzü) kullanacak. Ancak `*.Domain` projeleri hiçbir altyapı paketine referans veremez. BuildingBlocks'a ileride outbox, EF Core ve Kafka kodu da girecek.

## Seçenekler
- **A. Tek `BuildingBlocks` projesi:** basit. Ama içine altyapı kodu girdiği gün, ona referans veren Domain projeleri dolaylı olarak EF Core'a bağımlı olur ve mimari kural delinir.
- **B. `BuildingBlocks.Domain` + `BuildingBlocks.Infrastructure`:** Domain projeleri sadece altyapısız olan kısmı görür. İki proje yönetmek gerekir.

## Karar
B seçildi (Claude'un önerisi kabul edildi).

## Sonuçlar
- `BuildingBlocks.Domain` hiçbir altyapı paketine referans vermez; bu kural `*.Domain` projeleriyle aynı mimari testlerle korunur.
- `*.Domain` → `BuildingBlocks.Domain`; `*.Api` → `BuildingBlocks.Infrastructure`.
- İki projenin de küçük kalması ve iş kuralı içermemesi gerekir.

## Ne zaman değiştiririz
`BuildingBlocks.Infrastructure` farklı teknolojiler için büyürse (Kafka, Redis, EF) ve her servis hepsine ihtiyaç duymuyorsa, teknolojiye göre daha küçük projelere bölünür.
