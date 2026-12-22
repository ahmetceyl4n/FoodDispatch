namespace Ordering.Domain.Orders;

// Place'e gelen ham satır. Aynı ürün birden fazla satırda gelebilir; Order bunları birleştirir.
public sealed record OrderLine(Guid MenuItemId, string Name, Money UnitPrice, int Quantity);
