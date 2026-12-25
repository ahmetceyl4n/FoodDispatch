using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders.Events;

public sealed record OrderPlaced(Guid OrderId, DateTimeOffset OccurredAt) : IDomainEvent;
