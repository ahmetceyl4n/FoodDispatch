using BuildingBlocks.Domain;
using FluentAssertions;
using Ordering.Domain.Orders;
using Ordering.Domain.Orders.Events;
using Xunit;

namespace Ordering.UnitTests.Orders;

// Order aggregate'inin kuralları (ADR-0018). Order sadece iş gerçeklerini tutar;
// timeout ve "hangi adımdayız" bilgisi saga'da (OrderSaga) durur.
public class OrderTests
{
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly Guid Restaurant = Guid.NewGuid();
    private static readonly Guid Lahmacun = Guid.NewGuid();
    private static readonly Guid Ayran = Guid.NewGuid();

    private static DeliveryAddress Address => DeliveryAddress.Create("Moda Cad. No:5, Kadıköy", 40.98, 29.03).Value;

    private static Money Price(decimal amount, string currency = "TRY") => Money.Create(amount, currency).Value;

    private static OrderLine Line(Guid menuItemId, decimal price, int quantity, string currency = "TRY") =>
        new(menuItemId, menuItemId == Ayran ? "Ayran" : "Lahmacun", Price(price, currency), quantity);

    private static Result<Order> Place(params OrderLine[] lines) =>
        Order.Place(Customer, Restaurant, lines, Address);

    // İstenen durumda, olayları temizlenmiş sipariş: testler sadece kendi çağırdığı metodun olaylarını görür.
    private static Order OrderIn(OrderStatus status)
    {
        var order = Place(Line(Lahmacun, 100m, 2)).Value;

        switch (status)
        {
            case OrderStatus.Placed:
                break;
            case OrderStatus.PaymentAuthorized:
                order.MarkPaymentAuthorized();
                break;
            case OrderStatus.Confirmed:
                order.MarkPaymentAuthorized();
                order.Confirm();
                break;
            case OrderStatus.Cancelled:
                order.Cancel(CancellationReason.PaymentFailed);
                break;
        }

        order.Status.Should().Be(status, "test hazırlığı siparişi istenen duruma getirmeli");
        order.ClearDomainEvents();
        return order;
    }

    private static void ShouldRaiseOnly<TEvent>(Order order)
        where TEvent : IDomainEvent =>
        order.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<TEvent>()
            .Which.Should().BeEquivalentTo(new { OrderId = order.Id });

    // --- Sipariş verme ---

    [Fact]
    public void Place_creates_order_in_Placed_status_and_raises_OrderPlaced()
    {
        var result = Place(Line(Lahmacun, 100m, 2));

        result.IsSuccess.Should().BeTrue();
        var order = result.Value;
        order.Id.Should().NotBeEmpty();
        order.CustomerId.Should().Be(Customer);
        order.RestaurantId.Should().Be(Restaurant);
        order.DeliveryAddress.Should().Be(Address);
        order.Status.Should().Be(OrderStatus.Placed);
        order.CancellationReason.Should().BeNull();
        order.PlacedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
        order.Items.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { MenuItemId = Lahmacun, Name = "Lahmacun", UnitPrice = Price(100m), Quantity = 2 });
        ShouldRaiseOnly<OrderPlaced>(order);
    }

    [Fact]
    public void Place_without_customer_fails()
    {
        Order.Place(Guid.Empty, Restaurant, [Line(Lahmacun, 100m, 1)], Address)
            .Error.Should().Be(OrderErrors.EmptyCustomer);
    }

    [Fact]
    public void Place_without_restaurant_fails()
    {
        Order.Place(Customer, Guid.Empty, [Line(Lahmacun, 100m, 1)], Address)
            .Error.Should().Be(OrderErrors.EmptyRestaurant);
    }

    [Fact]
    public void Place_without_lines_fails()
    {
        Place().Error.Should().Be(OrderErrors.NoItems);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(Order.MaxQuantityPerItem + 1)]
    public void Place_with_quantity_out_of_range_fails(int quantity)
    {
        Place(Line(Lahmacun, 100m, quantity)).Error.Should().Be(OrderErrors.InvalidQuantity);
    }

    [Fact]
    public void Place_accepts_the_maximum_quantity()
    {
        Place(Line(Lahmacun, 100m, Order.MaxQuantityPerItem)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Place_merges_lines_of_the_same_menu_item()
    {
        var order = Place(Line(Lahmacun, 100m, 2), Line(Ayran, 20m, 1), Line(Lahmacun, 100m, 1)).Value;

        order.Items.Should().HaveCount(2);
        order.Items.Should().ContainSingle(i => i.MenuItemId == Lahmacun).Which.Quantity.Should().Be(3);
        order.Items.Should().ContainSingle(i => i.MenuItemId == Ayran).Which.Quantity.Should().Be(1);
    }

    [Fact]
    public void Place_fails_when_merged_quantity_exceeds_the_maximum()
    {
        // Ayrı ayrı geçerli (15 ve 10), birleşince 25: sınır birleştirmeden sonra kontrol edilir.
        Place(Line(Lahmacun, 100m, 15), Line(Lahmacun, 100m, 10))
            .Error.Should().Be(OrderErrors.InvalidQuantity);
    }

    [Fact]
    public void Place_fails_when_the_same_menu_item_has_different_prices()
    {
        // Fiyatlar aynı anda Restaurant'tan alınır; farklıysa bir şey bozuk, sessizce birini seçmeyiz.
        Place(Line(Lahmacun, 100m, 1), Line(Lahmacun, 90m, 1))
            .Error.Should().Be(OrderErrors.ConflictingPrices);
    }

    [Fact]
    public void Place_fails_when_lines_have_different_currencies()
    {
        Place(Line(Lahmacun, 100m, 1), Line(Ayran, 2m, 1, "EUR"))
            .Error.Should().Be(OrderErrors.MixedCurrencies);
    }

    [Fact]
    public void Total_is_the_sum_of_unit_price_times_quantity()
    {
        var order = Place(Line(Lahmacun, 100m, 2), Line(Ayran, 35.50m, 3)).Value;

        order.Total.Should().Be(Price(306.50m)); // 2 × 100 + 3 × 35,50
    }

    // --- Durum geçişleri ---

    [Fact]
    public void MarkPaymentAuthorized_moves_Placed_to_PaymentAuthorized()
    {
        var order = OrderIn(OrderStatus.Placed);

        order.MarkPaymentAuthorized().IsSuccess.Should().BeTrue();

        order.Status.Should().Be(OrderStatus.PaymentAuthorized);
        ShouldRaiseOnly<OrderPaymentAuthorized>(order);
    }

    [Fact]
    public void MarkPaymentAuthorized_twice_fails()
    {
        // Tekrar gelen mesajı inbox eler; buraya ulaştıysa bir bug var, görünür olmalı.
        var order = OrderIn(OrderStatus.PaymentAuthorized);

        order.MarkPaymentAuthorized().Error.Should().Be(OrderErrors.InvalidStatusTransition);
    }

    [Fact]
    public void Confirm_after_payment_authorized_succeeds()
    {
        var order = OrderIn(OrderStatus.PaymentAuthorized);

        order.Confirm().IsSuccess.Should().BeTrue();

        order.Status.Should().Be(OrderStatus.Confirmed);
        ShouldRaiseOnly<OrderConfirmed>(order);
    }

    [Fact]
    public void Confirm_before_payment_authorized_fails()
    {
        // "Parası güvence altına alınmamış sipariş onaylanamaz": saga'da bir bug olsa bile Order korur.
        var order = OrderIn(OrderStatus.Placed);

        order.Confirm().Error.Should().Be(OrderErrors.InvalidStatusTransition);
    }

    [Theory]
    [InlineData(OrderStatus.Placed, CancellationReason.PaymentFailed)]
    [InlineData(OrderStatus.PaymentAuthorized, CancellationReason.RestaurantRejected)]
    [InlineData(OrderStatus.PaymentAuthorized, CancellationReason.RestaurantTimeout)]
    public void Cancel_before_confirmation_succeeds_and_keeps_the_reason(OrderStatus from, CancellationReason reason)
    {
        var order = OrderIn(from);

        order.Cancel(reason).IsSuccess.Should().BeTrue();

        order.Status.Should().Be(OrderStatus.Cancelled);
        order.CancellationReason.Should().Be(reason);
        order.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<OrderCancelled>()
            .Which.Should().BeEquivalentTo(new { OrderId = order.Id, Reason = reason });
    }

    // Son durumlardan (Confirmed, Cancelled) hiçbir geçiş yapılamaz.
    // Onaydan sonraki iptal (örneğin kurye bulunamazsa) iade ister; Aşama 4'te ayrıca ele alınacak.
    private static readonly Dictionary<string, Func<Order, Result>> Transitions = new()
    {
        ["MarkPaymentAuthorized"] = order => order.MarkPaymentAuthorized(),
        ["Confirm"] = order => order.Confirm(),
        ["Cancel"] = order => order.Cancel(CancellationReason.PaymentFailed),
    };

    public static TheoryData<OrderStatus, string> TransitionsFromFinalStates
    {
        get
        {
            var data = new TheoryData<OrderStatus, string>();
            foreach (var status in new[] { OrderStatus.Confirmed, OrderStatus.Cancelled })
                foreach (var transition in Transitions.Keys)
                    data.Add(status, transition);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(TransitionsFromFinalStates))]
    public void Final_states_allow_no_transition_and_raise_no_event(OrderStatus status, string transition)
    {
        var order = OrderIn(status);

        Transitions[transition](order).Error.Should().Be(OrderErrors.InvalidStatusTransition);

        order.Status.Should().Be(status);
        order.DomainEvents.Should().BeEmpty();
    }
}
