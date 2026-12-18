namespace Identity.Api;

// Sistemdeki roller. Token'daki "role" claim'i bu değerlerden birini taşır;
// servisler yetkilendirmede aynı metinleri kullanır.
public static class Roles
{
    public const string Customer = "customer";
    public const string RestaurantOwner = "restaurant-owner";
    public const string Courier = "courier";

    public static readonly IReadOnlyList<string> All = [Customer, RestaurantOwner, Courier];
}
