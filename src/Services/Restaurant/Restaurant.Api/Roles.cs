namespace Restaurant.Api;

// Token'daki "role" claim'inin değerleri. Identity servisindeki Roles ile aynı metin olmalı;
// servisler birbirinin kodunu referans almadığı için burada tekrar yazıldı.
internal static class Roles
{
    public const string RestaurantOwner = "restaurant-owner";
}
