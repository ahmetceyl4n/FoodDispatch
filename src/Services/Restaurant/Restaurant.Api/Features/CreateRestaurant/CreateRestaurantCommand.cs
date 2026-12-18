using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.CreateRestaurant;

// OwnerId: isteği yapan kullanıcı (token'daki "sub"); restoranın sahibi olur (ADR-0017).
// DeliveryZone: GeoJSON Polygon'un dış halkası gibi [boylam, enlem] çiftleri; ilk ve son nokta aynı (ADR-0011).
public sealed record CreateRestaurantCommand(
    Guid OwnerId,
    string Name,
    double Latitude,
    double Longitude,
    IReadOnlyList<IReadOnlyList<double>> DeliveryZone) : IRequest<Result<Guid>>;

// HTTP gövdesi. Sahip gövdeden değil token'dan gelir: istemci başkası adına restoran açamasın.
public sealed record CreateRestaurantRequest(
    string Name,
    double Latitude,
    double Longitude,
    IReadOnlyList<IReadOnlyList<double>> DeliveryZone);
