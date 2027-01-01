using System.Buffers.Binary;
using System.Text;

namespace AxiomSharp.Earth.Tests;

public class Ntv2GridTests
{
    private static readonly Datum Old = new("old test datum", Ellipsoid.Bessel1841);

    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    // a small grid built by the test: 46..48 N, 10..12 E in steps of one degree, and a finer one 46..47 N, 10..11 E.
    // The parent's shifts are linear, so bilinear interpolation reproduces them exactly: dlat = 1 + u + 2 v and
    // dlon = -3 + 4 u - v seconds (positive west), u = degrees north of 46, v = degrees east of 10.
    internal static byte[] Build(bool bigEndian, float accuracy = 0.5f, int? count = null, bool child = true, bool end = true,
        double major = 6_377_397.155)
    {
        var bytes = new MemoryStream();
        void Record(string key, ReadOnlySpan<byte> value)
        {
            var record = new byte[16];
            Encoding.ASCII.GetBytes(key.PadRight(8)).CopyTo(record, 0);
            value.CopyTo(record.AsSpan(8));
            bytes.Write(record);
        }

        void Int(string key, int value)
        {
            var v = new byte[8];
            if (bigEndian)
            {
                BinaryPrimitives.WriteInt32BigEndian(v, value);
            }
            else
            {
                BinaryPrimitives.WriteInt32LittleEndian(v, value);
            }

            Record(key, v);
        }

        void Number(string key, double value)
        {
            var v = new byte[8];
            if (bigEndian)
            {
                BinaryPrimitives.WriteDoubleBigEndian(v, value);
            }
            else
            {
                BinaryPrimitives.WriteDoubleLittleEndian(v, value);
            }

            Record(key, v);
        }

        void Text(string key, string value) => Record(key, Encoding.ASCII.GetBytes(value.PadRight(8)));

        void Single(float value)
        {
            var v = new byte[4];
            if (bigEndian)
            {
                BinaryPrimitives.WriteSingleBigEndian(v, value);
            }
            else
            {
                BinaryPrimitives.WriteSingleLittleEndian(v, value);
            }

            bytes.Write(v);
        }

        Int("NUM_OREC", 11);
        Int("NUM_SREC", 11);
        Int("NUM_FILE", child ? 2 : 1);
        Text("GS_TYPE", "SECONDS");
        Text("VERSION", "TEST");
        Text("SYSTEM_F", "OLD");
        Text("SYSTEM_T", "NEW");
        Number("MAJOR_F", major);
        Number("MINOR_F", 6_356_078.963);
        Number("MAJOR_T", 6_378_137);
        Number("MINOR_T", 6_356_752.314);

        void Grid(string name, string parent, double south, double north, double west, double east, double step, Func<double, double, (float, float)> shift)
        {
            Text("SUB_NAME", name);
            Text("PARENT", parent);
            Text("CREATED", "");
            Text("UPDATED", "");
            Number("S_LAT", south * 3600);
            Number("N_LAT", north * 3600);
            Number("E_LONG", -east * 3600);
            Number("W_LONG", -west * 3600);
            Number("LAT_INC", step * 3600);
            Number("LONG_INC", step * 3600);
            int rows = (int)Math.Round((north - south) / step) + 1;
            int columns = (int)Math.Round((east - west) / step) + 1;
            Int("GS_COUNT", count ?? rows * columns);
            for (int r = 0; r < rows; r++)
            {
                // from the east end to the west end
                for (int c = 0; c < columns; c++)
                {
                    var (dLat, dLon) = shift(south + (r * step), east - (c * step));
                    Single(dLat);
                    Single(dLon);
                    Single(accuracy);
                    Single(accuracy);
                }
            }
        }

        static (float, float) Linear(double lat, double lon) =>
            ((float)(1 + (lat - 46) + (2 * (lon - 10))), (float)(-3 + (4 * (lat - 46)) - (lon - 10)));
        Grid("PARENT", "NONE", 46, 48, 10, 12, 1, Linear);
        if (child)
        {
            Grid("CHILD", "PARENT", 46, 47, 10, 11, 0.5, (_, _) => (10, 20));
        }

        if (end)
        {
            Text("END", "");
        }

        return bytes.ToArray();
    }

    private static Ntv2Grid Read(byte[] file, float? unstated = null) => Ntv2Grid.Read(new MemoryStream(file), Old, Datum.Wgs84,
        GridAccuracyUnit.Metres, unstated is { } u ? Rational.FromDouble(u) : default(Si<Length>));

    private static GeographicPosition At(double lat, double lon) =>
        new GeographicSystem(Old).At(Rational.FromDouble(lat).Degrees(), Rational.FromDouble(lon).Degrees(), 100);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterpolatesInTheFinestGridInBothByteOrders(bool bigEndian)
    {
        var grid = Read(Build(bigEndian));
        Assert.Equal(["PARENT", "CHILD"], grid.Grids.Select(g => g.Name));

        // u = 1.25, v = 0.5 in the parent: dlat = 3.25", dlon west = 1.5", so 1.5" to the west
        var outer = At(47.25, 10.5).To(GeographicSystem.Wgs84, 8, grid).Position;
        Assert.Equal((47.25 + (3.25 / 3600)) * Math.PI / 180, D(outer.Latitude.Value), 1e-7);
        Assert.Equal((10.5 - (1.5 / 3600)) * Math.PI / 180, D(outer.Longitude.Value), 1e-7);
        Assert.Equal(Math.Sqrt(0.5), D(outer.Accuracy!.Value), 1e-9);

        var inner = At(46.25, 10.5).To(GeographicSystem.Wgs84, 8, grid).Position;
        Assert.Equal((46.25 + (10.0 / 3600)) * Math.PI / 180, D(inner.Latitude.Value), 1e-7);
        Assert.Equal((10.5 - (20.0 / 3600)) * Math.PI / 180, D(inner.Longitude.Value), 1e-7);

        Assert.Equal(ConversionStatus.OutsideGrid, At(45, 11).To(GeographicSystem.Wgs84, 8, grid).Status);
        Assert.Equal(ConversionStatus.OutsideGrid, At(47, 13).To(GeographicSystem.Wgs84, 8, grid).Status);
    }

    // the way back gives the start; the accuracy is made tiny so that enough decimals are shown
    [Fact]
    public void RoundTripsByIteration()
    {
        var grid = Read(Build(false, 1e-9f, child: false));
        Assert.InRange(ReferenceSystemTests.RoundTrip(ReferenceSystemTests.Points(10_000, 8, 46, 48, 10, 12), new GeographicSystem(Old),
            p => p.To(GeographicSystem.Wgs84, 10, grid).Position, grid), 0, 1e-6);
    }

    [Fact]
    public void MissingAccuracyNeedsAStatement()
    {
        Assert.Contains("accuracyWhereUnstated", Assert.Throws<ArgumentException>(() => Read(Build(false, -1))).Message, StringComparison.Ordinal);
        var place = At(47.5, 11).To(GeographicSystem.Wgs84, 8, Read(Build(false, -1), 2)).Position;
        Assert.Equal(2, D(place.Accuracy!.Value));
    }

    [Fact]
    public void DamagedFilesAreRefused()
    {
        var file = Build(false);
        foreach (var length in new[] { 0, 10, 100, 176, 300, 360, file.Length - 100, file.Length - 20, file.Length - 10 })
        {
            Assert.Throws<InvalidDataException>(() => Read(file[..length]));
        }

        // a claimed count of two thousand million nodes fails on the limits, not by allocating
        Assert.Throws<InvalidDataException>(() => Read(Build(false, count: int.MaxValue)));
        Assert.Throws<InvalidDataException>(() => Read([.. Build(false, end: false), 1, 2, 3]));
        Assert.NotNull(Read(Build(false, end: false)));
        Assert.Throws<ArgumentException>(() => Read(Build(false, major: 6_378_137)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ntv2Grid.Read(new MemoryStream(file), Old, Datum.Wgs84, default));
    }
}
