using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Restaurant.Api.Features.GetRestaurant;
using Restaurant.Api.Features.ListRestaurantsForLocation;
using Xunit;

namespace Restaurant.IntegrationTests;

// Diğer testler de aynı veritabanına Kadıköy'de restoran ekliyor. Bu testler her biri kendi
// uzak bölgesini kullanır ve sadece kendi oluşturduğu restoranlara bakar.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantListTests(RestaurantApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient().AsOwner();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Customer_inside_zone_sees_open_restaurant_customer_outside_does_not()
    {
        var zone = Square(minLat: 39.90, minLng: 32.80); // Ankara
        var id = await CreateRestaurantAsync("Ankara Kebap", 39.95, 32.85, zone, open: true);

        (await ListAsync(39.92, 32.82)).Select(r => r.Id).Should().Contain(id);
        (await ListAsync(39.99, 32.95)).Select(r => r.Id).Should().NotContain(id); // karenin dışı
    }

    [Fact]
    public async Task Closed_restaurant_is_not_listed()
    {
        var zone = Square(minLat: 38.40, minLng: 27.10); // İzmir
        var id = await CreateRestaurantAsync("Kapali Lokanta", 38.45, 27.15, zone, open: false);

        (await ListAsync(38.45, 27.15)).Select(r => r.Id).Should().NotContain(id);
    }

    [Fact]
    public async Task Restaurants_are_ordered_by_distance_with_meters()
    {
        var zone = Square(minLat: 36.85, minLng: 30.65); // Antalya; iki restoran da aynı bölgeye teslim ediyor
        var far = await CreateRestaurantAsync("Uzak", 36.94, 30.74, zone, open: true);
        var near = await CreateRestaurantAsync("Yakin", 36.86, 30.66, zone, open: true);

        var list = (await ListAsync(36.855, 30.655)).Where(r => r.Id == near || r.Id == far).ToList();

        list.Select(r => r.Id).Should().Equal(near, far);
        list[0].DistanceMeters.Should().BeInRange(500, 1000);   // ~700 m
        list[1].DistanceMeters.Should().BeInRange(11000, 13000); // ~12 km
    }

    [Fact]
    public async Task Invalid_coordinates_return_400()
    {
        var response = await _client.GetAsync("/restaurants?lat=95&lng=29", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Missing_coordinates_return_400_not_500()
    {
        var response = await _client.GetAsync("/restaurants?lat=41", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Get_returns_delivery_zone_in_request_format()
    {
        var zone = Square(minLat: 37.00, minLng: 35.30); // Adana
        var id = await CreateRestaurantAsync("Adana Ocakbasi", 37.05, 35.35, zone, open: false);

        var restaurant = await _client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct);

        restaurant!.DeliveryZone.Should().BeEquivalentTo(zone, o => o.WithStrictOrdering());
    }

    // 0.1° kare (~11 km × ~9 km), [boylam, enlem] çiftleri, kapalı halka.
    private static double[][] Square(double minLat, double minLng) =>
    [
        [minLng, minLat], [minLng + 0.1, minLat], [minLng + 0.1, minLat + 0.1], [minLng, minLat + 0.1], [minLng, minLat],
    ];

    private sealed record IdResponse(Guid Id);

    private async Task<Guid> CreateRestaurantAsync(string name, double lat, double lng, double[][] zone, bool open)
    {
        var created = await _client.PostAsJsonAsync(
            "/restaurants", new { name, latitude = lat, longitude = lng, deliveryZone = zone }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;

        if (open)
        {
            await _client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = "Corba", price = 80m }, Ct);
            (await _client.PostAsync($"/restaurants/{id}/open", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        return id;
    }

    private async Task<List<RestaurantSummaryResponse>> ListAsync(double lat, double lng)
    {
        var response = await _client.GetAsync(
            FormattableString.Invariant($"/restaurants?lat={lat}&lng={lng}"), Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<RestaurantSummaryResponse>>(Ct))!;
    }
}
