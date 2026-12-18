using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.ArchiveRestaurant;

internal sealed class ArchiveRestaurantHandler(RestaurantDbContext db) : IRequestHandler<ArchiveRestaurantCommand, Result>
{
    public async Task<Result> Handle(ArchiveRestaurantCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var result = restaurant.Archive(command.ActorId);
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
