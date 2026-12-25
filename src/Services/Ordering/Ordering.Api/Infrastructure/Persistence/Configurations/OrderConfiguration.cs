using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ordering.Domain.Orders;

namespace Ordering.Api.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(o => o.Id);
        // Id'yi domain üretiyor (Guid.NewGuid); EF üretmeye çalışmasın.
        builder.Property(o => o.Id).ValueGeneratedNever();

        // Sadece get'i olan property'leri EF kendiliğinden eşlemez; açıkça yazılır (EF backing field'a yazar).
        builder.Property(o => o.CustomerId);
        builder.Property(o => o.RestaurantId);
        builder.Property(o => o.PlacedAt);

        // "Siparişlerim" sorgusu müşteriye göre gelecek.
        builder.HasIndex(o => o.CustomerId);

        // Enum'lar metin olarak: veritabanında okunur, enum'a araya yeni değer eklemek eski satırları bozmaz.
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(o => o.CancellationReason).HasConversion<string>().HasMaxLength(32);

        // Value object'ler ayrı tablo değil, orders tablosunda kolon: delivery_address_text, total_amount...
        builder.ComplexProperty(o => o.DeliveryAddress, address =>
        {
            address.Property(a => a.Text).HasMaxLength(500);
            address.Property(a => a.Latitude);
            address.Property(a => a.Longitude);
        });
        builder.ComplexProperty(o => o.Total, total =>
        {
            total.Property(m => m.Amount).HasPrecision(10, 2);
            total.Property(m => m.Currency).HasMaxLength(3).IsFixedLength();
        });

        // Aggregate versiyonu (ADR-0014). Saga'da aynı siparişe iki mesaj aynı anda dokunabilir
        // (ör. restoran kabulü ile timeout iptali): ikinci kayıt çakışma alır, ikisi birden geçemez.
        builder.Property<long>(AggregateVersionInterceptor.VersionProperty).IsConcurrencyToken();

        // Domain event'ler bu tabloya yazılmaz; OutboxInterceptor onları outbox_messages'a çevirir (ADR-0013).
        builder.Ignore(o => o.DomainEvents);

        // Kalemler ayrı order_items tablosunda. Dışarıdaki Items sadece okunur,
        // EF listeyi private _items alanı üzerinden doldurur.
        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey("OrderId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(o => o.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .AutoInclude(); // Sipariş her zaman kalemleriyle birlikte yüklenir.
    }
}
