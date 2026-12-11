using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.AddMenuItem;

public sealed record AddMenuItemCommand(Guid RestaurantId, string Name, decimal Price, string Currency)
    : IRequest<Result<Guid>>;

// HTTP gövdesi: restoran Id'si URL'den gelir, bu yüzden command'dan ayrı.
public sealed record AddMenuItemRequest(string Name, decimal Price, string Currency = "TRY");
