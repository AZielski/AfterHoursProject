using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Unit;

public class GeoMathTests
{
    [Fact]
    public void DistanceMeters_WarsawToKrakow_About252km()
    {
        var distance = GeoMath.DistanceM(52.2297, 21.0122, 50.0647, 19.9450);
        Assert.InRange(distance, 250_000, 254_000);
    }

    [Theory]
    [InlineData(350, 10, 20)]
    [InlineData(10, 350, 20)]
    [InlineData(90, 270, 180)]
    public void BearingDifference_WrapsAround360(double a, double b, double expected)
    {
        Assert.Equal(expected, GeoMath.AngleDifference(a, b), precision: 6);
    }
}
