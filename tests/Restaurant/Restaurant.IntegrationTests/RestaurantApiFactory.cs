using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Persistence;
using Testcontainers.PostgreSql;
using Xunit;

namespace Restaurant.IntegrationTests;

// Testler için gerçek bir Postgres container'ı açar ve uygulamayı ona bağlar.
// Container tüm test sınıfları için bir kez açılır (collection fixture), migration'lar açılışta uygulanır.
public sealed class RestaurantApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Compose'daki imaj PostGIS + TimescaleDB içeriyor ve çok büyük; şu an bunlara ihtiyaç yok.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        // İlk istemci oluşturulunca uygulama ayağa kalkar ve migration'ları uygular.
        CreateClient().Dispose();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:RestaurantDb", _postgres.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
    }

    // Testlerin veritabanına doğrudan erişmesi için (ör. eşzamanlılık testi).
    public RestaurantDbContext CreateDbContext() =>
        Services.CreateScope().ServiceProvider.GetRequiredService<RestaurantDbContext>();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class RestaurantApiTestGroup : ICollectionFixture<RestaurantApiFactory>
{
    public const string Name = "RestaurantApi";
}
