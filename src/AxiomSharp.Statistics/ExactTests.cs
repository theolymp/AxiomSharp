using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// Conditional (permutation) tests for small samples: every p-value is an exact fraction, ties included.
/// </summary>
public static partial class ExactTests
{
    private const int MaxRankObservations = 80;
    private const int MaxTables = 2_000_000;

    /// <summary>
    /// Fisher's exact test of independence for an $r \times c$ table of counts. With the margins fixed, a table $(n_{ij})$ has
    /// the probability
    /// $$P = \frac{\prod_i r_i!\,\prod_j c_j!}{N!\,\prod_{ij} n_{ij}!}.$$
    /// </summary>
    /// <remarks>
    /// <para>Two-sided: the sum of $P$ over all tables that are not more probable than the observed one (compared in integers).
    /// <see cref="Alternative.Greater"/> and <see cref="Alternative.Less"/> need a $2\times2$ table and sum the tables whose
    /// upper left count is at least, respectively at most, the observed one (odds ratio above, below $1$).</para>
    /// <para>The test statistic of the result is the probability of the observed table.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">Fewer than two rows or columns, a negative count, an empty table, more than $1000$
    /// observations, a one-sided test of a larger table, or more than two million tables with these margins.</exception>
    public static StatisticalTests.TestResult Fisher(int[,] table, Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(table);
        int rows = table.GetLength(0), columns = table.GetLength(1);
        if (rows < 2 || columns < 2)
        {
            throw new ArgumentException("The table needs at least two rows and two columns.", nameof(table));
        }

        var rowSums = new int[rows];
        var columnSums = new int[columns];
        long total = 0;
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                if (table[i, j] < 0)
                {
                    throw new ArgumentException("Counts must not be negative.", nameof(table));
                }

                total += table[i, j];
                if (total > 1000)
                {
                    throw new ArgumentException("At most 1000 observations; use the chi-square test for larger tables.", nameof(table));
                }

                rowSums[i] += table[i, j];
                columnSums[j] += table[i, j];
            }
        }

        if (total == 0)
        {
            throw new ArgumentException("The table is empty.", nameof(table));
        }

        if (alternative != Alternative.TwoSided && (rows != 2 || columns != 2))
        {
            throw new ArgumentException("One-sided alternatives need a 2x2 table.", nameof(alternative));
        }

        var factorial = new BigInteger[total + 1];
        factorial[0] = 1;
        for (int i = 1; i <= total; i++)
        {
            factorial[i] = factorial[i - 1] * i;
        }

        // weight = prod_i r_i! / prod_j n_ij!; the weights of all tables add up to N! / prod_j c_j!
        BigInteger observed = 1;
        for (int i = 0; i < rows; i++)
        {
            var w = factorial[rowSums[i]];
            for (int j = 0; j < columns; j++)
            {
                w /= factorial[table[i, j]];
            }

            observed *= w;
        }

        var all = factorial[total];
        foreach (var c in columnSums)
        {
            all /= factorial[c];
        }

        BigInteger extreme = 0;
        int tables = 0, steps = 0;
        var remaining = (int[])columnSums.Clone();
        void Row(int i, int j, int rest, BigInteger weight, int first)
        {
            if (++steps > 20 * MaxTables)
            {
                throw new ArgumentException("Too many tables with these margins; use the chi-square test.", nameof(table));
            }

            if (i == rows - 1)
            {
                // the last row is what is left of the columns
                var last = factorial[rowSums[i]];
                foreach (var n in remaining)
                {
                    last /= factorial[n];
                }

                if (++tables > MaxTables)
                {
                    throw new ArgumentException("Too many tables with these margins; use the chi-square test.", nameof(table));
                }

                var w = weight * last;
                if (alternative switch
                {
                    Alternative.Greater => first >= table[0, 0],
                    Alternative.Less => first <= table[0, 0],
                    _ => w <= observed,
                })
                {
                    extreme += w;
                }

                return;
            }

            if (j == columns - 1)
            {
                if (rest > remaining[j])
                {
                    return;
                }

                remaining[j] -= rest;
                Row(i + 1, 0, i + 1 < rows ? rowSums[i + 1] : 0, weight / factorial[rest], first);
                remaining[j] += rest;
                return;
            }

            for (int n = 0; n <= Math.Min(rest, remaining[j]); n++)
            {
                remaining[j] -= n;
                Row(i, j + 1, rest - n, (j == 0 ? weight * factorial[rowSums[i]] : weight) / factorial[n], i == 0 && j == 0 ? n : first);
                remaining[j] += n;
            }
        }

        Row(0, 0, rowSums[0], 1, 0);
        var p = new Rational(extreme, all);
        Steps.Add($"Fisher's exact test over {tables} tables with these margins: p = {p}");
        return Result(StatisticalTest.FisherExact, new Rational(observed, all), p, alpha, "rows and columns are dependent");
    }

    /// <summary>
    /// The Mann-Whitney (Wilcoxon rank-sum) test with its exact conditional distribution, also with ties: all
    /// $\binom{n_1+n_2}{n_1}$ ways to choose the ranks of the first sample from the pooled mid-ranks are equally likely.
    /// </summary>
    /// <remarks>
    /// The statistic is $U_1 = R_1 - n_1(n_1+1)/2$. <see cref="Alternative.Greater"/> (the first sample tends to be larger)
    /// is $P(U \ge U_1)$, <see cref="Alternative.Less"/> is $P(U \le U_1)$, and the two-sided p-value is
    /// $P(|U - n_1n_2/2| \ge |U_1 - n_1n_2/2|)$.
    /// </remarks>
    /// <exception cref="ArgumentException">An empty sample or more than $80$ observations in total.</exception>
    public static StatisticalTests.TestResult MannWhitney(IEnumerable<Rational> first, IEnumerable<Rational> second,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var a = first.ToArray();
        var b = second.ToArray();
        if (a.Length == 0 || b.Length == 0 || a.Length + b.Length > MaxRankObservations)
        {
            throw new ArgumentException($"Need two non-empty samples with at most {MaxRankObservations} observations in total.");
        }

        var ranks = DoubledMidRanks([.. a, .. b]);
        int observed = ranks.Take(a.Length).Sum();
        var counts = SubsetSums(ranks, a.Length);
        // mean of the doubled rank sum: n1 (N + 1)
        var p = Tail(counts[a.Length], observed, a.Length * (a.Length + b.Length + 1), alternative);
        var u = new Rational(observed - a.Length * (a.Length + 1), 2);
        Steps.Add($"Exact rank-sum distribution of the pooled mid-ranks: U = {u}, p = {p}");
        return Result(StatisticalTest.MannWhitneyU, u, p, alpha, "the two samples differ in location")
            with
        { Description = "Mann-Whitney test (exact)" };
    }

    /// <summary>
    /// The Wilcoxon signed-rank test with its exact conditional distribution, also with tied absolute differences: each of
    /// the $2^n$ sign patterns of the mid-ranks is equally likely. Differences equal to zero are dropped.
    /// </summary>
    /// <remarks>
    /// The statistic is $W^+$, the sum of the ranks of the positive differences $x_i - m_0$. <see cref="Alternative.Greater"/>
    /// is $P(W \ge W^+)$, <see cref="Alternative.Less"/> is $P(W \le W^+)$, two-sided
    /// $P(|W - n(n+1)/4| \ge |W^+ - n(n+1)/4|)$. For paired samples pass the differences.
    /// </remarks>
    /// <exception cref="ArgumentException">No non-zero difference or more than $80$ of them.</exception>
    public static StatisticalTests.TestResult WilcoxonSignedRank(IEnumerable<Rational> sample, Rational median = default,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(sample);
        // default(Rational) is 0
        var differences = sample.Select(x => x - median).Where(d => !d.IsZero).ToArray();
        if (differences.Length is 0 or > MaxRankObservations)
        {
            throw new ArgumentException($"Need between 1 and {MaxRankObservations} non-zero differences.");
        }

        var ranks = DoubledMidRanks([.. differences.Select(Rational.Abs)]);
        int observed = ranks.Where((_, i) => differences[i] > Rational.Zero).Sum();
        var counts = new BigInteger[ranks.Sum() + 1];
        counts[0] = 1;
        int reach = 0;
        foreach (var r in ranks)
        {
            reach += r;
            for (int s = reach; s >= r; s--)
            {
                counts[s] += counts[s - r];
            }
        }

        var p = Tail(counts, observed, ranks.Sum() / 2, alternative);
        var w = new Rational(observed, 2);
        Steps.Add($"Exact distribution over the 2^{differences.Length} sign patterns: W+ = {w}, p = {p}");
        return Result(StatisticalTest.WilcoxonSignedRank, w, p, alpha, "the median differs from the hypothesised value")
            with
        { Description = "Wilcoxon signed-rank test (exact)" };
    }

    private static StatisticalTests.TestResult Result(StatisticalTest test, Rational statistic, Rational p, Rational alpha, string claim)
    {
        var level = alpha == default ? new Rational(5, 100) : alpha;
        bool reject = p < level;
        return new StatisticalTests.TestResult(statistic, p, reject, test,
            reject ? $"Reject null hypothesis: {claim}" : $"Fail to reject null hypothesis: no evidence that {claim}");
    }

    // twice the mid-ranks, so that they are integers
    private static int[] DoubledMidRanks(Rational[] values)
        => [.. values.Select(v => 2 * values.Count(x => x < v) + values.Count(x => x == v) + 1)];

    // counts[k][s]: number of k-element subsets of the ranks with sum s
    private static BigInteger[][] SubsetSums(int[] ranks, int size)
    {
        int max = ranks.Sum();
        var counts = new BigInteger[size + 1][];
        for (int k = 0; k <= size; k++)
        {
            counts[k] = new BigInteger[max + 1];
        }

        counts[0][0] = 1;
        int reach = 0;
        foreach (var r in ranks)
        {
            reach += r;
            for (int k = size; k >= 1; k--)
            {
                for (int s = reach; s >= r; s--)
                {
                    counts[k][s] += counts[k - 1][s - r];
                }
            }
        }

        return counts;
    }

    // counts of the doubled statistic, centre = its mean (an integer for mid-ranks)
    private static Rational Tail(BigInteger[] counts, int observed, int centre, Alternative alternative)
    {
        BigInteger extreme = 0, all = 0;
        for (int s = 0; s < counts.Length; s++)
        {
            all += counts[s];
            if (alternative switch
            {
                Alternative.Greater => s >= observed,
                Alternative.Less => s <= observed,
                _ => Math.Abs(s - centre) >= Math.Abs(observed - centre),
            })
            {
                extreme += counts[s];
            }
        }

        return new Rational(extreme, all);
    }
}
