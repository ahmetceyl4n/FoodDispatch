using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Behaviors;
using BuildingBlocks.Infrastructure.Http;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Persistence.Outbox;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ordering.Api.Features;
using Ordering.Api.Infrastructure.Persistence;
using Ordering.Api.Infrastructure.Restaurants;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<OrderingDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("OrderingDb"))
    .UseSnakeCaseNamingConvention() // OrderItem → order_items
    .AddInterceptors(
        new OutboxInterceptor(),             // önce: event'ler outbox satırına çevrilir (ADR-0013)
        new AggregateVersionInterceptor())); // sonra: aggregate seviyesinde concurrency (ADR-0009)

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>)); // handler'dan önce: bozuk istek 400 döner
});
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly, includeInternalTypes: true);

// Restaurant'a senkron çağrı (ADR-0005, ADR-0019). Timeout şart: Restaurant takılırsa sipariş isteği
// sonsuza kadar asılı kalmasın, kısa sürede 503 dönsün. Retry ve circuit breaker Polly ile sonra gelecek.
builder.Services.AddHttpClient<RestaurantClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Services:Restaurant:BaseUrl"]
        ?? throw new InvalidOperationException("Services:Restaurant:BaseUrl ayarı eksik."));
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Services:Restaurant:TimeoutSeconds", 3));
});

// Token doğrulaması (ADR-0015). Varsayılan kapalı: endpoint AllowAnonymous demiyorsa token gerekir.
// Sipariş vermek her zaman giriş ister; Ordering'de anonim endpoint olmayacak (health hariç).
builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>(); // aynı siparişe eşzamanlı yazma → 409
builder.Services.AddHealthChecks();

var app = builder.Build();

// Lokal geliştirme ve Compose için: açılışta bekleyen migration'ları uygula.
// Birden çok kopya çalıştığında (Kubernetes) migration ayrı bir adımda yapılacak.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.MigrateAsync();
}

// Yakalanmayan exception'lar ProblemDetails olarak döner. Bozuk JSON gibi istemci hataları 400 kalsın, 500 görünmesin.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages(); // gövdesiz hata yanıtları (401, 404) da ProblemDetails olarak döner

app.UseAuthentication();
app.UseAuthorization();

app.MapOrderEndpoints();

// liveness: process ayakta mı?  readiness: trafik almaya hazır mı? (bağımlılık kontrolleri sonra)
app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapHealthChecks("/health/ready").AllowAnonymous();

await app.RunAsync();

// Integration testlerinde WebApplicationFactory<Program> için görünür olsun diye.
public partial class Program;
