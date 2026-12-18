using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

// API gateway: istemcilerin konuştuğu tek adres. İstekleri route kurallarına göre servislere iletir (YARP).
// Route ve cluster tanımları appsettings.json'daki "ReverseProxy" bölümünde; kod sadece YARP'ı devreye alır.
var builder = WebApplication.CreateBuilder(args);

// Token doğrulaması (ADR-0015): gateway sadece "geçerli bir token var mı?" sorusuna bakar.
// Yetki kararını (rol, sahiplik) servis verir. Servislerdeki ayarın aynısı (BuildingBlocks'taki AddJwtAuthentication);
// gateway, EF Core ve MediatR'ı da getiren BuildingBlocks'a bu birkaç satır için bağlanmasın diye burada tekrar yazıldı.
var jwt = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = jwt["Authority"];
        options.Audience = jwt["Audience"];
        options.RequireHttpsMetadata = jwt.GetValue("RequireHttpsMetadata", true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "sub";
        options.TokenValidationParameters.RoleClaimType = "role";
    });

// Varsayılan kapalı: route'ta "AuthorizationPolicy": "anonymous" yazmıyorsa geçerli token gerekir.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHealthChecks();

var app = builder.Build();

// Sıra önemli: önce token okunur (kim?), sonra route'un politikasına bakılır (girebilir mi?), en son iletilir.
app.UseAuthentication();
app.UseAuthorization();

// Gateway'in kendi sağlığı; arkadaki servislerin durumunu yansıtmaz (onlara YARP'ın aktif health check'i bakar).
app.MapHealthChecks("/health/live").AllowAnonymous();

// Authorization header'ı servise olduğu gibi iletilir; servis token'ı kendisi tekrar doğrular.
app.MapReverseProxy();

await app.RunAsync();

// Integration testlerinde WebApplicationFactory<Program> için görünür olsun diye.
public partial class Program;
