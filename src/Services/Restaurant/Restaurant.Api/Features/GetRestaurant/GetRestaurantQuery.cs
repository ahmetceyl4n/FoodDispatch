using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.GetRestaurant;

public sealed record GetRestaurantQuery(Guid RestaurantId) : IRequest<Result<RestaurantResponse>>;

public sealed record RestaurantResponse(
    Guid Id, string Name, bool IsOpen, double Latitude, double Longitude, IReadOnlyList<MenuItemResponse> Menu);

public sealed record MenuItemResponse(Guid Id, string Name, decimal Price, string Currency, bool IsAvailable);
