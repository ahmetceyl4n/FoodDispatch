using BuildingBlocks.Domain;
using Identity.Api.Infrastructure.Tokens;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Identity.Api.Features.Login;

internal sealed class LoginHandler(UserManager<IdentityUser<Guid>> users, TokenIssuer tokens, TimeProvider clock)
    : IRequestHandler<LoginCommand, Result<LoginResponse>>
{
    // Kullanıcı yok, şifre yanlış ya da hesap kilitli: hepsi aynı hata. Farklı mesaj, hangi e-postaların
    // kayıtlı olduğunu dışarı sızdırırdı (user enumeration).
    private static readonly Error InvalidCredentials =
        Error.Unauthorized("Identity.InvalidCredentials", "E-posta veya şifre hatalı.");

    public async Task<Result<LoginResponse>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(command.Email);
        if (user is null)
            return Result.Failure<LoginResponse>(InvalidCredentials);

        // Kaba kuvvet denemesine karşı: art arda yanlış şifreden sonra hesap bir süre kilitlenir (ayarlar Program.cs'te).
        if (await users.IsLockedOutAsync(user))
            return Result.Failure<LoginResponse>(InvalidCredentials);

        if (!await users.CheckPasswordAsync(user, command.Password))
        {
            await users.AccessFailedAsync(user); // sayaç sınıra ulaşınca kilit başlar
            return Result.Failure<LoginResponse>(InvalidCredentials);
        }

        await users.ResetAccessFailedCountAsync(user);

        var roles = await users.GetRolesAsync(user);
        var token = tokens.Issue(user.Id, roles);
        var expiresIn = (int)(token.ExpiresAt - clock.GetUtcNow()).TotalSeconds;

        return Result.Success(new LoginResponse(token.Value, "Bearer", expiresIn));
    }
}
