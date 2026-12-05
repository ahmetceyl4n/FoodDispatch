var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();

var app = builder.Build();

// liveness: process ayakta mı? (Kubernetes'te pod'un yeniden başlatılıp başlatılmayacağına karar verir)
app.MapHealthChecks("/health/live");
// readiness: trafik almaya hazır mı? (ileride Postgres ve Redis kontrolleri buraya eklenecek)
app.MapHealthChecks("/health/ready");

await app.RunAsync();
