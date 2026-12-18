using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Xunit;

namespace Identity.IntegrationTests;

// Gerçek Postgres container'ı ve testlere özel, geçici bir RSA anahtarıyla uygulamayı ayağa kaldırır.
public sealed class IdentityApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private readonly string _keyPath = Path.Combine(Path.GetTempPath(), $"fooddispatch-test-{Guid.NewGuid():N}.pem");

    public async ValueTask InitializeAsync()
    {
        using (var rsa = RSA.Create(2048))
            await File.WriteAllTextAsync(_keyPath, rsa.ExportPkcs8PrivateKeyPem());

        await _postgres.StartAsync();
        CreateClient().Dispose(); // uygulama açılır, migration ve roller uygulanır
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:IdentityDb", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SigningKeyPath", _keyPath);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedOnStartup", "false");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        File.Delete(_keyPath);
    }
}

[CollectionDefinition(Name)]
public sealed class IdentityApiTestGroup : ICollectionFixture<IdentityApiFactory>
{
    public const string Name = "IdentityApi";
}
