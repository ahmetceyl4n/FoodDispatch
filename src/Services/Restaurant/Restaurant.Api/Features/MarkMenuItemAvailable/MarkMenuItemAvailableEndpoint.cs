using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.MarkMenuItemAvailable;

internal static class MarkMenuItemAvailableEndpoint
{
    public static void MapMarkMenuItemAvailable(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/menu-items/{menuItemId:guid}/available",
            async (Guid restaurantId, Guid menuItemId, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new MarkMenuItemAvailableCommand(restaurantId, menuItemId), ct);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            });
}
