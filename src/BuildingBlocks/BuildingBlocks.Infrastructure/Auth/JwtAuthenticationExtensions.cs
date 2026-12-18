using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Infrastructure.Auth;

// Servislerin ortak JWT doğrulama kaydı (ADR-0015). Ayarlar config'teki "Jwt" bölümünden:
//   Authority             Identity servisinin adresi. Public key buradan bulunur: discovery → jwks_uri → anahtarlar.
//   Audience              Token'daki "aud" bu değer olmalı.
//   RequireHttpsMetadata  Discovery adresi https olmalı mı? İç ağda (Compose) http olduğu için orada false.
public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection("Jwt");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = jwt["Authority"];
                options.Audience = jwt["Audience"];
                options.RequireHttpsMetadata = jwt.GetValue("RequireHttpsMetadata", true);

                // Token'daki kısa adlar ("sub", "role") olduğu gibi kalsın; .NET'in uzun URI adlarına çevrilmesin.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "sub";
                options.TokenValidationParameters.RoleClaimType = "role"; // RequireRole(...) bu claim'e bakar
                // Issuer ayrıca yazılmaz: discovery belgesindeki "issuer" değeri beklenen issuer olur.
            });

        // Varsayılan kapalı: endpoint açıkça AllowAnonymous demiyorsa geçerli bir token ister.
        // Yeni eklenen bir endpoint'i korumayı unutmak böylece açık değil, 401 olur.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());

        return services;
    }
}
