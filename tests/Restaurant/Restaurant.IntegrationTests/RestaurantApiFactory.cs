using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Infrastructure.Persistence;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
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
    // Compose'daki ayarların aynısı. Testcontainers.Elasticsearch modülü yerine genel container:
    // modül güvenlik açık (HTTPS + şifre) varsayıyor, güvenlik kapalıyken "hazır" kontrolü hiç bitmiyor.
    private readonly IContainer _elasticsearch = new ContainerBuilder("elasticsearch:9.5.7")
        .WithEnvironment("discovery.type", "single-node")
        .WithEnvironment("xpack.security.enabled", "false")
        .WithEnvironment("ES_JAVA_OPTS", "-Xms512m -Xmx512m")
        .WithEnvironment("ingest.geoip.downloader.enabled", "false")
        .WithPortBinding(ElasticsearchPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r
            .ForPort(ElasticsearchPort)
            .ForPath("/_cluster/health?wait_for_status=yellow&timeout=5s")))
        .Build();

    private const ushort ElasticsearchPort = 9200;

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _elasticsearch.StartAsync());
        // İlk istemci oluşturulunca uygulama ayağa kalkar ve migration'ları uygular.
        CreateClient().Dispose();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:RestaurantDb", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Elasticsearch", ElasticsearchUrl());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        // Testler kendi verisini kurar; appsettings.Development.json'daki seed kapatılır.
        builder.UseSetting("Database:SeedOnStartup", "false");
        // Identity servisi yok: token'lar test anahtarıyla üretilip doğrulanır (TestAuth).
        builder.ConfigureTestServices(TestAuth.UseTestJwt);
    }

    // Testlerin veritabanına doğrudan erişmesi için (ör. eşzamanlılık testi).
    public RestaurantDbContext CreateDbContext() =>
        Services.CreateScope().ServiceProvider.GetRequiredService<RestaurantDbContext>();

    // Docker, container'ın 9200 portunu makinede rastgele boş bir porta bağlar.
    private string ElasticsearchUrl() =>
        $"http://{_elasticsearch.Hostname}:{_elasticsearch.GetMappedPublicPort(ElasticsearchPort)}";

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await _elasticsearch.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class RestaurantApiTestGroup : ICollectionFixture<RestaurantApiFactory>
{
    public const string Name = "RestaurantApi";
}
