using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Persistence.Configurations;

internal sealed class RestaurantConfiguration : IEntityTypeConfiguration<RestaurantAggregate>
{
    public void Configure(EntityTypeBuilder<RestaurantAggregate> builder)
    {
        builder.ToTable("restaurants");

        builder.HasKey(r => r.Id);
        // Id'yi domain üretiyor (Guid.NewGuid); EF üretmeye çalışmasın.
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Name).HasMaxLength(200);

        // GeoLocation ayrı tablo değil: location_latitude ve location_longitude kolonları.
        // PostGIS adımında tek bir geography kolonuna çevrilecek.
        // Alanlar { get; } olduğu için EF onları kendiliğinden eşlemez; açıkça söylüyoruz.
        builder.ComplexProperty(r => r.Location, location =>
        {
            location.Property(l => l.Latitude);
            location.Property(l => l.Longitude);
        });

        // Optimistic concurrency: Postgres'in her satırda tuttuğu xmin sistem kolonu (TicketReserve'deki gibi).
        builder.Property<uint>("Version").IsRowVersion();

        // Domain event'ler kaydedilmez; outbox geldiğinde ayrıca ele alınacak.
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
