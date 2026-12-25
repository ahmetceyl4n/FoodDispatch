using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ordering.Domain.Orders;

namespace Ordering.Api.Infrastructure.Persistence.Configurations;

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items");

        builder.HasKey(i => i.Id);
        // Domain'in ürettiği Id; EF yeni kalemi "var olan satır" sanıp UPDATE denemesin, INSERT etsin.
        builder.Property(i => i.Id).ValueGeneratedNever();

        // MenuItemId Restaurant'taki ürünü gösterir ama foreign key yok: o tablo başka servisin veritabanında.
        // Sadece get'i olan property'leri EF kendiliğinden eşlemez; açıkça yazılır.
        builder.Property(i => i.MenuItemId);
        builder.Property(i => i.Name).HasMaxLength(200);
        builder.Property(i => i.Quantity);

        // Snapshot fiyat (ADR-0005): unit_price_amount ve unit_price_currency kolonları.
        builder.ComplexProperty(i => i.UnitPrice, price =>
        {
            price.Property(m => m.Amount).HasPrecision(10, 2);
            price.Property(m => m.Currency).HasMaxLength(3).IsFixedLength();
        });
    }
}
