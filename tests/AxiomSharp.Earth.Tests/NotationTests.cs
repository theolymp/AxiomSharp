namespace AxiomSharp.Earth.Tests;

public class NotationTests
{
    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    private static GeographicPosition At(decimal latitude, decimal longitude) =>
        GeographicSystem.Wgs84.At(latitude.Degrees(), longitude.Degrees());

    // 48.1375 degrees = 48 + 8.25 / 60 = 48 deg 8 min 15 s
    [Fact]
    public void DegreesMinutesSeconds()
    {
        var latitude = 48.1375m.Degrees();
        Assert.Equal("48.1375° N", SexagesimalAngle.Format(latitude, AngleNotation.DecimalDegrees, AngleAxis.Latitude, 4));
        Assert.Equal("48°08.250' N", SexagesimalAngle.Format(latitude, AngleNotation.DegreesMinutes, AngleAxis.Latitude, 3));
        Assert.Equal("48°08'15\" N", SexagesimalAngle.Format(latitude, AngleNotation.DegreesMinutesSeconds, AngleAxis.Latitude, 0));
        Assert.Equal("11°00'00.0\" W", SexagesimalAngle.Format((-10.999999999m).Degrees(), AngleNotation.DegreesMinutesSeconds, AngleAxis.Longitude, 1));
        var parts = SexagesimalAngle.From((-48.1375m).Degrees());
        Assert.Equal((true, 48, 8, new Rational(15)), (parts.Negative, parts.Degrees, parts.Minutes, parts.Seconds));
        foreach (var text in new[] { "48°08'15\" N", "N 48° 8.25'", "48.1375", "+48.1375°" })
        {
            Assert.Equal(48.1375 * Math.PI / 180, D(SexagesimalAngle.Parse(text, AngleAxis.Latitude).Value), 1e-12);
        }

        Assert.Equal(-D(parts.Value.Value), 48.1375 * Math.PI / 180, 1e-12);
        foreach (var text in new[] { "48°60' N", "48.5°10' N", "-48 S", "48 E", "91", "N 48 S", "48°10", "", "abc" })
        {
            Assert.False(SexagesimalAngle.TryParse(text, AngleAxis.Latitude, out _), text);
        }

        Assert.Throws<FormatException>(() => SexagesimalAngle.Parse("181 E", AngleAxis.Longitude));
    }

    // expected texts from the python package mgrs 1.7.1
    [Theory]
    [InlineData(48.137222, 11.575556, "32UPU9160734760")]
    [InlineData(0, 0, "31NAA6602100000")]
    [InlineData(-33.8568, 151.2153, "56HLH3490052288")]
    [InlineData(60, 5, "32VKM7697958157")]
    [InlineData(78, 15, "33XWG0000058369")]
    [InlineData(85, 30, "ZCC7772818959")]
    [InlineData(-85, -30, "AXS2227181040")]
    [InlineData(90, 0, "ZAH0000000000")]
    [InlineData(-90, 0, "BAN0000000000")]
    public void MgrsOfKnownPlaces(double latitude, double longitude, string expected)
    {
        var square = MgrsSquare.At(At((decimal)latitude, (decimal)longitude), MgrsPrecision.Metre);
        Assert.StartsWith(expected, square.Text);
        var read = MgrsSquare.Parse(square.Text);
        Assert.Equal(square.SouthWest, read.SouthWest);
    }

    // every square read back is the square written, and contains the point
    [Fact]
    public void MgrsRoundTripsAtRandomPoints()
    {
        var points = ReferenceSystemTests.Points(10_000, 9);
        Parallel.ForEach(points.Select((p, i) => (p, i)), item =>
        {
            var (point, i) = item;
            var precision = (MgrsPrecision)(1 + (i % 6));
            var position = GeographicSystem.Wgs84.At(Rational.FromDouble(point.Lat).Degrees(), Rational.FromDouble(point.Lon).Degrees());
            var square = MgrsSquare.At(position, precision);
            Assert.True(MgrsSquare.TryParse(square.Text, out var read), $"{point}: {square}");
            Assert.Equal((square.Text, square.SouthWest), (read.Text, read.SouthWest));
            var place = position.To(square.Grid, 6).Position;
            var (x, y) = (D(place.Easting.Value) - D(square.SouthWest.Easting.Value), D(place.Northing.Value) - D(square.SouthWest.Northing.Value));
            Assert.InRange(x, -1e-5, square.Side + 1e-5);
            Assert.InRange(y, -1e-5, square.Side + 1e-5);
        });
    }

    [Fact]
    public void MgrsRefusesWhatIsNoSquare()
    {
        foreach (var text in new[] { "32XPU", "34XAA", "61UPU", "32UIU", "32UPU123", "32UPU123456789012", "CAA", "YAA", "32", "", "32UPW" })
        {
            Assert.False(MgrsSquare.TryParse(text, out _), text);
        }

        Assert.Equal("32UPU", MgrsSquare.Parse("32u pu").Text);
        Assert.Equal(4, MgrsSquare.Parse("32UPU").Corners.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => MgrsSquare.At(At(0, 0), default));
        Assert.Throws<NotSupportedException>(() => MgrsSquare.Parse("32UPU", Datum.Dhdn));
    }

    // "ezs42" is the hash of 42.605, -5.603: halving by hand gives latitude 42.583..42.627 and longitude -5.625..-5.581
    [Fact]
    public void GeohashCells()
    {
        var cell = GeohashCell.At(new GeodeticPoint(42.605m.Degrees(), (-5.603m).Degrees()), 5);
        Assert.Equal("ezs42", cell.Text);
        Assert.Equal(cell.South, GeohashCell.Parse("EZS42").South);
        Assert.Equal(180.0 / 4096 * Math.PI / 180, D(cell.North.Value) - D(cell.South.Value), 1e-12);
        Assert.Equal("s0000", GeohashCell.At(new GeodeticPoint(0, 0), 5).Text);
        Assert.Equal("ezs42", GeohashCell.At(cell.Centre, 5).Text);
        Assert.False(GeohashCell.TryParse("ezs4a", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeohashCell.At(cell.Centre, 23));
        foreach (var point in ReferenceSystemTests.Points(2000, 10))
        {
            var p = new GeodeticPoint(Rational.FromDouble(point.Lat).Degrees(), Rational.FromDouble(point.Lon).Degrees());
            var hash = GeohashCell.At(p, 9);
            Assert.Equal(hash.Text, GeohashCell.At(GeohashCell.Parse(hash.Text).Centre, 9).Text);
        }
    }
}
