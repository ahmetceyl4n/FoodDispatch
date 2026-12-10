using FluentAssertions;
using Restaurant.Domain.Restaurants;
using Restaurant.Domain.Restaurants.Events;
using Xunit;
// "Restaurant" hem namespace hem sınıf adı; C# önce namespace'i bulduğu için sınıfa takma ad veriyoruz.
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.UnitTests.Restaurants;

public class RestaurantTests
{
    private static GeoLocation Kadikoy => GeoLocation.Create(40.99, 29.03).Value;
    private static Money Tl(decimal amount) => Money.Create(amount).Value;

    private static RestaurantAggregate NewRestaurant() =>
        RestaurantAggregate.Create("Köfteci", Kadikoy).Value;

    // Menüsünde tek satılabilir ürün olan, olayları temizlenmiş restoran.
    private static (RestaurantAggregate Restaurant, MenuItem Item) RestaurantWithOneItem()
    {
        var restaurant = NewRestaurant();
        var item = restaurant.AddMenuItem("Lahmacun", Tl(100)).Value;
        restaurant.ClearDomainEvents();
        return (restaurant, item);
    }

    // --- Create ---

    [Fact]
    public void Create_with_valid_name_succeeds_closed_and_with_empty_menu()
    {
        var result = RestaurantAggregate.Create("  Köfteci  ", Kadikoy);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Köfteci");
        result.Value.IsOpen.Should().BeFalse();
        result.Value.Menu.Should().BeEmpty();
        result.Value.Id.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_with_empty_name_fails(string name)
    {
        RestaurantAggregate.Create(name, Kadikoy).Error.Should().Be(RestaurantErrors.EmptyName);
    }

    // --- AddMenuItem ---

    [Fact]
    public void AddMenuItem_adds_available_item_and_raises_MenuUpdated()
    {
        var restaurant = NewRestaurant();

        var result = restaurant.AddMenuItem("Lahmacun", Tl(100));

        result.IsSuccess.Should().BeTrue();
        restaurant.Menu.Should().ContainSingle().Which.IsAvailable.Should().BeTrue();
        restaurant.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<MenuUpdated>()
            .Which.RestaurantId.Should().Be(restaurant.Id);
    }

    [Fact]
    public void AddMenuItem_with_empty_name_fails()
    {
        NewRestaurant().AddMenuItem(" ", Tl(100)).Error.Should().Be(RestaurantErrors.EmptyName);
    }

    [Fact]
    public void AddMenuItem_with_duplicate_name_ignoring_case_fails()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        var result = restaurant.AddMenuItem("  lahmacun ", Tl(120));

        result.Error.Should().Be(RestaurantErrors.DuplicateMenuItem);
        restaurant.Menu.Should().HaveCount(1);
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AddMenuItem_with_different_currency_fails()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        var result = restaurant.AddMenuItem("Ayran", Money.Create(2m, "EUR").Value);

        result.Error.Should().Be(RestaurantErrors.CurrencyMismatch);
    }

    // --- Open / Close ---

    [Fact]
    public void Open_without_menu_fails()
    {
        var restaurant = NewRestaurant();

        restaurant.Open().Error.Should().Be(RestaurantErrors.NoAvailableItems);
        restaurant.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Open_when_all_items_unavailable_fails()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.MarkUnavailable(item.Id);

        restaurant.Open().Error.Should().Be(RestaurantErrors.NoAvailableItems);
    }

    [Fact]
    public void Open_with_available_item_succeeds()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        restaurant.Open().IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Open_when_already_open_is_idempotent()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open();

        restaurant.Open().IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Close_closes_and_is_idempotent()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open();

        restaurant.Close().IsSuccess.Should().BeTrue();
        restaurant.Close().IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeFalse();
    }

    // --- MarkUnavailable / MarkAvailable ---

    [Fact]
    public void MarkUnavailable_with_unknown_item_fails()
    {
        NewRestaurant().MarkUnavailable(Guid.NewGuid()).Error.Should().Be(RestaurantErrors.MenuItemNotFound);
    }

    [Fact]
    public void MarkUnavailable_last_available_item_of_open_restaurant_fails()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.Open();

        restaurant.MarkUnavailable(item.Id).Error.Should().Be(RestaurantErrors.LastAvailableItem);
        item.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void MarkUnavailable_last_available_item_of_closed_restaurant_succeeds_and_raises_MenuUpdated()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.MarkUnavailable(item.Id).IsSuccess.Should().BeTrue();
        item.IsAvailable.Should().BeFalse();
        restaurant.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MenuUpdated>();
    }

    [Fact]
    public void MarkUnavailable_on_open_restaurant_with_other_available_items_succeeds()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.AddMenuItem("Ayran", Tl(20));
        restaurant.Open();

        restaurant.MarkUnavailable(item.Id).IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void MarkUnavailable_on_unavailable_item_does_nothing()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.MarkUnavailable(item.Id);
        restaurant.ClearDomainEvents();

        restaurant.MarkUnavailable(item.Id).IsSuccess.Should().BeTrue();
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void MarkAvailable_makes_item_available_and_raises_MenuUpdated()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.MarkUnavailable(item.Id);
        restaurant.ClearDomainEvents();

        restaurant.MarkAvailable(item.Id).IsSuccess.Should().BeTrue();
        item.IsAvailable.Should().BeTrue();
        restaurant.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MenuUpdated>();
    }

    [Fact]
    public void MarkAvailable_on_available_item_does_nothing()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.MarkAvailable(item.Id).IsSuccess.Should().BeTrue();
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void MarkAvailable_with_unknown_item_fails()
    {
        NewRestaurant().MarkAvailable(Guid.NewGuid()).Error.Should().Be(RestaurantErrors.MenuItemNotFound);
    }

    // --- ChangePrice ---

    [Fact]
    public void ChangePrice_changes_price_and_raises_MenuUpdated()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.ChangePrice(item.Id, Tl(120)).IsSuccess.Should().BeTrue();
        item.Price.Should().Be(Tl(120));
        restaurant.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MenuUpdated>();
    }

    [Fact]
    public void ChangePrice_with_same_price_does_nothing()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.ChangePrice(item.Id, Tl(100)).IsSuccess.Should().BeTrue();
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangePrice_with_different_currency_fails()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.ChangePrice(item.Id, Money.Create(5m, "EUR").Value).Error
            .Should().Be(RestaurantErrors.CurrencyMismatch);
        item.Price.Should().Be(Tl(100));
    }

    [Fact]
    public void ChangePrice_with_unknown_item_fails()
    {
        NewRestaurant().ChangePrice(Guid.NewGuid(), Tl(10)).Error.Should().Be(RestaurantErrors.MenuItemNotFound);
    }
}
