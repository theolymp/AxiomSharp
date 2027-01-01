namespace AxiomSharp.Earth.Tests;

public class TransverseMercatorSeriesTests
{
    // far from the central meridian the high terms of the series grow like e^{2j eta}: the result at 30 digits must be the
    // one at 60 digits rounded, and the way back (the second series, beta) must return the point
    [Theory]
    [InlineData(100)]
    [InlineData(298)]
    [InlineData(1_000_000_000)]
    public void FarFromTheCentralMeridianAllDigitsHold(int inverseFlattening)
    {
        var map = new TransverseMercatorProjection(new Ellipsoid(6_378_000, new Rational(1, inverseFlattening)));
        var point = new GeodeticPoint(10.Degrees(), 45.Degrees());
        var coarse = map.Forward(point, 30);
        var fine = map.Forward(point, 60);
        Close(fine.X.Value, coarse.X.Value, 30);
        Close(fine.Y.Value, coarse.Y.Value, 30);
        var back = map.Inverse(fine, 40);
        Close(point.Latitude.Value, back.Latitude.Value, 38);
        Close(point.Longitude.Value, back.Longitude.Value, 38);
    }

    private static void Close(Expression expected, Expression actual, int digits) =>
        Assert.True(Rational.Abs(expected.Evaluate(70) - actual.Evaluate(70)) <= new Rational(1, System.Numerics.BigInteger.Pow(10, digits)),
            $"{expected} and {actual} differ beyond {digits} digits.");
}
