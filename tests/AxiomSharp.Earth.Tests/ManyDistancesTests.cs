using Xunit;

namespace AxiomSharp.Earth.Tests;

public class ManyDistancesTests
{
    [Fact]
    public void DoubleDistancesAgreeWithTheExactGeodesic()
    {
        var home = GeographicSystem.Wgs84.At(50.Degrees(), 8.Degrees());
        // radians: equator, southern hemisphere, the point itself, nearly antipodal
        double degree = Math.PI / 180;
        double[] latitudes = [0, -33 * degree, 50 * degree, -49.9 * degree];
        double[] longitudes = [90 * degree, 151 * degree, 8 * degree, -171.9 * degree];
        var metres = new double[4];
        home.DistancesTo(latitudes, longitudes, metres);
        for (int i = 0; i < 4; i++)
        {
            var exact = Ellipsoid.Wgs84.Geodesic(new(50.Degrees(), 8.Degrees()),
                new(Rational.FromDouble(latitudes[i], 0), Rational.FromDouble(longitudes[i], 0)), 6);
            Assert.Equal(exact.Distance!.Value.Evaluate(20).ToDouble(), metres[i], 1e-3);
        }
    }

    [Fact]
    public void MisuseIsRefused()
    {
        var home = GeographicSystem.Wgs84.At(50.Degrees(), 8.Degrees());
        Assert.Throws<ArgumentException>(() => home.DistancesTo([0.0], [0.0, 1], new double[1]));
        Assert.Throws<ArgumentException>(() => home.DistancesTo([2.0], [0.0], new double[1]));
        Assert.Throws<ArgumentException>(() => home.DistancesTo([0.0], [double.NaN], new double[1]));
    }
}
