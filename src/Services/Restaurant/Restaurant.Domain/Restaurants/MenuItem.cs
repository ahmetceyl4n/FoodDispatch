using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants;

// Aggregate içi entity: sadece Restaurant oluşturur ve değiştirir (internal).
// Kurallar (isim tekrarı, son satılabilir ürün vb.) Restaurant'ta kontrol edilir.
public sealed class MenuItem : Entity<Guid>
{
    internal MenuItem(Guid id, string name, Money price)
    {
        Id = id;
        Name = name;
        Price = price;
        IsAvailable = true;
    }

    public string Name { get; }
    public Money Price { get; private set; }
    public bool IsAvailable { get; private set; }

    internal void ChangePrice(Money price) => Price = price;
    internal void MarkUnavailable() => IsAvailable = false;
    internal void MarkAvailable() => IsAvailable = true;
}
