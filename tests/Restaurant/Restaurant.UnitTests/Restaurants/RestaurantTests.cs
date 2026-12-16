using BuildingBlocks.Domain;
using FluentAssertions;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Restaurant.Domain.Restaurants;
using Restaurant.Domain.Restaurants.Events;
using Xunit;
// "Restaurant" hem namespace hem sınıf adı; C# önce namespace'i bulduğu için sınıfa takma ad veriyoruz.
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.UnitTests.Restaurants;

public class RestaurantTests
{
    private static Point Kadikoy => TestGeometries.Point(40.99, 29.03);
    private static Polygon KadikoyZone => TestGeometries.KadikoyZone();
    private static Money Tl(decimal amount) => Money.Create(amount).Value;

    // Olayları temizlenmiş restoran: testler sadece kendi çağırdığı metodun olaylarını görür.
    private static RestaurantAggregate NewRestaurant()
    {
        var restaurant = RestaurantAggregate.Create("Köfteci", Kadikoy, KadikoyZone).Value;
        restaurant.ClearDomainEvents();
        return restaurant;
    }

    // Açık, olayları temizlenmiş restoran.
    private static RestaurantAggregate OpenRestaurant()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open();
        restaurant.ClearDomainEvents();
        return restaurant;
    }

    private static void ShouldRaiseOnly<TEvent>(RestaurantAggregate restaurant)
        where TEvent : IDomainEvent =>
        restaurant.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<TEvent>()
            .Which.Should().BeEquivalentTo(new { RestaurantId = restaurant.Id });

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
        var result = RestaurantAggregate.Create("  Köfteci  ", Kadikoy, KadikoyZone);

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
        RestaurantAggregate.Create(name, Kadikoy, KadikoyZone).Error.Should().Be(RestaurantErrors.EmptyName);
    }

    [Fact]
    public void Create_keeps_location_and_zone()
    {
        var restaurant = RestaurantAggregate.Create("Köfteci", Kadikoy, KadikoyZone).Value;

        restaurant.Location.Y.Should().Be(40.99);
        restaurant.Location.X.Should().Be(29.03);
        restaurant.DeliveryZone.EqualsExact(KadikoyZone).Should().BeTrue();
    }

    [Fact]
    public void Create_with_location_outside_zone_fails()
    {
        var besiktas = TestGeometries.Point(41.04, 29.10); // karenin kuzeyinde

        RestaurantAggregate.Create("Köfteci", besiktas, KadikoyZone).Error
            .Should().Be(RestaurantErrors.LocationOutsideDeliveryZone);
    }

    [Fact]
    public void Create_with_self_intersecting_zone_fails()
    {
        // Papyon: köşeler çapraz sırayla verildiği için kenarlar ortada kesişiyor.
        var bowtie = NtsGeometryServices.Instance.CreateGeometryFactory(4326).CreatePolygon(
        [
            new(29.00, 40.95), new(29.10, 41.05), new(29.10, 40.95), new(29.00, 41.05), new(29.00, 40.95),
        ]);

        RestaurantAggregate.Create("Köfteci", Kadikoy, bowtie).Error
            .Should().Be(RestaurantErrors.InvalidDeliveryZone);
    }

    [Fact]
    public void Create_with_zone_in_other_srid_fails()
    {
        var zone = TestGeometries.Square(40.95, 29.00, 0.1, NtsGeometryServices.Instance.CreateGeometryFactory(3857));

        RestaurantAggregate.Create("Köfteci", Kadikoy, zone).Error
            .Should().Be(RestaurantErrors.InvalidDeliveryZone);
    }

    [Fact]
    public void Create_with_location_in_other_srid_fails()
    {
        var location = NtsGeometryServices.Instance.CreateGeometryFactory(3857).CreatePoint(new Coordinate(29.03, 40.99));

        RestaurantAggregate.Create("Köfteci", location, KadikoyZone).Error
            .Should().Be(RestaurantErrors.InvalidLocation);
    }

    [Theory]
    [InlineData(91, 29)]
    [InlineData(-91, 29)]
    [InlineData(41, 181)]
    [InlineData(double.NaN, 29)]
    public void Create_with_out_of_range_location_fails(double latitude, double longitude)
    {
        RestaurantAggregate.Create("Köfteci", TestGeometries.Point(latitude, longitude), KadikoyZone).Error
            .Should().Be(RestaurantErrors.InvalidLocation);
    }

    [Fact]
    public void Create_stores_a_copy_so_caller_cannot_change_zone_later()
    {
        var zone = TestGeometries.KadikoyZone();
        var restaurant = RestaurantAggregate.Create("Köfteci", Kadikoy, zone).Value;

        zone.Coordinates[1].X = 50; // dışarıdaki nesneyi boz

        restaurant.DeliveryZone.Coordinates[1].X.Should().Be(29.10);
    }

    // --- Rename ---

    [Fact]
    public void Rename_trims_and_changes_name()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename("  Köfteci Ramiz  ").IsSuccess.Should().BeTrue();

        restaurant.Name.Should().Be("Köfteci Ramiz");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_with_empty_name_fails_and_keeps_old_name(string name)
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(name).Error.Should().Be(RestaurantErrors.EmptyName);
        restaurant.Name.Should().Be("Köfteci");
    }

    // --- Relocate ---

    [Fact]
    public void Relocate_changes_location_and_zone_together()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);
        var besiktas = TestGeometries.Point(41.04, 29.00);

        restaurant.Relocate(besiktas, besiktasZone).IsSuccess.Should().BeTrue();

        restaurant.Location.EqualsExact(besiktas).Should().BeTrue();
        restaurant.DeliveryZone.EqualsExact(besiktasZone).Should().BeTrue();
    }

    [Fact]
    public void Relocate_outside_new_zone_fails_and_keeps_old_place()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);

        restaurant.Relocate(Kadikoy, besiktasZone).Error.Should().Be(RestaurantErrors.LocationOutsideDeliveryZone);

        restaurant.DeliveryZone.EqualsExact(KadikoyZone).Should().BeTrue();
    }

    [Fact]
    public void Relocate_with_invalid_zone_fails()
    {
        var bowtie = NtsGeometryServices.Instance.CreateGeometryFactory(4326).CreatePolygon(
        [
            new(29.00, 40.95), new(29.10, 41.05), new(29.10, 40.95), new(29.00, 41.05), new(29.00, 40.95),
        ]);

        NewRestaurant().Relocate(Kadikoy, bowtie).Error.Should().Be(RestaurantErrors.InvalidDeliveryZone);
    }

    // --- Archive / Unarchive ---

    [Fact]
    public void Archive_closes_an_open_restaurant()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open();

        restaurant.Archive().IsSuccess.Should().BeTrue();

        restaurant.IsArchived.Should().BeTrue();
        restaurant.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Archive_twice_succeeds()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive();

        restaurant.Archive().IsSuccess.Should().BeTrue();
        restaurant.IsArchived.Should().BeTrue();
    }

    [Fact]
    public void Archived_restaurant_cannot_be_opened()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Archive();

        restaurant.Open().Error.Should().Be(RestaurantErrors.RestaurantArchived);
        restaurant.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Unarchive_keeps_restaurant_closed_but_allows_opening()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Archive();

        restaurant.Unarchive().IsSuccess.Should().BeTrue();

        restaurant.IsArchived.Should().BeFalse();
        restaurant.IsOpen.Should().BeFalse();
        restaurant.Open().IsSuccess.Should().BeTrue();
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

    // --- Domain events (ADR-0013: her değişiklik arama index'ine haber verir) ---

    [Fact]
    public void Create_raises_RestaurantCreated()
    {
        var restaurant = RestaurantAggregate.Create("Köfteci", Kadikoy, KadikoyZone).Value;

        ShouldRaiseOnly<RestaurantCreated>(restaurant);
    }

    [Fact]
    public void Rename_raises_RestaurantRenamed()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename("Köfteci Ramiz");

        ShouldRaiseOnly<RestaurantRenamed>(restaurant);
    }

    [Fact]
    public void Rename_to_same_name_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename("  Köfteci ").IsSuccess.Should().BeTrue();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Rename_with_empty_name_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(" ");

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Relocate_raises_RestaurantRelocated()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);

        restaurant.Relocate(TestGeometries.Point(41.04, 29.00), besiktasZone);

        ShouldRaiseOnly<RestaurantRelocated>(restaurant);
    }

    [Fact]
    public void Failed_relocate_raises_nothing()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);

        restaurant.Relocate(Kadikoy, besiktasZone);

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Open_raises_RestaurantOpened()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        restaurant.Open();

        ShouldRaiseOnly<RestaurantOpened>(restaurant);
    }

    [Fact]
    public void Open_when_already_open_raises_nothing()
    {
        var restaurant = OpenRestaurant();

        restaurant.Open();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Failed_open_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Open();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Close_raises_RestaurantClosed()
    {
        var restaurant = OpenRestaurant();

        restaurant.Close();

        ShouldRaiseOnly<RestaurantClosed>(restaurant);
    }

    [Fact]
    public void Close_when_already_closed_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Close().IsSuccess.Should().BeTrue();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Archive_open_restaurant_raises_only_RestaurantArchived()
    {
        var restaurant = OpenRestaurant();

        restaurant.Archive();

        ShouldRaiseOnly<RestaurantArchived>(restaurant);
    }

    [Fact]
    public void Archive_when_already_archived_raises_nothing()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive();
        restaurant.ClearDomainEvents();

        restaurant.Archive();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Unarchive_raises_RestaurantUnarchived()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive();
        restaurant.ClearDomainEvents();

        restaurant.Unarchive();

        ShouldRaiseOnly<RestaurantUnarchived>(restaurant);
    }

    [Fact]
    public void Unarchive_when_not_archived_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Unarchive().IsSuccess.Should().BeTrue();

        restaurant.DomainEvents.Should().BeEmpty();
    }
}
