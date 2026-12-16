using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record RestaurantRelocated(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
