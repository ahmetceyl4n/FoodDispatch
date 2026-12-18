using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Api.Infrastructure.Tokens;

// RSA anahtar çifti (ADR-0016). Private key sadece bu serviste; public key JWKS ile yayınlanır.
public sealed class SigningKey : IDisposable
{
    private readonly RSA _rsa;

    public SigningKey(string pemPath)
    {
        if (!File.Exists(pemPath))
            throw new InvalidOperationException($"JWT imza anahtarı bulunamadı: {pemPath}. Oluşturmak için deploy/.env.example dosyasına bakın.");

        _rsa = RSA.Create();
        _rsa.ImportFromPem(File.ReadAllText(pemPath));

        // kid: anahtarın kimliği. Token header'ına yazılır; doğrulayan JWKS'teki hangi anahtarı kullanacağını buradan bilir.
        // Public key'in parmak izinden (RFC 7638) türetilir: anahtar değişince kid de kendiliğinden değişir.
        var publicKey = new RsaSecurityKey(_rsa.ExportParameters(includePrivateParameters: false));
        var keyId = Base64UrlEncoder.Encode(publicKey.ComputeJwkThumbprint());

        publicKey.KeyId = keyId;
        PublicJwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(publicKey);
        Credentials = new SigningCredentials(new RsaSecurityKey(_rsa) { KeyId = keyId }, SecurityAlgorithms.RsaSha256);
    }

    // İmzalamak için: private key + algoritma (RS256).
    public SigningCredentials Credentials { get; }

    // Yayınlamak için: sadece public kısım (n, e) ve kid.
    public JsonWebKey PublicJwk { get; }

    public void Dispose() => _rsa.Dispose();
}
