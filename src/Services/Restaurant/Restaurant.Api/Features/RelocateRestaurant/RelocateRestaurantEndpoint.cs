using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.RelocateRestaurant;

internal static class RelocateRestaurantEndpoint
{
    public static void MapRelocateRestaurant(this RouteGroupBuilder group) =>
        group.MapPut("/{restaurantId:guid}/location",
            async (Guid restaurantId, RelocateRestaurantRequest request, ISender sender, CancellationToken ct) =>
            {
                var command = new RelocateRestaurantCommand(restaurantId, request.Latitude, request.Longitude, request.DeliveryZone);
                var result = await sender.Send(command, ct);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            });
}
