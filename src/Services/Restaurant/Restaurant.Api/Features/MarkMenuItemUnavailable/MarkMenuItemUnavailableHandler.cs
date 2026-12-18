using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.MarkMenuItemUnavailable;

internal sealed class MarkMenuItemUnavailableHandler(RestaurantDbContext db) : IRequestHandler<MarkMenuItemUnavailableCommand, Result>
{
    public async Task<Result> Handle(MarkMenuItemUnavailableCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var result = restaurant.MarkUnavailable(command.ActorId, command.MenuItemId);
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
