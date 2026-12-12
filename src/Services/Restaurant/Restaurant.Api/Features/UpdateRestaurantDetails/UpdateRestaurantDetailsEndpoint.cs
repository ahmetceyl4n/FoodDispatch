using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.UpdateRestaurantDetails;

internal static class UpdateRestaurantDetailsEndpoint
{
    public static void MapUpdateRestaurantDetails(this RouteGroupBuilder group) =>
        group.MapPut("/{restaurantId:guid}/details",
            async (Guid restaurantId, UpdateRestaurantDetailsRequest request, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new UpdateRestaurantDetailsCommand(restaurantId, request.Name), ct);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            });
}
