using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders;

// Aggregate içi entity: sadece Order oluşturur (internal), Restaurant'taki MenuItem gibi.
public sealed class OrderItem : Entity<Guid>
{
    internal OrderItem(Guid id, Guid menuItemId, string name, Money unitPrice, int quantity)
    {
        Id = id;
        MenuItemId = menuItemId;
        Name = name;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    // Sadece EF Core için.
    private OrderItem()
    {
        Name = null!;
        UnitPrice = null!;
    }

    public Guid MenuItemId { get; }
    public string Name { get; }
    public Money UnitPrice { get; } // Snapshot: sipariş anındaki fiyat (ADR-0005)
    public int Quantity { get; }
}
