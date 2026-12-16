namespace BuildingBlocks.Domain;

// Generic AggregateRoot<TId>'yi tipinden bağımsız tanımak ve event'lerine ulaşmak için.
// Altyapı (ör. outbox interceptor) aggregate'in Id tipini bilmeden event'leri okuyup temizleyebilir.
public interface IAggregateRoot
{
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
