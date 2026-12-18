using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.ChangeMenuItemPrice;

public sealed record ChangeMenuItemPriceCommand(Guid RestaurantId, Guid ActorId, Guid MenuItemId, decimal Price, string Currency)
    : IRequest<Result>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}

// HTTP gövdesi: Id'ler URL'den gelir.
public sealed record ChangeMenuItemPriceRequest(decimal Price, string Currency = "TRY");
