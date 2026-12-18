using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.UnarchiveRestaurant;

internal static class UnarchiveRestaurantEndpoint
{
    public static void MapUnarchiveRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/unarchive", async (Guid restaurantId, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new UnarchiveRestaurantCommand(restaurantId, user.GetUserId()), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
