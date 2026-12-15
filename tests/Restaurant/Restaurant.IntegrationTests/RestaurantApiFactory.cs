using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace Restaurant.IntegrationTests;

// Testler için gerçek Postgres ve Redis container'ları açar ve uygulamayı ona bağlar.
// Container tüm test sınıfları için bir kez açılır (collection fixture), migration'lar açılışta uygulanır.
public sealed class RestaurantApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Compose'daki imaj PostGIS + TimescaleDB içeriyor ve çok büyük; şu an bunlara ihtiyaç yok.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgis/postgis:18-3.7-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        // İlk istemci oluşturulunca uygulama ayağa kalkar ve migration'ları uygular.
        CreateClient().Dispose();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:RestaurantDb", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        // Testler kendi verisini kurar; appsettings.Development.json'daki seed kapatılır.
        builder.UseSetting("Database:SeedOnStartup", "false");
    }

    // Testlerin veritabanına doğrudan erişmesi için (ör. eşzamanlılık testi).
    public RestaurantDbContext CreateDbContext() =>
        Services.CreateScope().ServiceProvider.GetRequiredService<RestaurantDbContext>();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class RestaurantApiTestGroup : ICollectionFixture<RestaurantApiFactory>
{
    public const string Name = "RestaurantApi";
}
