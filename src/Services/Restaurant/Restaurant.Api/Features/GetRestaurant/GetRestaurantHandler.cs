using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Restaurant.Api.Infrastructure.Caching;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Api.Spatial;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.GetRestaurant;

// Okuma: aggregate yüklenmez, kural çalışmaz. Önce Redis'e bakılır (cache-aside, ADR-0010);
// yoksa doğrudan DTO'ya sorgulanır (AsNoTracking + Select) ve sonuç cache'e yazılır.
internal sealed class GetRestaurantHandler(
    RestaurantDbContext db, IDistributedCache cache, ILogger<GetRestaurantHandler> logger)
    : IRequestHandler<GetRestaurantQuery, Result<RestaurantResponse>>
{
    public async Task<Result<RestaurantResponse>> Handle(GetRestaurantQuery query, CancellationToken cancellationToken)
    {
        var response = await cache.GetOrCreateAsync(
            RestaurantCache.ById(query.RestaurantId),
            ct => LoadFromDatabaseAsync(query.RestaurantId, ct),
            RestaurantCache.Expiration,
            logger,
            cancellationToken);

        // Bulunamayan restoran cache'lenmez: biri az sonra o Id ile oluşturursa hemen görünsün.
        return response is null
            ? Result.Failure<RestaurantResponse>(RestaurantErrors.RestaurantNotFound)
            : Result.Success(response);
    }

    private Task<RestaurantResponse?> LoadFromDatabaseAsync(Guid restaurantId, CancellationToken cancellationToken) =>
        db.Restaurants
            .AsNoTracking()
            .Where(r => r.Id == restaurantId)
            .Select(r => new RestaurantResponse(
                r.Id,
                r.Name,
                r.IsOpen,
                r.IsArchived,
                r.Location.Y, // enlem (ST_Y)
                r.Location.X, // boylam (ST_X)
                Wgs84.ToRing(r.DeliveryZone), // poligon okunur, çeviri C#'ta yapılır
                r.Menu
                    .OrderBy(i => i.Name)
                    .Select(i => new MenuItemResponse(i.Id, i.Name, i.Price.Amount, i.Price.Currency, i.IsAvailable))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
}
