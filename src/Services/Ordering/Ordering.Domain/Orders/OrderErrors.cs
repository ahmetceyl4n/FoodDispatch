using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error EmptyCustomer =
        Error.Validation("Order.EmptyCustomer", "Sipariş bir müşteriye ait olmalı.");

    public static readonly Error EmptyRestaurant =
        Error.Validation("Order.EmptyRestaurant", "Sipariş bir restorana ait olmalı.");

    public static readonly Error NoItems =
        Error.Validation("Order.NoItems", "Sipariş en az bir ürün içermeli.");

    public static readonly Error InvalidQuantity =
        Error.Validation("Order.InvalidQuantity", $"Ürün adedi 1 ile {Order.MaxQuantityPerItem} arasında olmalı.");

    public static readonly Error ConflictingPrices =
        Error.Validation("Order.ConflictingPrices", "Aynı ürün farklı fiyatlarla gönderilemez.");

    public static readonly Error MixedCurrencies =
        Error.Validation("Order.MixedCurrencies", "Siparişteki tüm fiyatlar aynı para biriminde olmalı.");

    public static readonly Error InvalidPrice =
        Error.Validation("Order.InvalidPrice", "Fiyat sıfırdan büyük olmalı ve en fazla 2 ondalık basamak içermeli.");

    public static readonly Error InvalidCurrency =
        Error.Validation("Order.InvalidCurrency", "Para birimi 3 harfli bir kod olmalı (ör. TRY).");

    public static readonly Error EmptyAddress =
        Error.Validation("Order.EmptyAddress", "Teslimat adresi boş olamaz.");

    public static readonly Error InvalidCoordinates =
        Error.Validation("Order.InvalidCoordinates", "Enlem -90 ile 90, boylam -180 ile 180 arasında olmalı.");

    // Girdi bozuk değil, siparişin o anki durumuyla çelişiyor: 409.
    public static readonly Error InvalidStatusTransition =
        Error.Conflict("Order.InvalidStatusTransition", "Sipariş bu durumdayken bu işlem yapılamaz.");
}
