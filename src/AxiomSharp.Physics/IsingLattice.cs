namespace AxiomSharp.Physics;

/// <summary>How the edges of a lattice are joined.</summary>
public enum LatticeBoundary
{
    /// <summary>Free edges.</summary>
    Open = 1,

    /// <summary>Opposite edges are neighbours, in every direction longer than one site.</summary>
    Periodic,
}

/// <summary>The number of states with a sum $\sum_{\langle ij\rangle} s_i s_j$ over neighbours and a total spin $\sum s_i$.</summary>
public readonly record struct IsingCount(int BondSum, int Magnetisation, BigInteger States);

/// <summary>The result of a Monte Carlo run: averages over samples, with statistical errors. An estimate, not an exact value.</summary>
public sealed record IsingEstimate(
    SiResult<Energy> EnergyPerSpin, SiResult<Energy> EnergyError, Rational MeanAbsoluteMagnetisation, Rational MagnetisationError,
    int Sweeps, int Seed);

/// <summary>
/// The Ising model on a chain or a rectangular lattice: spins $s_i = \pm1$ with
/// $H = -J\sum_{\langle ij\rangle} s_i s_j - h\sum_i s_i$; $J$ and $h = \mu B$ are energies.
/// </summary>
public sealed partial class IsingLattice
{
    private readonly Lazy<ImmutableArray<IsingCount>> _counts;

    private IsingLattice(int rows, int columns, LatticeBoundary boundary)
    {
        if (!Enum.IsDefined(boundary))
        {
            throw new ArgumentOutOfRangeException(nameof(boundary), $"No boundary was given ({boundary}).");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        if ((long)rows * columns > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), $"A lattice of {rows} x {columns} sites is above one million.");
        }

        if (boundary == LatticeBoundary.Periodic && (rows == 2 || columns == 2))
        {
            throw new ArgumentException($"A periodic direction needs at least 3 sites; {rows} x {columns} would count a bond twice.", nameof(boundary));
        }

        (Rows, Columns, Boundary) = (rows, columns, boundary);
        _counts = new(Count);
    }

    /// <summary>The number of rows.</summary>
    public int Rows { get; }

    /// <summary>The number of columns.</summary>
    public int Columns { get; }

    /// <summary>The boundary condition.</summary>
    public LatticeBoundary Boundary { get; }

    /// <summary>The number of spins.</summary>
    public int Sites => Rows * Columns;

    /// <summary>The number of neighbour pairs.</summary>
    public int Bonds => (Rows * Along(Columns)) + (Columns * Along(Rows));

    private int Along(int length) => Boundary == LatticeBoundary.Periodic && length > 1 ? length : length - 1;

    /// <summary>A chain of <paramref name="sites"/> spins.</summary>
    public static IsingLattice Chain(int sites, LatticeBoundary boundary = LatticeBoundary.Open) => new(1, sites, boundary);

    /// <summary>A rectangular lattice.</summary>
    public static IsingLattice Rectangle(int rows, int columns, LatticeBoundary boundary = LatticeBoundary.Open) => new(rows, columns, boundary);

    /// <summary>
    /// The exact number of states for every pair of bond sum and magnetisation, by a transfer over the sites. Limits: at most
    /// 100 sites, the shorter side at most 8 (6 if periodic).
    /// </summary>
    /// <exception cref="InvalidOperationException">The lattice is too large for exact counting.</exception>
    public ImmutableArray<IsingCount> States => _counts.Value;

    private ImmutableArray<IsingCount> Count()
    {
        var (width, length) = (Math.Min(Rows, Columns), Math.Max(Rows, Columns));
        var periodic = Boundary == LatticeBoundary.Periodic;
        if (Sites > 100 || width > (periodic && width > 1 ? 6 : 8))
        {
            throw new InvalidOperationException(
                $"Exact counting is limited to 100 sites with a shorter side of at most 8 (periodic: 6), not {Rows} x {Columns}; use Sample.");
        }

        var wrapRow = periodic && width > 1;
        var wrapLength = periodic && length > 1;
        var bonds = Bonds;
        var span = (2 * bonds) + 1;
        var size = span * (Sites + 1);
        var total = new UInt128[size];
        var rowStates = 1 << width;
        // a periodic length remembers the first row: one pass for each
        var passes = wrapLength ? rowStates : 1;
        for (var pass = 0; pass < passes; pass++)
        {
            var current = new UInt128[]?[rowStates];
            for (var row = wrapLength ? pass : 0; row < (wrapLength ? pass + 1 : rowStates); row++)
            {
                var inner = 0;
                for (var i = 0; i + 1 < width; i++)
                {
                    inner += (((row >> i) ^ (row >> (i + 1))) & 1) == 0 ? 1 : -1;
                }

                if (wrapRow)
                {
                    inner += ((row ^ (row >> (width - 1))) & 1) == 0 ? 1 : -1;
                }

                current[row] ??= new UInt128[size];
                current[row]![((inner + bonds) * (Sites + 1)) + BitOperations.PopCount((uint)row)] += 1;
            }

            var sites = width;
            for (var step = width; step < Sites; step++, sites++)
            {
                var at = step % width;
                var next = new UInt128[]?[rowStates];
                for (var profile = 0; profile < rowStates; profile++)
                {
                    if (current[profile] is not { } counts)
                    {
                        continue;
                    }

                    for (var spin = 0; spin < 2; spin++)
                    {
                        // the bit 'at' is the neighbour above, the bit before it the neighbour to the left
                        var added = ((profile >> at) & 1) == spin ? 1 : -1;
                        if (at > 0)
                        {
                            added += ((profile >> (at - 1)) & 1) == spin ? 1 : -1;
                        }

                        if (wrapRow && at == width - 1)
                        {
                            added += (profile & 1) == spin ? 1 : -1;
                        }

                        var target = (profile & ~(1 << at)) | (spin << at);
                        var into = next[target] ??= new UInt128[size];
                        var shift = (added * (Sites + 1)) + spin;
                        for (var i = Math.Max(0, -shift); i < Math.Min(size, size - shift); i++)
                        {
                            into[i + shift] += counts[i];
                        }
                    }
                }

                current = next;
            }

            for (var profile = 0; profile < rowStates; profile++)
            {
                if (current[profile] is not { } counts)
                {
                    continue;
                }

                var closing = wrapLength ? width - (2 * BitOperations.PopCount((uint)(profile ^ pass))) : 0;
                var shift = closing * (Sites + 1);
                for (var i = Math.Max(0, -shift); i < Math.Min(size, size - shift); i++)
                {
                    total[i + shift] += counts[i];
                }
            }
        }

        var result = ImmutableArray.CreateBuilder<IsingCount>();
        for (var i = 0; i < size; i++)
        {
            if (total[i] != 0)
            {
                result.Add(new((i / (Sites + 1)) - bonds, (2 * (i % (Sites + 1))) - Sites, (BigInteger)total[i]));
            }
        }

        return result.ToImmutable();
    }

    private static Expression C(Rational value) => Expression.Constant(value);

    // sum of count * f * e^{beta (J s + h M)}
    private Expression Sum(Expression beta, Expression coupling, Expression field, Func<IsingCount, Rational> weight)
    {
        // equal exponents are collected first
        var noField = field is ConstantExpression { Value.IsZero: true };
        var terms = new Dictionary<(int, int), Rational>();
        foreach (var count in States)
        {
            var key = (count.BondSum, noField ? 0 : count.Magnetisation);
            terms[key] = terms.GetValueOrDefault(key) + (weight(count) * new Rational(count.States, BigInteger.One));
        }

        Expression sum = C(0);
        foreach (var ((bond, magnetisation), factor) in terms.OrderBy(t => t.Key))
        {
            if (!factor.IsZero)
            {
                sum += C(factor) * Expression.Exp(beta * ((C(bond) * coupling) + (C(magnetisation) * field)));
            }
        }

        return sum.Simplify();
    }

    /// <summary>$Z = \sum_{\text{states}} e^{-\beta H}$, exact; <paramref name="beta"/> in 1/J.</summary>
    public Expression PartitionFunction(Expression beta, Si<Energy> coupling, Si<Energy> field = default)
    {
        ArgumentNullException.ThrowIfNull(beta);
        return Sum(beta, coupling.Value, field.ValueOrNull ?? C(0), _ => 1);
    }

    /// <summary>The mean energy $\langle H\rangle$ of the lattice.</summary>
    public SiResult<Energy> MeanEnergy(Expression beta, Si<Energy> coupling, Si<Energy> field = default)
    {
        ArgumentNullException.ThrowIfNull(beta);
        var (j, h) = (coupling.Value, field.ValueOrNull ?? C(0));
        var z = Sum(beta, j, h, _ => 1);
        var bond = Sum(beta, j, h, c => c.BondSum);
        var spin = Sum(beta, j, h, c => c.Magnetisation);
        return new((-((j * bond) + (h * spin)) / z).Simplify());
    }

    /// <summary>The mean magnetisation per spin $\langle\sum s_i\rangle / N$; zero without a field.</summary>
    public Expression Magnetisation(Expression beta, Si<Energy> coupling, Si<Energy> field = default)
    {
        ArgumentNullException.ThrowIfNull(beta);
        var (j, h) = (coupling.Value, field.ValueOrNull ?? C(0));
        return (Sum(beta, j, h, c => new(c.Magnetisation, Sites)) / Sum(beta, j, h, _ => 1)).Simplify();
    }
}
