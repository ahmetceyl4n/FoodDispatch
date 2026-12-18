using Identity.Api.Infrastructure.Tokens;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Api.Features.Discovery;

// Doğrulayanların (gateway, servisler) public key'i bulması için iki standart adres (ADR-0016).
// ASP.NET Core'un JwtBearer'ı Authority verilince önce discovery belgesini okur, oradaki jwks_uri'den anahtarları alır
// ve önbellekte tutar; anahtar config'e kopyalanmaz.
internal static class DiscoveryEndpoints
{
    public static void MapDiscovery(this IEndpointRouteBuilder app)
    {
        // OpenID Connect discovery belgesinin JwtBearer'ın kullandığı alt kümesi.
        app.MapGet("/.well-known/openid-configuration", (HttpRequest request, IOptions<JwtOptions> options) =>
            Results.Ok(new Dictionary<string, object>
            {
                ["issuer"] = options.Value.Issuer,
                // Mutlak adres, isteğin geldiği adresten kurulur: Compose'da http://identity:8080, lokalde localhost.
                ["jwks_uri"] = $"{request.Scheme}://{request.Host}/.well-known/jwks.json",
                ["id_token_signing_alg_values_supported"] = new[] { SecurityAlgorithms.RsaSha256 },
            }));

        // JWKS: sadece public key (kty, n, e) ve kid. Birden fazla anahtar listelenebilir (key rotation).
        app.MapGet("/.well-known/jwks.json", (SigningKey key) =>
            Results.Ok(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = key.PublicJwk.Kty,
                        use = "sig",
                        alg = SecurityAlgorithms.RsaSha256,
                        kid = key.PublicJwk.Kid,
                        n = key.PublicJwk.N,
                        e = key.PublicJwk.E,
                    },
                },
            }));
    }
}
