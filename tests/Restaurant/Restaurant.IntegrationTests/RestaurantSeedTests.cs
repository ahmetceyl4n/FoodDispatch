using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Features.ListRestaurantsForLocation;
using Xunit;

namespace Restaurant.IntegrationTests;

// Seed verisi CI'da da domain kurallarından geçsin: geçersiz bir bölge yazılırsa bu test kırılır.
[Collection(RestaurantApiTestGroup.Name)]
public sealed class RestaurantSeedTests(RestaurantApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seed_runs_twice_without_duplicates_and_respects_the_bosphorus()
    {
        // Seed açık iki ayrı uygulama açılışı: ikincisi hiçbir şey eklememeli.
        await using (var first = SeededApp())
            first.CreateClient().Dispose(); // CreateClient uygulamayı başlatır → seed çalışır

        await using var second = SeededApp();
        using var client = second.CreateClient();

        await using (var db = factory.CreateDbContext())
            (await db.Restaurants.CountAsync(r => r.Name == "Kadıköy Dürüm Evi", Ct)).Should().Be(1);

        var kadikoy = await ListNamesAsync(client, "lat=40.99&lng=29.03");
        kadikoy.Should().Contain("Kadıköy Dürüm Evi").And.NotContain("Moda Balıkçısı"); // Moda kapalı

        // Beşiktaş, Kadıköy'e ~6 km ama boğazın karşısında: Kadıköy'deki restoran teslimat yapmıyor.
        var besiktas = await ListNamesAsync(client, "lat=41.045&lng=29.005");
        besiktas.Should().Contain("Beşiktaş Köftecisi").And.NotContain("Kadıköy Dürüm Evi");
    }

    private WebApplicationFactory<Program> SeededApp() =>
        factory.WithWebHostBuilder(b => b.UseSetting("Database:SeedOnStartup", "true"));

    private static async Task<List<string>> ListNamesAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<RestaurantSummaryResponse>>($"/restaurants?{query}", Ct))!
            .Select(r => r.Name)
            .ToList();
}
