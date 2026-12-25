using BuildingBlocks.Domain;

namespace Ordering.Api.Features.PlaceOrder;

// Restaurant'ın verisine bağlı kurallar: Order aggregate'i bu veriyi görmediği için handler'da kontrol edilir.
internal static class PlaceOrderErrors
{
    public static readonly Error RestaurantNotAcceptingOrders =
        Error.Conflict("Order.RestaurantNotAcceptingOrders", "Restoran şu an sipariş almıyor.");

    public static readonly Error OutsideDeliveryZone =
        Error.Validation("Order.OutsideDeliveryZone", "Restoran bu adrese teslimat yapmıyor.");

    public static readonly Error MenuItemNotFound =
        Error.Validation("Order.MenuItemNotFound", "Sepetteki bir ürün bu restoranın menüsünde yok.");

    public static readonly Error MenuItemUnavailable =
        Error.Conflict("Order.MenuItemUnavailable", "Sepetteki bir ürün şu an satışta değil.");
}
