using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.CreateRestaurant;

internal static class CreateRestaurantEndpoint
{
    public static void MapCreateRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/", async (CreateRestaurantRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
        {
            var command = new CreateRestaurantCommand(
                user.GetUserId(), request.Name, request.Latitude, request.Longitude, request.DeliveryZone);
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Created($"/restaurants/{result.Value}", new { id = result.Value })
                : result.ToProblem();
        })
        .RequireAuthorization(policy => policy.RequireRole(Roles.RestaurantOwner)); // müşteri ya da kurye restoran açamaz → 403
}
