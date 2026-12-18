using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Spatial;
using Restaurant.Domain.Restaurants;
using RestaurantAggregate = Restaurant.Domain.Restaurants.Restaurant;

namespace Restaurant.Api.Infrastructure.Persistence;

// Geliştirme ortamı için örnek İstanbul restoranları. Sadece Database:SeedOnStartup açıksa çalışır.
// Restoranlar aggregate üzerinden kurulur (Create, AddMenuItem, Open): seed verisi de domain kurallarından geçer.
// İsmi zaten veritabanında olan restoran tekrar eklenmez; uygulama her açıldığında güvenle çalışabilir.
internal static partial class RestaurantSeeder
{
    // Örnek restoranların sahibi: Identity'nin seed ettiği owner@fooddispatch.local hesabı.
    // Servisler birbirinin veritabanını göremediği için iki seed de bu sabit id'yi kullanır (IdentitySeeder.DevOwnerId).
    // Compose'da owner@ ile login olan kullanıcı bu restoranları yönetebilir.
    public static readonly Guid DevOwnerId = Guid.Parse("0d3c6a2e-5f1b-4c7a-9e8d-000000000001");

    private sealed record SeedRestaurant(
        string Name,
        double Latitude,
        double Longitude,
        double[][] DeliveryZone, // [boylam, enlem] çiftleri, API isteğiyle aynı format
        (string Name, decimal Price)[] Menu,
        bool Open);

    // Bölgeler elle çizildi. Anadolu yakasındakiler (Kadıköy, Üsküdar, Ataşehir) Avrupa yakasına
    // geçmiyor, Avrupa yakasındakiler de Anadolu'ya: yarıçap yerine poligon seçmemizin sebebi (ADR-0011).
    private static readonly SeedRestaurant[] Restaurants =
    [
        new("Kadıköy Dürüm Evi", 40.990, 29.027,
            [[29.015, 40.975], [29.060, 40.970], [29.075, 40.995], [29.050, 41.010], [29.020, 41.000], [29.015, 40.975]],
            [("Adana Dürüm", 220m), ("Urfa Dürüm", 220m), ("Ayran", 40m)],
            Open: true),
        new("Moda Balıkçısı", 40.983, 29.026,
            [[29.015, 40.975], [29.060, 40.970], [29.075, 40.995], [29.050, 41.010], [29.020, 41.000], [29.015, 40.975]],
            [("Balık Ekmek", 180m), ("Midye Tava", 250m)],
            Open: false), // kapalı: listede çıkmamalı
        new("Üsküdar Pidecisi", 41.026, 29.022,
            [[29.010, 41.010], [29.050, 41.010], [29.060, 41.040], [29.020, 41.050], [29.010, 41.010]],
            [("Kıymalı Pide", 200m), ("Kaşarlı Pide", 190m), ("Ayran", 40m)],
            Open: true),
        new("Ataşehir Burger", 40.992, 29.124,
            [[29.095, 40.975], [29.150, 40.975], [29.150, 41.010], [29.095, 41.010], [29.095, 40.975]],
            [("Klasik Burger", 280m), ("Patates", 90m)],
            Open: true),
        new("Beşiktaş Köftecisi", 41.043, 29.007,
            [[28.990, 41.035], [29.015, 41.035], [29.030, 41.060], [29.005, 41.070], [28.985, 41.055], [28.990, 41.035]],
            [("Izgara Köfte", 260m), ("Piyaz", 80m)],
            Open: true),
        new("Şişli Lahmacun", 41.060, 28.987,
            [[28.970, 41.045], [29.000, 41.045], [29.005, 41.075], [28.975, 41.080], [28.970, 41.045]],
            [("Lahmacun", 110m), ("Ayran", 40m)],
            Open: true),
    ];

    public static async Task SeedAsync(RestaurantDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var names = Restaurants.Select(r => r.Name).ToList();
        var existing = await db.Restaurants
            .Where(r => names.Contains(r.Name))
            .Select(r => r.Name)
            .ToListAsync(cancellationToken);

        var added = 0;
        foreach (var seed in Restaurants.Where(r => !existing.Contains(r.Name)))
        {
            db.Restaurants.Add(Build(seed));
            added++;
        }

        await db.SaveChangesAsync(cancellationToken);
        LogSeeded(logger, added, existing.Count);
    }

    // Seed verisi bizim yazdığımız sabit veri: kurala uymuyorsa bu bir programlama hatası, açılış patlasın.
    private static RestaurantAggregate Build(SeedRestaurant seed)
    {
        var restaurant = Unwrap(RestaurantAggregate.Create(
            DevOwnerId, seed.Name, Wgs84.Point(seed.Latitude, seed.Longitude), Wgs84.Polygon(seed.DeliveryZone)), seed.Name);

        foreach (var (name, price) in seed.Menu)
            Unwrap(restaurant.AddMenuItem(DevOwnerId, name, Unwrap(Money.Create(price), seed.Name)), seed.Name);

        if (seed.Open)
            Check(restaurant.Open(DevOwnerId), seed.Name);

        return restaurant;
    }

    private static T Unwrap<T>(BuildingBlocks.Domain.Result<T> result, string name)
    {
        Check(result, name);
        return result.Value;
    }

    private static void Check(BuildingBlocks.Domain.Result result, string name)
    {
        if (result.IsFailure)
            throw new InvalidOperationException($"Seed verisi geçersiz ({name}): {result.Error.Code}");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seed: {Added} restoran eklendi, {Existing} zaten vardı")]
    private static partial void LogSeeded(ILogger logger, int added, int existing);
}
