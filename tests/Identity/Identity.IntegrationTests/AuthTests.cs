using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Identity.IntegrationTests;

[Collection(IdentityApiTestGroup.Name)]
public sealed class AuthTests(IdentityApiFactory factory)
{
    private const string Password = "correct-horse-battery";
    private readonly HttpClient _client = factory.CreateClient();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@test.local";

    [Fact]
    public async Task Registered_customer_gets_a_token_that_verifies_with_the_published_key()
    {
        var email = NewEmail();
        var register = await _client.PostAsJsonAsync("/auth/register", new { email, password = Password }, TestContext.Current.CancellationToken);
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        var userId = (await register.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetGuid();

        var token = await LoginAsync(email, Password);

        // Doğrulayan taraf gibi davran: anahtarı discovery → JWKS yolundan al, imzayı ve süreyi kontrol et.
        var discovery = await _client.GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", TestContext.Current.CancellationToken);
        var jwks = new JsonWebKeySet(await _client.GetStringAsync(discovery.GetProperty("jwks_uri").GetString(), TestContext.Current.CancellationToken));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = discovery.GetProperty("issuer").GetString(),
            ValidAudience = "fooddispatch-api",
            IssuerSigningKeys = jwks.GetSigningKeys(),
        });

        result.IsValid.Should().BeTrue(result.Exception?.Message);
        result.Claims["sub"].Should().Be(userId.ToString());
        result.Claims["role"].Should().Be("customer");
        ((JsonWebToken)result.SecurityToken).Alg.Should().Be(SecurityAlgorithms.RsaSha256);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var token = await LoginAsync(email, Password);

        // Başka bir RSA anahtarı: imza tutmamalı. Ortak secret olmadığı için JWKS'i bilen biri token üretemez.
        using var otherRsa = System.Security.Cryptography.RSA.Create(2048);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            IssuerSigningKey = new RsaSecurityKey(otherRsa.ExportParameters(false)),
        });

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Registering_the_same_email_twice_returns_409()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var second = await _client.PostAsJsonAsync("/auth/register", new { email, password = Password }, TestContext.Current.CancellationToken);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Short_password_returns_400()
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email = NewEmail(), password = "kisa" }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_return_the_same_401()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var wrongPassword = await _client.PostAsJsonAsync("/auth/login", new { email, password = "wrong-password" }, TestContext.Current.CancellationToken);
        var unknownEmail = await _client.PostAsJsonAsync("/auth/login", new { email = NewEmail(), password = Password }, TestContext.Current.CancellationToken);

        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        // Aynı kod ve mesaj: yanıta bakarak e-postanın kayıtlı olup olmadığı anlaşılmamalı (traceId her istekte farklı).
        var first = await wrongPassword.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var second = await unknownEmail.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        first.GetProperty("code").GetString().Should().Be("Identity.InvalidCredentials");
        second.GetProperty("code").GetString().Should().Be("Identity.InvalidCredentials");
        first.GetProperty("title").GetString().Should().Be(second.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Account_is_locked_after_five_wrong_passwords()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        for (var i = 0; i < 5; i++)
            await _client.PostAsJsonAsync("/auth/login", new { email, password = "wrong-password" }, TestContext.Current.CancellationToken);

        // Doğru şifre bile kilit süresince reddedilir.
        var correct = await _client.PostAsJsonAsync("/auth/login", new { email, password = Password }, TestContext.Current.CancellationToken);
        correct.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task RegisterAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/auth/register", new { email, password = Password }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync("/auth/login", new { email, password }, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        body.GetProperty("tokenType").GetString().Should().Be("Bearer");
        return body.GetProperty("accessToken").GetString()!;
    }
}
