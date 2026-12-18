using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.SearchRestaurants;

internal static class SearchRestaurantsEndpoint
{
    private const int DefaultPageSize = 20;

    // GET /restaurants/search?q=kofte&lat=41.0&lng=29.05&page=1&pageSize=20
    // lat ve lng zorunlu: gelmezse ASP.NET Core 400 döner. q, page, pageSize isteğe bağlı.
    public static void MapSearchRestaurants(this RouteGroupBuilder group) =>
        group.MapGet("/search", async (
            string? q, double lat, double lng, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
        {
            var query = new SearchRestaurantsQuery(q, lat, lng, page ?? 1, pageSize ?? DefaultPageSize);
            var result = await sender.Send(query, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
        })
        .AllowAnonymous(); // okuma herkese açık (ADR-0015)
}
