namespace Identity.Api.Infrastructure.Tokens;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    // Token'ı kimin ürettiği ("iss"). Doğrulayanlar bu değeri discovery belgesinden öğrenir.
    public required string Issuer { get; init; }

    // Token'ın kimin için üretildiği ("aud"). Tüm servisler aynı API'nin parçası sayılır, tek değer yeterli.
    public required string Audience { get; init; }

    // Refresh token olmadığı için süre kısa tutulmadı; iptal edilemeyen token'ın en fazla yaşayacağı süre bu (ADR-0016).
    public int LifetimeMinutes { get; init; } = 60;

    // RSA private key'in PEM dosyası. Göreli yol uygulamanın content root'una göre çözülür. Dosya commit edilmez.
    public required string SigningKeyPath { get; init; }
}
