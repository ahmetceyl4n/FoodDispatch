using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.SearchRestaurants;

// "Bu konuma teslimat yapan açık restoranlar arasında Q'ya uyanlar." Elasticsearch'ten okur (ADR-0013).
// Q boşsa: aynı filtre, en yakından uzağa. Konum zorunlu; konumsuz arama teslimat bölgesini kontrol edemez.
public sealed record SearchRestaurantsQuery(string? Q, double Latitude, double Longitude, int Page, int PageSize)
    : IRequest<Result<SearchRestaurantsResponse>>;

public sealed record SearchRestaurantsResponse(IReadOnlyList<RestaurantSearchResult> Items, long Total, int Page, int PageSize);

public sealed record RestaurantSearchResult(Guid Id, string Name, double Latitude, double Longitude, int DistanceMeters);
