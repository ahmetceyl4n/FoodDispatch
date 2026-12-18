using BuildingBlocks.Domain;
using MediatR;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Api.Spatial;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Features.CreateRestaurant;

internal sealed class CreateRestaurantHandler(RestaurantDbContext db)
    : IRequestHandler<CreateRestaurantCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRestaurantCommand command, CancellationToken cancellationToken)
    {
        var restaurant = RestaurantAggregate.Create(
            command.OwnerId,
            command.Name,
            Wgs84.Point(command.Latitude, command.Longitude),
            Wgs84.Polygon(command.DeliveryZone));
        if (restaurant.IsFailure)
            return Result.Failure<Guid>(restaurant.Error);

        db.Restaurants.Add(restaurant.Value);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(restaurant.Value.Id);
    }
}
