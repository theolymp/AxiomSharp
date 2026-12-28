using System.Numerics;

namespace AxiomSharp.Statistics;

public static partial class ExactTests
{
    private const int MaxPermutationSums = 2_000_000;
    private const int MaxTrials = 10_000;

    /// <summary>
    /// The two-sample permutation test for the difference of means (Fisher-Pitman): all $\binom{n_1+n_2}{n_1}$ ways to
    /// choose the first sample from the pooled data are equally likely.
    /// </summary>
    /// <remarks>
    /// The statistic is $\bar x - \bar y$. <see cref="Alternative.Greater"/> (the first sample tends to be larger) counts the
    /// choices with a difference at least as large, <see cref="Alternative.Less"/> at most as large, two-sided those with an
    /// absolute difference at least $|\bar x - \bar y|$. The attainable sums are counted by dynamic programming, so data with
    /// many equal or closely spaced values stay small.
    /// </remarks>
    /// <exception cref="ArgumentException">An empty sample, more than $80$ observations, or more than two million
    /// different partial sums.</exception>
    public static StatisticalTests.TestResult Permutation(IEnumerable<Rational> first, IEnumerable<Rational> second,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var a = first.ToArray();
        var b = second.ToArray();
        int n = a.Length + b.Length;
        if (a.Length == 0 || b.Length == 0 || n > MaxRankObservations)
        {
            throw new ArgumentException($"Need two non-empty samples with at most {MaxRankObservations} observations in total.");
        }

        Rational[] pooled = [.. a, .. b];
        BigInteger scale = 1;
        foreach (var x in pooled)
        {
            scale = scale / BigInteger.GreatestCommonDivisor(scale, x.Denominator) * x.Denominator;
        }

        var values = pooled.Select(x => x.Numerator * (scale / x.Denominator)).ToArray();

        // sums[k]: sum of a k-element subset -> number of such subsets
        var sums = new Dictionary<BigInteger, BigInteger>[a.Length + 1];
        for (int k = 0; k <= a.Length; k++)
        {
            sums[k] = [];
        }

        sums[0][0] = 1;
        int entries = 1;
        long work = 0;
        for (int i = 0; i < n; i++)
        {
            // only sizes that can still grow to the size of the first sample
            for (int k = Math.Min(i + 1, a.Length); k >= Math.Max(1, a.Length - (n - i - 1)); k--)
            {
                foreach (var (sum, ways) in sums[k - 1])
                {
                    var key = sum + values[i];
                    if (sums[k].TryGetValue(key, out var old))
                    {
                        sums[k][key] = old + ways;
                    }
                    else
                    {
                        sums[k][key] = ways;
                        entries++;
                    }

                    if (++work > MaxGroupWork / 2 || entries > MaxPermutationSums)
                    {
                        throw TooLarge(nameof(first));
                    }
                }
            }
        }

        var total = values.Aggregate(BigInteger.Zero, (s, v) => s + v);
        var observedSum = values.Take(a.Length).Aggregate(BigInteger.Zero, (s, v) => s + v);
        // the difference of means is increasing in n * sum - n1 * total
        var observed = n * observedSum - a.Length * total;
        BigInteger extreme = 0, all = 0;
        foreach (var (sum, ways) in sums[a.Length])
        {
            all += ways;
            var d = n * sum - a.Length * total;
            if (alternative switch
            {
                Alternative.Greater => d >= observed,
                Alternative.Less => d <= observed,
                _ => BigInteger.Abs(d) >= BigInteger.Abs(observed),
            })
            {
                extreme += ways;
            }
        }

        var difference = new Rational(observed, scale * a.Length * b.Length);
        var p = new Rational(extreme, all);
        Steps.Add($"Permutation distribution of the sum of the first sample: difference of means = {difference}, p = {p}");
        return Result("Permutation test for the difference of means", difference, p, alpha, "the two means differ");
    }

    /// <summary>
    /// The exact binomial test of $H_0$: success probability $= p_0$.
    /// </summary>
    /// <remarks>
    /// The statistic is the number of successes $k$. <see cref="Alternative.Greater"/> is $P(K \ge k)$,
    /// <see cref="Alternative.Less"/> is $P(K \le k)$ and the two-sided p-value sums all outcomes that are not more probable
    /// than $k$ (for $p_0 = \frac12$ twice the smaller tail, capped at $1$: the sign test).
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">No trial or more than $10000$, $k$ outside $0 \dots n$, $p_0$ outside
    /// $(0, 1)$.</exception>
    /// <exception cref="ArgumentException">A denominator of $p_0$ that makes the powers longer than a million bits.</exception>
    public static StatisticalTests.TestResult Binomial(int successes, int trials, Rational probability,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(trials, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trials, MaxTrials);
        ArgumentOutOfRangeException.ThrowIfNegative(successes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(successes, trials);
        if (probability <= Rational.Zero || probability >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(probability), "The probability must lie strictly between 0 and 1.");
        }

        if (probability.Denominator.GetBitLength() * trials > 1_000_000)
        {
            throw new ArgumentException("The powers of the denominator are too long; use a simpler probability.", nameof(probability));
        }

        BigInteger s = probability.Numerator, f = probability.Denominator - s;
        // weight(j) = C(n, j) s^j f^(n-j), all weights add up to (s + f)^n; only one weight is kept at a time
        var observed = BigInteger.One;
        if (alternative == Alternative.TwoSided)
        {
            for (int j = 1; j <= successes; j++)
            {
                observed = observed * (trials - successes + j) / j;
            }

            observed *= BigInteger.Pow(s, successes) * BigInteger.Pow(f, trials - successes);
        }

        BigInteger extreme = 0, weight = BigInteger.Pow(f, trials);
        for (int j = 0; j <= trials; j++)
        {
            if (alternative switch
            {
                Alternative.Greater => j >= successes,
                Alternative.Less => j <= successes,
                _ => weight <= observed,
            })
            {
                extreme += weight;
            }

            if (j < trials)
            {
                weight = weight * (trials - j) * s / ((j + 1) * f);
            }
        }

        var p = new Rational(extreme, BigInteger.Pow(probability.Denominator, trials));
        Steps.Add($"Exact binomial distribution B({trials}, {probability}): k = {successes}, p = {p}");
        return Result("Binomial test (exact)", successes, p, alpha, "the success probability differs from the hypothesised value");
    }

    /// <summary>
    /// McNemar's exact test for paired yes/no data: under $H_0$ (equal marginal probabilities) a discordant pair falls into
    /// either cell with probability $\frac12$.
    /// </summary>
    /// <remarks>
    /// The arguments are the two discordant counts of the $2\times2$ table: pairs with yes/no and with no/yes. The statistic is
    /// the first one, $P$ is the binomial test with $n = b + c$ and $p_0 = \frac12$; <see cref="Alternative.Greater"/> means
    /// that yes/no is more probable than no/yes. The concordant pairs do not enter.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A negative count, no discordant pair or more than $10000$.</exception>
    public static StatisticalTests.TestResult McNemar(int yesNo, int noYes, Alternative alternative = Alternative.TwoSided,
        Rational alpha = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(yesNo);
        ArgumentOutOfRangeException.ThrowIfNegative(noYes);
        var test = Binomial(yesNo, checked(yesNo + noYes), new Rational(1, 2), alternative, alpha);
        return Result("McNemar test (exact)", yesNo, test.PValue, alpha, "the two marginal probabilities differ");
    }
}
