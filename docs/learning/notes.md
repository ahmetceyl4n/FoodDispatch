# Öğrenme notları

Projede öğrendiğim kavramlar, neden kullandığımız ve alternatifleri. Claude Code yeni bir kavram çıktığında buraya not ekler (`CLAUDE.md`, madde 4). Aynı kavram tekrar çıkarsa mevcut not güncellenir.

Şablon:

```markdown
## Kavram adı (adım X, tarih)
- Ne: 1-2 cümlelik sade açıklama
- Neden kullandık: bu projedeki somut gerekçe
- Alternatifler: ve neden seçilmedikleri
- Mülakat sorusu: bu konuda sorulabilecek bir soru ve kısa cevabı
```

---

## Monorepo ve mikroservis bağımsızlığı (adım 0, 2026-12-05)
- Ne: Kod organizasyonu (tek repo, tek solution) ile çalışma zamanı organizasyonu (ayrı process, image, veritabanı) birbirinden bağımsız kararlardır.
- Neden kullandık: Tek kişilik projede tek solution en az yükü getiriyor; servis sınırını solution değil, mimari testler (NetArchTest) ve servis başına CI path filtreleri koruyor.
- Alternatifler: Servis başına solution (senkron tutma yükü), BuildingBlocks'u NuGet paketi yapmak (sürümleme yükü), polyrepo (tek kişi için gereksiz).
- Mülakat sorusu: "Tek solution'daki servisler gerçekten mikroservis mi?" Evet. Mikroservisi ayrı deploy, ayrı veri ve ağ üzerinden iletişim tanımlar; solution sadece IDE ve build için bir proje listesi. Google'ın monorepo'su da binlerce bağımsız servisi barındırıyor.

## Path filtreli CI ve zorunlu kontroller (adım 0, 2026-12-05)
- Ne: Monorepo'da sadece değişen servisi build etmek için path filtresi kullanılır. Branch protection'da zorunlu olan kontrol hiç çalışmazsa PR "bekliyor" durumunda takılı kalır.
- Neden kullandık: Workflow her zaman çalışıyor; `dorny/paths-filter` ile servis job'ları gerektiğinde atlanıyor. Zorunlu kontrol tek bir `ci-passed` job'ı; atlanan job'ları başarı, başarısız olanları hata sayıyor.
- Alternatifler: GitHub'ın `on.pull_request.paths` filtresi (workflow hiç tetiklenmeyince zorunlu kontrol takılıyor), her şeyi her PR'da build etmek (servis sayısı arttıkça yavaşlar).
- Mülakat sorusu: "BuildingBlocks değişince ne olur?" Ortak klasörler her servisin filtresinde var, bu yüzden tüm servisler build ve test edilir. Ortak kod servisleri birbirine bağlar; BuildingBlocks'un küçük tutulmasının bir nedeni de bu.
