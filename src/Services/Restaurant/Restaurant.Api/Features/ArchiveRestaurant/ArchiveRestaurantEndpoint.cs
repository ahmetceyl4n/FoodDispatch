using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Restaurant.Api.Features.ArchiveRestaurant;

// Soft delete (ADR-0012): DELETE değil, durum değişikliği; kayıt silinmez.
internal static class ArchiveRestaurantEndpoint
{
    public static void MapArchiveRestaurant(this RouteGroupBuilder group) =>
        group.MapPost("/{restaurantId:guid}/archive", async (Guid restaurantId, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new ArchiveRestaurantCommand(restaurantId, user.GetUserId()), ct);
            return result.IsSuccess ? Results.NoContent() : result.ToProblem();
        });
}
