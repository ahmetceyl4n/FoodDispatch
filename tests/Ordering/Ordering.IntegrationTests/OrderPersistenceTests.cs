using BuildingBlocks.Infrastructure.Persistence.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Ordering.Domain.Orders;
using Xunit;

namespace Ordering.IntegrationTests;

// EF eşlemesi: sipariş kalemleri ve value object'leriyle kaydedilip aynen geri okunabiliyor mu,
// event'ler outbox'a düşüyor mu, eşzamanlı iki geçişten biri çakışma alıyor mu.
[Collection(OrderingApiTestGroup.Name)]
public sealed class OrderPersistenceTests(OrderingApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Order NewOrder()
    {
        var address = DeliveryAddress.Create("Moda Cad. No:5, Kadıköy", 40.98, 29.03).Value;
        OrderLine[] lines =
        [
            new(Guid.NewGuid(), "Lahmacun", Money.Create(100m).Value, 2),
            new(Guid.NewGuid(), "Ayran", Money.Create(35.50m).Value, 3),
        ];
        return Order.Place(Guid.NewGuid(), Guid.NewGuid(), lines, address).Value;
    }

    [Fact]
    public async Task Order_round_trips_with_items_and_value_objects()
    {
        var order = NewOrder();
        await using (var write = factory.CreateDbContext())
        {
            write.Orders.Add(order);
            await write.SaveChangesAsync(Ct);
        }

        await using var read = factory.CreateDbContext();
        var loaded = await read.Orders.SingleAsync(o => o.Id == order.Id, Ct);

        loaded.Should().BeEquivalentTo(order, options => options
            .Excluding(o => o.DomainEvents)
            .Using<DateTimeOffset>(c => c.Subject.Should().BeCloseTo(c.Expectation, TimeSpan.FromMilliseconds(1)))
            .WhenTypeIs<DateTimeOffset>());
        loaded.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task OrderPlaced_is_written_to_the_outbox_in_the_same_save()
    {
        var order = NewOrder();
        await using (var write = factory.CreateDbContext())
        {
            write.Orders.Add(order);
            await write.SaveChangesAsync(Ct);
        }

        await using var read = factory.CreateDbContext();
        // content jsonb: Postgres'te jsonb üzerinde LIKE yok. Tipe göre veritabanında, Id'ye göre bellekte süzülür.
        var placed = await read.Set<OutboxMessage>()
            .Where(m => m.Type == "OrderPlaced")
            .ToListAsync(Ct);

        placed.Where(m => m.Content.Contains(order.Id.ToString())).Should().ContainSingle();
    }

    [Fact]
    public async Task Concurrent_confirm_and_cancel_cannot_both_succeed()
    {
        // Saga'daki yarış: restoran kabulü ile restoran timeout'u aynı anda gelir.
        var order = NewOrder();
        order.MarkPaymentAuthorized();
        await using (var setup = factory.CreateDbContext())
        {
            setup.Orders.Add(order);
            await setup.SaveChangesAsync(Ct);
        }

        await using var acceptance = factory.CreateDbContext();
        await using var timeout = factory.CreateDbContext();
        var forAcceptance = await acceptance.Orders.SingleAsync(o => o.Id == order.Id, Ct);
        var forTimeout = await timeout.Orders.SingleAsync(o => o.Id == order.Id, Ct);

        // İkisi de kendi kopyasında PaymentAuthorized görüyor, ikisinin kuralı da geçiyor.
        forAcceptance.Confirm().IsSuccess.Should().BeTrue();
        forTimeout.Cancel(CancellationReason.RestaurantTimeout).IsSuccess.Should().BeTrue();

        await acceptance.SaveChangesAsync(Ct);
        var saveTimeout = () => timeout.SaveChangesAsync(Ct);

        // Versiyon olmasaydı ikinci kayıt geçer: onaylanmış sipariş sessizce iptale dönerdi.
        await saveTimeout.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}
