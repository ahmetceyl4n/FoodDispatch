using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.ChangeMenuItemPrice;

public sealed record ChangeMenuItemPriceCommand(Guid RestaurantId, Guid MenuItemId, decimal Price, string Currency)
    : IRequest<Result>;

// HTTP gövdesi: Id'ler URL'den gelir.
public sealed record ChangeMenuItemPriceRequest(decimal Price, string Currency = "TRY");
