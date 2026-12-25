using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Ordering.Api.Features.PlaceOrder;

internal static class PlaceOrderEndpoint
{
    public static void MapPlaceOrder(this RouteGroupBuilder group) =>
        group.MapPost("/", async (PlaceOrderRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                // Müşteri kim: token'daki sub. Gövdeden alınsaydı biri başkası adına sipariş verebilirdi.
                var command = new PlaceOrderCommand(
                    user.GetUserId(),
                    request.RestaurantId,
                    request.Items ?? [],
                    request.Address?.Text ?? string.Empty,
                    request.Address?.Latitude ?? double.NaN,
                    request.Address?.Longitude ?? double.NaN);

                var result = await sender.Send(command, ct);
                return result.IsSuccess
                    ? Results.Created($"/orders/{result.Value}", new { id = result.Value })
                    : result.ToProblem();
            })
            .RequireAuthorization(policy => policy.RequireRole(Roles.Customer)); // restoran sahibi ya da kurye sipariş veremez → 403
}
