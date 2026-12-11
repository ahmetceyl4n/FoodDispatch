using BuildingBlocks.Domain;

namespace Restaurant.Domain.Restaurants;

public sealed record Money
{
    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }
    public string Currency { get; }

    public static Result<Money> Create(decimal amount, string currency = "TRY")
    {
        // 10.999 gibi kuruştan küçük değerleri reddet; yuvarlamayı sessizce yapmak fiyatı değiştirir.
        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            return Result.Failure<Money>(RestaurantErrors.InvalidPrice);

        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3 || !currency.All(char.IsAsciiLetter))
            return Result.Failure<Money>(RestaurantErrors.InvalidCurrency);

        return Result.Success(new Money(amount, currency.ToUpperInvariant()));
    }
}
