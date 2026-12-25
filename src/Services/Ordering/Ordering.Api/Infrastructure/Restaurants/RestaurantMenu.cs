namespace Ordering.Api.Infrastructure.Restaurants;

// Restaurant'ın GET /restaurants/{id} yanıtının sadece Ordering'in ihtiyaç duyduğu kısmı (tolerant reader).
// Restaurant yanıta alan eklerse ya da kullanmadığımız bir alanı değiştirirse burası bozulmaz.
// Restaurant.Api'deki tipi referans almıyoruz: servisler birbirinin kodunu paylaşmaz.
// DeliveryZone: [boylam, enlem] çiftleri, kapalı halka (ilk nokta = son nokta), Restaurant'ın GeoJSON formatı.
internal sealed record RestaurantMenu(
    Guid Id, bool IsOpen, bool IsArchived, IReadOnlyList<double[]> DeliveryZone, IReadOnlyList<RestaurantMenuItem> Menu);

internal sealed record RestaurantMenuItem(Guid Id, string Name, decimal Price, string Currency, bool IsAvailable);
