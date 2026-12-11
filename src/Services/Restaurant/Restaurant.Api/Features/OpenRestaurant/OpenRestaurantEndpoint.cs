using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.OpenRestaurant;

internal static class OpenRestaurantEndpoint
{
    public static void MapOpenRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/open", async (Guid restaurantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new OpenRestaurantCommand(restaurantId), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
