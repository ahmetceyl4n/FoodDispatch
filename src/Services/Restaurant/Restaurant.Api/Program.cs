using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Behaviors;
using BuildingBlocks.Infrastructure.Caching;
using BuildingBlocks.Infrastructure.Http;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Persistence.Outbox;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Features;
using Restaurant.Api.Infrastructure.Persistence;
using Restaurant.Api.Infrastructure.Search;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<RestaurantDbContext>(options => options
    .UseNpgsql(
        builder.Configuration.GetConnectionString("RestaurantDb"),
        npgsql => npgsql.UseNetTopologySuite()) // Point/Polygon ↔ PostGIS geometry (ADR-0011)
    .UseSnakeCaseNamingConvention() // MenuItem → menu_items, IsOpen → is_open
    .AddInterceptors(
        new OutboxInterceptor(),             // önce: event'ler outbox satırına çevrilir (ADR-0013)
        new AggregateVersionInterceptor())); // sonra: aggregate seviyesinde concurrency (ADR-0009)

// Redis cache (ADR-0010). Redis ölürse istekler beklemesin diye süreler kısa tutulur.
builder.Services.AddStackExchangeRedisCache(options =>
{
    var redis = ConfigurationOptions.Parse(builder.Configuration.GetConnectionString("Redis")!);
    redis.AbortOnConnectFail = false;              // Açılışta Redis yoksa uygulama yine kalksın, arkada bağlanmayı denesin
    redis.ConnectTimeout = 1000;                   // Bağlanma için en fazla 1 sn bekle (varsayılan 5 sn)
    redis.SyncTimeout = 1000;                      // Her komutun cevabı için en fazla 1 sn bekle
    redis.AsyncTimeout = 1000;
    redis.BacklogPolicy = BacklogPolicy.FailFast;  // Bağlantı kopukken komutları kuyrukta bekletme, hemen hata ver
    options.ConfigurationOptions = redis;
    options.InstanceName = "restaurant-api:";      // Redis ortak; anahtarlar diğer servislerinkiyle karışmasın
});

// Restoran araması için Elasticsearch (ADR-0013). Veri Postgres'ten outbox ile kopyalanır:
// indexer arka planda outbox'ı okur, index'i de o oluşturur (Elasticsearch kapalıysa API yine açılır).
builder.Services.AddRestaurantSearch(builder.Configuration);
builder.Services.AddHostedService<RestaurantSearchIndexer>();

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    // Sıra önemli: önce doğrulama, sonra handler, en son başarılıysa cache silme.
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(CacheInvalidationBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly, includeInternalTypes: true);

// Token doğrulaması (ADR-0015). Varsayılan kapalı: endpoint AllowAnonymous demiyorsa token gerekir.
builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Lokal geliştirme ve Compose için: açılışta bekleyen migration'ları uygula.
// Birden çok kopya çalıştığında (Kubernetes) migration ayrı bir adımda yapılacak.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<RestaurantDbContext>().Database.MigrateAsync();
}

// Sadece lokal geliştirme ve Compose: boş veritabanı yerine örnek İstanbul restoranları.
if (app.Configuration.GetValue<bool>("Database:SeedOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await RestaurantSeeder.SeedAsync(
        scope.ServiceProvider.GetRequiredService<RestaurantDbContext>(),
        app.Logger,
        CancellationToken.None);
}

// Yakalanmayan exception'lar ProblemDetails olarak döner; çakışma 409, diğerleri 500.
// İstisna: eksik/bozuk parametre (ör. lat yok). Geliştirme ortamında ASP.NET Core bunu exception olarak fırlatır;
// içindeki durum kodu (400) kullanılır, yoksa istemcinin hatası 500 görünürdü.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
// Gövdesiz hata yanıtları (ör. bozuk JSON → 400) da ProblemDetails formatında döner.
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapRestaurantEndpoints();

// liveness: process ayakta mı? (Kubernetes'te pod'un yeniden başlatılıp başlatılmayacağına karar verir)
app.MapHealthChecks("/health/live").AllowAnonymous();
// readiness: trafik almaya hazır mı? (ileride Postgres ve Redis kontrolleri buraya eklenecek)
app.MapHealthChecks("/health/ready").AllowAnonymous();

await app.RunAsync();

// Integration testlerinde WebApplicationFactory<Program> için görünür olsun diye.
public partial class Program;
