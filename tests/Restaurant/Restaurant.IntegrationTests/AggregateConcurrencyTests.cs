using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Restaurant.Domain.Restaurants;
using Xunit;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.IntegrationTests;

// ADR-0009: aggregate'in iç parçası değişse bile, aynı aggregate'e eşzamanlı ikinci kayıt çakışma almalı.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class AggregateConcurrencyTests(RestaurantApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Concurrent_open_and_marking_last_item_unavailable_cannot_both_succeed()
    {
        // Hazırlık: tek satılabilir ürünü olan, kapalı bir restoran.
        Guid restaurantId, itemId;
        await using (var setup = factory.CreateDbContext())
        {
            var restaurant = RestaurantAggregate.Create(TestAuth.OwnerId, "Kofteci", TestZones.Point(40.99, 29.03), TestZones.Kadikoy()).Value;
            itemId = restaurant.AddMenuItem(TestAuth.OwnerId, "Lahmacun", Money.Create(100m).Value).Value.Id;
            setup.Restaurants.Add(restaurant);
            await setup.SaveChangesAsync(Ct);
            restaurantId = restaurant.Id;
        }

        // İki ayrı istek gibi: ikisi de restoranı aynı halde (kapalı, 1 satılabilir ürün) yüklüyor.
        await using var ali = factory.CreateDbContext();
        await using var ayse = factory.CreateDbContext();
        var forAli = await ali.Restaurants.SingleAsync(r => r.Id == restaurantId, Ct);
        var forAyse = await ayse.Restaurants.SingleAsync(r => r.Id == restaurantId, Ct);

        // Ali restoranı açıyor (kök satır değişir). Ayşe son ürünü kapatıyor (sadece menu_items satırı değişir).
        // Her biri kendi kopyasında kuralı geçiyor: Ali'ninkinde ürün satışta, Ayşe'ninkinde restoran kapalı.
        forAli.Open(TestAuth.OwnerId).IsSuccess.Should().BeTrue();
        forAyse.MarkUnavailable(TestAuth.OwnerId, itemId).IsSuccess.Should().BeTrue();

        await ali.SaveChangesAsync(Ct);
        var saveAyse = () => ayse.SaveChangesAsync(Ct);

        // Interceptor olmasaydı Ayşe'nin kaydı geçer ve "açık ama satacak ürünü yok" bir restoran oluşurdu.
        await saveAyse.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    // ADR-0014: kökün sayacı yeni aggregate'te 1'den başlar, kendi alanı ya da sadece menüsü değişince 1 artar.
    [Fact]
    public async Task Version_starts_at_one_and_increments_on_root_and_menu_changes()
    {
        Guid restaurantId, itemId;
        await using (var setup = factory.CreateDbContext())
        {
            var restaurant = RestaurantAggregate.Create(TestAuth.OwnerId, "Kofteci", TestZones.Point(40.99, 29.03), TestZones.Kadikoy()).Value;
            itemId = restaurant.AddMenuItem(TestAuth.OwnerId, "Lahmacun", Money.Create(100m).Value).Value.Id;
            setup.Restaurants.Add(restaurant);
            await setup.SaveChangesAsync(Ct);
            restaurantId = restaurant.Id;
        }
        (await VersionOf(restaurantId)).Should().Be(1);

        // Kökün kendi alanı değişiyor.
        await using (var db = factory.CreateDbContext())
        {
            var restaurant = await db.Restaurants.SingleAsync(r => r.Id == restaurantId, Ct);
            restaurant.Rename(TestAuth.OwnerId, "Kofteci Ali").IsSuccess.Should().BeTrue();
            await db.SaveChangesAsync(Ct);
        }
        (await VersionOf(restaurantId)).Should().Be(2);

        // Sadece menü ürünü değişiyor (restaurants satırının kendi alanı aynı).
        await using (var db = factory.CreateDbContext())
        {
            var restaurant = await db.Restaurants.SingleAsync(r => r.Id == restaurantId, Ct);
            restaurant.MarkUnavailable(TestAuth.OwnerId, itemId).IsSuccess.Should().BeTrue();
            await db.SaveChangesAsync(Ct);
        }
        (await VersionOf(restaurantId)).Should().Be(3);
    }

    private async Task<long> VersionOf(Guid restaurantId)
    {
        await using var db = factory.CreateDbContext();
        return await db.Restaurants
            .Where(r => r.Id == restaurantId)
            .Select(r => EF.Property<long>(r, "Version"))
            .SingleAsync(Ct);
    }
}
