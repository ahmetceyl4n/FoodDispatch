namespace Restaurant.Api.Caching;

public static class RestaurantCacheKeys
{
    // "v1": cache'lenen DTO'nun şekli değişirse sürüm artırılır, eski kayıtlar okunmaya çalışılmaz (ADR-0010).
    public static string ById(Guid restaurantId) => $"restaurant:v1:{restaurantId}";
}
