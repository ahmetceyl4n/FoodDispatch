using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants.Events;

public sealed record RestaurantOpened(Guid RestaurantId, DateTimeOffset OccurredAt) : IDomainEvent;
