using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.MarkMenuItemAvailable;

internal sealed class MarkMenuItemAvailableHandler(RestaurantDbContext db) : IRequestHandler<MarkMenuItemAvailableCommand, Result>
{
    public async Task<Result> Handle(MarkMenuItemAvailableCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var result = restaurant.MarkAvailable(command.ActorId, command.MenuItemId);
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
