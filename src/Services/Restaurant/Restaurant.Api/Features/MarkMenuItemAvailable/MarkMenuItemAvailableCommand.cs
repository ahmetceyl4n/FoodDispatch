using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.MarkMenuItemAvailable;

public sealed record MarkMenuItemAvailableCommand(Guid RestaurantId, Guid MenuItemId) : IRequest<Result>;
