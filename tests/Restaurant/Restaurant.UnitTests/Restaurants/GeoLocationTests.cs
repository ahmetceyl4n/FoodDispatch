using FluentAssertions;
using Restaurant.Domain.Restaurants;
using Xunit;

namespace Restaurant.UnitTests.Restaurants;

public class GeoLocationTests
{
    [Theory]
    [InlineData(41.0082, 28.9784)]
    [InlineData(-90, -180)]
    [InlineData(90, 180)]
    public void Create_with_valid_coordinates_succeeds(double lat, double lon)
    {
        GeoLocation.Create(lat, lon).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(90.1, 0)]
    [InlineData(-90.1, 0)]
    [InlineData(0, 180.1)]
    [InlineData(0, -180.1)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.NaN)]
    public void Create_with_invalid_coordinates_fails(double lat, double lon)
    {
        GeoLocation.Create(lat, lon).Error.Should().Be(RestaurantErrors.InvalidLocation);
    }
}
