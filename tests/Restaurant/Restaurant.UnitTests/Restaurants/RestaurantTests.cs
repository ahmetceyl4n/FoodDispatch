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

    // Restoranın sahibi ve başka bir kullanıcı (ADR-0017).
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();

    // Olayları temizlenmiş restoran: testler sadece kendi çağırdığı metodun olaylarını görür.
    private static RestaurantAggregate NewRestaurant()
    {
        var restaurant = RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, KadikoyZone).Value;
        restaurant.ClearDomainEvents();
        return restaurant;
    }

    // Açık, olayları temizlenmiş restoran.
    private static RestaurantAggregate OpenRestaurant()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open(Owner);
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
        var item = restaurant.AddMenuItem(Owner, "Lahmacun", Tl(100)).Value;
        restaurant.ClearDomainEvents();
        return (restaurant, item);
    }

    // --- Create ---

    [Fact]
    public void Create_with_valid_name_succeeds_closed_and_with_empty_menu()
    {
        var result = RestaurantAggregate.Create(Owner, "  Köfteci  ", Kadikoy, KadikoyZone);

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
        RestaurantAggregate.Create(Owner, name, Kadikoy, KadikoyZone).Error.Should().Be(RestaurantErrors.EmptyName);
    }

    [Fact]
    public void Create_keeps_location_and_zone()
    {
        var restaurant = RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, KadikoyZone).Value;

        restaurant.Location.Y.Should().Be(40.99);
        restaurant.Location.X.Should().Be(29.03);
        restaurant.DeliveryZone.EqualsExact(KadikoyZone).Should().BeTrue();
    }

    [Fact]
    public void Create_with_location_outside_zone_fails()
    {
        var besiktas = TestGeometries.Point(41.04, 29.10); // karenin kuzeyinde

        RestaurantAggregate.Create(Owner, "Köfteci", besiktas, KadikoyZone).Error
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

        RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, bowtie).Error
            .Should().Be(RestaurantErrors.InvalidDeliveryZone);
    }

    [Fact]
    public void Create_with_zone_in_other_srid_fails()
    {
        var zone = TestGeometries.Square(40.95, 29.00, 0.1, NtsGeometryServices.Instance.CreateGeometryFactory(3857));

        RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, zone).Error
            .Should().Be(RestaurantErrors.InvalidDeliveryZone);
    }

    [Fact]
    public void Create_with_location_in_other_srid_fails()
    {
        var location = NtsGeometryServices.Instance.CreateGeometryFactory(3857).CreatePoint(new Coordinate(29.03, 40.99));

        RestaurantAggregate.Create(Owner, "Köfteci", location, KadikoyZone).Error
            .Should().Be(RestaurantErrors.InvalidLocation);
    }

    [Theory]
    [InlineData(91, 29)]
    [InlineData(-91, 29)]
    [InlineData(41, 181)]
    [InlineData(double.NaN, 29)]
    public void Create_with_out_of_range_location_fails(double latitude, double longitude)
    {
        RestaurantAggregate.Create(Owner, "Köfteci", TestGeometries.Point(latitude, longitude), KadikoyZone).Error
            .Should().Be(RestaurantErrors.InvalidLocation);
    }

    [Fact]
    public void Create_stores_a_copy_so_caller_cannot_change_zone_later()
    {
        var zone = TestGeometries.KadikoyZone();
        var restaurant = RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, zone).Value;

        zone.Coordinates[1].X = 50; // dışarıdaki nesneyi boz

        restaurant.DeliveryZone.Coordinates[1].X.Should().Be(29.10);
    }

    // --- Rename ---

    [Fact]
    public void Rename_trims_and_changes_name()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(Owner, "  Köfteci Ramiz  ").IsSuccess.Should().BeTrue();

        restaurant.Name.Should().Be("Köfteci Ramiz");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_with_empty_name_fails_and_keeps_old_name(string name)
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(Owner, name).Error.Should().Be(RestaurantErrors.EmptyName);
        restaurant.Name.Should().Be("Köfteci");
    }

    // --- Relocate ---

    [Fact]
    public void Relocate_changes_location_and_zone_together()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);
        var besiktas = TestGeometries.Point(41.04, 29.00);

        restaurant.Relocate(Owner, besiktas, besiktasZone).IsSuccess.Should().BeTrue();

        restaurant.Location.EqualsExact(besiktas).Should().BeTrue();
        restaurant.DeliveryZone.EqualsExact(besiktasZone).Should().BeTrue();
    }

    [Fact]
    public void Relocate_outside_new_zone_fails_and_keeps_old_place()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);

        restaurant.Relocate(Owner, Kadikoy, besiktasZone).Error.Should().Be(RestaurantErrors.LocationOutsideDeliveryZone);

        restaurant.DeliveryZone.EqualsExact(KadikoyZone).Should().BeTrue();
    }

    [Fact]
    public void Relocate_with_invalid_zone_fails()
    {
        var bowtie = NtsGeometryServices.Instance.CreateGeometryFactory(4326).CreatePolygon(
        [
            new(29.00, 40.95), new(29.10, 41.05), new(29.10, 40.95), new(29.00, 41.05), new(29.00, 40.95),
        ]);

        NewRestaurant().Relocate(Owner, Kadikoy, bowtie).Error.Should().Be(RestaurantErrors.InvalidDeliveryZone);
    }

    // --- Archive / Unarchive ---

    [Fact]
    public void Archive_closes_an_open_restaurant()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open(Owner);

        restaurant.Archive(Owner).IsSuccess.Should().BeTrue();

        restaurant.IsArchived.Should().BeTrue();
        restaurant.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Archive_twice_succeeds()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive(Owner);

        restaurant.Archive(Owner).IsSuccess.Should().BeTrue();
        restaurant.IsArchived.Should().BeTrue();
    }

    [Fact]
    public void Archived_restaurant_cannot_be_opened()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Archive(Owner);

        restaurant.Open(Owner).Error.Should().Be(RestaurantErrors.RestaurantArchived);
        restaurant.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Unarchive_keeps_restaurant_closed_but_allows_opening()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Archive(Owner);

        restaurant.Unarchive(Owner).IsSuccess.Should().BeTrue();

        restaurant.IsArchived.Should().BeFalse();
        restaurant.IsOpen.Should().BeFalse();
        restaurant.Open(Owner).IsSuccess.Should().BeTrue();
    }

    // --- AddMenuItem ---

    [Fact]
    public void AddMenuItem_adds_available_item_and_raises_MenuUpdated()
    {
        var restaurant = NewRestaurant();

        var result = restaurant.AddMenuItem(Owner, "Lahmacun", Tl(100));

        result.IsSuccess.Should().BeTrue();
        restaurant.Menu.Should().ContainSingle().Which.IsAvailable.Should().BeTrue();
        restaurant.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<MenuUpdated>()
            .Which.RestaurantId.Should().Be(restaurant.Id);
    }

    [Fact]
    public void AddMenuItem_with_empty_name_fails()
    {
        NewRestaurant().AddMenuItem(Owner, " ", Tl(100)).Error.Should().Be(RestaurantErrors.EmptyName);
    }

    [Fact]
    public void AddMenuItem_with_duplicate_name_ignoring_case_fails()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        var result = restaurant.AddMenuItem(Owner, "  lahmacun ", Tl(120));

        result.Error.Should().Be(RestaurantErrors.DuplicateMenuItem);
        restaurant.Menu.Should().HaveCount(1);
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AddMenuItem_with_different_currency_fails()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        var result = restaurant.AddMenuItem(Owner, "Ayran", Money.Create(2m, "EUR").Value);

        result.Error.Should().Be(RestaurantErrors.CurrencyMismatch);
    }

    // --- Open / Close ---

    [Fact]
    public void Open_without_menu_fails()
    {
        var restaurant = NewRestaurant();

        restaurant.Open(Owner).Error.Should().Be(RestaurantErrors.NoAvailableItems);
        restaurant.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Open_when_all_items_unavailable_fails()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.MarkUnavailable(Owner, item.Id);

        restaurant.Open(Owner).Error.Should().Be(RestaurantErrors.NoAvailableItems);
    }

    [Fact]
    public void Open_with_available_item_succeeds()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        restaurant.Open(Owner).IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Open_when_already_open_is_idempotent()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open(Owner);

        restaurant.Open(Owner).IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Close_closes_and_is_idempotent()
    {
        var (restaurant, _) = RestaurantWithOneItem();
        restaurant.Open(Owner);

        restaurant.Close(Owner).IsSuccess.Should().BeTrue();
        restaurant.Close(Owner).IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeFalse();
    }

    // --- MarkUnavailable / MarkAvailable ---

    [Fact]
    public void MarkUnavailable_with_unknown_item_fails()
    {
        NewRestaurant().MarkUnavailable(Owner, Guid.NewGuid()).Error.Should().Be(RestaurantErrors.MenuItemNotFound);
    }

    [Fact]
    public void MarkUnavailable_last_available_item_of_open_restaurant_fails()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.Open(Owner);

        restaurant.MarkUnavailable(Owner, item.Id).Error.Should().Be(RestaurantErrors.LastAvailableItem);
        item.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void MarkUnavailable_last_available_item_of_closed_restaurant_succeeds_and_raises_MenuUpdated()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.MarkUnavailable(Owner, item.Id).IsSuccess.Should().BeTrue();
        item.IsAvailable.Should().BeFalse();
        restaurant.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MenuUpdated>();
    }

    [Fact]
    public void MarkUnavailable_on_open_restaurant_with_other_available_items_succeeds()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.AddMenuItem(Owner, "Ayran", Tl(20));
        restaurant.Open(Owner);

        restaurant.MarkUnavailable(Owner, item.Id).IsSuccess.Should().BeTrue();
        restaurant.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void MarkUnavailable_on_unavailable_item_does_nothing()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.MarkUnavailable(Owner, item.Id);
        restaurant.ClearDomainEvents();

        restaurant.MarkUnavailable(Owner, item.Id).IsSuccess.Should().BeTrue();
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void MarkAvailable_makes_item_available_and_raises_MenuUpdated()
    {
        var (restaurant, item) = RestaurantWithOneItem();
        restaurant.MarkUnavailable(Owner, item.Id);
        restaurant.ClearDomainEvents();

        restaurant.MarkAvailable(Owner, item.Id).IsSuccess.Should().BeTrue();
        item.IsAvailable.Should().BeTrue();
        restaurant.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MenuUpdated>();
    }

    [Fact]
    public void MarkAvailable_on_available_item_does_nothing()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.MarkAvailable(Owner, item.Id).IsSuccess.Should().BeTrue();
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void MarkAvailable_with_unknown_item_fails()
    {
        NewRestaurant().MarkAvailable(Owner, Guid.NewGuid()).Error.Should().Be(RestaurantErrors.MenuItemNotFound);
    }

    // --- ChangePrice ---

    [Fact]
    public void ChangePrice_changes_price_and_raises_MenuUpdated()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.ChangePrice(Owner, item.Id, Tl(120)).IsSuccess.Should().BeTrue();
        item.Price.Should().Be(Tl(120));
        restaurant.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MenuUpdated>();
    }

    [Fact]
    public void ChangePrice_with_same_price_does_nothing()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.ChangePrice(Owner, item.Id, Tl(100)).IsSuccess.Should().BeTrue();
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangePrice_with_different_currency_fails()
    {
        var (restaurant, item) = RestaurantWithOneItem();

        restaurant.ChangePrice(Owner, item.Id, Money.Create(5m, "EUR").Value).Error
            .Should().Be(RestaurantErrors.CurrencyMismatch);
        item.Price.Should().Be(Tl(100));
    }

    [Fact]
    public void ChangePrice_with_unknown_item_fails()
    {
        NewRestaurant().ChangePrice(Owner, Guid.NewGuid(), Tl(10)).Error.Should().Be(RestaurantErrors.MenuItemNotFound);
    }

    // --- Domain events (ADR-0013: her değişiklik arama index'ine haber verir) ---

    [Fact]
    public void Create_raises_RestaurantCreated()
    {
        var restaurant = RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, KadikoyZone).Value;

        ShouldRaiseOnly<RestaurantCreated>(restaurant);
    }

    [Fact]
    public void Rename_raises_RestaurantRenamed()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(Owner, "Köfteci Ramiz");

        ShouldRaiseOnly<RestaurantRenamed>(restaurant);
    }

    [Fact]
    public void Rename_to_same_name_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(Owner, "  Köfteci ").IsSuccess.Should().BeTrue();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Rename_with_empty_name_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Rename(Owner, " ");

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Relocate_raises_RestaurantRelocated()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);

        restaurant.Relocate(Owner, TestGeometries.Point(41.04, 29.00), besiktasZone);

        ShouldRaiseOnly<RestaurantRelocated>(restaurant);
    }

    [Fact]
    public void Failed_relocate_raises_nothing()
    {
        var restaurant = NewRestaurant();
        var besiktasZone = TestGeometries.Square(minLat: 41.03, minLng: 28.99, size: 0.04);

        restaurant.Relocate(Owner, Kadikoy, besiktasZone);

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Open_raises_RestaurantOpened()
    {
        var (restaurant, _) = RestaurantWithOneItem();

        restaurant.Open(Owner);

        ShouldRaiseOnly<RestaurantOpened>(restaurant);
    }

    [Fact]
    public void Open_when_already_open_raises_nothing()
    {
        var restaurant = OpenRestaurant();

        restaurant.Open(Owner);

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Failed_open_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Open(Owner);

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Close_raises_RestaurantClosed()
    {
        var restaurant = OpenRestaurant();

        restaurant.Close(Owner);

        ShouldRaiseOnly<RestaurantClosed>(restaurant);
    }

    [Fact]
    public void Close_when_already_closed_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Close(Owner).IsSuccess.Should().BeTrue();

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Archive_open_restaurant_raises_only_RestaurantArchived()
    {
        var restaurant = OpenRestaurant();

        restaurant.Archive(Owner);

        ShouldRaiseOnly<RestaurantArchived>(restaurant);
    }

    [Fact]
    public void Archive_when_already_archived_raises_nothing()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive(Owner);
        restaurant.ClearDomainEvents();

        restaurant.Archive(Owner);

        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Unarchive_raises_RestaurantUnarchived()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive(Owner);
        restaurant.ClearDomainEvents();

        restaurant.Unarchive(Owner);

        ShouldRaiseOnly<RestaurantUnarchived>(restaurant);
    }

    [Fact]
    public void Unarchive_when_not_archived_raises_nothing()
    {
        var restaurant = NewRestaurant();

        restaurant.Unarchive(Owner).IsSuccess.Should().BeTrue();

        restaurant.DomainEvents.Should().BeEmpty();
    }
    // --- Sahiplik (ADR-0017) ---

    [Fact]
    public void Create_stores_the_owner()
    {
        var restaurant = RestaurantAggregate.Create(Owner, "Köfteci", Kadikoy, KadikoyZone).Value;

        restaurant.OwnerId.Should().Be(Owner);
    }

    [Fact]
    public void Create_without_an_owner_fails()
    {
        RestaurantAggregate.Create(Guid.Empty, "Köfteci", Kadikoy, KadikoyZone)
            .Error.Should().Be(RestaurantErrors.EmptyOwner);
    }

    // Her yazma metodu bir satır; yeni bir yazma metodu eklenirse buraya da eklenir.
    // Test verisi olarak fonksiyon değil isim verilir: xUnit test verisini serileştirebilmek ister.
    private static readonly Dictionary<string, Func<RestaurantAggregate, Guid, Result>> WriteOperations = new()
    {
        ["Rename"] = (r, actor) => r.Rename(actor, "Yeni Ad"),
        ["Relocate"] = (r, actor) => r.Relocate(actor, Kadikoy, KadikoyZone),
        ["Archive"] = (r, actor) => r.Archive(actor),
        ["Unarchive"] = (r, actor) => r.Unarchive(actor),
        ["AddMenuItem"] = (r, actor) => r.AddMenuItem(actor, "Ayran", Tl(20)),
        ["Open"] = (r, actor) => r.Open(actor),
        ["Close"] = (r, actor) => r.Close(actor),
        ["MarkUnavailable"] = (r, actor) => r.MarkUnavailable(actor, r.Menu[0].Id),
        ["MarkAvailable"] = (r, actor) => r.MarkAvailable(actor, r.Menu[0].Id),
        ["ChangePrice"] = (r, actor) => r.ChangePrice(actor, r.Menu[0].Id, Tl(150)),
    };

    public static TheoryData<string> WriteOperationNames => new(WriteOperations.Keys);

    [Theory]
    [MemberData(nameof(WriteOperationNames))]
    public void Non_owner_cannot_change_anything(string operation)
    {
        var (restaurant, _) = RestaurantWithOneItem();

        var result = WriteOperations[operation](restaurant, Stranger);

        result.Error.Should().Be(RestaurantErrors.NotOwner);
        // Her değişiklik bir event üretir; event yoksa hiçbir şey değişmemiştir.
        restaurant.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Every_write_operation_is_covered_by_the_ownership_test()
    {
        // Aggregate'e yeni bir public yazma metodu eklenip yukarıdaki listeye eklenmezse bu test kırılır.
        var writeMethods = typeof(RestaurantAggregate)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
            .Where(m => typeof(Result).IsAssignableFrom(m.ReturnType))
            .Select(m => m.Name);

        WriteOperations.Keys.Should().BeEquivalentTo(writeMethods);
    }

    [Fact]
    public void Non_owner_gets_NotOwner_even_when_another_rule_would_also_fail()
    {
        var restaurant = NewRestaurant();
        restaurant.Archive(Owner);
        restaurant.ClearDomainEvents();

        // Arşivli restoranı açmak zaten yasak; ama yabancıya "arşivli" bilgisi sızmamalı.
        restaurant.Open(Stranger).Error.Should().Be(RestaurantErrors.NotOwner);
    }

    [Fact]
    public void Non_owner_cannot_probe_which_menu_items_exist()
    {
        var restaurant = NewRestaurant();

        // Olmayan ürün için de "bulunamadı" değil, NotOwner döner.
        restaurant.MarkUnavailable(Stranger, Guid.NewGuid()).Error.Should().Be(RestaurantErrors.NotOwner);
    }
}
