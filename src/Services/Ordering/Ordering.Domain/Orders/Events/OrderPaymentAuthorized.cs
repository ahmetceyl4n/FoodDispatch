using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders.Events;

public sealed record OrderPaymentAuthorized(Guid OrderId, DateTimeOffset OccurredAt) : IDomainEvent;
