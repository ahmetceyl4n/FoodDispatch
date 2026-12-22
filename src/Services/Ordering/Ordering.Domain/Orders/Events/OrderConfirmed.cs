using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders.Events;

public sealed record OrderConfirmed(Guid OrderId, DateTimeOffset OccurredAt) : IDomainEvent;
