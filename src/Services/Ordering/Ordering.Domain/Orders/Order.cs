using BuildingBlocks.Domain;
using Ordering.Domain.Orders.Events;

namespace Ordering.Domain.Orders;

// Sadece iş kurallarını tutar; timeout ve "saga hangi adımda" bilgisi OrderSaga'da (ADR-0018).
public sealed class Order : AggregateRoot<Guid>
{
    public const int MaxQuantityPerItem = 20;

    private readonly List<OrderItem> _items = [];

    private Order(Guid id, Guid customerId, Guid restaurantId, DeliveryAddress address,
        List<OrderItem> items, Money total, DateTimeOffset placedAt)
    {
        Id = id;
        CustomerId = customerId;
        RestaurantId = restaurantId;
        DeliveryAddress = address;
        _items.AddRange(items);
        Total = total;
        Status = OrderStatus.Placed;
        PlacedAt = placedAt;
    }

    // Sadece EF Core için: veritabanından okurken nesneyi bununla kurar, alanları sonra doldurur.
    private Order()
    {
        DeliveryAddress = null!;
        Total = null!;
    }

    public Guid CustomerId { get; }
    public Guid RestaurantId { get; }
    public DeliveryAddress DeliveryAddress { get; }
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();
    public Money Total { get; }
    public OrderStatus Status { get; private set; }
    public CancellationReason? CancellationReason { get; private set; }
    public DateTimeOffset PlacedAt { get; }

    public static Result<Order> Place(
        Guid customerId, Guid restaurantId, IReadOnlyList<OrderLine> lines, DeliveryAddress address)
    {
        if (customerId == Guid.Empty)
            return Result.Failure<Order>(OrderErrors.EmptyCustomer);
        if (restaurantId == Guid.Empty)
            return Result.Failure<Order>(OrderErrors.EmptyRestaurant);
        if (lines.Count == 0)
            return Result.Failure<Order>(OrderErrors.NoItems);

        // Birleştirmeden ÖNCE: yoksa -1 ve 3 adet toplanıp "geçerli" 2 adet olurdu.
        if (lines.Any(l => l.Quantity < 1))
            return Result.Failure<Order>(OrderErrors.InvalidQuantity);

        var currency = lines[0].UnitPrice.Currency;
        if (lines.Any(l => l.UnitPrice.Currency != currency))
            return Result.Failure<Order>(OrderErrors.MixedCurrencies);

        // OrderLine (istek) → OrderItem (gerçek): aynı ürünün satırları birleştirilir.
        var items = new List<OrderItem>();
        foreach (var group in lines.GroupBy(l => l.MenuItemId))
        {
            var first = group.First();

            if (group.Any(l => l.UnitPrice != first.UnitPrice))
                return Result.Failure<Order>(OrderErrors.ConflictingPrices);

            // Üst sınır birleştirmeden SONRA: 15 + 10 = 25 reddedilmeli.
            var quantity = group.Sum(l => l.Quantity);
            if (quantity > MaxQuantityPerItem)
                return Result.Failure<Order>(OrderErrors.InvalidQuantity);

            items.Add(new OrderItem(Guid.NewGuid(), first.MenuItemId, first.Name, first.UnitPrice, quantity));
        }

        // Fiyatlar 2 haneli, adetler tam sayı: toplam da 2 haneli ve pozitif, Create burada başarısız olamaz.
        var total = Money.Create(items.Sum(i => i.UnitPrice.Amount * i.Quantity), currency).Value;

        var order = new Order(Guid.NewGuid(), customerId, restaurantId, address, items, total, DateTimeOffset.UtcNow);
        order.Raise(new OrderPlaced(order.Id, order.PlacedAt));
        return Result.Success(order);
    }

    public Result MarkPaymentAuthorized()
    {
        if (Status != OrderStatus.Placed)
            return Result.Failure(OrderErrors.InvalidStatusTransition);

        Status = OrderStatus.PaymentAuthorized;
        Raise(new OrderPaymentAuthorized(Id, DateTimeOffset.UtcNow));
        return Result.Success();
    }

    public Result Confirm()
    {
        // Parası güvence altına alınmamış sipariş onaylanamaz.
        if (Status != OrderStatus.PaymentAuthorized)
            return Result.Failure(OrderErrors.InvalidStatusTransition);

        Status = OrderStatus.Confirmed;
        Raise(new OrderConfirmed(Id, DateTimeOffset.UtcNow));
        return Result.Success();
    }

    public Result Cancel(CancellationReason reason)
    {
        // Sadece onaydan önce. Onay sonrası iptal iade ister (Aşama 4).
        if (Status is not (OrderStatus.Placed or OrderStatus.PaymentAuthorized))
            return Result.Failure(OrderErrors.InvalidStatusTransition);

        Status = OrderStatus.Cancelled;
        CancellationReason = reason;
        Raise(new OrderCancelled(Id, reason, DateTimeOffset.UtcNow));
        return Result.Success();
    }
}
