using BuildingBlocks.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Persistence;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Features.GetRestaurant;

// Okuma: aggregate yüklenmez, kural çalışmaz. Doğrudan DTO'ya sorgulanır (AsNoTracking + Select).
internal sealed class GetRestaurantHandler(RestaurantDbContext db)
    : IRequestHandler<GetRestaurantQuery, Result<RestaurantResponse>>
{
    public async Task<Result<RestaurantResponse>> Handle(GetRestaurantQuery query, CancellationToken cancellationToken)
    {
        var response = await db.Restaurants
            .AsNoTracking()
            .Where(r => r.Id == query.RestaurantId)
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

        return response is null
            ? Result.Failure<RestaurantResponse>(RestaurantErrors.RestaurantNotFound)
            : Result.Success(response);
    }
}
