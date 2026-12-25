using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Ordering.Api.Infrastructure.Persistence;
using Ordering.Api.Infrastructure.Restaurants;
using Testcontainers.PostgreSql;
using Xunit;

namespace Ordering.IntegrationTests;

// Gerçek bir Postgres container'ıyla uygulamayı ayağa kaldırır; açılışta migration çalışır.
public sealed class OrderingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();

    // Restaurant servisi testlerde çalışmaz; RestaurantClient bu sahte handler ile konuşur.
    public FakeRestaurantApi Restaurants { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        CreateClient().Dispose(); // uygulama açılır, migration uygulanır
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:OrderingDb", _postgres.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        // Timeout testi uzun sürmesin.
        builder.UseSetting("Services:Restaurant:TimeoutSeconds", "1");
        builder.ConfigureTestServices(services =>
        {
            // Identity servisi yok: token'lar test anahtarıyla üretilip doğrulanır (TestAuth).
            TestAuth.UseTestJwt(services);
            services.AddHttpClient<RestaurantClient>().ConfigurePrimaryHttpMessageHandler(() => Restaurants);
        });
    }

    // Testlerin veritabanına doğrudan erişmesi için (ör. eşleme ve eşzamanlılık testleri).
    public OrderingDbContext CreateDbContext() =>
        Services.CreateScope().ServiceProvider.GetRequiredService<OrderingDbContext>();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class OrderingApiTestGroup : ICollectionFixture<OrderingApiFactory>
{
    public const string Name = "OrderingApi";
}
