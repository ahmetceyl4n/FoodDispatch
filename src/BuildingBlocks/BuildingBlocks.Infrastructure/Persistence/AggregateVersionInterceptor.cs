using BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BuildingBlocks.Infrastructure.Persistence;

// Aggregate seviyesinde optimistic concurrency (ADR-0009).
// Aggregate'in iç parçası (ör. MenuItem) değiştiğinde kök satırı da UPDATE edilir; böylece kökün
// concurrency token'ı (Postgres'te xmin) değişir ve aynı aggregate'e eşzamanlı ikinci kayıt çakışma alır.
// Varsayım: bir SaveChanges'ta tek bir aggregate değişir.
public sealed class AggregateVersionInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        TouchAggregateRoots(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        TouchAggregateRoots(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void TouchAggregateRoots(DbContext? context)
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

        // Kendi alanı değişmemiş kökleri "değişti" say: EF "UPDATE ... WHERE xmin = @eski" çalıştırır.
        // Added/Modified köklere dokunulmaz (yeni kökü Modified yapmak INSERT yerine UPDATE denemesine yol açar).
        foreach (var entry in tracker.Entries().Where(e => e.Entity is IAggregateRoot && e.State == EntityState.Unchanged))
            entry.State = EntityState.Modified;
    }
}
