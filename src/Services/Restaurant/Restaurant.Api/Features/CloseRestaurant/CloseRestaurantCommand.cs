using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.CloseRestaurant;

public sealed record CloseRestaurantCommand(Guid RestaurantId) : IRequest<Result>;
