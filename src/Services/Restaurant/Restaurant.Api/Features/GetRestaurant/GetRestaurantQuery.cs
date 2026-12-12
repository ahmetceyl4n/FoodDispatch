using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.GetRestaurant;

public sealed record GetRestaurantQuery(Guid RestaurantId) : IRequest<Result<RestaurantResponse>>;

public sealed record RestaurantResponse(
    Guid Id,
    string Name,
    bool IsOpen,
    bool IsArchived,
    double Latitude,
    double Longitude,
    IReadOnlyList<double[]> DeliveryZone, // [boylam, enlem] çiftleri, istekteki formatla aynı
    IReadOnlyList<MenuItemResponse> Menu);

public sealed record MenuItemResponse(Guid Id, string Name, decimal Price, string Currency, bool IsAvailable);
