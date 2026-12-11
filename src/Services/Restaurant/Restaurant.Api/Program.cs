using BuildingBlocks.Infrastructure.Behaviors;
using BuildingBlocks.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<RestaurantDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("RestaurantDb"))
    .UseSnakeCaseNamingConvention() // MenuItem → menu_items, IsOpen → is_open
    .AddInterceptors(new AggregateVersionInterceptor())); // Aggregate seviyesinde concurrency (ADR-0009)

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly, includeInternalTypes: true);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Lokal geliştirme ve Compose için: açılışta bekleyen migration'ları uygula.
// Birden çok kopya çalıştığında (Kubernetes) migration ayrı bir adımda yapılacak.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<RestaurantDbContext>().Database.MigrateAsync();
}

// liveness: process ayakta mı? (Kubernetes'te pod'un yeniden başlatılıp başlatılmayacağına karar verir)
app.MapHealthChecks("/health/live");
// readiness: trafik almaya hazır mı? (ileride Postgres ve Redis kontrolleri buraya eklenecek)
app.MapHealthChecks("/health/ready");

await app.RunAsync();
