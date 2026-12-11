using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.CreateRestaurant;

internal static class CreateRestaurantEndpoint
{
    public static void MapCreateRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/", async (CreateRestaurantCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Created($"/restaurants/{result.Value}", new { id = result.Value })
                : result.ToProblem();
        });
}
