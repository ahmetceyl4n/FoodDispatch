using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record RestaurantUnarchived(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
