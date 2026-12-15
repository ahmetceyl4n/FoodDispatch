# Öğrenme notları

Projede öğrendiklerim konu konu. Her konu klasöründe:

- `notlar.md`: kavramlar, neden kullandığımız, alternatifler; en sonda o konunun **bütün mülakat soruları** toplu.
- `nasil-calisir.md` (büyük akışlarda): sistemin senaryolarla, kodun gerçek çalışma sırasıyla anlatımı.

Bildiğim ve bilmediğim konuların listesi `topics.md` (yerel, repoda yok).

| Konu | Ne var | Dosyalar |
| --- | --- | --- |
| [Arama](arama/) | Elasticsearch, Türkçe analyzer, mapping, reindex ve alias, sadece id taşıyan event | [notlar](arama/notlar.md) · [nasıl çalışır](arama/nasil-calisir.md) |
| [Outbox](outbox/) | Aynı transaction'da event, polling, SKIP LOCKED, hata türleri ve backoff, domain/integration event | [notlar](outbox/notlar.md) · akış: [arama/nasil-calisir](arama/nasil-calisir.md) |
| [Tutarlılık](tutarlilik/) | Aggregate versiyonu, xmin → sayaç, AsNoTracking tuzağı | [notlar](tutarlilik/notlar.md) |
| [Cache](cache/) | Redis cache, değişince silme + TTL | [notlar](cache/notlar.md) |
| [Konum](konum/) | PostGIS, teslimat bölgesi, NTS | [notlar](konum/notlar.md) |
| [Genel](genel/) | Monorepo, CI, factory method, doğrulama, EF constructor | [notlar](genel/notlar.md) |

## Not şablonu

```markdown
## Kavram adı (adım X, tarih)
- Ne: 1-2 cümlelik sade açıklama
- Neden kullandık: bu projedeki somut gerekçe
- Alternatifler: ve neden seçilmedikleri
```
Mülakat soruları notun içine değil, dosyanın sonundaki **Mülakat soruları** bölümüne, notun başlığı altına yazılır. Aynı kavram tekrar çıkarsa yeni not açılmaz, mevcut not güncellenir.
