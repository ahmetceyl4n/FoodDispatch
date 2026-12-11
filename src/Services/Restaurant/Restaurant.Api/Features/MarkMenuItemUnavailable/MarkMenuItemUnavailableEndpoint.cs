using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.MarkMenuItemUnavailable;

internal static class MarkMenuItemUnavailableEndpoint
{
    public static void MapMarkMenuItemUnavailable(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/menu-items/{menuItemId:guid}/unavailable",
            async (Guid restaurantId, Guid menuItemId, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new MarkMenuItemUnavailableCommand(restaurantId, menuItemId), ct);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            });
}
