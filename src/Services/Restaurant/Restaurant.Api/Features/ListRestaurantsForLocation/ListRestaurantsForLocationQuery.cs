using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.ListRestaurantsForLocation;

// "Bu konuma teslimat yapan açık restoranlar", yakından uzağa.
public sealed record ListRestaurantsForLocationQuery(double Latitude, double Longitude)
    : IRequest<Result<IReadOnlyList<RestaurantSummaryResponse>>>;

public sealed record RestaurantSummaryResponse(Guid Id, string Name, double Latitude, double Longitude, int DistanceMeters);
