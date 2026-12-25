using BuildingBlocks.Domain;
using MediatR;
using Ordering.Api.Infrastructure.Persistence;
using Ordering.Api.Infrastructure.Restaurants;
using Ordering.Domain.Orders;

namespace Ordering.Api.Features.PlaceOrder;

// 1) Restaurant'tan güncel menüyü al  2) Restaurant'a bağlı kuralları kontrol et (açık mı, bölge, menü)
// 3) Order.Place ile siparişi oluştur (sipariş kuralları orada)  4) Kaydet: OrderPlaced aynı transaction'da outbox'a yazılır.
internal sealed class PlaceOrderHandler(OrderingDbContext db, RestaurantClient restaurants)
    : IRequestHandler<PlaceOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        var restaurant = await restaurants.GetMenuAsync(command.RestaurantId, cancellationToken);
        if (restaurant.IsFailure)
            return Result.Failure<Guid>(restaurant.Error);

        if (restaurant.Value.IsArchived || !restaurant.Value.IsOpen)
            return Result.Failure<Guid>(PlaceOrderErrors.RestaurantNotAcceptingOrders);

        var address = DeliveryAddress.Create(command.AddressText, command.Latitude, command.Longitude);
        if (address.IsFailure)
            return Result.Failure<Guid>(address.Error);

        // Liste ekranı zaten bölge dışı restoranı göstermez; bu kontrol API'ye doğrudan istek atanlar için.
        if (!DeliveryZone.Contains(restaurant.Value.DeliveryZone, address.Value.Latitude, address.Value.Longitude))
            return Result.Failure<Guid>(PlaceOrderErrors.OutsideDeliveryZone);

        // Ürünler restoranın menüsünden aranır: başka restoranın ürün Id'si gönderilirse burada yakalanır.
        var menu = restaurant.Value.Menu.ToDictionary(i => i.Id);
        var lines = new List<OrderLine>(command.Items.Count);
        foreach (var item in command.Items)
        {
            if (!menu.TryGetValue(item.MenuItemId, out var menuItem))
                return Result.Failure<Guid>(PlaceOrderErrors.MenuItemNotFound);
            if (!menuItem.IsAvailable)
                return Result.Failure<Guid>(PlaceOrderErrors.MenuItemUnavailable);

            var price = Money.Create(menuItem.Price, menuItem.Currency);
            if (price.IsFailure)
                return Result.Failure<Guid>(price.Error);

            // Ad ve fiyat Restaurant'tan, adet istemciden: sipariş anının fotoğrafı (snapshot).
            lines.Add(new OrderLine(menuItem.Id, menuItem.Name, price.Value, item.Quantity));
        }

        var order = Order.Place(command.CustomerId, command.RestaurantId, lines, address.Value);
        if (order.IsFailure)
            return Result.Failure<Guid>(order.Error);

        db.Orders.Add(order.Value);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(order.Value.Id);
    }
}
