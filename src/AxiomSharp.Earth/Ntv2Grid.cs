using System.Buffers.Binary;
using System.Text;

namespace AxiomSharp.Earth;

/// <summary>The unit of the accuracies in a grid file; the format does not say which it is.</summary>
public enum GridAccuracyUnit
{
    /// <summary>The file gives metres.</summary>
    Metres = 1,

    /// <summary>The file gives seconds of arc.</summary>
    ArcSeconds,
}

/// <summary>One grid of an NTv2 file.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Parent">The grid it refines, or <c>NONE</c>.</param>
/// <param name="Coverage">The area it covers.</param>
/// <param name="LatitudeStep">The spacing of the rows.</param>
/// <param name="LongitudeStep">The spacing of the columns.</param>
public sealed record GridInfo(string Name, string Parent, AreaOfUse Coverage, SiResult<Angle> LatitudeStep, SiResult<Angle> LongitudeStep);

/// <summary>
/// A datum shift from a grid file in the NTv2 format: latitude and longitude shifts on nodes, interpolated bilinearly in the
/// finest grid that contains the point. The way back solves $s + \Delta(s) = t$ by iteration. Heights are not changed. The
/// module contains no grid file: the caller brings it and is responsible for its terms of use.
/// </summary>
public sealed class Ntv2Grid : DatumShift
{
    private const int MaxGrids = 10_000;
    private const long MaxNodes = 20_000_000;

    private readonly List<Sub> _grids;
    private readonly GridAccuracyUnit _unit;
    private readonly Rational? _unstated;

    private Ntv2Grid(Datum source, Datum target, Rational nominal, List<Sub> grids, GridAccuracyUnit unit, Rational? unstated,
        string? citation)
        : base(source, target, nominal, null, citation)
    {
        _grids = grids;
        _unit = unit;
        _unstated = unstated;
        Grids = [.. grids.Select(g => g.Info)];
    }

    /// <summary>The grids of the file.</summary>
    public IReadOnlyList<GridInfo> Grids { get; }

    /// <summary>
    /// Reads a grid file in either byte order. Every length and count is checked; a damaged or cut-off file is refused.
    /// </summary>
    /// <param name="stream">The file; it is read up to its end record and left open.</param>
    /// <param name="source">The datum the file starts from; its semi-major axis has to match the file.</param>
    /// <param name="target">The datum the file leads to.</param>
    /// <param name="unit">The unit of the accuracies in the file, from the documentation of the grid.</param>
    /// <param name="accuracyWhereUnstated">The accuracy in metres where the file has none (values not above zero).</param>
    /// <param name="citation">Where the file comes from.</param>
    /// <exception cref="InvalidDataException">The file is not a complete NTv2 file of seconds.</exception>
    /// <exception cref="ArgumentException">The datums do not fit the file, or accuracies are missing.</exception>
    public static Ntv2Grid Read(Stream stream, Datum source, Datum target, GridAccuracyUnit unit,
        Si<Length> accuracyWhereUnstated = default, string? citation = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (!Enum.IsDefined(unit))
        {
            throw new ArgumentOutOfRangeException(nameof(unit), "Say in which unit the file states its accuracies.");
        }

        Rational? unstated = null;
        if (accuracyWhereUnstated.ValueOrNull is { } given)
        {
            unstated = given.Evaluate(30);
            if (unstated.Value.Sign <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(accuracyWhereUnstated), "An accuracy is positive.");
            }
        }

        var reader = new Records(stream);
        var first = reader.Next("NUM_OREC");
        if (BinaryPrimitives.ReadInt32BigEndian(first) == 11)
        {
            reader.BigEndian = true;
        }
        else if (BinaryPrimitives.ReadInt32LittleEndian(first) != 11)
        {
            throw Damaged("the overview header does not have 11 records");
        }

        if (reader.Integer("NUM_SREC") != 11)
        {
            throw Damaged("the grid headers do not have 11 records");
        }

        int count = reader.Integer("NUM_FILE");
        if (count is < 1 or > MaxGrids)
        {
            throw Damaged($"{count} grids");
        }

        if (reader.Text("GS_TYPE") != "SECONDS")
        {
            throw Damaged("only shifts in seconds of arc are read");
        }

        reader.Text("VERSION");
        reader.Text("SYSTEM_F");
        reader.Text("SYSTEM_T");
        var majorF = reader.Number("MAJOR_F");
        reader.Number("MINOR_F");
        var majorT = reader.Number("MAJOR_T");
        reader.Number("MINOR_T");
        Matches(source, majorF, nameof(source));
        Matches(target, majorT, nameof(target));

        var grids = new List<Sub>();
        long total = 0;
        var worst = Rational.Zero;
        bool missing = false;
        for (int g = 0; g < count; g++)
        {
            var sub = ReadGrid(reader, ref total);
            grids.Add(sub);
            for (int i = 0; i < sub.Nodes.Length; i += 4)
            {
                var (a, b) = (sub.Nodes[i + 2], sub.Nodes[i + 3]);
                if (a > 0 && b > 0)
                {
                    var metres = Rational.FromDouble(Math.Sqrt(((double)a * a) + ((double)b * b))) * (unit == GridAccuracyUnit.Metres ? 1 : 31);
                    worst = metres > worst ? metres : worst;
                }
                else
                {
                    missing = true;
                }
            }
        }

        reader.End();
        foreach (var grid in grids)
        {
            if (grid.Info.Parent != "NONE" && !grids.Exists(g => g != grid && g.Info.Name == grid.Info.Parent))
            {
                throw Damaged($"the parent {grid.Info.Parent} of the grid {grid.Info.Name} is not in the file");
            }
        }

        if (missing && unstated is null)
        {
            throw new ArgumentException("The file has nodes without an accuracy: give accuracyWhereUnstated.", nameof(accuracyWhereUnstated));
        }

        if (missing && unstated > worst)
        {
            worst = unstated!.Value;
        }

        return new(source, target, worst, grids, unit, unstated, citation);
    }

    private static void Matches(Datum datum, double major, string parameter)
    {
        var a = EarthMath.Number(datum.Ellipsoid.A, 30, "semi-major axis").ToDouble();
        if (!(Math.Abs(a - major) <= 1))
        {
            throw new ArgumentException($"The file states a semi-major axis of {major} m, the datum {datum.Name} has {a} m.", parameter);
        }
    }

    private static InvalidDataException Damaged(string what) => new($"This is not a readable NTv2 grid file: {what}.");

    private static Sub ReadGrid(Records reader, ref long total)
    {
        var name = reader.Text("SUB_NAME");
        var parent = reader.Text("PARENT");
        reader.Text("CREATED");
        reader.Text("UPDATED");
        var south = reader.Number("S_LAT");
        var north = reader.Number("N_LAT");
        var east = reader.Number("E_LONG");
        var west = reader.Number("W_LONG");
        var latStep = reader.Number("LAT_INC");
        var lonStep = reader.Number("LONG_INC");
        int count = reader.Integer("GS_COUNT");
        if (!(south >= -324_000 && north <= 324_000 && south < north && east >= -1_296_000 && west <= 1_296_000 && east < west
            && latStep > 0 && lonStep > 0))
        {
            throw Damaged($"the limits of the grid {name}");
        }

        var (rows, columns) = (((north - south) / latStep) + 1, ((west - east) / lonStep) + 1);
        if (Math.Abs(rows - Math.Round(rows)) > 1e-4 || Math.Abs(columns - Math.Round(columns)) > 1e-4
            || rows > MaxNodes || columns > MaxNodes || Math.Round(rows) * Math.Round(columns) != count)
        {
            throw Damaged($"the node count of the grid {name} does not fit its limits");
        }

        total += count;
        if (total > MaxNodes)
        {
            throw Damaged($"more than {MaxNodes} nodes");
        }

        // read in blocks: a cut-off file fails before its claimed size is allocated
        var blocks = new List<float[]>();
        for (int done = 0; done < count;)
        {
            var block = new float[4 * Math.Min(4096, count - done)];
            reader.Nodes(block, name);
            blocks.Add(block);
            done += block.Length / 4;
        }

        var nodes = new float[4 * count];
        int at = 0;
        foreach (var block in blocks)
        {
            block.CopyTo(nodes, at);
            at += block.Length;
        }

        SiResult<Angle> Radians(double seconds) => new((EarthMath.Constant(Rational.FromDouble(seconds)) * Expression.Pi / 648_000).Simplify());
        var coverage = new AreaOfUse(Radians(south).Value, Radians(north).Value, Radians(-west).Value, Radians(-east).Value);
        return new(new(name, parent, coverage, Radians(latStep), Radians(lonStep)), south, east, latStep, lonStep,
            (int)Math.Round(rows), (int)Math.Round(columns), nodes);
    }

    internal override ConversionStatus Apply(ref Geo geo, bool inverse, int work, out Rational accuracy)
    {
        accuracy = Rational.Zero;
        var pi = RationalMath.Pi(work);
        var lat = EarthMath.R(geo.Phi * 648_000 / pi, work);
        var west = EarthMath.R(-geo.Lambda * 648_000 / pi, work);
        if (!inverse)
        {
            if (Find(lat, west) is not { } found)
            {
                return ConversionStatus.OutsideGrid;
            }

            var (dLat, dLon, stated) = found.Grid.At(lat, found.West, work, _unit, _unstated);
            accuracy = stated;
            lat += dLat;
            west += dLon;
        }
        else
        {
            var (s, w) = (lat, west);
            var tolerance = EarthMath.Tiny(work - 12);
            bool converged = false;
            for (int i = 0; i < 200 && !converged; i++)
            {
                // while searching, a guess just outside is read at the nearest edge; the solution has to lie inside
                var (grid, x) = Find(s, w) ?? Nearest(s, w);
                var (dLat, dLon, _) = grid.At(s, x, work, _unit, _unstated);
                var (nextS, nextW) = (EarthMath.R(lat - dLat, work), EarthMath.R(west - dLon, work));
                converged = Rational.Abs(nextS - s) <= tolerance && Rational.Abs(nextW - w) <= tolerance;
                (s, w) = (nextS, nextW);
            }

            if (Find(s, w) is not { } found)
            {
                return ConversionStatus.OutsideGrid;
            }

            if (!converged)
            {
                return ConversionStatus.NotConverged;
            }

            accuracy = found.Grid.At(s, found.West, work, _unit, _unstated).Accuracy;
            (lat, west) = (s, w);
        }

        geo = new(EarthMath.R(lat * pi / 648_000, work), EarthMath.Wrap(EarthMath.R(-west * pi / 648_000, work), work), geo.Height);
        return ConversionStatus.Converted;
    }

    // the grid with the smallest cells that contains the point, with the longitude in its range
    private (Sub Grid, Rational West)? Find(Rational latitude, Rational west)
    {
        (Sub, Rational)? best = null;
        var smallest = double.MaxValue;
        foreach (var grid in _grids)
        {
            var size = grid.LatitudeStep * grid.LongitudeStep;
            if (size < smallest && grid.Covers(latitude, west) is { } x)
            {
                (best, smallest) = ((grid, x), size);
            }
        }

        return best;
    }

    private (Sub Grid, Rational West) Nearest(Rational latitude, Rational west)
    {
        var (lat, lon) = (latitude.ToDouble(), west.ToDouble());
        double Off(Sub g) => Math.Max(0, Math.Max(g.South - lat, lat - g.North)) + Math.Max(0, Math.Max(g.East - lon, lon - g.West));
        return (_grids.MinBy(Off)!, west);
    }

    private sealed record Sub(GridInfo Info, double South, double East, double LatitudeStep, double LongitudeStep, int Rows,
        int Columns, float[] Nodes)
    {
        public double North => South + ((Rows - 1) * LatitudeStep);

        public double West => East + ((Columns - 1) * LongitudeStep);

        public Rational? Covers(Rational latitude, Rational west)
        {
            var slack = new Rational(1, 1_000_000_000);
            if (latitude < Rational.FromDouble(South) - slack || latitude > Rational.FromDouble(North) + slack)
            {
                return null;
            }

            foreach (var x in (Rational[])[west, west + 1_296_000, west - 1_296_000])
            {
                if (x >= Rational.FromDouble(East) - slack && x <= Rational.FromDouble(West) + slack)
                {
                    return x;
                }
            }

            return null;
        }

        // bilinear in the cell of the point; outside the grid the edge values
        public (Rational Latitude, Rational Longitude, Rational Accuracy) At(Rational latitude, Rational west, int work,
            GridAccuracyUnit unit, Rational? unstated)
        {
            var (row, fy) = Cell(latitude, South, LatitudeStep, Rows, work);
            var (column, fx) = Cell(west, East, LongitudeStep, Columns, work);
            int at = 4 * ((row * Columns) + column);
            int[] corners = [at, at + 4, at + (4 * Columns), at + (4 * Columns) + 4];
            Rational[] weights = [(1 - fx) * (1 - fy), fx * (1 - fy), (1 - fx) * fy, fx * fy];
            var (dLat, dLon, sum) = (Rational.Zero, Rational.Zero, Rational.Zero);
            bool known = true;
            for (int i = 0; i < 4; i++)
            {
                var k = corners[i];
                dLat += weights[i] * Rational.FromDouble(Nodes[k]);
                dLon += weights[i] * Rational.FromDouble(Nodes[k + 1]);
                var (a, b) = (Nodes[k + 2], Nodes[k + 3]);
                known &= a > 0 && b > 0;
                if (known)
                {
                    // a second of arc is taken as 31 m, which is not below its length anywhere
                    sum += weights[i] * Rational.FromDouble(Math.Sqrt(((double)a * a) + ((double)b * b)))
                        * (unit == GridAccuracyUnit.Metres ? 1 : 31);
                }
            }

            return (EarthMath.R(dLat, work), EarthMath.R(dLon, work), known ? RationalMath.Round(sum, 12) : unstated!.Value);
        }

        private static (int Index, Rational Fraction) Cell(Rational value, double start, double step, int count, int work)
        {
            var position = EarthMath.R((value - Rational.FromDouble(start)) / Rational.FromDouble(step), work);
            position = position < Rational.Zero ? Rational.Zero : position > new Rational(count - 1) ? new Rational(count - 1) : position;
            var index = Math.Min((int)EarthMath.Floor(position), count - 2);
            return (index, position - index);
        }
    }

    // the 16-byte records and node blocks of the file
    private sealed class Records(Stream stream)
    {
        private readonly byte[] _record = new byte[16];

        public bool BigEndian { get; set; }

        private void Fill(byte[] buffer, int length, string what)
        {
            if (stream.ReadAtLeast(buffer.AsSpan(0, length), length, throwOnEndOfStream: false) != length)
            {
                throw Damaged($"it ends inside {what}");
            }
        }

        public ReadOnlySpan<byte> Next(string key)
        {
            Fill(_record, 16, key);
            if (Encoding.ASCII.GetString(_record, 0, 8).TrimEnd(' ', '\0') != key)
            {
                throw Damaged($"the record {key} is missing");
            }

            return _record.AsSpan(8);
        }

        public int Integer(string key)
        {
            var value = Next(key);
            return BigEndian ? BinaryPrimitives.ReadInt32BigEndian(value) : BinaryPrimitives.ReadInt32LittleEndian(value);
        }

        public double Number(string key)
        {
            var value = Next(key);
            var number = BigEndian ? BinaryPrimitives.ReadDoubleBigEndian(value) : BinaryPrimitives.ReadDoubleLittleEndian(value);
            return double.IsFinite(number) ? number : throw Damaged($"{key} is not a number");
        }

        public string Text(string key) => Encoding.ASCII.GetString(Next(key)).TrimEnd(' ', '\0');

        public void Nodes(float[] values, string name)
        {
            var bytes = new byte[values.Length * 4];
            Fill(bytes, bytes.Length, $"the nodes of the grid {name}");
            for (int i = 0; i < values.Length; i++)
            {
                var at = bytes.AsSpan(4 * i);
                values[i] = BigEndian ? BinaryPrimitives.ReadSingleBigEndian(at) : BinaryPrimitives.ReadSingleLittleEndian(at);
                if (!float.IsFinite(values[i]) || (i % 4 < 2 && Math.Abs(values[i]) > 3600))
                {
                    throw Damaged($"a node of the grid {name} is no plausible shift");
                }
            }
        }

        // the end record may be left out only where the file ends exactly
        public void End()
        {
            int read = stream.ReadAtLeast(_record, 16, throwOnEndOfStream: false);
            if (read != 0 && (read < 8 || Encoding.ASCII.GetString(_record, 0, 3) != "END"))
            {
                throw Damaged("there is data after the last grid that is not the end record");
            }
        }
    }
}
