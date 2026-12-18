using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.ChangeMenuItemPrice;

internal sealed class ChangeMenuItemPriceHandler(RestaurantDbContext db) : IRequestHandler<ChangeMenuItemPriceCommand, Result>
{
    public async Task<Result> Handle(ChangeMenuItemPriceCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure(RestaurantErrors.RestaurantNotFound);

        var price = Money.Create(command.Price, command.Currency);
        if (price.IsFailure)
            return Result.Failure(price.Error);

        var result = restaurant.ChangePrice(command.ActorId, command.MenuItemId, price.Value);
        if (result.IsFailure)
            return result;

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
