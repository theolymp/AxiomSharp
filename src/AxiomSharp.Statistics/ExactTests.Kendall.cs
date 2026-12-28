using System.Numerics;

namespace AxiomSharp.Statistics;

public static partial class ExactTests
{
    private const int MaxKendallPairs = 200;
    private const int MaxKendallStates = 1 << 16;

    /// <summary>
    /// The exact test of Kendall's rank correlation: under $H_0$ (independence) all assignments of the $y$-values to the
    /// $x$-values are equally likely. Ties in both variables are allowed.
    /// </summary>
    /// <remarks>
    /// The statistic of the result is $S = \sum_{i \lt j} \operatorname{sgn}(x_j - x_i)\operatorname{sgn}(y_j - y_i)$,
    /// concordant minus discordant pairs; without ties $\tau = 2S/(n(n-1))$, and with ties $\tau_b$ is a positive multiple of
    /// $S$, so both give the same p-value. <see cref="Alternative.Greater"/> is $P(S \ge s)$, <see cref="Alternative.Less"/>
    /// $P(S \le s)$, two-sided $P(|S| \ge |s|)$. Without ties the inversion numbers of permutations are counted
    /// ($n \le 200$); with ties the values are assigned group by group.
    /// </remarks>
    /// <exception cref="ArgumentException">Different lengths, fewer than two pairs, a constant variable, more than $200$
    /// pairs, or with ties too many intermediate states: for one variable the product of (tie group size $+1$) over its distinct
    /// values must be at most $65536$, with at most $10^7$ steps (two almost tie-free variables: about $n \le 15$).</exception>
    public static StatisticalTests.TestResult Kendall(IEnumerable<Rational> x, IEnumerable<Rational> y,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var a = x.ToArray();
        var b = y.ToArray();
        int n = a.Length;
        if (b.Length != n || n is < 2 or > MaxKendallPairs)
        {
            throw new ArgumentException($"Need between 2 and {MaxKendallPairs} pairs.");
        }

        var xSizes = a.GroupBy(v => v).OrderBy(g => g.Key).Select(g => g.Count()).ToArray();
        var ySizes = b.GroupBy(v => v).OrderBy(g => g.Key).Select(g => g.Count()).ToArray();
        if (xSizes.Length == 1 || ySizes.Length == 1)
        {
            throw new ArgumentException("One variable is constant: the correlation is undefined.");
        }

        long observed = 0;
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                observed += a[j].CompareTo(a[i]) switch { > 0 => 1, < 0 => -1, _ => 0 }
                    * (b[j].CompareTo(b[i]) switch { > 0 => 1, < 0 => -1, _ => 0 });
            }
        }

        var distribution = xSizes.Length == n && ySizes.Length == n
            ? InversionDistribution(n)
            : StateCount(xSizes) < StateCount(ySizes)
                ? TiedKendallDistribution(ySizes, xSizes) // S is symmetric in x and y
                : TiedKendallDistribution(xSizes, ySizes);
        BigInteger extreme = 0, all = 0;
        foreach (var (s, ways) in distribution)
        {
            all += ways;
            if (alternative switch
            {
                Alternative.Greater => s >= observed,
                Alternative.Less => s <= observed,
                _ => Math.Abs(s) >= Math.Abs(observed),
            })
            {
                extreme += ways;
            }
        }

        var p = new Rational(extreme, all);
        Steps.Add($"Exact permutation distribution of Kendall's S: S = {observed}, p = {p}");
        return Result("Kendall rank correlation test (exact)", observed, p, alpha, "the variables are monotonically associated");
    }

    // S = n(n-1)/2 - 2 * inversions
    private static IEnumerable<(long S, BigInteger Ways)> InversionDistribution(int n)
    {
        var counts = new BigInteger[] { 1 };
        for (int k = 2; k <= n; k++)
        {
            // the k-th element adds 0 .. k-1 inversions: a sliding window sum
            var next = new BigInteger[counts.Length + k - 1];
            BigInteger window = 0;
            for (int i = 0; i < next.Length; i++)
            {
                if (i < counts.Length)
                {
                    window += counts[i];
                }

                if (i >= k)
                {
                    window -= counts[i - k];
                }

                next[i] = window;
            }

            counts = next;
        }

        long pairs = (long)n * (n - 1) / 2;
        return counts.Select((ways, inversions) => (pairs - 2L * inversions, ways));
    }

    // the product of (size + 1) over the tie groups, stopped above the limit
    private static long StateCount(int[] sizes)
        => sizes.Aggregate(1L, (product, size) => Math.Min(product * (size + 1), MaxKendallStates + 1L));

    // assign y-values to the x-groups in increasing order of x; the state is the number of y-values of each kind left
    private static IEnumerable<(long S, BigInteger Ways)> TiedKendallDistribution(int[] xSizes, int[] ySizes)
    {
        if (StateCount(ySizes) > MaxKendallStates)
        {
            throw TooLarge("y");
        }

        var states = new Dictionary<int[], Dictionary<long, BigInteger>>(StateComparer.Instance)
        {
            [ySizes] = new() { [0] = 1 },
        };
        long work = 0;
        foreach (var group in xSizes)
        {
            var next = new Dictionary<int[], Dictionary<long, BigInteger>>(StateComparer.Instance);
            foreach (var (state, sums) in states)
            {
                var taken = new int[state.Length];
                void Take(int value, int left, BigInteger weight)
                {
                    if (value == state.Length)
                    {
                        if (left > 0)
                        {
                            return;
                        }

                        var rest = state.Zip(taken, (s, t) => s - t).ToArray();
                        // pairs of one value of this group with a value of a later group
                        long gain = 0, below = 0, total = rest.Sum();
                        for (int v = 0; v < rest.Length; v++)
                        {
                            gain += taken[v] * (total - below - rest[v] - below);
                            below += rest[v];
                        }

                        if (!next.TryGetValue(rest, out var target))
                        {
                            next[rest] = target = [];
                        }

                        foreach (var (s, ways) in sums)
                        {
                            if (++work > MaxGroupWork / 10)
                            {
                                throw TooLarge("y");
                            }

                            target[s + gain] = target.GetValueOrDefault(s + gain) + ways * weight;
                        }

                        return;
                    }

                    if (++work > MaxGroupWork / 10)
                    {
                        throw TooLarge("y");
                    }

                    // weight: the number of distinct orders of the taken values within the group
                    BigInteger choose = 1;
                    for (int t = 0; t <= Math.Min(left, state[value]); t++)
                    {
                        taken[value] = t;
                        Take(value + 1, left - t, weight * choose);
                        choose = choose * (left - t) / (t + 1);
                    }

                    taken[value] = 0;
                }

                Take(0, group, 1);
            }

            states = next;
        }

        return states.Values.Single().Select(e => (e.Key, e.Value));
    }
}
