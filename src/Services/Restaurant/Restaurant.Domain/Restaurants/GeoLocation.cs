using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants;

public sealed record GeoLocation
{
    private GeoLocation(double latitude, double longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
    }

    public double Latitude { get; }
    public double Longitude { get; }

    public static Result<GeoLocation> Create(double latitude, double longitude)
    {
        // NaN karşılaştırmalarda hep false döner, aralık kontrolünden kaçar; ayrıca kontrol edilir.
        if (double.IsNaN(latitude) || double.IsNaN(longitude) ||
            latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return Result.Failure<GeoLocation>(RestaurantErrors.InvalidLocation);

        return Result.Success(new GeoLocation(latitude, longitude));
    }
}
