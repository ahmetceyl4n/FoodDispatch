using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record RestaurantClosed(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
