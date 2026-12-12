using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Restaurant.IntegrationTests;

// Testlerde kullanılan konum/bölge. API'ye [boylam, enlem] çiftleri gider (GeoJSON sırası).
internal static class TestZones
{
    // Kadıköy çevresinde ~11 km'lik kare; (40.99, 29.03) ve (41.0, 29.05) içinde.
    public static readonly double[][] KadikoyRing =
    [
        [29.00, 40.95], [29.10, 40.95], [29.10, 41.05], [29.00, 41.05], [29.00, 40.95],
    ];

    private static readonly GeometryFactory Wgs84 = NtsGeometryServices.Instance.CreateGeometryFactory(4326);

    public static Point Point(double latitude, double longitude) => Wgs84.CreatePoint(new Coordinate(longitude, latitude));

    public static Polygon Kadikoy() => Wgs84.CreatePolygon(KadikoyRing.Select(p => new Coordinate(p[0], p[1])).ToArray());
}
