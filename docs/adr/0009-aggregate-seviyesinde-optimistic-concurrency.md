# 0009. Aggregate seviyesinde optimistic concurrency

Durum: Kabul edildi, versiyon kaynağı [0014](0014-aggregate-versiyon-sayaci.md) ile değişti (`xmin` → sayaç) · Tarih: 2026-12-11

## Bağlam
Optimistic concurrency için Postgres'in `xmin` sistem kolonunu kullanıyoruz. `xmin` sadece değişen satırda değişir. Aggregate'in iç parçaları (`MenuItem`) ayrı tabloda tutulduğu için (ADR-0008) menüdeki bir değişiklik `restaurants` satırına dokunmaz. Bu yüzden aynı aggregate üzerinde aynı anda yapılan iki işlem birbirini fark etmez. Örnek: biri restoranı açarken öbürü son satılabilir ürünü kapatırsa, ikisi de kendi kuralını geçer ve ADR-0006'daki "açık restoranın satılabilir ürünü olmalı" kuralı delinir.

## Seçenekler
- **A. Kökü her seferinde güncelle:** Kaydetmeden önce bir EF interceptor, aggregate'in herhangi bir parçası değiştiyse kök satırı da günceller; böylece kökün `xmin`'i değişir ve eşzamanlı ikinci kayıt çakışma hatası alır.
- **B. Pessimistic kilit:** Aggregate yazma amacıyla `SELECT ... FOR UPDATE` ile yüklenir; ikinci işlem bekler. Her yazma işleminde açık transaction ve özel sorgu gerekir.
- **C. Riski kabul et:** Değişiklik yok; eşzamanlı düzenleme nadir kabul edilir.

## Karar
A seçildi.

## Sonuçlar
- Tutarlılık sınırı aggregate'in tamamıdır: herhangi bir parçası değişince kökün versiyonu değişir.
- Interceptor `BuildingBlocks.Infrastructure` içinde bir kez yazılır, sonraki aggregate'lere (ör. `Order` ve satırları) de uygulanır.
- Her kayıtta kök satır için fazladan bir UPDATE çalışır.
- Çakışmada `DbUpdateConcurrencyException` oluşur; API bunu 409 Conflict olarak döner.
- Bir transaction'da tek aggregate değiştirilir kuralı varsayılır.

## Ne zaman değiştiririz
Aynı aggregate üzerinde çakışmalar sıklaşır ve kullanıcılar sürekli 409 alırsa B (pessimistic kilit) veya aggregate'i bölmek (ADR-0006) düşünülür.
