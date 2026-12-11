using BuildingBlocks.Domain;
using MediatR;
using Restaurant.Api.Persistence;
using Restaurant.Domain.Restaurants;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Features.CreateRestaurant;

internal sealed class CreateRestaurantHandler(RestaurantDbContext db)
    : IRequestHandler<CreateRestaurantCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRestaurantCommand command, CancellationToken cancellationToken)
    {
        var location = GeoLocation.Create(command.Latitude, command.Longitude);
        if (location.IsFailure)
            return Result.Failure<Guid>(location.Error);

        var restaurant = RestaurantAggregate.Create(command.Name, location.Value);
        if (restaurant.IsFailure)
            return Result.Failure<Guid>(restaurant.Error);

        db.Restaurants.Add(restaurant.Value);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(restaurant.Value.Id);
    }
}
