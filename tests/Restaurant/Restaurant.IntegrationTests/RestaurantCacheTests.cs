using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Infrastructure.Caching;
using Restaurant.Api.Features.GetRestaurant;
using Xunit;

namespace Restaurant.IntegrationTests;

// ADR-0010: değişince silme ve Redis çökünce Postgres'e düşme.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantCacheTests(RestaurantApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record IdResponse(Guid Id);

    private static async Task<Guid> CreateOpenRestaurantAsync(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/restaurants", new { name = "Pideci", latitude = 41.0, longitude = 29.05, deliveryZone = TestZones.KadikoyRing }, Ct);
        var id = (await created.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;
        await client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = "Pide", price = 150m }, Ct);
        (await client.PostAsync($"/restaurants/{id}/open", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        return id;
    }

    [Fact]
    public async Task Get_puts_restaurant_in_cache()
    {
        var client = factory.CreateClient().AsOwner();
        var id = await CreateOpenRestaurantAsync(client);
        var cache = factory.Services.GetRequiredService<IDistributedCache>();

        await client.GetAsync($"/restaurants/{id}", Ct);

        (await cache.GetAsync(RestaurantCache.ById(id), Ct)).Should().NotBeNull();
    }

    [Fact]
    public async Task Closing_removes_cached_copy_so_next_get_sees_closed()
    {
        var client = factory.CreateClient().AsOwner();
        var id = await CreateOpenRestaurantAsync(client);

        // Cache'e "AÇIK" olarak girer.
        (await client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct))!.IsOpen.Should().BeTrue();

        await client.PostAsync($"/restaurants/{id}/close", null, Ct);

        // Silme olmasaydı burada 10 dakika boyunca "AÇIK" dönerdi.
        (await client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct))!.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task When_redis_is_unreachable_reads_and_writes_still_work()
    {
        // Aynı uygulama, ama Redis adresi kimsenin dinlemediği bir port.
        await using var withoutRedis = factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Redis", "localhost:1"));
        var client = withoutRedis.CreateClient().AsOwner();

        var id = await CreateOpenRestaurantAsync(client);
        (await client.PostAsync($"/restaurants/{id}/close", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await client.GetAsync($"/restaurants/{id}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<RestaurantResponse>(Ct))!.IsOpen.Should().BeFalse();
    }
}
