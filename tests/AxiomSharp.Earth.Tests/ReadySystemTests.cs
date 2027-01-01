namespace AxiomSharp.Earth.Tests;

public class ReadySystemTests
{
    private const double A = 6_378_137;
    private const double F = 1 / 298.257223563;

    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    private static GeographicPosition At(Datum datum, double latitude, double longitude) =>
        new GeographicSystem(datum).At(Rational.FromDouble(latitude).Degrees(), Rational.FromDouble(longitude).Degrees(), 100);

    [Fact]
    public void RoundTripsOnUtm()
    {
        foreach (var (zone, hemisphere, south, north) in new[] { (32, Hemisphere.North, 0, 84), (60, Hemisphere.South, -80, 0), (1, Hemisphere.North, 0, 84) })
        {
            var grid = ProjectedSystem.Utm(Datum.Wgs84, new(zone, hemisphere));
            var west = (zone * 6) - 186;

            // three zones of 10 000 points each, borders included, one zone beyond on both sides
            var points = ReferenceSystemTests.Points(10_000, zone, south, north, west, west + 6);
            Assert.InRange(ReferenceSystemTests.RoundTrip(points, new GeographicSystem(Datum.Wgs84), p => p.To(grid, 8).Position), 0, 1e-6);
        }
    }

    [Fact]
    public void RoundTripsOnGaussKrueger()
    {
        var grid = ProjectedSystem.GaussKrueger(3);
        var points = ReferenceSystemTests.Points(10_000, 5, 47, 55, 7.5, 10.5);
        Assert.InRange(ReferenceSystemTests.RoundTrip(points, GeographicSystem.Dhdn, p => p.To(grid, 8).Position), 0, 1e-6);
    }

    [Fact]
    public void RoundTripsOnWebMercator()
    {
        var points = ReferenceSystemTests.Points(10_000, 6, -85, 85);
        Assert.InRange(ReferenceSystemTests.RoundTrip(points, GeographicSystem.Wgs84, p => p.To(ProjectedSystem.WebMercator, 8).Position), 0, 1e-6);
    }

    [Theory]
    [InlineData(Hemisphere.North, 60, 90)]
    [InlineData(Hemisphere.South, -90, -60)]
    public void RoundTripsOnUps(Hemisphere hemisphere, int south, int north)
    {
        var grid = ProjectedSystem.Ups(Datum.Wgs84, hemisphere);
        var points = ReferenceSystemTests.Points(10_000, 7, south, north);
        Assert.InRange(ReferenceSystemTests.RoundTrip(points, GeographicSystem.Wgs84, p => p.To(grid, 8).Position), 0, 1e-6);
    }

    // independent route in doubles: rho = 2 a k0 t / sqrt((1+e)^(1+e) (1-e)^(1-e)), t = tan(pi/4 - phi/2) ((1 + e sin)/(1 - e sin))^(e/2)
    [Fact]
    public void UpsFollowsThePolarFormulasOfTheEllipsoid()
    {
        var e = Math.Sqrt(F * (2 - F));
        var phi = 85 * Math.PI / 180;
        var t = Math.Tan((Math.PI / 4) - (phi / 2)) * Math.Pow((1 + (e * Math.Sin(phi))) / (1 - (e * Math.Sin(phi))), e / 2);
        var rho = 2 * A * 0.994 * t / Math.Sqrt(Math.Pow(1 + e, 1 + e) * Math.Pow(1 - e, 1 - e));
        var north = At(Datum.Wgs84, 85, 30).To(ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.North), 6).Position;
        Assert.Equal(2_000_000 + (rho * 0.5), D(north.Easting.Value), 1e-3);
        Assert.Equal(2_000_000 - (rho * Math.Cos(Math.PI / 6)), D(north.Northing.Value), 1e-3);
        var south = At(Datum.Wgs84, -85, 30).To(ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.South), 6).Position;
        Assert.Equal(2_000_000 + (rho * Math.Cos(Math.PI / 6)), D(south.Northing.Value), 1e-3);

        var pole = At(Datum.Wgs84, 90, 0).To(ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.North), 6).Position;
        Assert.Equal(2_000_000, D(pole.Easting.Value), 1e-5);
        var scale = ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.North).ScaleAt(pole.To(GeographicSystem.Wgs84, 6).Position.Point, 8);
        Assert.Equal(0.994, scale.Meridian.ToDouble(), 1e-8);
        Assert.Equal(0.994, scale.Parallel.ToDouble(), 1e-8);
        Assert.Equal(ConversionStatus.OutsideMap, At(Datum.Wgs84, -90, 0).To(ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.North)).Status);
    }

    // at the equator h = a / M = 1 / (1 - e^2) and k = a / N = 1; at 60 degrees both are about 1 / cos = 2
    [Fact]
    public void WebMercatorScales()
    {
        var equator = ProjectedSystem.WebMercator.ScaleAt(At(Datum.Wgs84, 0, 0).Point, 10);
        Assert.Equal(1 / (1 - (F * (2 - F))), equator.Meridian.ToDouble(), 1e-9);
        Assert.Equal(1, equator.Parallel.ToDouble(), 1e-9);
        var north = ProjectedSystem.WebMercator.ScaleAt(At(Datum.Wgs84, 60, 0).Point, 10);
        var w2 = 1 - (F * (2 - F) * 0.75);
        Assert.Equal(2 * Math.Sqrt(w2), north.Parallel.ToDouble(), 1e-9);
        Assert.Equal(2 * w2 * Math.Sqrt(w2) / (1 - (F * (2 - F))), north.Meridian.ToDouble(), 1e-9);

        // x = R lambda, y = R atanh(sin phi) with R = 6378137
        var place = At(Datum.Wgs84, 45, 10).To(ProjectedSystem.WebMercator, 6).Position;
        Assert.Equal(A * 10 * Math.PI / 180, D(place.Easting.Value), 1e-4);
        Assert.Equal(A * Math.Atanh(Math.Sin(Math.PI / 4)), D(place.Northing.Value), 1e-4);
    }

    [Fact]
    public void EpsgNumbersLeadToTheReadySystems()
    {
        foreach (var code in new[] { 4326, 4978, 4258, 4314, 3857, 32661, 32761, 32601, 32760, 25832, 31466, 31469 })
        {
            Assert.Equal(code, CoordinateReferenceSystem.FromEpsg(code).Epsg);
        }

        Assert.Equal(ProjectedSystem.Utm(Datum.Wgs84, new(32, Hemisphere.North)), CoordinateReferenceSystem.FromEpsg(32632));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoordinateReferenceSystem.FromEpsg(2000));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProjectedSystem.GaussKrueger(-1));
    }

    // 9 degrees is the central meridian of zone 3: easting is the false easting, northing the meridian arc on Bessel
    [Fact]
    public void GaussKruegerOnTheCentralMeridian()
    {
        var place = At(Datum.Dhdn, 50, 9).To(ProjectedSystem.GaussKrueger(3), 6).Position;
        Assert.Equal(3_500_000, D(place.Easting.Value), 1e-5);
        Assert.Equal(D(Ellipsoid.Bessel1841.MeridianArc(50.Degrees(), 8).Value), D(place.Northing.Value), 1e-5);
        Assert.Equal(place.Northing, place.First);
    }
}
