using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.CreateRestaurant;

// DeliveryZone: GeoJSON Polygon'un dış halkası gibi [boylam, enlem] çiftleri; ilk ve son nokta aynı (ADR-0011).
public sealed record CreateRestaurantCommand(
    string Name,
    double Latitude,
    double Longitude,
    IReadOnlyList<IReadOnlyList<double>> DeliveryZone) : IRequest<Result<Guid>>;
