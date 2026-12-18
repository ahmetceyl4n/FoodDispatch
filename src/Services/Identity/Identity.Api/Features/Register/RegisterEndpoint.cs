using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Identity.Api.Features.Register;

internal static class RegisterEndpoint
{
    // POST /auth/register  { "email": "...", "password": "..." }
    public static void MapRegister(this RouteGroupBuilder group) =>
        group.MapPost("/register", async (RegisterCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess
                ? Results.Created((string?)null, new { id = result.Value })
                : result.ToProblem();
        });
}
