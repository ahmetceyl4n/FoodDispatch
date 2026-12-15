using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Api.Spatial;

namespace Restaurant.Api.Features.ListRestaurantsForLocation;

internal sealed class ListRestaurantsForLocationHandler(RestaurantDbContext db)
    : IRequestHandler<ListRestaurantsForLocationQuery, Result<IReadOnlyList<RestaurantSummaryResponse>>>
{
    // Tek istekte dönecek en fazla restoran; sayfalama gerekince değişir.
    private const int MaxResults = 50;

    public async Task<Result<IReadOnlyList<RestaurantSummaryResponse>>> Handle(
        ListRestaurantsForLocationQuery query, CancellationToken cancellationToken)
    {
        var customer = Wgs84.Point(query.Latitude, query.Longitude);

        // Filtre veritabanında: Contains → ST_Contains(delivery_zone, @nokta), GiST index'i kullanır.
        var candidates = await db.Restaurants
            .AsNoTracking()
            // IsArchived ayrıca yazılır: arşivlenen restoran zaten kapanıyor, ama kural sorguda da açık dursun.
            .Where(r => r.IsOpen && !r.IsArchived && r.DeliveryZone.Contains(customer))
            .Select(r => new { r.Id, r.Name, Latitude = r.Location.Y, Longitude = r.Location.X })
            .ToListAsync(cancellationToken);

        // Sıralama bellekte, metre cinsinden: geometry kolonunda ST_Distance derece döner,
        // İstanbul enleminde doğu-batı derecesi kuzey-güneyden ~%25 kısa olduğu için sıra bozulabilir.
        // Aday sayısı küçük (sadece bölgesi bu noktayı içerenler).
        IReadOnlyList<RestaurantSummaryResponse> result = candidates
            .Select(r => new RestaurantSummaryResponse(
                r.Id, r.Name, r.Latitude, r.Longitude,
                (int)Math.Round(Wgs84.DistanceMeters(query.Latitude, query.Longitude, r.Latitude, r.Longitude))))
            .OrderBy(r => r.DistanceMeters)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .Take(MaxResults)
            .ToList();

        return Result.Success(result);
    }
}
