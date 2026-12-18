using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.OpenRestaurant;

internal static class OpenRestaurantEndpoint
{
    public static void MapOpenRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/open", async (Guid restaurantId, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new OpenRestaurantCommand(restaurantId, user.GetUserId()), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
