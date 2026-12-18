using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.GetRestaurant;

internal static class GetRestaurantEndpoint
{
    public static void MapGetRestaurant(this RouteGroupBuilder group) =>
        group.MapGet("/{restaurantId:guid}", async (Guid restaurantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new GetRestaurantQuery(restaurantId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
        })
        .AllowAnonymous(); // okuma herkese açık (ADR-0015)
}
