using System.Net;
using System.Net.Http.Json;
using Elastic.Clients.Elasticsearch;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Features.SearchRestaurants;
using Xunit;

namespace Restaurant.IntegrationTests;

// GET /restaurants/search: Elasticsearch'ten okur. Restoranlar API ile oluşturulur, indexer onları
// arka planda Elasticsearch'e yazar. Her test kendi uzak bölgesini kullanır; diğer testlerin
// restoranları o noktaya teslimat yapmadığı için sonuçlara karışmaz.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantSearchTests(RestaurantApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient().AsOwner();
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ElasticsearchClient Elastic => factory.Services.GetRequiredService<ElasticsearchClient>();

    [Fact]
    public async Task Word_prefix_finds_restaurant_regardless_of_case_and_turkish_letters()
    {
        var zone = Square(minLat: 41.00, minLng: 39.70); // Trabzon
        var id = await CreateAsync("Trabzon Köftecisi", 41.05, 39.75, zone, menu: "Ayran");
        await CreateAsync("Pideci Hasan", 41.05, 39.75, zone, menu: "Kaşarlı Pide");
        await IndexedAsync();

        // "kofte" bütün kelime olarak "köftecisi"ne uymaz; önek araması yakalar.
        (await SearchAsync("kofte", 41.04, 39.74)).Items.Select(r => r.Id).Should().Equal(id);
        (await SearchAsync("KÖFTE", 41.04, 39.74)).Items.Select(r => r.Id).Should().Equal(id);
    }

    [Fact]
    public async Task Typo_is_tolerated()
    {
        var zone = Square(minLat: 39.90, minLng: 41.25); // Erzurum
        var id = await CreateAsync("Urfa Lahmacun Salonu", 39.95, 41.30, zone, menu: "Ayran");
        await IndexedAsync();

        (await SearchAsync("lahmcun", 39.94, 41.29)).Items.Select(r => r.Id).Should().Equal(id); // bir harf eksik
    }

    [Fact]
    public async Task Menu_item_is_searchable()
    {
        var zone = Square(minLat: 41.28, minLng: 36.30); // Samsun
        var id = await CreateAsync("Karadeniz Sofrası", 41.33, 36.35, zone, menu: "Kuymak");
        await IndexedAsync();

        (await SearchAsync("kuymak", 41.32, 36.34)).Items.Select(r => r.Id).Should().Equal(id);
    }

    [Fact]
    public async Task Name_match_ranks_above_menu_match_and_ties_go_to_the_nearest()
    {
        var zone = Square(minLat: 38.70, minLng: 35.45); // Kayseri
        var farName = await CreateAsync("Köfteci Ramiz", 38.79, 35.54, zone, menu: "Ayran");      // ~12 km
        var nearName = await CreateAsync("Köfte Evi", 38.75, 35.50, zone, menu: "Ayran");         // ~6 km
        var menuOnly = await CreateAsync("Dönerci Ali", 38.71, 35.46, zone, menu: "Köfte Ekmek"); // ~700 m
        await IndexedAsync();

        var ids = (await SearchAsync("köfte", 38.705, 35.455)).Items.Select(r => r.Id);

        // Önce adı uyanlar (kendi aralarında yakından uzağa), sonra sadece menüsü uyan; o en yakın olsa bile.
        ids.Should().Equal(nearName, farName, menuOnly);
    }

    [Fact]
    public async Task Closed_archived_and_out_of_zone_restaurants_are_not_returned()
    {
        var zone = Square(minLat: 37.85, minLng: 32.45); // Konya
        var visible = await CreateAsync("Konya Etli Ekmek", 37.90, 32.50, zone, menu: "Etli Ekmek");
        await CreateAsync("Kapali Etli Ekmek", 37.90, 32.50, zone, menu: "Etli Ekmek", open: false);
        var archived = await CreateAsync("Arsiv Etli Ekmek", 37.90, 32.50, zone, menu: "Etli Ekmek");
        (await _client.PostAsync($"/restaurants/{archived}/archive", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        // Açık ama bölgesi bu noktayı kapsamıyor (bölge 0.1° kuzeyde).
        await CreateAsync("Uzak Etli Ekmek", 37.97, 32.50, Square(minLat: 37.96, minLng: 32.45), menu: "Etli Ekmek");
        await IndexedAsync();

        (await SearchAsync("etli ekmek", 37.86, 32.46)).Items.Select(r => r.Id).Should().Equal(visible);
        (await SearchAsync(null, 37.86, 32.46)).Items.Select(r => r.Id).Should().Equal(visible);
    }

    [Fact]
    public async Task Empty_query_lists_nearest_first_with_meters()
    {
        var zone = Square(minLat: 40.18, minLng: 29.05); // Bursa
        var far = await CreateAsync("Uzak Iskender", 40.27, 29.14, zone, menu: "Iskender");
        var near = await CreateAsync("Yakin Iskender", 40.19, 29.06, zone, menu: "Iskender");
        await IndexedAsync();

        var items = (await SearchAsync(null, 40.185, 29.055)).Items;

        items.Select(r => r.Id).Should().Equal(near, far);
        items[0].DistanceMeters.Should().BeInRange(500, 1000);    // ~700 m
        items[1].DistanceMeters.Should().BeInRange(11000, 13000); // ~12 km
    }

    [Fact]
    public async Task Results_are_paged()
    {
        var zone = Square(minLat: 39.75, minLng: 30.50); // Eskişehir
        var ids = new[]
        {
            await CreateAsync("Cibörek 1", 39.76, 30.51, zone, menu: "Cibörek"),
            await CreateAsync("Cibörek 2", 39.78, 30.53, zone, menu: "Cibörek"),
            await CreateAsync("Cibörek 3", 39.80, 30.55, zone, menu: "Cibörek"),
        };
        await IndexedAsync();

        var first = await SearchAsync(null, 39.755, 30.505, page: 1, pageSize: 2);
        var second = await SearchAsync(null, 39.755, 30.505, page: 2, pageSize: 2);

        first.Total.Should().Be(3);
        first.Items.Select(r => r.Id).Should().Equal(ids[0], ids[1]);
        second.Items.Select(r => r.Id).Should().Equal(ids[2]);
    }

    [Theory]
    [InlineData("/restaurants/search?q=kofte")]                       // konum yok
    [InlineData("/restaurants/search?q=kofte&lat=95&lng=29")]         // geçersiz enlem
    [InlineData("/restaurants/search?lat=41&lng=29&pageSize=51")]     // sayfa çok büyük
    [InlineData("/restaurants/search?lat=41&lng=29&page=0")]
    [InlineData("/restaurants/search?lat=41&lng=29&page=300&pageSize=50")] // ilk 10.000 sonucun ötesi
    public async Task Invalid_request_returns_400(string url)
    {
        var response = await _client.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Returns_503_when_elasticsearch_is_unreachable()
    {
        // Aynı uygulama, ama Elasticsearch adresi kapalı bir port: bağlantı reddedilir.
        await using var broken = factory.WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Elasticsearch", "http://localhost:1"));
        using var client = broken.CreateClient();

        var response = await client.GetAsync("/restaurants/search?q=kofte&lat=41&lng=29", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    // 0.1° kare (~11 km × ~9 km), [boylam, enlem] çiftleri, kapalı halka.
    private static double[][] Square(double minLat, double minLng) =>
    [
        [minLng, minLat], [minLng + 0.1, minLat], [minLng + 0.1, minLat + 0.1], [minLng, minLat + 0.1], [minLng, minLat],
    ];

    private sealed record IdResponse(Guid Id);

    private readonly List<(Guid Id, bool Open)> _created = [];

    private async Task<Guid> CreateAsync(string name, double lat, double lng, double[][] zone, string menu, bool open = true)
    {
        var created = await _client.PostAsJsonAsync(
            "/restaurants", new { name, latitude = lat, longitude = lng, deliveryZone = zone }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<IdResponse>(Ct))!.Id;

        (await _client.PostAsJsonAsync($"/restaurants/{id}/menu-items", new { name = menu, price = 80m }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        if (open)
            (await _client.PostAsync($"/restaurants/{id}/open", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        _created.Add((id, open));
        return id;
    }

    // Indexer asenkron (~1 sn): oluşturulan her restoranın dokümanı son hâline gelene kadar bekle.
    // Sonra refresh: GET ile doküman hemen okunur, ama arama ancak refresh'ten sonra görür (near real-time).
    private async Task IndexedAsync()
    {
        foreach (var (id, open) in _created)
        {
            var deadline = DateTime.UtcNow + WaitLimit;
            while (true)
            {
                var doc = await Elastic.GetAsync<IndexedState>("restaurants", id, Ct);
                var archived = await IsArchivedAsync(id);
                if (doc.Found && doc.Source!.IsArchived == archived && (archived || doc.Source.IsOpen == open))
                    break;
                if (DateTime.UtcNow > deadline)
                    throw new TimeoutException($"Restoran {id} Elasticsearch'te beklenen hâle gelmedi.");
                await Task.Delay(200, Ct);
            }
        }
        (await Elastic.Indices.RefreshAsync("restaurants", Ct)).IsValidResponse.Should().BeTrue();
    }

    private async Task<bool> IsArchivedAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.Restaurants.Where(r => r.Id == id).Select(r => r.IsArchived).SingleAsync(Ct);
    }

    private async Task<SearchRestaurantsResponse> SearchAsync(string? q, double lat, double lng, int? page = null, int? pageSize = null)
    {
        var url = FormattableString.Invariant($"/restaurants/search?lat={lat}&lng={lng}");
        if (q is not null)
            url += $"&q={Uri.EscapeDataString(q)}";
        if (page is not null)
            url += FormattableString.Invariant($"&page={page}");
        if (pageSize is not null)
            url += FormattableString.Invariant($"&pageSize={pageSize}");

        var response = await _client.GetAsync(url, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<SearchRestaurantsResponse>(Ct))!;
    }

    public sealed record IndexedState(bool IsOpen, bool IsArchived);
}
