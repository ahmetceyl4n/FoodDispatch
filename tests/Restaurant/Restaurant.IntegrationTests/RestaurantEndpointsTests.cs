using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Features.GetRestaurant;
using Xunit;

namespace Restaurant.IntegrationTests;

[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantEndpointsTests(RestaurantApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient().AsOwner();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record IdResponse(Guid Id);

    private async Task<Guid> CreateRestaurantAsync(string name = "Kofteci")
    {
        var response = await _client.PostAsJsonAsync(
            "/restaurants", new { name, latitude = 40.99, longitude = 29.03, deliveryZone = TestZones.KadikoyRing }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;
    }

    [Fact]
    public async Task Create_add_item_open_then_get_returns_open_restaurant_with_menu()
    {
        var id = await CreateRestaurantAsync("Köfteci");

        (await _client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = "Lahmacun", price = 100m }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        (await _client.PostAsync($"/restaurants/{id}/open", null, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var restaurant = await _client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct);

        restaurant!.Name.Should().Be("Köfteci");
        restaurant.IsOpen.Should().BeTrue();
        restaurant.Menu.Should().ContainSingle()
            .Which.Should().Match<MenuItemResponse>(i => i.Name == "Lahmacun" && i.Price == 100m && i.Currency == "TRY");
    }

    [Fact]
    public async Task Create_with_invalid_input_returns_400_with_field_errors()
    {
        var response = await _client.PostAsJsonAsync("/restaurants", new { name = "", latitude = 95, longitude = 29, deliveryZone = TestZones.KadikoyRing }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        problem!.Errors.Keys.Should().BeEquivalentTo("Name", "Latitude");
    }

    [Fact]
    public async Task Create_with_unclosed_zone_returns_400_on_delivery_zone()
    {
        double[][] unclosed = [[29.00, 40.95], [29.10, 40.95], [29.10, 41.05], [29.00, 41.05]];

        var response = await _client.PostAsJsonAsync(
            "/restaurants", new { name = "Kofteci", latitude = 40.99, longitude = 29.03, deliveryZone = unclosed }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        problem!.Errors.Keys.Should().BeEquivalentTo("DeliveryZone");
    }

    [Fact]
    public async Task Create_with_location_outside_zone_returns_400_with_domain_error_code()
    {
        var response = await _client.PostAsJsonAsync(
            "/restaurants", new { name = "Kofteci", latitude = 41.10, longitude = 29.03, deliveryZone = TestZones.KadikoyRing }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("Restaurant.LocationOutsideDeliveryZone");
    }

    [Fact]
    public async Task Open_without_menu_returns_409_with_domain_error_code()
    {
        var id = await CreateRestaurantAsync();

        var response = await _client.PostAsync($"/restaurants/{id}/open", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        problem!.Extensions["code"]!.ToString().Should().Be("Restaurant.NoAvailableItems");
    }

    [Fact]
    public async Task Change_price_and_toggle_availability_are_reflected_in_get()
    {
        var id = await CreateRestaurantAsync();
        var itemResponse = await _client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = "Ayran", price = 20m }, Ct);
        var itemId = (await itemResponse.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;
        var itemUrl = $"/restaurants/{id}/menu-items/{itemId}";

        (await _client.PutAsJsonAsync($"{itemUrl}/price", new { price = 25m }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.PostAsync($"{itemUrl}/unavailable", null, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var item = (await _client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct))!.Menu.Single();
        item.Price.Should().Be(25m);
        item.IsAvailable.Should().BeFalse();

        (await _client.PostAsync($"{itemUrl}/available", null, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<RestaurantResponse>($"/restaurants/{id}", Ct))!.Menu.Single()
            .IsAvailable.Should().BeTrue();
    }

    [Fact]
    public async Task Unavailable_on_last_item_of_open_restaurant_returns_409()
    {
        var id = await CreateRestaurantAsync();
        var itemResponse = await _client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = "Ayran", price = 20m }, Ct);
        var itemId = (await itemResponse.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;
        await _client.PostAsync($"/restaurants/{id}/open", null, Ct);

        var response = await _client.PostAsync($"/restaurants/{id}/menu-items/{itemId}/unavailable", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        problem!.Extensions["code"]!.ToString().Should().Be("Restaurant.LastAvailableItem");
    }

    [Fact]
    public async Task Unknown_menu_item_returns_404()
    {
        var id = await CreateRestaurantAsync();

        var response = await _client.PostAsync($"/restaurants/{id}/menu-items/{Guid.NewGuid()}/unavailable", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_unknown_restaurant_returns_404()
    {
        var response = await _client.GetAsync($"/restaurants/{Guid.NewGuid()}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
