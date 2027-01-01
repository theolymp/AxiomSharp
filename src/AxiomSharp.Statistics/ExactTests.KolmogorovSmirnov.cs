using System.Numerics;

namespace AxiomSharp.Statistics;

public static partial class ExactTests
{
    private const int MaxKolmogorovSample = 200;
    private const long MaxKolmogorovBits = 20_000;
    private const int MaxKolmogorovTwoSample = 2000;

    /// <summary>
    /// The exact null distribution of the one-sample Kolmogorov-Smirnov statistic for a continuous distribution:
    /// $P(D_n \ge d)$, or the one-sided $P(D_n^+ \ge d)$ ($=P(D_n^- \ge d)$).
    /// </summary>
    /// <remarks>
    /// With the uniform order statistics $U_{(i)}$, $D_n \lt d$ means $i/n - d \lt U_{(i)} \lt (i-1)/n + d$ for all $i$ (the
    /// one-sided statistic needs the lower bounds only). The probability of these bounds is counted exactly by dynamic
    /// programming over the intervals between the bounds.
    /// </remarks>
    /// <param name="n">Sample size, $1 \dots 200$.</param>
    /// <param name="d">The observed value of the statistic.</param>
    /// <param name="alternative"><see cref="Alternative.TwoSided"/> for $D_n$, otherwise the one-sided statistic.</param>
    /// <exception cref="ArgumentException">A denominator of $d$ that makes the numbers longer than $20000$ bits.</exception>
    public static Rational KolmogorovSmirnovTail(int n, Rational d, Alternative alternative = Alternative.TwoSided)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, MaxKolmogorovSample);
        if (d <= Rational.Zero)
        {
            return Rational.One;
        }

        if (d >= Rational.One)
        {
            return Rational.Zero;
        }

        // all bounds are multiples of 1/scale
        var scale = d.Denominator / BigInteger.GreatestCommonDivisor(d.Denominator, n) * n;
        if (scale.GetBitLength() * n > MaxKolmogorovBits)
        {
            throw new ArgumentException("The denominator of the statistic is too large for this sample size.", nameof(d));
        }

        var shift = d.Numerator * (scale / d.Denominator);
        var step = scale / n;
        var lower = new BigInteger[n];
        var upper = new BigInteger[n];
        for (int i = 0; i < n; i++)
        {
            lower[i] = BigInteger.Max(0, (i + 1) * step - shift);
            upper[i] = alternative == Alternative.TwoSided ? BigInteger.Min(scale, i * step + shift) : scale;
        }

        var points = lower.Concat(upper).Append(BigInteger.Zero).Append(scale).Distinct().Order().ToArray();
        var choose = new BigInteger[n + 1][];
        for (int i = 0; i <= n; i++)
        {
            choose[i] = new BigInteger[i + 1];
            choose[i][0] = choose[i][i] = 1;
            for (int j = 1; j < i; j++)
            {
                choose[i][j] = choose[i - 1][j - 1] + choose[i - 1][j];
            }
        }

        // count[j]: weight of j sample points left of the current point
        var count = new BigInteger[n + 1];
        count[0] = 1;
        int below = 0, allowed = 0;
        for (int t = 0; t + 1 < points.Length; t++)
        {
            while (below < n && upper[below] <= points[t])
            {
                below++;
            }

            while (allowed < n && lower[allowed] <= points[t])
            {
                allowed++;
            }

            var length = points[t + 1] - points[t];
            var powers = new BigInteger[allowed - below + 1 > 0 ? allowed - below + 1 : 1];
            powers[0] = 1;
            for (int m = 1; m < powers.Length; m++)
            {
                powers[m] = powers[m - 1] * length;
            }

            var next = new BigInteger[n + 1];
            for (int j = below; j <= allowed; j++)
            {
                if (count[j].IsZero)
                {
                    continue;
                }

                for (int m = 0; j + m <= allowed; m++)
                {
                    next[j + m] += count[j] * choose[j + m][m] * powers[m];
                }
            }

            count = next;
        }

        return Rational.One - new Rational(count[n], BigInteger.Pow(scale, n));
    }

    /// <summary>
    /// The exact one-sample Kolmogorov-Smirnov test against a continuous distribution whose distribution function is rational
    /// at the observations.
    /// </summary>
    /// <remarks>
    /// The statistic is $D_n = \sup|F_n - F|$; <see cref="Alternative.Greater"/> uses $D_n^+ = \sup(F_n - F)$ (the sample tends
    /// to be smaller than $F$ says) and <see cref="Alternative.Less"/> $D_n^- = \sup(F - F_n)$. The p-value is
    /// <see cref="KolmogorovSmirnovTail"/>. $F$ must be continuous and fully specified (no parameter estimated from the data).
    /// </remarks>
    /// <param name="sample">The observations.</param>
    /// <param name="cumulative">The exact distribution function $F$; its values must lie in $[0, 1]$. Do not pass rounded values
    /// of a transcendental function: the p-value would then belong to the rounded statistic.</param>
    /// <param name="alternative">The statistic to use.</param>
    /// <param name="alpha">Significance level, $0.05$ by default.</param>
    public static StatisticalTests.TestResult KolmogorovSmirnov(IEnumerable<Rational> sample, Func<Rational, Rational> cumulative,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(cumulative);
        var data = sample.Order().ToArray();
        int n = data.Length;
        if (n is 0 or > MaxKolmogorovSample)
        {
            throw new ArgumentException($"Need between 1 and {MaxKolmogorovSample} observations.", nameof(sample));
        }

        Rational plus = Rational.Zero, minus = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            var f = cumulative(data[i]);
            if (f < Rational.Zero || f > Rational.One)
            {
                throw new ArgumentException("The distribution function must take values in [0, 1].", nameof(cumulative));
            }

            // for tied values the largest index gives D+ and the smallest D-
            plus = Larger(plus, new Rational(i + 1, n) - f);
            minus = Larger(minus, f - new Rational(i, n));
        }

        var d = alternative switch
        {
            Alternative.Greater => plus,
            Alternative.Less => minus,
            _ => Larger(plus, minus),
        };
        var p = KolmogorovSmirnovTail(n, d, alternative);
        Steps.Add($"Exact Kolmogorov distribution for n = {n}: D = {d}, p = {p}");
        return Result(StatisticalTest.KolmogorovSmirnov, d, p, alpha, "the sample does not come from the given distribution")
            with
        { Description = "Kolmogorov-Smirnov test (exact)" };
    }

    /// <summary>
    /// The exact two-sample Kolmogorov-Smirnov test: all $\binom{n_1+n_2}{n_1}$ ways to split the pooled observations are
    /// equally likely.
    /// </summary>
    /// <remarks>
    /// The statistic is $D = \sup|F_1 - F_2|$ (<see cref="Alternative.Greater"/>: $\sup(F_1 - F_2)$,
    /// <see cref="Alternative.Less"/>: $\sup(F_2 - F_1)$) of the empirical distribution functions. The splits are lattice paths
    /// from $(0,0)$ to $(n_1,n_2)$; those that stay below $D$ are counted. With tied observations the path is only checked
    /// after each group of equal values, which gives the exact conditional p-value.
    /// </remarks>
    /// <exception cref="ArgumentException">An empty sample or more than $2000$ observations in total.</exception>
    public static StatisticalTests.TestResult KolmogorovSmirnov(IEnumerable<Rational> first, IEnumerable<Rational> second,
        Alternative alternative = Alternative.TwoSided, Rational alpha = default)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var a = first.Order().ToArray();
        var b = second.Order().ToArray();
        int m = a.Length, n = b.Length;
        if (m == 0 || n == 0 || m + n > MaxKolmogorovTwoSample)
        {
            throw new ArgumentException($"Need two non-empty samples with at most {MaxKolmogorovTwoSample} observations in total.");
        }

        var pooled = a.Concat(b).Order().ToArray();
        // m n (F1 - F2) after i observations of the first and j of the second sample
        long Difference(int i, int j) => (long)i * n - (long)j * m;
        long Measure(long x) => alternative switch
        {
            Alternative.Greater => x,
            Alternative.Less => -x,
            _ => Math.Abs(x),
        };

        long observed = 0;
        for (int k = 1, i = 0, j = 0; k <= pooled.Length; k++)
        {
            while (i < m && a[i] <= pooled[k - 1])
            {
                i++;
            }

            while (j < n && b[j] <= pooled[k - 1])
            {
                j++;
            }

            observed = Math.Max(observed, Measure(Difference(i, j)));
        }

        var p = Rational.One;
        if (observed > 0)
        {
            var paths = new BigInteger[n + 1];
            for (int i = 0; i <= m; i++)
            {
                for (int j = 0; j <= n; j++)
                {
                    int k = i + j;
                    bool checkedHere = k == 0 || k == pooled.Length || pooled[k - 1] != pooled[k];
                    var here = k == 0 ? BigInteger.One : paths[j] + (j > 0 ? paths[j - 1] : BigInteger.Zero);
                    paths[j] = checkedHere && Measure(Difference(i, j)) >= observed ? BigInteger.Zero : here;
                }
            }

            BigInteger all = 1;
            for (int i = 1; i <= m; i++)
            {
                all = all * (n + i) / i;
            }

            p = Rational.One - new Rational(paths[n], all);
        }

        var d = new Rational(observed, (long)m * n);
        Steps.Add($"Lattice paths below the observed distance: D = {d}, p = {p}");
        return Result(StatisticalTest.KolmogorovSmirnov, d, p, alpha, "the two distributions differ")
            with
        { Description = "Kolmogorov-Smirnov two-sample test (exact)" };
    }

    private static Rational Larger(Rational x, Rational y) => x > y ? x : y;
}
