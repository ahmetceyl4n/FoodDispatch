using BuildingBlocks.Infrastructure.Http;
using MediatR;

namespace Identity.Api.Features.Login;

internal static class LoginEndpoint
{
    // POST /auth/login  { "email": "...", "password": "..." }  →  { accessToken, tokenType, expiresIn }
    public static void MapLogin(this RouteGroupBuilder group) =>
        group.MapPost("/login", async (LoginCommand command, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : result.ToProblem();
        });
}
