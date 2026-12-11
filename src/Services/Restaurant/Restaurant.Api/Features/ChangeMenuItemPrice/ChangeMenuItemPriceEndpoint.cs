using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.ChangeMenuItemPrice;

internal static class ChangeMenuItemPriceEndpoint
{
    public static void MapChangeMenuItemPrice(this RouteGroupBuilder group) =>
        group.MapPut("/{restaurantId:guid}/menu-items/{menuItemId:guid}/price",
            async (Guid restaurantId, Guid menuItemId, ChangeMenuItemPriceRequest request, ISender sender, CancellationToken ct) =>
            {
                var command = new ChangeMenuItemPriceCommand(restaurantId, menuItemId, request.Price, request.Currency);
                var result = await sender.Send(command, ct);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            });
}
