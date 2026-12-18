using Identity.Api.Features.Discovery;
using Identity.Api.Features.Login;
using Identity.Api.Features.Register;

namespace Identity.Api.Features;

internal static class AuthEndpoints
{
    public static void MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        // Gateway'den açılan yollar.
        var auth = app.MapGroup("/auth");
        auth.MapRegister();
        auth.MapLogin();

        // Sadece iç ağdan (gateway ve servisler) okunur; gateway'de route'u yok.
        app.MapDiscovery();
    }
}
