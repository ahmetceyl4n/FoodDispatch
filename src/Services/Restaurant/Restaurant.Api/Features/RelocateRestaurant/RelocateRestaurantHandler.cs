using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Api.Spatial;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.RelocateRestaurant;

internal sealed class RelocateRestaurantHandler(RestaurantDbContext db) : IRequestHandler<RelocateRestaurantCommand, Result>
{
    public async Task<Result> Handle(RelocateRestaurantCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var result = restaurant.Relocate(
            command.ActorId,
            Wgs84.Point(command.Latitude, command.Longitude),
            Wgs84.Polygon(command.DeliveryZone));
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
