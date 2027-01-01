namespace AxiomSharp.Earth.Tests;

public class DateLineTests
{
    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    // a longitude is printed as one number or as pi, never as "a number minus a turn", and lies in (-pi, pi]
    private static void AssertLongitude(double degrees, SiResult<Angle> longitude)
    {
        Assert.DoesNotContain("pi)", longitude.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("* pi", longitude.ToString(), StringComparison.Ordinal);
        Assert.True(longitude.Value.Evaluate(60) <= RationalMath.Pi(60), longitude.ToString());
        Assert.True(longitude.Value.Evaluate(60) > -RationalMath.Pi(60), longitude.ToString());
        Assert.Equal(degrees * Math.PI / 180, D(longitude.Value), 1e-9);
    }

    private static readonly ProjectedSystem[] Grids =
    [
        ProjectedSystem.Utm(Datum.Wgs84, new UtmZone(1, Hemisphere.South)),
        ProjectedSystem.Utm(Datum.Wgs84, new UtmZone(60, Hemisphere.South)),
        ProjectedSystem.GaussKrueger(60, Datum.Wgs84),
    ];

    // 180 degrees is written +180 whichever side it was given from; 180.5 is -179.5
    [Theory]
    [InlineData("-180", 180)]
    [InlineData("180", 180)]
    [InlineData("180.5", -179.5)]
    [InlineData("-179.999", -179.999)]
    [InlineData("179.999", 179.999)]
    public void ThereAndBackAcrossTheDateLine(string given, double expected)
    {
        var world = GeographicSystem.Wgs84;
        var there = world.At((-80).Degrees(), decimal.Parse(given, System.Globalization.CultureInfo.InvariantCulture).Degrees());
        var centred = there.To(GeocentricSystem.Wgs84, 6).Position;
        AssertLongitude(expected, centred.To(world, 9).Position.Longitude);
        foreach (var grid in Grids)
        {
            AssertLongitude(expected, there.To(grid, 9).Position.To(world, 9).Position.Longitude);
        }

        var frame = new LocalFrame(there);
        AssertLongitude(expected, frame.ToGeocentric(frame.ToEastNorthUp(there, 9), 9).To(world, 9).Position.Longitude);
        AssertLongitude(expected, Ellipsoid.Wgs84.ToGeodetic(Ellipsoid.Wgs84.ToCartesian(there.Point), 9).Point!.Longitude);
    }

    // closer to the date line than the shown digits reach: the shown number stays on its own side
    [Fact]
    public void RoundingDoesNotCarryBeyondTheDateLine()
    {
        var world = GeographicSystem.Wgs84;
        foreach (var sign in new[] { -1, 1 })
        {
            var near = (sign * (180 - new Rational(1, 1_000_000_000_000))).Degrees();
            var back = world.At(0, near).To(GeocentricSystem.Wgs84, 30).Position.To(world, 6).Position;
            Assert.Equal(sign, back.Longitude.Value.Evaluate(40).Numerator.Sign);
            AssertLongitude(sign * 180, back.Longitude);
        }
    }

    [Fact]
    public void GridPositionsNameTheirAxes()
    {
        var place = GeographicSystem.Wgs84.At(48.Degrees(), 12.Degrees());
        var utm = place.To(ProjectedSystem.Utm(Datum.Wgs84, new UtmZone(32, Hemisphere.North)), 3).Position.ToString();
        Assert.True(utm.IndexOf("easting", StringComparison.Ordinal) < utm.IndexOf("northing", StringComparison.Ordinal), utm);
        var krueger = place.To(ProjectedSystem.GaussKrueger(4, Datum.Wgs84), 3).Position.ToString();
        var north = krueger.IndexOf(": northing", StringComparison.Ordinal);
        Assert.True(north >= 0 && north < krueger.IndexOf(", easting", StringComparison.Ordinal), krueger);
    }
}
