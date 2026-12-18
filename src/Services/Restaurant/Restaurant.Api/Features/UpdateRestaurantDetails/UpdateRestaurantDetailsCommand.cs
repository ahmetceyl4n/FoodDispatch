using BuildingBlocks.Domain;
using BuildingBlocks.Infrastructure.Caching;
using MediatR;
using Restaurant.Api.Infrastructure.Caching;

namespace Restaurant.Api.Features.UpdateRestaurantDetails;

public sealed record UpdateRestaurantDetailsCommand(Guid RestaurantId, Guid ActorId, string Name) : IRequest<Result>, IInvalidatesCache
{
    public IEnumerable<string> CacheKeys => [RestaurantCache.ById(RestaurantId)];
}

// HTTP gövdesi. Kuralı olmayan profil bilgileri burada toplanır; ileride açıklama, telefon vb. eklenir.
public sealed record UpdateRestaurantDetailsRequest(string Name);
