using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants;

public static class RestaurantErrors
{
    // Validation: girdi bozuk (400)
    public static readonly Error EmptyName =
        Error.Validation("Restaurant.EmptyName", "Ad boş olamaz.");
    public static readonly Error EmptyOwner =
        Error.Validation("Restaurant.EmptyOwner", "Restoranın sahibi belirtilmeli.");
    public static readonly Error InvalidPrice =
        Error.Validation("Restaurant.InvalidPrice", "Fiyat sıfırdan büyük olmalı ve en fazla 2 ondalık basamak içermeli.");
    public static readonly Error InvalidCurrency =
        Error.Validation("Restaurant.InvalidCurrency", "Para birimi 3 harfli ISO kodu olmalı (ör. TRY).");
    public static readonly Error InvalidLocation =
        Error.Validation("Restaurant.InvalidLocation", "Konum SRID 4326 olmalı; enlem -90..90, boylam -180..180 aralığında.");
    public static readonly Error InvalidDeliveryZone =
        Error.Validation("Restaurant.InvalidDeliveryZone", "Teslimat bölgesi geçerli bir poligon olmalı (kapalı, kendini kesmeyen, SRID 4326).");
    public static readonly Error LocationOutsideDeliveryZone =
        Error.Validation("Restaurant.LocationOutsideDeliveryZone", "Restoranın konumu teslimat bölgesinin içinde olmalı.");

    // Conflict: kural mevcut durumla çelişiyor (409)
    public static readonly Error DuplicateMenuItem =
        Error.Conflict("Restaurant.DuplicateMenuItem", "Bu isimde bir ürün zaten var.");
    public static readonly Error NoAvailableItems =
        Error.Conflict("Restaurant.NoAvailableItems", "Satılabilir ürünü olmayan restoran açılamaz.");
    public static readonly Error LastAvailableItem =
        Error.Conflict("Restaurant.LastAvailableItem", "Açık restoranın son satılabilir ürünü kapatılamaz.");
    public static readonly Error RestaurantArchived =
        Error.Conflict("Restaurant.Archived", "Arşivlenmiş restoran açılamaz; önce arşivden çıkarılmalı.");
    public static readonly Error CurrencyMismatch =
        Error.Conflict("Restaurant.CurrencyMismatch", "Menüdeki tüm fiyatlar aynı para biriminde olmalı.");

    // NotFound: aranan şey yok (404)
    public static readonly Error RestaurantNotFound =
        Error.NotFound("Restaurant.NotFound", "Restoran bulunamadı.");
    public static readonly Error MenuItemNotFound =
        Error.NotFound("Restaurant.MenuItemNotFound", "Menü ürünü bulunamadı.");

    // Forbidden: kim olduğu belli ama bu işe yetkisi yok (403)
    public static readonly Error NotOwner =
        Error.Forbidden("Restaurant.NotOwner", "Bu restoranı sadece sahibi değiştirebilir.");
}
