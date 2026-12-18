using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.UpdateRestaurantDetails;

internal static class UpdateRestaurantDetailsEndpoint
{
    public static void MapUpdateRestaurantDetails(this RouteGroupBuilder group) =>
        group.MapPut("/{restaurantId:guid}/details",
            async (Guid restaurantId, UpdateRestaurantDetailsRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new UpdateRestaurantDetailsCommand(restaurantId, user.GetUserId(), request.Name), ct);
                return result.IsSuccess ? Results.NoContent() : result.ToProblem();
            });
}
