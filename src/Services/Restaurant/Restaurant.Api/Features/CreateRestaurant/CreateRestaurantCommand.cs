using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.CreateRestaurant;

public sealed record CreateRestaurantCommand(string Name, double Latitude, double Longitude) : IRequest<Result<Guid>>;
