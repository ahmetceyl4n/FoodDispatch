using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Infrastructure.Persistence.Configurations;

internal sealed class RestaurantConfiguration : IEntityTypeConfiguration<RestaurantAggregate>
{
    public void Configure(EntityTypeBuilder<RestaurantAggregate> builder)
    {
        builder.ToTable("restaurants");

        builder.HasKey(r => r.Id);
        // Id'yi domain üretiyor (Guid.NewGuid); EF üretmeye çalışmasın.
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Name).HasMaxLength(200);

        // PostGIS kolonları (ADR-0011). geometry (geography değil): ST_Contains ve GiST doğrudan çalışır.
        // Tip ve SRID kolonda sabit: veritabanı da yanlış şekli/SRID'i reddeder.
        builder.Property(r => r.Location).HasColumnType("geometry(Point, 4326)");
        builder.Property(r => r.DeliveryZone).HasColumnType("geometry(Polygon, 4326)");

        // GiST: "bu nokta hangi bölgelerin içinde" sorgusu tüm tabloyu taramasın.
        // Önce bölgelerin çevreleyen dikdörtgenine bakar, sadece adayları gerçek şekille karşılaştırır.
        builder.HasIndex(r => r.DeliveryZone).HasMethod("gist");

        // Aggregate versiyonu (ADR-0014): her değişiklikte AggregateVersionInterceptor 1 artırır.
        // Concurrency token: UPDATE ... WHERE version = @eski. Arama index'ine de versiyon olarak gider.
        builder.Property<long>(AggregateVersionInterceptor.VersionProperty).IsConcurrencyToken();

        // Domain event'ler bu tabloya yazılmaz; OutboxInterceptor onları outbox_messages'a çevirir (ADR-0013).
        builder.Ignore(r => r.DomainEvents);

        // Menü: ayrı menu_items tablosu (ADR-0008). Dışarıdaki Menu sadece okunur,
        // EF listeyi private _menu alanı üzerinden doldurur.
        builder.HasMany(r => r.Menu)
            .WithOne()
            .HasForeignKey("RestaurantId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(r => r.Menu)
            .HasField("_menu")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .AutoInclude(); // Aggregate her zaman menüsüyle birlikte yüklenir.
    }
}
