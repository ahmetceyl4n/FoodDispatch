using NetTopologySuite.Geometries;

namespace Ordering.Api.Infrastructure.Restaurants;

// Restaurant'tan gelen teslimat poligonu adresi kapsıyor mu? Restaurant listede aynı kontrolü PostGIS'te yapar
// (ST_Contains); burada aynı soru bellekte NTS ile sorulur. X = boylam, Y = enlem (GeoJSON sırası).
internal static class DeliveryZone
{
    private static readonly GeometryFactory Factory = new();

    public static bool Contains(IReadOnlyList<double[]> ring, double latitude, double longitude)
    {
        // Restaurant geçerli halka garanti eder; yine de bozuk veri gelirse NTS exception fırlatmasın,
        // "teslim edemez" sayılsın (güvenli taraf: yanlışlıkla sipariş kabul etmektense reddetmek).
        if (ring.Count < 4 || ring.Any(p => p.Length < 2) || !ring[0].AsSpan(0, 2).SequenceEqual(ring[^1].AsSpan(0, 2)))
            return false;

        var polygon = Factory.CreatePolygon(ring.Select(p => new Coordinate(p[0], p[1])).ToArray());
        return polygon.Contains(Factory.CreatePoint(new Coordinate(longitude, latitude)));
    }
}
