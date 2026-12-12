using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.UnarchiveRestaurant;

internal static class UnarchiveRestaurantEndpoint
{
    public static void MapUnarchiveRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/unarchive", async (Guid restaurantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new UnarchiveRestaurantCommand(restaurantId), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
