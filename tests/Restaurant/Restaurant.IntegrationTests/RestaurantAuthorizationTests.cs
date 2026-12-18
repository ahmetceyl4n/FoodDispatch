using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Restaurant.IntegrationTests;

// Kimlik doğrulama, rol (ADR-0015) ve sahiplik (ADR-0017) kontrolleri, HTTP üzerinden uçtan uca.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantAuthorizationTests(RestaurantApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object NewRestaurant() =>
        new { name = "Yetki Testi", latitude = 41.0, longitude = 29.05, deliveryZone = TestZones.KadikoyRing };

    [Fact]
    public async Task Reading_restaurants_needs_no_token()
    {
        using var anonymous = factory.CreateClient();

        var response = await anonymous.GetAsync("/restaurants?lat=41.0&lng=29.05", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Writing_without_a_token_returns_401()
    {
        using var anonymous = factory.CreateClient();

        var response = await anonymous.PostAsJsonAsync("/restaurants", NewRestaurant(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_customer_cannot_create_a_restaurant()
    {
        using var customer = factory.CreateClient().AsUser(Guid.NewGuid(), "customer");

        var response = await customer.PostAsJsonAsync("/restaurants", NewRestaurant(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_token_signed_with_another_key_is_rejected()
    {
        // Doğru issuer, audience ve rol; ama uygulamanın tanımadığı bir anahtarla imzalı.
        using var otherKey = RSA.Create(2048);
        var forged = TestAuth.CreateToken(Guid.NewGuid(), new RsaSecurityKey(otherKey), "restaurant-owner");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);

        var response = await client.PostAsJsonAsync("/restaurants", NewRestaurant(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record IdResponse(Guid Id);

    private static async Task<Guid> CreateRestaurantAsAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/restaurants", body, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;
    }

    [Fact]
    public async Task The_restaurant_belongs_to_the_user_in_the_token()
    {
        var ownerId = Guid.NewGuid();
        using var owner = factory.CreateClient().AsUser(ownerId, "restaurant-owner");

        var id = await CreateRestaurantAsAsync(owner, NewRestaurant());

        await using var db = factory.CreateDbContext();
        (await db.Restaurants.SingleAsync(r => r.Id == id, Ct)).OwnerId.Should().Be(ownerId);
    }

    [Fact]
    public async Task The_owner_cannot_be_set_from_the_request_body()
    {
        // Gövdeye başka birinin id'si yazılsa bile sahip token'dan gelir.
        var ownerId = Guid.NewGuid();
        using var owner = factory.CreateClient().AsUser(ownerId, "restaurant-owner");
        var body = new { ownerId = Guid.NewGuid(), name = "Gövde Testi", latitude = 41.0, longitude = 29.05, deliveryZone = TestZones.KadikoyRing };

        var id = await CreateRestaurantAsAsync(owner, body);

        await using var db = factory.CreateDbContext();
        (await db.Restaurants.SingleAsync(r => r.Id == id, Ct)).OwnerId.Should().Be(ownerId);
    }

    [Fact]
    public async Task Another_owner_cannot_change_the_restaurant()
    {
        using var owner = factory.CreateClient().AsUser(Guid.NewGuid(), "restaurant-owner");
        using var otherOwner = factory.CreateClient().AsUser(Guid.NewGuid(), "restaurant-owner");
        var id = await CreateRestaurantAsAsync(owner, NewRestaurant());

        var response = await otherOwner.PutAsJsonAsync($"/restaurants/{id}/details", new { name = "Ele Geçirildi" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!.Extensions["code"]!.ToString()
            .Should().Be("Restaurant.NotOwner");
    }

    [Fact]
    public async Task The_owner_can_change_their_restaurant()
    {
        using var owner = factory.CreateClient().AsUser(Guid.NewGuid(), "restaurant-owner");
        var id = await CreateRestaurantAsAsync(owner, NewRestaurant());

        var response = await owner.PutAsJsonAsync($"/restaurants/{id}/details", new { name = "Yeni Ad" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
