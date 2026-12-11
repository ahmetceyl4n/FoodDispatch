using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.CloseRestaurant;

internal static class CloseRestaurantEndpoint
{
    public static void MapCloseRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/close", async (Guid restaurantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new CloseRestaurantCommand(restaurantId), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
