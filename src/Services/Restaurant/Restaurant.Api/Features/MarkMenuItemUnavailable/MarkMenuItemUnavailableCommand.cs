using BuildingBlocks.Domain;
using MediatR;

namespace Restaurant.Api.Features.MarkMenuItemUnavailable;

public sealed record MarkMenuItemUnavailableCommand(Guid RestaurantId, Guid MenuItemId) : IRequest<Result>;
