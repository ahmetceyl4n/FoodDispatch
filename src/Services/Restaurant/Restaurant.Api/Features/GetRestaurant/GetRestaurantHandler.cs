using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Restaurant.Api.Caching;
using Restaurant.Api.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.GetRestaurant;

// Okuma: aggregate yüklenmez, kural çalışmaz. Önce Redis'e bakılır (cache-aside, ADR-0010);
// yoksa doğrudan DTO'ya sorgulanır (AsNoTracking + Select) ve sonuç cache'e yazılır.
internal sealed class GetRestaurantHandler(
    RestaurantDbContext db, IDistributedCache cache, ILogger<GetRestaurantHandler> logger)
    : IRequestHandler<GetRestaurantQuery, Result<RestaurantResponse>>
{
    // Asıl tazelik silmeyle sağlanır; bu süre sadece silme kaçarsa diye yedek.
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(10);

    public async Task<Result<RestaurantResponse>> Handle(GetRestaurantQuery query, CancellationToken cancellationToken)
    {
        var response = await cache.GetOrCreateAsync(
            RestaurantCacheKeys.ById(query.RestaurantId),
            ct => LoadFromDatabaseAsync(query.RestaurantId, ct),
            CacheExpiration,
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
                r.Location.Latitude,
                r.Location.Longitude,
                r.Menu
                    .OrderBy(i => i.Name)
                    .Select(i => new MenuItemResponse(i.Id, i.Name, i.Price.Amount, i.Price.Currency, i.IsAvailable))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
}
