using System.Numerics;

namespace AxiomSharp.Statistics;

public static partial class ExactTests
{
    private const int MaxGroupStates = 1_000_000;
    private const long MaxGroupWork = 100_000_000;
    private const int MaxFriedmanTreatments = 7;

    /// <summary>
    /// The Kruskal-Wallis test with its exact conditional distribution, ties included: all $N!/(n_1!\cdots n_k!)$ ways to
    /// deal the pooled mid-ranks into groups of the observed sizes are equally likely, and $p = P(H \ge h)$.
    /// </summary>
    /// <remarks>
    /// $H = \bigl(\frac{12}{N(N+1)}\sum_j R_j^2/n_j - 3(N+1)\bigr)/C$ with the rank sums $R_j$ and the tie correction
    /// $C = 1 - \sum (t^3 - t)/(N^3 - N)$. The distribution of the rank sums is counted by dynamic programming over the
    /// distinct values. The test statistic of the result is the exact $H$.
    /// </remarks>
    /// <exception cref="ArgumentException">Fewer than two groups, an empty group, all observations equal, more than $80$
    /// observations, or more than a million intermediate states (use <see cref="AdvancedHypothesisTesting.KruskalWallisTest"/>).</exception>
    public static StatisticalTests.TestResult KruskalWallis(IEnumerable<IEnumerable<Rational>> groups, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var data = groups.Select(g => g.ToArray()).ToArray();
        int k = data.Length, n = data.Sum(g => g.Length);
        if (k < 2 || data.Any(g => g.Length == 0) || n > MaxRankObservations)
        {
            throw new ArgumentException($"Need at least two non-empty groups with at most {MaxRankObservations} observations in total.", nameof(groups));
        }

        var ranks = DoubledMidRanks([.. data.SelectMany(g => g)]);
        var ties = ranks.GroupBy(r => r).Select(g => (Rank: g.Key, Count: g.Count())).OrderBy(g => g.Rank).ToArray();
        if (ties.Length == 1)
        {
            throw new ArgumentException("All observations are equal: the statistic is undefined.", nameof(groups));
        }

        // state: the sizes used of the groups 0..k-1, then their doubled rank sums
        var states = new Dictionary<int[], BigInteger>(StateComparer.Instance) { [new int[2 * k]] = 1 };
        long work = 0;
        foreach (var (rank, count) in ties)
        {
            var next = new Dictionary<int[], BigInteger>(StateComparer.Instance);
            foreach (var (state, ways) in states)
            {
                var target = (int[])state.Clone();
                void Deal(int group, int left, BigInteger weight)
                {
                    int room = data[group].Length - state[group];
                    if (++work > MaxGroupWork)
                    {
                        throw TooLarge(nameof(groups));
                    }

                    if (group == k - 1)
                    {
                        if (left > room)
                        {
                            return;
                        }

                        target[group] = state[group] + left;
                        target[k + group] = state[k + group] + left * rank;
                        var key = (int[])target.Clone();
                        next[key] = next.GetValueOrDefault(key) + weight;
                        if (next.Count > MaxGroupStates)
                        {
                            throw TooLarge(nameof(groups));
                        }

                        return;
                    }

                    BigInteger choose = 1;
                    for (int a = 0; a <= Math.Min(left, room); a++)
                    {
                        target[group] = state[group] + a;
                        target[k + group] = state[k + group] + a * rank;
                        Deal(group + 1, left - a, weight * choose);
                        choose = choose * (left - a) / (a + 1);
                    }
                }

                Deal(0, count, ways);
            }

            states = next;
        }

        // S = sum R_j^2 / n_j, compared as the integer L * sum (2 R_j)^2 / n_j
        BigInteger lcm = 1;
        foreach (var g in data)
        {
            lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, g.Length) * g.Length;
        }

        BigInteger Scaled(ReadOnlySpan<int> sums)
        {
            BigInteger s = 0;
            for (int j = 0; j < k; j++)
            {
                s += (BigInteger)sums[j] * sums[j] * (lcm / data[j].Length);
            }

            return s;
        }

        var observedSums = new int[k];
        for (int j = 0, i = 0; j < k; j++)
        {
            for (int m = 0; m < data[j].Length; m++)
            {
                observedSums[j] += ranks[i++];
            }
        }

        var observed = Scaled(observedSums);
        BigInteger extreme = 0, all = 0;
        foreach (var (state, ways) in states)
        {
            all += ways;
            if (Scaled(state.AsSpan(k)) >= observed)
            {
                extreme += ways;
            }
        }

        var p = new Rational(extreme, all);
        var tieSum = ties.Sum(t => (long)t.Count * t.Count * t.Count - t.Count);
        var correction = Rational.One - new Rational(tieSum, (long)n * n * n - n);
        var h = (new Rational(12, (long)n * (n + 1)) * new Rational(observed, lcm * 4) - 3 * (n + 1)) / correction;
        Steps.Add($"Exact distribution of the rank sums over the groups: H = {h}, p = {p}");
        return Result(StatisticalTest.KruskalWallis, h, p, alpha, "the groups differ in location")
            with
        { Description = "Kruskal-Wallis test (exact)" };
    }

    /// <summary>
    /// The Friedman test with its exact conditional distribution, ties included: within every block (row) all orderings of
    /// its mid-ranks over the treatments (columns) are equally likely, and $p = P(Q \ge q)$.
    /// </summary>
    /// <remarks>
    /// $Q = 12 \sum_j (R_j - b(k+1)/2)^2 \big/ \bigl(bk(k+1) - \sum (t^3 - t)/(k-1)\bigr)$ for $b$ blocks, $k$ treatments,
    /// the column rank sums $R_j$ and the tie groups of sizes $t$ within the blocks. The statistic of the result is the
    /// exact $Q$.
    /// </remarks>
    /// <param name="blocks">One row per block (subject) with one value per treatment.</param>
    /// <param name="alpha">Significance level, $0.05$ by default.</param>
    /// <exception cref="ArgumentException">Fewer than two blocks or treatments, rows of different lengths, all rows constant,
    /// more than seven treatments, or too many intermediate states.</exception>
    public static StatisticalTests.TestResult Friedman(IEnumerable<IEnumerable<Rational>> blocks, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var data = blocks.Select(r => r.ToArray()).ToArray();
        int b = data.Length, k = b == 0 ? 0 : data[0].Length;
        if (b < 2 || k < 2 || k > MaxFriedmanTreatments || data.Any(r => r.Length != k))
        {
            throw new ArgumentException($"Need at least two blocks with the same number (2 to {MaxFriedmanTreatments}) of treatments.", nameof(blocks));
        }

        var rows = data.Select(DoubledMidRanks).ToArray();
        long tieSum = rows.Sum(r => r.GroupBy(x => x).Sum(g => (long)g.Count() * g.Count() * g.Count() - g.Count()));
        var denominator = (long)b * k * (k + 1) - new Rational(tieSum, k - 1);
        if (denominator.IsZero)
        {
            throw new ArgumentException("Every block is constant: the statistic is undefined.", nameof(blocks));
        }

        // columns are exchangeable, so only the sorted vector of rank sums is kept
        var states = new Dictionary<int[], BigInteger>(StateComparer.Instance) { [new int[k]] = 1 };
        long work = 0;
        BigInteger all = 1;
        foreach (var row in rows)
        {
            var arrangements = DistinctArrangements(row);
            all *= arrangements.Count;
            var next = new Dictionary<int[], BigInteger>(StateComparer.Instance);
            foreach (var (state, ways) in states)
            {
                foreach (var arrangement in arrangements)
                {
                    if (++work > MaxGroupWork / 4)
                    {
                        throw TooLarge(nameof(blocks));
                    }

                    var key = new int[k];
                    for (int j = 0; j < k; j++)
                    {
                        key[j] = state[j] + arrangement[j];
                    }

                    Array.Sort(key);
                    next[key] = next.GetValueOrDefault(key) + ways;
                    if (next.Count > MaxGroupStates)
                    {
                        throw TooLarge(nameof(blocks));
                    }
                }
            }

            states = next;
        }

        static long Squares(int[] sums) => sums.Sum(s => (long)s * s);

        var observedSums = new int[k];
        foreach (var row in rows)
        {
            for (int j = 0; j < k; j++)
            {
                observedSums[j] += row[j];
            }
        }

        long observed = Squares(observedSums);
        BigInteger extreme = 0;
        foreach (var (state, ways) in states)
        {
            if (Squares(state) >= observed)
            {
                extreme += ways;
            }
        }

        var p = new Rational(extreme, all);
        // sum (R_j - b(k+1)/2)^2 = sum R_j^2 - k b^2 (k+1)^2 / 4 with R_j half the doubled sum
        var q = 12 * (new Rational(observed, 4) - new Rational((long)k * b * b * (k + 1) * (k + 1), 4)) / denominator;
        Steps.Add($"Exact distribution over the orderings within the {b} blocks: Q = {q}, p = {p}");
        return Result(StatisticalTest.Friedman, q, p, alpha, "the treatments differ");
    }

    private static ArgumentException TooLarge(string parameter)
        => new("The exact distribution is too large for these sizes; use an asymptotic test.", parameter);

    private static List<int[]> DistinctArrangements(int[] values)
    {
        var current = values.Order().ToArray();
        var result = new List<int[]>();
        while (true)
        {
            result.Add((int[])current.Clone());
            int i = current.Length - 2;
            while (i >= 0 && current[i] >= current[i + 1])
            {
                i--;
            }

            if (i < 0)
            {
                return result;
            }

            int j = current.Length - 1;
            while (current[j] <= current[i])
            {
                j--;
            }

            (current[i], current[j]) = (current[j], current[i]);
            Array.Reverse(current, i + 1, current.Length - i - 1);
        }
    }

    private sealed class StateComparer : IEqualityComparer<int[]>
    {
        public static readonly StateComparer Instance = new();

        public bool Equals(int[]? x, int[]? y) => x.AsSpan().SequenceEqual(y);

        public int GetHashCode(int[] obj)
        {
            var hash = new HashCode();
            foreach (var v in obj)
            {
                hash.Add(v);
            }

            return hash.ToHashCode();
        }
    }
}
