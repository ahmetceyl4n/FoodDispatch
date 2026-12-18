using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.CloseRestaurant;

internal static class CloseRestaurantEndpoint
{
    public static void MapCloseRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/close", async (Guid restaurantId, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new CloseRestaurantCommand(restaurantId, user.GetUserId()), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
