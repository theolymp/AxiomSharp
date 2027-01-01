namespace AxiomSharp.Earth;

/// <summary>A range of latitudes and longitudes (from Greenwich) for which a datum shift is stated to hold.</summary>
public sealed record AreaOfUse
{
    /// <summary>The range; a plain number is in radians. West may exceed east across the date line.</summary>
    /// <param name="south">The southern latitude.</param>
    /// <param name="north">The northern latitude.</param>
    /// <param name="west">The western longitude.</param>
    /// <param name="east">The eastern longitude.</param>
    public AreaOfUse(Si<Angle> south, Si<Angle> north, Si<Angle> west, Si<Angle> east)
    {
        South = new(south.Value.Simplify());
        North = new(north.Value.Simplify());
        West = new(EarthMath.Normalize(west.Value));
        East = new(EarthMath.Normalize(east.Value));
        if (South.Value.Evaluate(40) >= North.Value.Evaluate(40))
        {
            throw new ArgumentException("The southern latitude of an area lies below the northern one.", nameof(north));
        }
    }

    /// <summary>The southern latitude.</summary>
    public SiResult<Angle> South { get; }

    /// <summary>The northern latitude.</summary>
    public SiResult<Angle> North { get; }

    /// <summary>The western longitude.</summary>
    public SiResult<Angle> West { get; }

    /// <summary>The eastern longitude.</summary>
    public SiResult<Angle> East { get; }

    internal bool Contains(Datum datum, Geo geo, int work)
    {
        Rational Number(SiResult<Angle> angle) => EarthMath.Number(angle.Value, work, "area of use");
        var (west, east) = (Number(West), Number(East));
        var inLongitude = west <= east ? geo.Lambda >= west && geo.Lambda <= east : geo.Lambda >= west || geo.Lambda <= east;
        return inLongitude && geo.Phi >= Number(South) && geo.Phi <= Number(North);
    }
}

/// <summary>
/// A transformation from one datum to another, with the accuracy it is stated to have. It can be used in both directions; the
/// way back is the true inverse. A conversion takes the chain of the given shifts with the fewest links, among these the one
/// of the smallest stated accuracy, and among equals the one given first.
/// </summary>
public abstract class DatumShift
{
    private protected DatumShift(Datum source, Datum target, Rational accuracy, AreaOfUse? area, string? citation)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (source == target)
        {
            throw new ArgumentException($"A datum shift joins two datums, not {source.Name} with itself.", nameof(target));
        }

        Source = source;
        Target = target;
        NominalAccuracy = accuracy;
        Area = area;
        Citation = citation;
    }

    /// <summary>The datum the shift starts from.</summary>
    public Datum Source { get; }

    /// <summary>The datum it leads to.</summary>
    public Datum Target { get; }

    /// <summary>Where the shift is stated to hold; null if nothing is said.</summary>
    public AreaOfUse? Area { get; }

    /// <summary>Where the numbers come from.</summary>
    public string? Citation { get; }

    internal Rational NominalAccuracy { get; }

    // applies the shift (or its inverse) and gives the accuracy at this point in metres
    internal abstract ConversionStatus Apply(ref Geo geo, bool inverse, int work, out Rational accuracy);

    /// <summary>The datums.</summary>
    public override string ToString() => $"{Source.Name} to {Target.Name}";

    internal static List<(DatumShift Shift, bool Inverse)>? Path(Datum from, Datum to, ReadOnlySpan<DatumShift> shifts)
    {
        List<(DatumShift, bool)> start = [];
        if (from == to)
        {
            return start;
        }

        var all = shifts.ToArray();
        var seen = new HashSet<Datum> { from };
        var frontier = new List<(Datum At, Rational Cost, List<(DatumShift, bool)> Steps)> { (from, Rational.Zero, start) };
        while (frontier.Count > 0)
        {
            var next = new List<(Datum At, Rational Cost, List<(DatumShift, bool)> Steps)>();
            foreach (var (at, cost, steps) in frontier)
            {
                foreach (var shift in all)
                {
                    var inverse = shift.Target == at;
                    var end = inverse ? shift.Source : shift.Source == at ? shift.Target : null;
                    if (end is not null && !seen.Contains(end))
                    {
                        next.Add((end, cost + shift.NominalAccuracy, [.. steps, (shift, inverse)]));
                    }
                }
            }

            var arrived = next.Where(n => n.At == to).OrderBy(n => n.Cost).FirstOrDefault();
            if (arrived.Steps is not null)
            {
                return arrived.Steps;
            }

            frontier = [.. next.OrderBy(n => n.Cost).DistinctBy(n => n.At)];
            seen.UnionWith(frontier.Select(n => n.At));
        }

        return null;
    }
}
