using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.ListRestaurantsForLocation;

internal static class ListRestaurantsForLocationEndpoint
{
    // GET /restaurants?lat=41.0&lng=29.05
    public static void MapListRestaurantsForLocation(this RouteGroupBuilder group) =>
        group.MapGet("/", async (double lat, double lng, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new ListRestaurantsForLocationQuery(lat, lng), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
        })
        .AllowAnonymous(); // okuma herkese açık (ADR-0015)
}
