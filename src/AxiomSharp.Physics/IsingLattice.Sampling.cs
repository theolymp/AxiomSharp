namespace AxiomSharp.Physics;

public sealed partial class IsingLattice
{
    private const int Batches = 20;

    /// <summary>
    /// A Metropolis Monte Carlo run for lattices too large to count: a tenth of the sweeps to settle (not measured), then one
    /// sample per sweep; errors from 20 batch means. The same seed gives the same result. Near the critical point and at low
    /// temperature successive states are strongly correlated and the errors are too small.
    /// </summary>
    public IsingEstimate Sample(Si<Energy> coupling, Si<Temperature> temperature, int sweeps = 2000, int seed = 1, Si<Energy> field = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sweeps, Batches);
        if ((long)sweeps * Sites > 2_000_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(sweeps), $"{sweeps} sweeps over {Sites} sites are above 2e9 updates.");
        }

        var t = temperature.Value.Simplify();
        var (j, h) = (coupling.Value.Simplify(), (field.ValueOrNull ?? C(0)).Simplify());
        Thermo.RequirePositive(t, nameof(temperature), "temperature");
        var kt = C(PhysicalConstants.Boltzmann) * t;
        var (bj, bh) = (SvgCanvas.Number((j / kt).Simplify()), SvgCanvas.Number((h / kt).Simplify()));

        var random = new Random(seed);
        var spins = new sbyte[Sites];
        Array.Fill(spins, (sbyte)1);
        var neighbours = Neighbours();
        var burn = (sweeps / 10) + 1;
        var perBatch = sweeps / Batches;
        var bondSums = new long[Batches];
        var spinSums = new long[Batches];
        var absSums = new long[Batches];
        for (var sweep = -burn; sweep < perBatch * Batches; sweep++)
        {
            for (var n = 0; n < Sites; n++)
            {
                var i = random.Next(Sites);
                var around = 0;
                foreach (var other in neighbours[i])
                {
                    around += spins[other];
                }

                var cost = 2 * spins[i] * ((bj * around) + bh);
                if (cost <= 0 || random.NextDouble() < Math.Exp(-cost))
                {
                    spins[i] = (sbyte)-spins[i];
                }
            }

            if (sweep < 0)
            {
                continue;
            }

            long bonds = 0, total = 0;
            for (var i = 0; i < Sites; i++)
            {
                total += spins[i];
                foreach (var other in neighbours[i])
                {
                    bonds += spins[i] * spins[other];
                }
            }

            var batch = sweep / perBatch;
            bondSums[batch] += bonds / 2;
            spinSums[batch] += total;
            absSums[batch] += Math.Abs(total);
        }

        var scale = new Rational(1, (long)perBatch * Sites);
        var (bond, bondError) = Mean(bondSums, scale);
        var (spin, _) = Mean(spinSums, scale);
        var (absolute, absoluteError) = Mean(absSums, scale);
        var energy = (-((j * C(bond)) + (h * C(spin)))).Simplify();
        // with a field the error of the field term is added in quadrature
        var spinError = Mean(spinSums, scale).Error;
        var error = Expression.Sqrt((j * j * C(bondError * bondError)) + (h * h * C(spinError * spinError))).Simplify();
        return new(new(energy), new(error), absolute, absoluteError, perBatch * Batches, seed);
    }

    private static (Rational Mean, Rational Error) Mean(long[] sums, Rational scale)
    {
        var values = sums.Select(s => new Rational(s) * scale).ToArray();
        var mean = values.Aggregate(Rational.Zero, (a, b) => a + b) / values.Length;
        var variance = values.Aggregate(Rational.Zero, (a, b) => a + ((b - mean) * (b - mean))) / (values.Length - 1);
        return (mean, RationalMath.Sqrt(variance / values.Length, 12));
    }

    private int[][] Neighbours()
    {
        var result = new int[Sites][];
        var periodic = Boundary == LatticeBoundary.Periodic;
        var list = new List<int>(4);
        for (var r = 0; r < Rows; r++)
        {
            for (var c = 0; c < Columns; c++)
            {
                list.Clear();
                foreach (var (dr, dc) in ((int, int)[])[(-1, 0), (1, 0), (0, -1), (0, 1)])
                {
                    var (row, column) = (r + dr, c + dc);
                    if (periodic)
                    {
                        row = Rows > 1 ? (row + Rows) % Rows : row;
                        column = Columns > 1 ? (column + Columns) % Columns : column;
                    }

                    if (row >= 0 && row < Rows && column >= 0 && column < Columns)
                    {
                        list.Add((row * Columns) + column);
                    }
                }

                result[(r * Columns) + c] = [.. list];
            }
        }

        return result;
    }
}
