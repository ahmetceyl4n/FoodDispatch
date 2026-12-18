using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.UnarchiveRestaurant;

internal sealed class UnarchiveRestaurantHandler(RestaurantDbContext db) : IRequestHandler<UnarchiveRestaurantCommand, Result>
{
    public async Task<Result> Handle(UnarchiveRestaurantCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var result = restaurant.Unarchive(command.ActorId);
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
