using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Restaurant.Api.Spatial;

// API girdisini (enlem/boylam, GeoJSON sırasıyla [boylam, enlem] çiftleri) NTS şekillerine çevirir.
// SRID 4326 = GPS koordinatları. NTS'de X = boylam, Y = enlem.
internal static class Wgs84
{
    public const int Srid = 4326;

    private static readonly GeometryFactory Factory = NtsGeometryServices.Instance.CreateGeometryFactory(Srid);

    public static Point Point(double latitude, double longitude) =>
        Factory.CreatePoint(new Coordinate(longitude, latitude));

    // Halka kapalı olmalı (ilk nokta = son nokta) ve en az 4 nokta içermeli; bunu validator garanti eder,
    // yoksa NTS burada exception fırlatır. Kendini kesme gibi geometri kuralları aggregate'te kontrol edilir.
    public static Polygon Polygon(IEnumerable<IReadOnlyList<double>> ring) =>
        Factory.CreatePolygon(ring.Select(p => new Coordinate(p[0], p[1])).ToArray());

    // Polygon → [boylam, enlem] çiftleri (dış halka). API cevabı istekle aynı formatta olsun diye.
    public static IReadOnlyList<double[]> ToRing(Polygon polygon) =>
        polygon.ExteriorRing.Coordinates.Select(c => new[] { c.X, c.Y }).ToList();

    private const double EarthRadiusMeters = 6_371_000;

    // Haversine: dünya küre kabul edilerek iki GPS noktası arası metre. Şehir ölçeğinde hata binde birin altında.
    public static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = double.DegreesToRadians(lat2 - lat1);
        var dLng = double.DegreesToRadians(lng2 - lng1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) +
                Math.Cos(double.DegreesToRadians(lat1)) * Math.Cos(double.DegreesToRadians(lat2)) * Math.Pow(Math.Sin(dLng / 2), 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Sqrt(a));
    }
}
