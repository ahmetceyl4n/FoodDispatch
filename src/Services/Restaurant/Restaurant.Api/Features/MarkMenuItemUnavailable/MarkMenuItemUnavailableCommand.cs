using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.MarkMenuItemUnavailable;

public sealed record MarkMenuItemUnavailableCommand(Guid RestaurantId, Guid ActorId, Guid MenuItemId) : IRequest<Result>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}
