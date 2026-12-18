using BuildingBlocks.Domain;
using MediatR;

namespace Identity.Api.Features.Login;

public sealed record LoginCommand(string Email, string Password) : IRequest<Result<LoginResponse>>;

// expiresIn saniye cinsinden (OAuth'taki token yanıtıyla aynı adlar).
public sealed record LoginResponse(string AccessToken, string TokenType, int ExpiresIn);
