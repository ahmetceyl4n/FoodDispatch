using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Restaurant.Domain.Restaurants;

namespace Restaurant.Api.Infrastructure.Persistence.Configurations;

internal sealed class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
    public void Configure(EntityTypeBuilder<MenuItem> builder)
    {
        builder.ToTable("menu_items");

        builder.HasKey(i => i.Id);
        // Domain'in ürettiği Id. ValueGeneratedNever ayrıca şunu sağlar: menüye eklenen yeni ürünü
        // EF "var olan satır" sanıp UPDATE denemez, INSERT eder.
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.Name).HasMaxLength(200);

        // Money ayrı tablo değil: price_amount ve price_currency kolonları.
        builder.ComplexProperty(i => i.Price, price =>
        {
            price.Property(m => m.Amount).HasPrecision(10, 2);
            price.Property(m => m.Currency).HasMaxLength(3).IsFixedLength();
        });
    }
}
