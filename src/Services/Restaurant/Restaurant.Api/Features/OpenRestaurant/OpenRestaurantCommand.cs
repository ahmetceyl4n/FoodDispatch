using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.OpenRestaurant;

public sealed record OpenRestaurantCommand(Guid RestaurantId) : IRequest<Result>;
