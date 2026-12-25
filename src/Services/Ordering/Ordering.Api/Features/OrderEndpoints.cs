using Ordering.Api.Features.PlaceOrder;

namespace Ordering.Api.Features;

// Tüm /orders endpoint'lerinin listesi: yeni bir slice eklenince buraya bir satır eklenir.
internal static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/orders");

        group.MapPlaceOrder();
    }
}
