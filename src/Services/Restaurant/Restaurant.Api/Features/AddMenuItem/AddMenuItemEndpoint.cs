using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.AddMenuItem;

internal static class AddMenuItemEndpoint
{
    public static void MapAddMenuItem(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/menu-items",
            async (Guid restaurantId, AddMenuItemRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                var command = new AddMenuItemCommand(restaurantId, user.GetUserId(), request.Name, request.Price, request.Currency);
                var result = await sender.Send(command, ct);
                return result.IsSuccess
                    ? Results.Created($"/restaurants/{restaurantId}", new { id = result.Value })
                    : result.ToProblem();
            });
}
