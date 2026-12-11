namespace Restaurant.Api.Caching;

// Restoran cache'inin politikası tek yerde: anahtar ve süre (ADR-0010).
public static class RestaurantCache
{
    // Asıl tazelik silmeyle sağlanır; bu süre sadece silme kaçarsa diye yedek.
    public static readonly TimeSpan Expiration = TimeSpan.FromMinutes(10);

    // "v1": cache'lenen DTO'nun şekli değişirse sürüm artırılır, eski kayıtlar okunmaya çalışılmaz.
    public static string ById(Guid restaurantId) => $"restaurant:v1:{restaurantId}";
}
