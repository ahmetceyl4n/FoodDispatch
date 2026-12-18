using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.AddMenuItem;

public sealed record AddMenuItemCommand(Guid RestaurantId, Guid ActorId, string Name, decimal Price, string Currency)
    : IRequest<Result<Guid>>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}

// HTTP gövdesi: restoran Id'si URL'den gelir, bu yüzden command'dan ayrı.
public sealed record AddMenuItemRequest(string Name, decimal Price, string Currency = "TRY");
