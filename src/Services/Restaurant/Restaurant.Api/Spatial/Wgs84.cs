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
}
