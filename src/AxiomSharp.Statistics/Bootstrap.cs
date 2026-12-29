using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>A value of a bootstrap statistic with its probability.</summary>
public sealed record BootstrapAtom(Rational Value, Rational Probability);

/// <summary>The distribution of a statistic over resamples (drawn with replacement) of a sample.</summary>
public sealed class BootstrapDistribution
{
    private readonly BootstrapAtom[] _atoms;

    internal BootstrapDistribution(SortedDictionary<Rational, Rational> probabilities, bool isExact)
    {
        _atoms = [.. probabilities.Select(p => new BootstrapAtom(p.Key, p.Value))];
        IsExact = isExact;
        foreach (var atom in _atoms)
        {
            Mean += atom.Value * atom.Probability;
        }

        foreach (var atom in _atoms)
        {
            var d = atom.Value - Mean;
            Variance += d * d * atom.Probability;
        }
    }

    /// <summary>The values in increasing order with their probabilities (relative frequencies for a simulation).</summary>
    public IReadOnlyList<BootstrapAtom> Atoms => _atoms;

    /// <summary>True if all resamples were counted, false for a random simulation.</summary>
    public bool IsExact { get; }

    /// <summary>The mean of the distribution.</summary>
    public Rational Mean { get; }

    /// <summary>The variance of the distribution; its square root is the bootstrap standard error.</summary>
    public Rational Variance { get; }

    /// <summary>The smallest value $v$ with $P(X \le v) \ge p$, for $0 \lt p \le 1$.</summary>
    public Rational Quantile(Rational p)
    {
        if (!p.IsPositive || p > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(p), p, "The probability must lie in (0, 1].");
        }

        var cumulative = Rational.Zero;
        foreach (var atom in _atoms)
        {
            cumulative += atom.Probability;
            if (cumulative >= p)
            {
                return atom.Value;
            }
        }

        return _atoms[^1].Value;
    }

    /// <summary>The percentile interval: the quantiles $\alpha/2$ and $1 - \alpha/2$ with $1 - \alpha$ = <paramref name="level"/>.</summary>
    public (Rational Lower, Rational Upper) PercentileInterval(Rational level)
    {
        if (!level.IsPositive || level >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The level must lie in (0, 1).");
        }

        var tail = (1 - level) / 2;
        return (Quantile(tail), Quantile(1 - tail));
    }
}

/// <summary>
/// The nonparametric bootstrap. For small samples the distribution of the mean or median of a resample is computed exactly from
/// the multinomial probabilities of all resamples; for larger ones it is simulated with a seed.
/// </summary>
public static class Bootstrap
{
    /// <summary>The largest number of distinct resamples that is enumerated ($2^{21}$; at most 12 distinct observations can be enumerated).</summary>
    public const int EnumerationLimit = 1 << 21;

    /// <summary>The exact distribution of the resample mean.</summary>
    public static BootstrapDistribution ExactMean(IReadOnlyList<Rational> data)
        => Exact(data, (values, counts, n) =>
        {
            var sum = Rational.Zero;
            for (int i = 0; i < values.Length; i++)
            {
                sum += values[i] * counts[i];
            }

            return sum / n;
        });

    /// <summary>The exact distribution of the resample median (the mean of the two middle values for an even size).</summary>
    public static BootstrapDistribution ExactMedian(IReadOnlyList<Rational> data)
        => Exact(data, (values, counts, n) =>
        {
            Rational At(int position)
            {
                int i = 0;
                for (int seen = counts[0]; seen <= position; seen += counts[i])
                {
                    i++;
                }

                return values[i];
            }

            return (At((n - 1) / 2) + At(n / 2)) / 2;
        });

    /// <summary>
    /// The simulated distribution of <paramref name="statistic"/> over <paramref name="resamples"/> random resamples; the same
    /// <paramref name="seed"/> gives the same result.
    /// </summary>
    public static BootstrapDistribution Resample(IReadOnlyList<Rational> data, Func<IReadOnlyList<Rational>, Rational> statistic,
        int resamples, int seed)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(statistic);
        ArgumentOutOfRangeException.ThrowIfZero(data.Count, nameof(data));
        ArgumentOutOfRangeException.ThrowIfLessThan(resamples, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resamples, 1_000_000);
        var random = new Random(seed);
        var counts = new SortedDictionary<Rational, int>();
        var sample = new Rational[data.Count];
        for (int r = 0; r < resamples; r++)
        {
            for (int i = 0; i < sample.Length; i++)
            {
                sample[i] = data[random.Next(data.Count)];
            }

            var value = statistic(Array.AsReadOnly(sample));
            counts[value] = counts.GetValueOrDefault(value) + 1;
        }

        var probabilities = new SortedDictionary<Rational, Rational>();
        foreach (var (value, count) in counts)
        {
            probabilities[value] = new Rational(count, resamples);
        }

        return new BootstrapDistribution(probabilities, false);
    }

    private static BootstrapDistribution Exact(IReadOnlyList<Rational> data, Func<Rational[], int[], int, Rational> statistic)
    {
        ArgumentNullException.ThrowIfNull(data);
        int n = data.Count;
        ArgumentOutOfRangeException.ThrowIfZero(n, nameof(data));
        var groups = data.GroupBy(v => v).OrderBy(g => g.Key).ToArray();
        var values = groups.Select(g => g.Key).ToArray();
        var multiplicity = groups.Select(g => g.Count()).ToArray();
        BigInteger total = 1;
        for (int i = 1; i < values.Length && total <= EnumerationLimit; i++)
        {
            total = total * (n + i) / i;
        }

        if (total > EnumerationLimit)
        {
            throw new ArgumentException($"More than {EnumerationLimit} resamples would have to be enumerated; use Resample.", nameof(data));
        }

        var weights = new SortedDictionary<Rational, BigInteger>();
        var counts = new int[values.Length];
        Visit(0, n, BigInteger.One);
        var denominator = BigInteger.Pow(n, n);
        var probabilities = new SortedDictionary<Rational, Rational>();
        foreach (var (value, weight) in weights)
        {
            probabilities[value] = new Rational(weight, denominator);
        }

        return new BootstrapDistribution(probabilities, true);

        // weight = number of the n^n equally likely index resamples with these counts
        void Visit(int index, int remaining, BigInteger weight)
        {
            if (index == values.Length - 1)
            {
                counts[index] = remaining;
                var value = statistic(values, counts, n);
                weights[value] = weights.GetValueOrDefault(value) + weight * BigInteger.Pow(multiplicity[index], remaining);
                return;
            }

            BigInteger choose = 1, power = 1;
            for (int k = 0; k <= remaining; k++)
            {
                counts[index] = k;
                Visit(index + 1, remaining - k, weight * choose * power);
                choose = choose * (remaining - k) / (k + 1);
                power *= multiplicity[index];
            }
        }
    }
}
