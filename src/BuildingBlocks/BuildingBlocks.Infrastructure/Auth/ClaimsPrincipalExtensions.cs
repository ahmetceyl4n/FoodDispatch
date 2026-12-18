using System.Security.Claims;

namespace BuildingBlocks.Infrastructure.Auth;

public static class ClaimsPrincipalExtensions
{
    // Token'daki "sub": isteği yapan kullanıcının id'si. Endpoint'ler bunu command'a koyar.
    // Sadece kimliği doğrulanmış endpoint'lerde çağrılır; "sub" yoksa ya da Guid değilse bu bir programlama hatasıdır.
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var sub = user.FindFirstValue("sub");
        return Guid.TryParse(sub, out var id)
            ? id
            : throw new InvalidOperationException("Token'da geçerli bir 'sub' claim'i yok.");
    }
}
