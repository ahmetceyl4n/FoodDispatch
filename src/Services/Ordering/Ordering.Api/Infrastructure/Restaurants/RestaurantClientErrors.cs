using BuildingBlocks.Domain;

namespace Ordering.Api.Infrastructure.Restaurants;

internal static class RestaurantClientErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Restaurant.NotFound", "Restoran bulunamadı.");

    // Restaurant çökmüş, yavaş ya da 5xx dönüyor: sipariş şu an verilemez, biraz sonra tekrar denenebilir (ADR-0005).
    public static readonly Error Unavailable =
        Error.Unavailable("Restaurant.Unavailable", "Restoran bilgisine şu an ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.");
}
