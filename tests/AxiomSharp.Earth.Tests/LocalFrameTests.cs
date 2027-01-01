namespace AxiomSharp.Earth.Tests;

public class LocalFrameTests
{
    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    // at latitude 0, longitude 0: east is +y, north is +z, up is +x
    [Fact]
    public void AxesOnTheEquator()
    {
        var frame = new LocalFrame(GeographicSystem.Wgs84.At(0, 0));
        var target = GeocentricSystem.Wgs84.At(6_378_137 + 30, 40, 120);
        var local = frame.ToEastNorthUp(target, 8);
        Assert.Equal(40, D(local.East.Value), 1e-7);
        Assert.Equal(120, D(local.North.Value), 1e-7);
        Assert.Equal(30, D(local.Up.Value), 1e-7);
        Assert.Equal(-30, D(local.ToNorthEastDown().Down.Value), 1e-7);
        Assert.Equal(local.East, frame.ToNorthEastDown(target, 8).ToEastNorthUp().East);
        var look = frame.LookAt(target, 8);
        Assert.Equal(Math.Atan2(40, 120), D(look.Azimuth.Value), 1e-9);
        Assert.Equal(Math.Atan2(30, Math.Sqrt((40 * 40) + (120 * 120))), D(look.Elevation.Value), 1e-9);
        Assert.Equal(130, D(look.Range.Value), 1e-7);
        Assert.Equal(1.5 * Math.PI, D(frame.LookAt(GeocentricSystem.Wgs84.At(6_378_137, -5, 0), 8).Azimuth.Value), 1e-9);
    }

    [Fact]
    public void AboveIsUpAndMisuseIsRefused()
    {
        var origin = GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 500);
        var frame = new LocalFrame(origin);
        var above = frame.LookAt(GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 1500), 8);
        Assert.Equal(Math.PI / 2, D(above.Elevation.Value), 1e-8);
        Assert.Equal(1000, D(above.Range.Value), 1e-7);
        Assert.Throws<ArgumentException>(() => frame.LookAt(origin, 8));
        Assert.Contains("convert it first", Assert.Throws<InvalidOperationException>(
            () => frame.LookAt(GeographicSystem.Etrs89.At(0, 0))).Message, StringComparison.Ordinal);
        var other = new LocalFrame(GeographicSystem.Wgs84.At(0, 0));
        Assert.Throws<ArgumentException>(() => frame.ToGeocentric(other.ToEastNorthUp(origin, 8)));
    }

    [Fact]
    public void RoundTripsAtTenThousandPoints()
    {
        var frame = new LocalFrame(GeographicSystem.Wgs84.At(48.Degrees(), 179.9999m.Degrees(), 500));
        Assert.InRange(ReferenceSystemTests.RoundTrip(ReferenceSystemTests.Points(10_000, 11), GeographicSystem.Wgs84,
            p => frame.ToGeocentric(frame.ToEastNorthUp(p, 10), 10)), 0, 1e-6);
    }

    // the largest number of digits passes through every conversion of the package
    [Fact]
    public void LargestDigits()
    {
        var point = GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 500);
        var utm = point.To(ProjectedSystem.Utm(Datum.Wgs84, new UtmZone(32, Hemisphere.North)), 100).Position;
        var back = utm.To(GeographicSystem.Wgs84, 100).Position;
        Assert.Equal(D(point.Latitude.Value), D(back.Latitude.Value), 1e-14);
        var frame = new LocalFrame(point);
        Assert.Equal(0, D(frame.LookAt(GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 600), 100).Azimuth.Value), 1e-14);
        Assert.Equal(100, D(frame.ToGeocentric(frame.ToEastNorthUp(GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees(), 600), 100), 100)
            .To(GeographicSystem.Wgs84, 100).Position.Height.Value) - 500, 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => frame.LookAt(GeographicSystem.Wgs84.At(0, 0), 101));
    }
}
