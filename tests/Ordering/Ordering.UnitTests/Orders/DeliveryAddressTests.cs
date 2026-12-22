using FluentAssertions;
using Ordering.Domain.Orders;
using Xunit;

namespace Ordering.UnitTests.Orders;

// Teslimat adresi: kuryenin okuyacağı metin ve Aşama 4'te en yakın kuryeyi bulmak için konum.
public class DeliveryAddressTests
{
    [Fact]
    public void Create_with_text_and_coordinates_succeeds_and_trims_text()
    {
        var result = DeliveryAddress.Create("  Moda Cad. No:5, Kadıköy  ", 40.98, 29.03);

        result.IsSuccess.Should().BeTrue();
        result.Value.Text.Should().Be("Moda Cad. No:5, Kadıköy");
        result.Value.Latitude.Should().Be(40.98);
        result.Value.Longitude.Should().Be(29.03);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_without_text_fails(string text)
    {
        DeliveryAddress.Create(text, 40.98, 29.03).Error.Should().Be(OrderErrors.EmptyAddress);
    }

    [Theory]
    [InlineData(91, 29)]
    [InlineData(-91, 29)]
    [InlineData(41, 181)]
    [InlineData(41, -181)]
    public void Create_with_coordinates_out_of_range_fails(double latitude, double longitude)
    {
        DeliveryAddress.Create("Moda", latitude, longitude).Error.Should().Be(OrderErrors.InvalidCoordinates);
    }
}
