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
    // Kaç kez denendi ve başarısız oldu. Kaç denemede vazgeçileceğine okuyucu (indexer) karar verir.
    public int AttemptCount { get; private set; }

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

    // Satırın kendisinden kaynaklanan hata (ör. restoran bulunamadı, doküman reddedildi).
    // Hedef sistem (Elasticsearch) tamamen kapalıysa çağrılmaz; o durumda satır değil sistem sorunlu.
    // Sınıra ulaşan satır polling sorgusuna artık girmez (zehirli mesaj); silinmez, Error'dan incelenir.
    public void MarkFailed(string error)
    {
        AttemptCount++;
        Error = error;
    }
}
