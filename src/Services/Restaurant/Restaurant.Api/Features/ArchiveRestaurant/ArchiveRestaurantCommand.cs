using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.ArchiveRestaurant;

public sealed record ArchiveRestaurantCommand(Guid RestaurantId, Guid ActorId) : IRequest<Result>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}
