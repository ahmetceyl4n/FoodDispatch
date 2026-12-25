using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Infrastructure.Persistence.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Ordering.Domain.Orders;
using Xunit;

namespace Ordering.IntegrationTests;

// POST /orders: fiyat Restaurant'tan alınır (ADR-0005, ADR-0019), sipariş ve OrderPlaced aynı transaction'da yazılır.
[Collection(OrderingApiTestGroup.Name)]
public sealed class PlaceOrderTests(OrderingApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly Guid Lahmacun = Guid.NewGuid();
    private static readonly Guid Ayran = Guid.NewGuid();
    private static readonly Guid Kunefe = Guid.NewGuid();

    // Her test kendi restoranını kurar: sahte API'deki kayıtlar testler arasında karışmaz.
    private RestaurantStub OpenRestaurant(bool isOpen = true, bool isArchived = false)
    {
        var restaurant = new RestaurantStub(
            Guid.NewGuid(), "Kofteci", isOpen, isArchived, 40.99, 29.03,
            [[29.0, 40.9], [29.1, 40.9], [29.1, 41.0], [29.0, 41.0], [29.0, 40.9]], // Kadıköy civarı kare
            [
                new MenuItemStub(Lahmacun, "Lahmacun", 100m, "TRY", IsAvailable: true),
                new MenuItemStub(Ayran, "Ayran", 35.50m, "TRY", IsAvailable: true),
                new MenuItemStub(Kunefe, "Künefe", 180m, "TRY", IsAvailable: false),
            ]);
        factory.Restaurants.Returns(restaurant);
        return restaurant;
    }

    private static object Body(Guid restaurantId, params (Guid MenuItemId, int Quantity)[] items) => new
    {
        restaurantId,
        items = items.Select(i => new { menuItemId = i.MenuItemId, quantity = i.Quantity }),
        address = new { text = "Moda Cad. No:5, Kadıköy", latitude = 40.98, longitude = 29.03 },
    };

    private async Task<HttpResponseMessage> PlaceAsync(object body)
    {
        using var client = factory.CreateClient().AsCustomer();
        return await client.PostAsJsonAsync("/orders", body, Ct);
    }

    private static async Task ShouldBeProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain(code);
    }

    [Fact]
    public async Task Customer_places_an_order_with_prices_from_the_restaurant()
    {
        var restaurant = OpenRestaurant();

        var response = await PlaceAsync(Body(restaurant.Id, (Lahmacun, 2), (Ayran, 3)));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<CreatedResponse>(Ct))!.Id;
        response.Headers.Location!.ToString().Should().Be($"/orders/{id}");

        await using var db = factory.CreateDbContext();
        var order = await db.Orders.SingleAsync(o => o.Id == id, Ct);
        order.CustomerId.Should().Be(TestAuth.CustomerId, "müşteri gövdeden değil token'dan alınır");
        order.RestaurantId.Should().Be(restaurant.Id);
        order.Status.Should().Be(OrderStatus.Placed);
        order.Items.Should().BeEquivalentTo(
        [
            new { MenuItemId = Lahmacun, Name = "Lahmacun", UnitPrice = Money.Create(100m).Value, Quantity = 2 },
            new { MenuItemId = Ayran, Name = "Ayran", UnitPrice = Money.Create(35.50m).Value, Quantity = 3 },
        ]);
        order.Total.Should().Be(Money.Create(306.50m).Value);

        var placed = await db.Set<OutboxMessage>().Where(m => m.Type == "OrderPlaced").ToListAsync(Ct);
        placed.Where(m => m.Content.Contains(id.ToString())).Should().ContainSingle();
    }

    [Fact]
    public async Task Address_outside_the_delivery_zone_is_rejected()
    {
        var restaurant = OpenRestaurant();
        var body = new
        {
            restaurantId = restaurant.Id,
            items = new[] { new { menuItemId = Lahmacun, quantity = 1 } },
            address = new { text = "Bahçeköy, Sarıyer", latitude = 41.17, longitude = 28.98 }, // kare bölgenin kuzeyinde
        };

        await ShouldBeProblem(await PlaceAsync(body), HttpStatusCode.BadRequest, "Order.OutsideDeliveryZone");

        await using var db = factory.CreateDbContext();
        (await db.Orders.AnyAsync(o => o.RestaurantId == restaurant.Id, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task Closed_restaurant_does_not_accept_orders()
    {
        var restaurant = OpenRestaurant(isOpen: false);

        await ShouldBeProblem(await PlaceAsync(Body(restaurant.Id, (Lahmacun, 1))),
            HttpStatusCode.Conflict, "Order.RestaurantNotAcceptingOrders");
    }

    [Fact]
    public async Task Archived_restaurant_does_not_accept_orders()
    {
        var restaurant = OpenRestaurant(isArchived: true);

        await ShouldBeProblem(await PlaceAsync(Body(restaurant.Id, (Lahmacun, 1))),
            HttpStatusCode.Conflict, "Order.RestaurantNotAcceptingOrders");
    }

    [Fact]
    public async Task Unknown_restaurant_is_not_found()
    {
        await ShouldBeProblem(await PlaceAsync(Body(Guid.NewGuid(), (Lahmacun, 1))),
            HttpStatusCode.NotFound, "Restaurant.NotFound");
    }

    [Fact]
    public async Task Menu_item_of_another_restaurant_is_rejected()
    {
        var restaurant = OpenRestaurant();

        await ShouldBeProblem(await PlaceAsync(Body(restaurant.Id, (Lahmacun, 1), (Guid.NewGuid(), 1))),
            HttpStatusCode.BadRequest, "Order.MenuItemNotFound");
    }

    [Fact]
    public async Task Unavailable_menu_item_is_rejected()
    {
        var restaurant = OpenRestaurant();

        await ShouldBeProblem(await PlaceAsync(Body(restaurant.Id, (Kunefe, 1))),
            HttpStatusCode.Conflict, "Order.MenuItemUnavailable");
    }

    [Fact]
    public async Task Invalid_request_is_rejected_before_calling_the_restaurant()
    {
        var restaurantId = Guid.NewGuid();

        var response = await PlaceAsync(Body(restaurantId, (Lahmacun, 0)));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Restaurants.WasCalledFor(restaurantId).Should().BeFalse("bozuk istek için Restaurant'a gidilmez");
    }

    [Fact]
    public async Task Restaurant_server_error_returns_503()
    {
        var restaurantId = Guid.NewGuid();
        factory.Restaurants.Fails(restaurantId, HttpStatusCode.InternalServerError);

        await ShouldBeProblem(await PlaceAsync(Body(restaurantId, (Lahmacun, 1))),
            HttpStatusCode.ServiceUnavailable, "Restaurant.Unavailable");
    }

    [Fact]
    public async Task Unreachable_restaurant_returns_503()
    {
        var restaurantId = Guid.NewGuid();
        factory.Restaurants.IsUnreachable(restaurantId);

        await ShouldBeProblem(await PlaceAsync(Body(restaurantId, (Lahmacun, 1))),
            HttpStatusCode.ServiceUnavailable, "Restaurant.Unavailable");
    }

    [Fact]
    public async Task Hanging_restaurant_times_out_with_503_instead_of_waiting_forever()
    {
        var restaurantId = Guid.NewGuid();
        factory.Restaurants.Hangs(restaurantId);

        var stopwatch = Stopwatch.StartNew();
        var response = await PlaceAsync(Body(restaurantId, (Lahmacun, 1)));

        await ShouldBeProblem(response, HttpStatusCode.ServiceUnavailable, "Restaurant.Unavailable");
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10), "testte timeout 1 saniye");
    }

    [Fact]
    public async Task Only_customers_can_place_orders()
    {
        var restaurant = OpenRestaurant();
        using var client = factory.CreateClient().AsUser(Guid.NewGuid(), "restaurant-owner");

        var response = await client.PostAsJsonAsync("/orders", Body(restaurant.Id, (Lahmacun, 1)), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private sealed record CreatedResponse(Guid Id);
}
