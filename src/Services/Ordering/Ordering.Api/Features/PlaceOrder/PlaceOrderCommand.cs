using BuildingBlocks.Domain;
using MediatR;

namespace Ordering.Api.Features.PlaceOrder;

// İstemci fiyat ve ürün adı göndermez: onları handler Restaurant'tan alır (ADR-0005, ADR-0019).
public sealed record PlaceOrderCommand(
    Guid CustomerId,
    Guid RestaurantId,
    IReadOnlyList<PlaceOrderItem> Items,
    string AddressText,
    double Latitude,
    double Longitude) : IRequest<Result<Guid>>;

public sealed record PlaceOrderItem(Guid MenuItemId, int Quantity);

// HTTP gövdesi: müşteri Id'si gövdeden değil token'dan gelir, bu yüzden command'dan ayrı.
public sealed record PlaceOrderRequest(Guid RestaurantId, IReadOnlyList<PlaceOrderItem> Items, DeliveryAddressRequest Address);

public sealed record DeliveryAddressRequest(string Text, double Latitude, double Longitude);
