using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record RestaurantArchived(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
