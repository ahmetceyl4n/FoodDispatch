using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record MenuUpdated(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
