using System.Text.Json;
using BuildingBlocks.Domain;

namespace BuildingBlocks.Infrastructure.Persistence.Outbox;

// Outbox tablosundaki bir satır: kaydedilmiş ama henüz işlenmemiş bir domain event.
// Aggregate'in değişikliğiyle aynı SaveChanges'ta (aynı transaction'da) yazılır (ADR-0013).
public sealed class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Content { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? Error { get; private set; }

    // EF Core için.
    private OutboxMessage() { }

    public static OutboxMessage From(IDomainEvent domainEvent)
    {
        var type = domainEvent.GetType();
        return new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = type.Name,
            // Tipi vermezsek serializer sadece IDomainEvent'in alanlarını (OccurredAt) yazar.
            Content = JsonSerializer.Serialize(domainEvent, type),
            OccurredAt = domainEvent.OccurredAt,
        };
    }

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
        Error = null;
    }

    public void MarkFailed(string error) => Error = error;
}
