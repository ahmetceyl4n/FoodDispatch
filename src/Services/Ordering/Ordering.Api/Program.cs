using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Ordering.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<OrderingDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("OrderingDb"))
    .UseSnakeCaseNamingConvention() // OrderItem → order_items
    .AddInterceptors(
        new OutboxInterceptor(),             // önce: event'ler outbox satırına çevrilir (ADR-0013)
        new AggregateVersionInterceptor())); // sonra: aggregate seviyesinde concurrency (ADR-0009)

// Token doğrulaması (ADR-0015). Varsayılan kapalı: endpoint AllowAnonymous demiyorsa token gerekir.
// Sipariş vermek her zaman giriş ister; Ordering'de anonim endpoint olmayacak (health hariç).
builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Lokal geliştirme ve Compose için: açılışta bekleyen migration'ları uygula.
// Birden çok kopya çalıştığında (Kubernetes) migration ayrı bir adımda yapılacak.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages(); // gövdesiz hata yanıtları (401, 404) da ProblemDetails olarak döner

app.UseAuthentication();
app.UseAuthorization();

// liveness: process ayakta mı?  readiness: trafik almaya hazır mı? (bağımlılık kontrolleri sonra)
app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapHealthChecks("/health/ready").AllowAnonymous();

await app.RunAsync();

// Integration testlerinde WebApplicationFactory<Program> için görünür olsun diye.
public partial class Program;
