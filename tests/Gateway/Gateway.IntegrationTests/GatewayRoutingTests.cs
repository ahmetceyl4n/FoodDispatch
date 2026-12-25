using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Gateway.IntegrationTests;

// Gateway'in iki işi (ADR-0015): isteği doğru servise iletmek ve geçersiz token'lı yazmayı servise göndermeden kesmek.
[Collection(GatewayTestGroup.Name)]
public sealed class GatewayRoutingTests(GatewayFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Token(SecurityKey signingKey) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = GatewayFactory.Issuer,
            Audience = GatewayFactory.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = "restaurant-owner" },
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
        });

    private HttpClient ClientWithToken(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Reads_are_forwarded_without_a_token()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/restaurants?lat=41&lng=29", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<EchoResponse>(Ct))!.Path.Should().Be("/restaurants");
    }

    [Fact]
    public async Task Writes_without_a_token_are_rejected_before_reaching_the_service()
    {
        using var client = factory.CreateClient();
        var hitsBefore = factory.BackendHits;

        var response = await client.PostAsync("/restaurants", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        factory.BackendHits.Should().Be(hitsBefore); // servise hiç gitmedi
    }

    [Fact]
    public async Task Writes_with_a_token_signed_by_another_key_are_rejected()
    {
        using var otherKey = RSA.Create(2048);
        using var client = ClientWithToken(Token(new RsaSecurityKey(otherKey)));

        var response = await client.PostAsync("/restaurants", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Writes_with_a_valid_token_are_forwarded_with_the_authorization_header()
    {
        // Servis token'ı kendisi tekrar doğrular; bu yüzden header olduğu gibi gitmeli.
        var token = Token(GatewayFactory.Key);
        using var client = ClientWithToken(token);

        var response = await client.PostAsync("/restaurants/abc/open", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var echo = (await response.Content.ReadFromJsonAsync<EchoResponse>(Ct))!;
        echo.Method.Should().Be("POST");
        echo.Path.Should().Be("/restaurants/abc/open");
        echo.Authorization.Should().Be($"Bearer {token}");
    }

    [Fact]
    public async Task Auth_routes_are_open_so_users_can_log_in()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/auth/login", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<EchoResponse>(Ct))!.Path.Should().Be("/auth/login");
    }

    [Fact]
    public async Task Order_reads_need_a_token_too()
    {
        // Restoranların aksine siparişler kişiye özel: okumak da giriş ister.
        using var client = factory.CreateClient();
        var hitsBefore = factory.BackendHits;

        var response = await client.GetAsync("/orders", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        factory.BackendHits.Should().Be(hitsBefore);
    }

    [Fact]
    public async Task Orders_with_a_valid_token_are_forwarded()
    {
        using var client = ClientWithToken(Token(GatewayFactory.Key));

        var response = await client.PostAsync("/orders", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<EchoResponse>(Ct))!.Path.Should().Be("/orders");
    }

    [Fact]
    public async Task Unknown_paths_are_not_forwarded()
    {
        using var client = factory.CreateClient();
        var hitsBefore = factory.BackendHits;

        var response = await client.GetAsync("/couriers", Ct); // kurye servisi Aşama 4'te gelecek

        // Eşleşen route yok. Fallback policy endpoint'i olmayan isteğe de uygulanır: anonim istemci 401 alır,
        // gateway'in hangi yolları bildiğini öğrenemez. İstek hiçbir servise gitmez.
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        factory.BackendHits.Should().Be(hitsBefore);
    }

    [Fact]
    public async Task Health_endpoint_needs_no_token()
    {
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/live", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
