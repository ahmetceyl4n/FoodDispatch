using Restaurant.Api.Features.AddMenuItem;
using Restaurant.Api.Features.ChangeMenuItemPrice;
using Restaurant.Api.Features.CloseRestaurant;
using Restaurant.Api.Features.CreateRestaurant;
using Restaurant.Api.Features.GetRestaurant;
using Restaurant.Api.Features.ListRestaurantsForLocation;
using Restaurant.Api.Features.MarkMenuItemAvailable;
using Restaurant.Api.Features.MarkMenuItemUnavailable;
using Restaurant.Api.Features.OpenRestaurant;

namespace Restaurant.Api.Features;

// Tüm /restaurants endpoint'lerinin listesi: yeni bir slice eklenince buraya bir satır eklenir.
internal static class RestaurantEndpoints
{
    public static void MapRestaurantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/restaurants");

        group.MapCreateRestaurant();
        group.MapGetRestaurant();
        group.MapListRestaurantsForLocation();
        group.MapAddMenuItem();
        group.MapOpenRestaurant();
        group.MapCloseRestaurant();
        group.MapMarkMenuItemUnavailable();
        group.MapMarkMenuItemAvailable();
        group.MapChangeMenuItemPrice();
    }
}
