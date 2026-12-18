using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.UpdateRestaurantDetails;

internal sealed class UpdateRestaurantDetailsHandler(RestaurantDbContext db) : IRequestHandler<UpdateRestaurantDetailsCommand, Result>
{
    public async Task<Result> Handle(UpdateRestaurantDetailsCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var result = restaurant.Rename(command.ActorId, command.Name);
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
