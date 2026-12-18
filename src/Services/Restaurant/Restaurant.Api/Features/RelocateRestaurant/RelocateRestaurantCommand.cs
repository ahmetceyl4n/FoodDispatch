using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.RelocateRestaurant;

public sealed record RelocateRestaurantCommand(
    Guid RestaurantId,
    Guid ActorId,
    double Latitude,
    double Longitude,
    IReadOnlyList<IReadOnlyList<double>> DeliveryZone) : IRequest<Result>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}

// HTTP gövdesi: konum ve bölge birlikte gelir (aggregate'teki kural ikisine birden bakar).
public sealed record RelocateRestaurantRequest(double Latitude, double Longitude, IReadOnlyList<IReadOnlyList<double>> DeliveryZone);
