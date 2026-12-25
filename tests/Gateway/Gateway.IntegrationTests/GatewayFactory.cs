using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Gateway.IntegrationTests;

// Gerçek gateway (Program.cs + appsettings.json'daki route'lar), arkasında sahte bir servis.
// Sahte servis gelen isteği olduğu gibi geri yazar: testler gateway'in neyi ilettiğini, neyi kestiğini görür.
public sealed class GatewayFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Issuer = "test-identity";
    public const string Audience = "fooddispatch-api"; // gateway'in appsettings.json'daki değeri

    internal static readonly RsaSecurityKey Key = new(RSA.Create(2048)) { KeyId = "test-key" };

    private WebApplication? _backend;
    private string _backendUrl = string.Empty;

    // Sahte servise ulaşan istek sayısı: gateway'in kestiği istek buraya hiç gelmemeli.
    public int BackendHits => _hits;
    private int _hits;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0"); // boş bir port
        _backend = builder.Build();
        _backend.Run(async context =>
        {
            Interlocked.Increment(ref _hits);
            await context.Response.WriteAsJsonAsync(new EchoResponse(
                context.Request.Method,
                context.Request.Path,
                context.Request.Headers.Authorization.ToString()));
        });
        await _backend.StartAsync();

        _backendUrl = _backend.Urls.First(); // port 0 verildiği için gerçek adres başladıktan sonra belli olur
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Bütün cluster'lar sahte servise gider; aktif health check kapatılır (sahte serviste /health/ready yok).
        foreach (var cluster in new[] { "restaurant", "identity", "ordering" })
        {
            builder.UseSetting($"ReverseProxy:Clusters:{cluster}:Destinations:primary:Address", _backendUrl);
            builder.UseSetting($"ReverseProxy:Clusters:{cluster}:HealthCheck:Active:Enabled", "false");
        }

        // Identity servisi yok: public key discovery yerine doğrudan verilir.
        builder.ConfigureTestServices(services =>
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(Key);
                options.Configuration = configuration;
            }));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_backend is not null)
            await _backend.DisposeAsync();
    }
}

public sealed record EchoResponse(string Method, string Path, string Authorization);

[CollectionDefinition(Name)]
public sealed class GatewayTestGroup : ICollectionFixture<GatewayFactory>
{
    public const string Name = "Gateway";
}
