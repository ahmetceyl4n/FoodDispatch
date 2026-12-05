# 0001. Monorepo, kökte tek solution

Durum: Kabul edildi · Tarih: 2026-12-05

## Bağlam
Tüm servisler tek repoda duracak (plan.md). Projelerin nasıl gruplanıp build edileceği ve testlerin nerede duracağı belirlenmeli. Tek kişilik bir proje; servisler aynı hızda gelişiyor.

## Seçenekler
- **A. Kökte tek `FoodDispatch.slnx`:** basit, tüm kod tek yerde. Bir servisin başka bir servisin Domain'ine referans vermesi kolaylaşır.
- **B. Servis başına solution:** servis sınırı build seviyesinde görünür. Birden çok solution'ı senkron tutmak gerekir.
- **C. Servis başına solution + BuildingBlocks NuGet paketi:** gerçek sürüm bağımsızlığı sağlar, ama paket yayınlama ve sürümleme yükü tek kişilik bir proje için ağır.

## Karar
A seçildi (Claude'un önerisi kabul edildi). Testler kökteki `tests/` klasöründe durur (plan.md'deki düzen).

Solution dosyası çalışma zamanını etkilemez. Her servis yine ayrı process, ayrı image ve ayrı veritabanı olarak çalışır; mikroservis bağımsızlığı korunur.

## Sonuçlar
- Servisler arası referans sınırını solution değil, mimari testler (NetArchTest) korur.
- Servis başına bağımsız CI, path filtreleriyle sağlanır. Testler kökte durduğu için her servisin filtresi iki yolu izler: `src/Services/<Servis>/**` ve `tests/<Servis>/**`.
- Paket sürümleri merkezi yönetilir (`Directory.Packages.props`); tüm servisler aynı sürümleri kullanır.

## Ne zaman değiştiririz
Servisler farklı ekiplere dağılırsa, solution IDE'yi belirgin şekilde yavaşlatırsa veya bir servisin bağımlılık sürümünü diğerlerinden ayırmak gerekirse B'ye (ya da C'ye) geçilir.
