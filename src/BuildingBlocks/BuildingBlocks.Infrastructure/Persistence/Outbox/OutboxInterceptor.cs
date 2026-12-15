using BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BuildingBlocks.Infrastructure.Persistence.Outbox;

// Aggregate'lerin biriktirdiği domain event'leri SaveChanges sırasında outbox satırına çevirir.
// Satırlar aggregate değişikliğiyle aynı SaveChanges'ta, yani aynı transaction'da yazılır (ADR-0013).
public sealed class OutboxInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void AddOutboxMessages(DbContext? context)
    {
        if (context is null)
            return;

        // EF'in takip ettiği nesneler arasından event'i olan aggregate'ler.
        var aggregates = context.ChangeTracker.Entries<IAggregateRoot>()
            .Select(e => e.Entity)
            .Where(a => a.DomainEvents.Count > 0)
            .ToList();

        if (aggregates.Count == 0)
            return;

        var messages = aggregates
            .SelectMany(a => a.DomainEvents)
            .Select(OutboxMessage.From)
            .ToList();

        context.Set<OutboxMessage>().AddRange(messages);

        // Event'ler artık outbox satırı olarak context'te; aynı event ikinci bir SaveChanges'ta tekrar yazılmasın.
        foreach (var aggregate in aggregates)
            aggregate.ClearDomainEvents();
    }
}
