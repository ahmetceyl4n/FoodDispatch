using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Caching;

namespace Restaurant.Api.Features.AddMenuItem;

public sealed record AddMenuItemCommand(Guid RestaurantId, string Name, decimal Price, string Currency)
    : IRequest<Result<Guid>>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCacheKeys.ById(RestaurantId)];
}

// HTTP gövdesi: restoran Id'si URL'den gelir, bu yüzden command'dan ayrı.
public sealed record AddMenuItemRequest(string Name, decimal Price, string Currency = "TRY");
