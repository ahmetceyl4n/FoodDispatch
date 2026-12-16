using BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BuildingBlocks.Infrastructure.Persistence;

// Aggregate seviyesinde optimistic concurrency (ADR-0009, ADR-0014).
// Her aggregate kökünde "Version" adlı bir sayaç (shadow property, concurrency token) bulunur.
// Aggregate'in herhangi bir parçası (ör. MenuItem) değiştiğinde kökün sayacı 1 artar; EF
// "UPDATE ... SET version = @yeni WHERE version = @eski" çalıştırır ve eşzamanlı ikinci kayıt çakışma alır.
// Aynı sayaç arama index'ine versiyon olarak gönderilir: eski veri yeniyi ezemez.
// Varsayım: bir SaveChanges'ta tek bir aggregate değişir.
public sealed class AggregateVersionInterceptor : SaveChangesInterceptor
{
    public const string VersionProperty = "Version";

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        BumpAggregateVersions(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        BumpAggregateVersions(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void BumpAggregateVersions(DbContext? context)
    {
        if (context is null)
            return;

        var tracker = context.ChangeTracker;
        // Listeye yeni eklenen alt nesneleri (Added) görmek için değişiklikleri önce hesaplat.
        tracker.DetectChanges();

        var hasChanges = tracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

        if (!hasChanges)
            return;

        // Root'lar tipinden bulunur: Restaurant IAggregateRoot'tur, MenuItem değildir.
        foreach (var entry in tracker.Entries().Where(e => e.Entity is IAggregateRoot).ToList())
        {
            var version = entry.Property(VersionProperty);
            switch (entry.State)
            {
                case EntityState.Added:
                    version.CurrentValue = 1L;  // yeni aggregate: INSERT, ilk versiyon
                    break;
                case EntityState.Unchanged:     // sadece alt parçası (menü) değişti
                case EntityState.Modified:      // kökün kendi alanı değişti
                    // Sadece sayacı "değişti" işaretle (entry.State = Modified yazsaydık tüm kolonlar UPDATE edilirdi).
                    // OriginalValue WHERE'de, CurrentValue SET'te kullanılır.
                    version.CurrentValue = (long)version.OriginalValue! + 1;
                    version.IsModified = true;
                    break;
            }
        }
    }
}
