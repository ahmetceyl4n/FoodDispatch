using BuildingBlocks.Infrastructure.Behaviors;
using FluentValidation;
using Identity.Api.Features;
using Identity.Api.Infrastructure.Persistence;
using Identity.Api.Infrastructure.Tokens;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<UsersDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("IdentityDb"))
    .UseSnakeCaseNamingConvention());

// AddIdentityCore: sadece kullanıcı/rol yönetimi (UserManager, RoleManager, şifre hash'leme).
// AddIdentity'nin getirdiği cookie oturumu yok; kimlik JWT ile taşınıyor (ADR-0016).
builder.Services
    .AddIdentityCore<IdentityUser<Guid>>(options =>
    {
        options.User.RequireUniqueEmail = true;
        // Karmaşıklık kuralları (büyük harf, sembol) yerine uzunluk: NIST SP 800-63B'nin önerisi.
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        // Art arda 5 yanlış şifreden sonra hesap 5 dakika kilitlenir (LoginHandler).
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<UsersDbContext>();

// Token üretimi (ADR-0016). Anahtar dosyası açılışta okunur; yoksa uygulama başlamaz (aşağıda).
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton(sp =>
{
    var path = sp.GetRequiredService<IOptions<JwtOptions>>().Value.SigningKeyPath;
    return new SigningKey(Path.Combine(builder.Environment.ContentRootPath, path));
});
builder.Services.AddSingleton<TokenIssuer>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly, includeInternalTypes: true);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Fail fast: anahtar dosyası eksik ya da bozuksa ilk login'de değil, açılışta hata ver.
// (Build'den sonra olduğu için "dotnet ef" migration üretirken anahtar aranmaz.)
app.Services.GetRequiredService<SigningKey>();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<UsersDbContext>().Database.MigrateAsync();
    await IdentitySeeder.SeedRolesAsync(scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>());
}

// Sadece lokal: restoran sahibi ve kurye test hesapları. Şifre config'te yoksa atlanır.
var seedPassword = app.Configuration["Database:SeedUserPassword"];
if (app.Configuration.GetValue<bool>("Database:SeedOnStartup") && !string.IsNullOrEmpty(seedPassword))
{
    await using var scope = app.Services.CreateAsyncScope();
    await IdentitySeeder.SeedDevelopmentUsersAsync(
        scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>(), seedPassword, app.Logger);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapIdentityEndpoints();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

await app.RunAsync();

// Integration testlerinde WebApplicationFactory<Program> için görünür olsun diye.
public partial class Program;
