using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record RestaurantCreated(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
