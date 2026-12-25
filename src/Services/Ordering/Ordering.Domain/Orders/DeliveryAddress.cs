using BuildingBlocks.Domain;

namespace Ordering.Domain.Orders;

public sealed record DeliveryAddress
{
    private DeliveryAddress(string text, double latitude, double longitude)
    {
        Text = text;
        Latitude = latitude;
        Longitude = longitude;
    }

    public string Text { get; }
    public double Latitude { get; }
    public double Longitude { get; }

    public static Result<DeliveryAddress> Create(string text, double latitude, double longitude)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Result.Failure<DeliveryAddress>(OrderErrors.EmptyAddress);

        // "Aralıkta mı?" diye soruyoruz, "dışında mı?" diye değil: NaN her karşılaştırmada false döner, böylece reddedilir.
        if (!(latitude >= -90 && latitude <= 90) || !(longitude >= -180 && longitude <= 180))
            return Result.Failure<DeliveryAddress>(OrderErrors.InvalidCoordinates);

        return Result.Success(new DeliveryAddress(text.Trim(), latitude, longitude));
    }
}
