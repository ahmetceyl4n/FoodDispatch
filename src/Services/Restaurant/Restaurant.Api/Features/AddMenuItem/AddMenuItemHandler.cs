using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.AddMenuItem;

// Yazma akışı: aggregate'i yükle → metodunu çağır → kaydet. Kural kontrolü aggregate'te.
internal sealed class AddMenuItemHandler(RestaurantDbContext db) : IRequestHandler<AddMenuItemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddMenuItemCommand command, CancellationToken cancellationToken)
    {
        // Menü AutoInclude ile birlikte gelir: "aynı isimde ürün var mı" kuralı tüm menüyü görmeli.
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == command.RestaurantId, cancellationToken);
        if (restaurant is null)
            return Result.Failure<Guid>(RestaurantErrors.RestaurantNotFound);

        var price = Money.Create(command.Price, command.Currency);
        if (price.IsFailure)
            return Result.Failure<Guid>(price.Error);

        var item = restaurant.AddMenuItem(command.ActorId, command.Name, price.Value);
        if (item.IsFailure)
            return Result.Failure<Guid>(item.Error);

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(item.Value.Id);
    }
}
