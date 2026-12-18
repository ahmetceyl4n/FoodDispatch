using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Api.Infrastructure.Tokens;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

// Access token üretir. Token hiçbir yerde saklanmaz: imzalanır, istemciye verilir, unutulur.
internal sealed class TokenIssuer(SigningKey signingKey, IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(Guid userId, IEnumerable<string> roles)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(options.Value.LifetimeMinutes);

        // Kısa JWT claim adları ("sub", "role"); .NET'in uzun URI adları (ClaimTypes.Role) kullanılmaz.
        // E-posta bilerek yok: servislerin ihtiyacı kullanıcının id'si ve rolü; kişisel veri token'da gezmesin.
        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = userId.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(), // token'ın kendi kimliği (log, ileride iptal listesi)
            ["role"] = roles.ToArray(),
        };

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Value.Issuer,
            Audience = options.Value.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = claims,
            SigningCredentials = signingKey.Credentials,
        });

        return new AccessToken(token, expiresAt);
    }
}
