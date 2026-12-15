using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.MarkMenuItemAvailable;

public sealed record MarkMenuItemAvailableCommand(Guid RestaurantId, Guid MenuItemId) : IRequest<Result>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}
