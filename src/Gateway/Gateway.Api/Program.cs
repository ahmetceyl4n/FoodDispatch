// API gateway: istemcilerin konuştuğu tek adres. İstekleri route kurallarına göre servislere iletir (YARP).
// Route ve cluster tanımları appsettings.json'daki "ReverseProxy" bölümünde; kod sadece YARP'ı devreye alır.
// JWT doğrulaması ve rate limiting sonraki adımlarda bu dosyaya, MapReverseProxy'den önce middleware olarak eklenecek.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHealthChecks();

var app = builder.Build();

// Gateway'in kendi sağlığı; arkadaki servislerin durumunu yansıtmaz (onlara YARP'ın aktif health check'i bakar).
app.MapHealthChecks("/health/live");

app.MapReverseProxy();

await app.RunAsync();

// Integration testlerinde WebApplicationFactory<Program> için görünür olsun diye.
public partial class Program;
