using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Restaurant.Api.Features.GetRestaurant;
using Restaurant.Api.Features.ListRestaurantsForLocation;
using Xunit;

namespace Restaurant.IntegrationTests;

// İsim, konum ve arşiv endpoint'leri. Her test GET'i önce bir kez çağırır (cache dolar),
// değişiklikten sonraki GET yeni hali görüyorsa cache de silinmiş demektir.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantManagementTests(RestaurantApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient().AsOwner();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Eskişehir ve Bursa: diğer testlerin bölgeleriyle çakışmasın.
    private static readonly double[][] EskisehirZone = Square(minLat: 39.74, minLng: 30.48);
    private static readonly double[][] BursaZone = Square(minLat: 40.15, minLng: 29.02);

    [Fact]
    public async Task Rename_changes_name_seen_by_get()
    {
        var id = await CreateOpenRestaurantAsync();
        await GetAsync(id);

        (await _client.PutAsJsonAsync($"/restaurants/{id}/details", new { name = "  Yeni Isim  " }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetAsync(id)).Name.Should().Be("Yeni Isim");
    }

    [Fact]
    public async Task Rename_with_empty_name_returns_400()
    {
        var id = await CreateOpenRestaurantAsync();

        (await _client.PutAsJsonAsync($"/restaurants/{id}/details", new { name = "" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Relocate_moves_restaurant_to_new_zone()
    {
        var id = await CreateOpenRestaurantAsync();
        await GetAsync(id);

        (await _client.PutAsJsonAsync(
                $"/restaurants/{id}/location", new { latitude = 40.20, longitude = 29.07, deliveryZone = BursaZone }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListIdsAsync(40.20, 29.07)).Should().Contain(id);     // Bursa
        (await ListIdsAsync(39.79, 30.53)).Should().NotContain(id);  // eski yer, Eskişehir
        (await GetAsync(id)).DeliveryZone.Should().BeEquivalentTo(BursaZone, o => o.WithStrictOrdering());
    }

    [Fact]
    public async Task Relocate_with_location_outside_zone_returns_400_and_keeps_old_place()
    {
        var id = await CreateOpenRestaurantAsync();

        var response = await _client.PutAsJsonAsync(
            $"/restaurants/{id}/location", new { latitude = 39.79, longitude = 30.53, deliveryZone = BursaZone }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("Restaurant.LocationOutsideDeliveryZone");
        (await ListIdsAsync(39.79, 30.53)).Should().Contain(id);
    }

    [Fact]
    public async Task Archived_restaurant_disappears_from_list_cannot_open_and_comes_back_after_unarchive()
    {
        var id = await CreateOpenRestaurantAsync();
        await GetAsync(id);

        (await _client.PostAsync($"/restaurants/{id}/archive", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var archived = await GetAsync(id); // kayıt silinmedi, GET hâlâ buluyor
        archived.IsArchived.Should().BeTrue();
        archived.IsOpen.Should().BeFalse();
        (await ListIdsAsync(39.79, 30.53)).Should().NotContain(id);

        var open = await _client.PostAsync($"/restaurants/{id}/open", null, Ct);
        open.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await open.Content.ReadAsStringAsync(Ct)).Should().Contain("Restaurant.Archived");

        (await _client.PostAsync($"/restaurants/{id}/unarchive", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.PostAsync($"/restaurants/{id}/open", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListIdsAsync(39.79, 30.53)).Should().Contain(id);
    }

    [Fact]
    public async Task Archive_unknown_restaurant_returns_404()
    {
        (await _client.PostAsync($"/restaurants/{Guid.NewGuid()}/archive", null, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static double[][] Square(double minLat, double minLng) =>
    [
        [minLng, minLat], [minLng + 0.1, minLat], [minLng + 0.1, minLat + 0.1], [minLng, minLat + 0.1], [minLng, minLat],
    ];

    private sealed record IdResponse(Guid Id);

    // Eskişehir'de açık bir restoran.
    private async Task<Guid> CreateOpenRestaurantAsync()
    {
        var created = await _client.PostAsJsonAsync(
            "/restaurants", new { name = "Eskisehir Cibörek", latitude = 39.79, longitude = 30.53, deliveryZone = EskisehirZone }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;
        await _client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = "Ciborek", price = 120m }, Ct);
        (await _client.PostAsync($"/restaurants/{id}/open", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        return id;
    }

    private async Task<RestaurantResponse> GetAsync(Guid id) =>
        (await _client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct))!;

    private async Task<List<Guid>> ListIdsAsync(double lat, double lng) =>
        (await _client.GetFromJsonAsync<List<RestaurantSummaryResponse>>(
            FormattableString.Invariant($"/restaurants?lat={lat}&lng={lng}"), Ct))!
            .Select(r => r.Id)
            .ToList();
}
