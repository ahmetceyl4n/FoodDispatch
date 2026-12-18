using Elastic.Clients.Elasticsearch;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Restaurant.Api.Infrastructure.Search;
using Restaurant.Domain.Restaurants;
using Xunit;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.IntegrationTests;

// ADR-0013/0014: outbox → indexer → Elasticsearch. Indexer test host'unda gerçekten arka planda çalışır.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantSearchIndexingTests(RestaurantApiFactory factory)
{
    private const string Index = "restaurants";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ElasticsearchClient Elastic => factory.Services.GetRequiredService<ElasticsearchClient>();

    [Fact]
    public async Task Created_restaurant_appears_in_search_index_with_available_items_only()
    {
        var id = await CreateRestaurantAsync("Kadıköy Köftecisi", available: "İzmir Köfte", unavailable: "Piyaz");

        var indexed = await WaitForAsync(id, doc => doc is not null);

        indexed!.Name.Should().Be("Kadıköy Köftecisi");
        indexed.MenuItems.Should().Equal("İzmir Köfte");
    }

    [Fact]
    public async Task Renamed_restaurant_is_updated_in_search_index()
    {
        var id = await CreateRestaurantAsync("Eski Ad");
        await WaitForAsync(id, doc => doc?.Name == "Eski Ad");

        await ChangeAsync(id, r => r.Rename(TestAuth.OwnerId, "Yeni Ad"));

        var indexed = await WaitForAsync(id, doc => doc?.Name == "Yeni Ad");
        indexed!.Name.Should().Be("Yeni Ad");
    }

    [Fact]
    public async Task Indexing_does_not_change_the_aggregate_version()
    {
        // AsNoTracking tuzağı: indexer restoranı takip ederek yükleseydi SaveChanges'te versiyonu artardı.
        var id = await CreateRestaurantAsync("Versiyon Testi");
        await WaitForAsync(id, doc => doc is not null);
        await WaitUntilOutboxProcessedAsync(id);

        (await VersionOfAsync(id)).Should().Be(1);
    }

    [Fact]
    public async Task Older_version_does_not_overwrite_newer_document_and_row_counts_as_processed()
    {
        var id = await CreateRestaurantAsync("Ilk Ad");
        await WaitForAsync(id, doc => doc is not null);

        // Başka bir indexer'ın daha yeni bir versiyonu (100) zaten yazmış olduğunu taklit et.
        var newer = await Elastic.IndexAsync(
            new { name = "Daha Yeni", menuItems = Array.Empty<string>() }, Index, id,
            i => i.Version(100).VersionType(VersionType.External), Ct);
        newer.IsValidResponse.Should().BeTrue(newer.DebugInformation);

        // Restoran değişir (versiyon 2): indexer 409 alır, bunu başarı sayar.
        await ChangeAsync(id, r => r.Rename(TestAuth.OwnerId, "Eski Veri"));
        await WaitUntilOutboxProcessedAsync(id);

        (await GetAsync(id))!.Name.Should().Be("Daha Yeni");
        await using var db = factory.CreateDbContext();
        var failed = await db.Database
            .SqlQuery<int>($"SELECT attempt_count AS \"Value\" FROM outbox_messages WHERE content->>'RestaurantId' = {id.ToString()} AND attempt_count > 0")
            .ToListAsync(Ct);
        failed.Should().BeEmpty();
    }

    [Fact]
    public async Task Alias_points_to_the_versioned_index_the_code_expects()
    {
        var alias = await Elastic.Indices.GetAliasAsync(new Elastic.Clients.Elasticsearch.IndexManagement.GetAliasRequest(
            Names.Parse(Index, System.Globalization.CultureInfo.InvariantCulture)), Ct);

        alias.IsValidResponse.Should().BeTrue(alias.DebugInformation);
        alias.Aliases!.Keys.Select(k => k.ToString()).Should().Equal(RestaurantSearchIndex.CurrentName);
    }

    [Fact]
    public async Task Fill_writes_every_restaurant_in_the_database_even_without_outbox_events()
    {
        // Reindex'in "doldur" adımı: outbox'a bakmaz, Postgres'teki her restoranı yazar.
        var id = await CreateRestaurantAsync("Doldurma Testi");
        const string scratch = "fill_test_restaurants"; // "restaurants*" kalıbına uymasın: alias geçişi silmesin
        await Elastic.Indices.DeleteAsync(scratch, Ct);
        (await Elastic.Indices.CreateAsync(RestaurantSearchIndex.CreateRequest(scratch), Ct)).IsValidResponse.Should().BeTrue();

        await using var db = factory.CreateDbContext();
        var written = await ElasticsearchIndexInitializer.FillFromDatabaseAsync(Elastic, db, scratch, NullLogger.Instance, Ct);
        await Elastic.Indices.RefreshAsync(scratch, Ct);

        var restaurantCount = await db.Restaurants.CountAsync(Ct);
        written.Should().Be(restaurantCount);
        (await Elastic.CountAsync(c => c.Indices(scratch), Ct)).Count.Should().Be(restaurantCount);
        (await Elastic.GetAsync<IndexedRestaurant>(scratch, id, Ct)).Source!.Name.Should().Be("Doldurma Testi");

        // Tekrar çalıştırmak güvenli: aynı versiyonlar 409 alır, hata sayılmaz.
        var again = () => ElasticsearchIndexInitializer.FillFromDatabaseAsync(Elastic, db, scratch, NullLogger.Instance, Ct);
        await again.Should().NotThrowAsync();
    }

    private async Task<Guid> CreateRestaurantAsync(string name, string available = "Ayran", string? unavailable = null)
    {
        await using var db = factory.CreateDbContext();
        var restaurant = RestaurantAggregate.Create(TestAuth.OwnerId, name, TestZones.Point(40.99, 29.03), TestZones.Kadikoy()).Value;
        restaurant.AddMenuItem(TestAuth.OwnerId, available, Money.Create(50m).Value);
        if (unavailable is not null)
        {
            var item = restaurant.AddMenuItem(TestAuth.OwnerId, unavailable, Money.Create(30m).Value).Value;
            restaurant.MarkUnavailable(TestAuth.OwnerId, item.Id);
        }
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync(Ct);
        return restaurant.Id;
    }

    private async Task ChangeAsync(Guid id, Func<RestaurantAggregate, BuildingBlocks.Domain.Result> change)
    {
        await using var db = factory.CreateDbContext();
        var restaurant = await db.Restaurants.SingleAsync(r => r.Id == id, Ct);
        change(restaurant).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync(Ct);
    }

    private async Task<long> VersionOfAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.Restaurants.Where(r => r.Id == id)
            .Select(r => EF.Property<long>(r, "Version")).SingleAsync(Ct);
    }

    private async Task<IndexedRestaurant?> GetAsync(Guid id)
    {
        var response = await Elastic.GetAsync<IndexedRestaurant>(Index, id, Ct);
        return response.Found ? response.Source : null;
    }

    // Indexer asenkron çalışır (~1 sn polling): koşul sağlanana kadar kısa aralıklarla bak.
    private async Task<IndexedRestaurant?> WaitForAsync(Guid id, Func<IndexedRestaurant?, bool> condition)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (true)
        {
            var doc = await GetAsync(id);
            if (condition(doc))
                return doc;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Restoran {id} için arama dokümanı beklenen hâle gelmedi. Son hâl: {doc?.Name ?? "yok"}");
            await Task.Delay(200, Ct);
        }
    }

    private async Task WaitUntilOutboxProcessedAsync(Guid id)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (true)
        {
            await using var db = factory.CreateDbContext();
            var pending = await db.Database
                .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM outbox_messages WHERE content->>'RestaurantId' = {id.ToString()} AND processed_at IS NULL")
                .SingleAsync(Ct);
            if (pending == 0)
                return;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Restoran {id} için {pending} outbox satırı işlenmedi.");
            await Task.Delay(200, Ct);
        }
    }

    // Elasticsearch'teki dokümanın testte ihtiyaç duyulan kısmı (client JSON'u camelCase okur).
    public sealed record IndexedRestaurant(string Name, IReadOnlyList<string> MenuItems);
}
