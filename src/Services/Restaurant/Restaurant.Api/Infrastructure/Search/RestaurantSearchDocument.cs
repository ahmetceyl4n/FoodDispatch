using NetTopologySuite.Geometries;
using Restaurant.Api.Spatial;

namespace Restaurant.Api.Infrastructure.Search;

// Elasticsearch'teki bir restoranın hâli. Postgres'teki aggregate'in aramaya yetecek kadar kopyası;
// kaynak her zaman Postgres, bu doküman her an yeniden üretilebilir (ADR-0013).
// JSON alan adları client'ın varsayılan ayarıyla camelCase olur: MenuItems → menuItems.
internal sealed record RestaurantSearchDocument(
    Guid Id,
    string Name,
    IReadOnlyList<string> MenuItems, // Sadece satıştaki ürünlerin adları
    bool IsOpen,
    bool IsArchived,
    GeoPointDocument Location,
    GeoJsonPolygon DeliveryZone)
{
    public static RestaurantSearchDocument From(Domain.Restaurants.Restaurant restaurant) => new(
        restaurant.Id,
        restaurant.Name,
        restaurant.Menu.Where(m => m.IsAvailable).Select(m => m.Name).ToList(),
        restaurant.IsOpen,
        restaurant.IsArchived,
        new GeoPointDocument(restaurant.Location.Y, restaurant.Location.X), // NTS: Y = enlem, X = boylam
        GeoJsonPolygon.From(restaurant.DeliveryZone));
}

// geo_point alanı {"lat": .., "lon": ..} biçimini kabul eder.
internal sealed record GeoPointDocument(double Lat, double Lon);

// geo_shape alanı GeoJSON kabul eder: {"type": "Polygon", "coordinates": [[[boylam, enlem], ...]]}
internal sealed record GeoJsonPolygon(string Type, IReadOnlyList<IReadOnlyList<double[]>> Coordinates)
{
    public static GeoJsonPolygon From(Polygon polygon) => new("Polygon", [Wgs84.ToRing(polygon)]);
}
