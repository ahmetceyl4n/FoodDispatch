using FluentAssertions;
using Ordering.Domain.Orders;
using Xunit;

namespace Ordering.UnitTests.Orders;

// Ordering'in kendi Money'si: servisler birbirinin Domain projesine referans vermez.
public class MoneyTests
{
    [Fact]
    public void Create_with_valid_amount_succeeds_and_defaults_to_TRY()
    {
        var result = Money.Create(149.90m);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(149.90m);
        result.Value.Currency.Should().Be("TRY");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10.999)] // kuruştan küçük: sessizce yuvarlamak fiyatı değiştirir
    public void Create_with_invalid_amount_fails(decimal amount)
    {
        Money.Create(amount).Error.Should().Be(OrderErrors.InvalidPrice);
    }

    [Theory]
    [InlineData("")]
    [InlineData("TL")]
    [InlineData("EURO")]
    [InlineData("12A")]
    public void Create_with_invalid_currency_fails(string currency)
    {
        Money.Create(10m, currency).Error.Should().Be(OrderErrors.InvalidCurrency);
    }

    [Fact]
    public void Currency_is_normalized_to_upper_case()
    {
        Money.Create(10m, "eur").Value.Currency.Should().Be("EUR");
    }

    [Fact]
    public void Same_amount_and_currency_are_equal()
    {
        Money.Create(10m).Value.Should().Be(Money.Create(10.00m).Value);
    }
}
