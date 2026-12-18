using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Restaurant.IntegrationTests;

// Testlerde Identity servisi çalışmaz. Onun yerine test kendi RSA anahtarıyla token üretir;
// uygulama da public key'i discovery'den almak yerine bu anahtarı kullanır.
// Doğrulama kodu aynı kalır: imza, issuer, audience, süre ve rol gerçekten kontrol edilir.
internal static class TestAuth
{
    public const string Issuer = "test-identity";
    public const string Audience = "fooddispatch-api"; // uygulamanın appsettings.json'daki değeri

    public static readonly Guid OwnerId = Guid.Parse("7a1f2c4e-0000-4000-8000-000000000001");

    private static readonly RsaSecurityKey Key = new(RSA.Create(2048)) { KeyId = "test-key" };

    // Uygulamanın JWT ayarını test anahtarına çevirir. Configuration verilince JwtBearer discovery'ye hiç gitmez.
    public static void UseTestJwt(IServiceCollection services) =>
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(Key);
            options.Configuration = configuration;
        });

    public static string CreateToken(Guid userId, params string[] roles) =>
        CreateToken(userId, Key, roles);

    // Başka bir anahtarla imzalanmış token: "imza tutmuyor" senaryosu için.
    public static string CreateToken(Guid userId, SecurityKey signingKey, params string[] roles) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = userId.ToString(),
                ["role"] = roles,
            },
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
        });

    public static HttpClient AsUser(this HttpClient client, Guid userId, params string[] roles)
    {
        ArgumentNullException.ThrowIfNull(client);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(userId, roles));
        return client;
    }

    // Testlerin çoğu restoranı yöneten kişi olarak çalışır.
    public static HttpClient AsOwner(this HttpClient client) => client.AsUser(OwnerId, "restaurant-owner");
}
