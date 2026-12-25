using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders.Events;

// Neden de taşınır: saga'da ödeme mi yoksa restoran mı yüzünden iptal edildiğine göre provizyon kaldırılır veya kaldırılmaz.
public sealed record OrderCancelled(Guid OrderId, CancellationReason Reason, DateTimeOffset OccurredAt) : IDomainEvent;
