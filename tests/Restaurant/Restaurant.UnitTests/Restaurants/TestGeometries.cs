using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Restaurant.UnitTests.Restaurants;

// Testlerde konum ve bölge üretmek için. Dikkat: NTS'de X = boylam, Y = enlem.
internal static class TestGeometries
{
    private static readonly GeometryFactory Wgs84 = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public static Point Point(double latitude, double longitude) =>
        Wgs84.CreatePoint(new Coordinate(longitude, latitude));

    // Kadıköy çevresinde ~11 km'lik kare.
    public static Polygon KadikoyZone() => Square(minLat: 40.95, minLng: 29.00, size: 0.1);

    public static Polygon Square(double minLat, double minLng, double size, GeometryFactory? factory = null) =>
        (factory ?? Wgs84).CreatePolygon(
        [
            new(minLng, minLat),
            new(minLng + size, minLat),
            new(minLng + size, minLat + size),
            new(minLng, minLat + size),
            new(minLng, minLat),
        ]);
}
