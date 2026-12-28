using System.Numerics;
namespace AxiomSharp.Statistics;

/// <summary>A confidence interval $[L,U]$ with its confidence level $1-\alpha$.</summary>
/// <param name="Lower">Lower limit.</param>
/// <param name="Upper">Upper limit.</param>
/// <param name="Confidence">Confidence level $1-\alpha$.</param>
/// <param name="PointEstimate">The point estimate at the centre (or the estimate the interval is built around).</param>
public sealed record ConfidenceInterval(Rational Lower, Rational Upper, Rational Confidence, Rational PointEstimate)
{
    /// <summary>Half the width $(U-L)/2$.</summary>
    public Rational Margin => (Upper - Lower) / 2;

    /// <summary>Whether <paramref name="value"/> lies in $[L,U]$.</summary>
    public bool Contains(Rational value) => value >= Lower && value <= Upper;
}

/// <summary>
/// Confidence intervals (Konfidenzintervalle) for the mean, a proportion and the variance of a normal population.
/// </summary>
/// <remarks>
/// Quantiles come from the exact Student t, normal and $\chi^2$ distributions (accurate to <c>context.Digits</c> digits); the
/// default confidence level is $0.95$. Every method reports its calculation through <see cref="Steps"/>.
/// </remarks>
public static class ConfidenceIntervals
{
    private static Rational Level(Rational confidence)
    {
        if (confidence == default)
        {
            return new Rational(95, 100);
        }

        if (confidence <= Rational.Zero || confidence >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), "The confidence level must lie strictly between 0 and 1.");
        }

        return confidence;
    }

    /// <summary>
    /// Interval for the mean with unknown variance: $\bar{x}\pm t_{1-\alpha/2;\,n-1}\,\frac{s}{\sqrt{n}}$.
    /// </summary>
    public static ConfidenceInterval Mean(IEnumerable<Rational> sample, Rational confidence = default, EvaluationContext? context = null)
    {
        confidence = Level(confidence);
        var data = sample.ToList();
        if (data.Count < 2)
        {
            throw new ArgumentException("Need at least 2 observations");
        }

        using var _ = Steps.Section("Confidence interval for the mean (t)");

        var (variance, mean, _) = DescriptiveStatistics.VarianceCore(data, true);
        int digits = ProbabilityDistribution.DigitsOf(context);
        var se = StatSteps.Sqrt(variance / new Rational(data.Count), digits);
        var t = new StudentTDistribution(data.Count - 1).Quantile(Rational.One - (Rational.One - confidence) / 2, context);
        var margin = t * se;
        Steps.AddFormula("Quantile and standard error", $@"t_{{1-\alpha/2;\,{data.Count - 1}}} = {StatSteps.Num(t)},\quad \frac{{s}}{{\sqrt{{n}}}} = {StatSteps.Num(se)}", "Student t quantile", approximate: true);
        Steps.AddFormula("Interval", $@"\bar{{x}} \pm t\,\frac{{s}}{{\sqrt{{n}}}} = {StatSteps.Num(mean)} \pm {StatSteps.Num(margin)}", "t interval", approximate: true);
        return new ConfidenceInterval(mean - margin, mean + margin, confidence, mean);
    }

    /// <summary>
    /// Interval for the mean with known standard deviation: $\bar{x}\pm z_{1-\alpha/2}\,\frac{\sigma}{\sqrt{n}}$.
    /// </summary>
    public static ConfidenceInterval MeanKnownSigma(IEnumerable<Rational> sample, Rational standardDeviation, Rational confidence = default, EvaluationContext? context = null)
    {
        confidence = Level(confidence);
        var data = sample.ToList();
        if (data.Count < 1)
        {
            throw new ArgumentException("Need at least 1 observation");
        }

        if (standardDeviation <= Rational.Zero)
        {
            throw new ArgumentException("The standard deviation must be positive");
        }

        using var _ = Steps.Section("Confidence interval for the mean (z)");

        var mean = DescriptiveStatistics.MeanCore(data);
        int digits = ProbabilityDistribution.DigitsOf(context);
        var se = StatSteps.Sqrt(standardDeviation * standardDeviation / new Rational(data.Count), digits);
        var z = NormalDistribution.Standard().Quantile(Rational.One - (Rational.One - confidence) / 2, context);
        var margin = z * se;
        Steps.AddFormula("Interval", $@"\bar{{x}} \pm z_{{1-\alpha/2}}\,\frac{{\sigma}}{{\sqrt{{n}}}} = {StatSteps.Num(mean)} \pm {StatSteps.Num(z)}\cdot {StatSteps.Num(se)}", "z interval", approximate: true);
        return new ConfidenceInterval(mean - margin, mean + margin, confidence, mean);
    }

    /// <summary>
    /// Wilson score interval for a proportion:
    /// $\frac{\hat p + \frac{z^2}{2n} \pm z\sqrt{\frac{\hat p(1-\hat p)}{n}+\frac{z^2}{4n^2}}}{1+\frac{z^2}{n}}$ (better coverage than the Wald interval, in particular for small $n$ or $\hat p$ near $0$ or $1$).
    /// </summary>
    public static ConfidenceInterval ProportionWilson(int successes, int trials, Rational confidence = default, EvaluationContext? context = null)
    {
        confidence = Level(confidence);
        if (trials <= 0 || successes < 0 || successes > trials)
        {
            throw new ArgumentException("Need 0 <= successes <= trials and trials > 0");
        }

        using var _ = Steps.Section("Wilson score interval for a proportion");

        int digits = ProbabilityDistribution.DigitsOf(context);
        var n = new Rational(trials);
        var pHat = new Rational(successes, trials);
        var z = NormalDistribution.Standard().Quantile(Rational.One - (Rational.One - confidence) / 2, context);
        var z2 = z * z;
        var centre = pHat + z2 / (2 * n);
        var root = StatSteps.Sqrt(pHat * (Rational.One - pHat) / n + z2 / (4 * n * n), digits);
        var denominator = Rational.One + z2 / n;
        var lower = (centre - z * root) / denominator;
        var upper = (centre + z * root) / denominator;
        Steps.AddFormula("Interval", $@"\frac{{\hat p + z^2/(2n) \pm z\sqrt{{\hat p(1-\hat p)/n + z^2/(4n^2)}}}}{{1+z^2/n}} = [{StatSteps.Decimal(lower)},\ {StatSteps.Decimal(upper)}]", "Wilson interval", approximate: true);
        return new ConfidenceInterval(RationalExtensionsMax0(lower), StatSteps.Min(Rational.One, upper), confidence, pHat);
    }

    /// <summary>
    /// The Clopper-Pearson interval for a proportion: the lower limit solves $P(X \ge k \mid p) = (1-c)/2$, the upper limit
    /// $P(X \le k \mid p) = (1-c)/2$ with $X \sim B(n,p)$, so the coverage is at least $c$ for every $p$.
    /// </summary>
    /// <remarks>
    /// The limits are found by bisection on the exact binomial sums (integer arithmetic) and are accurate to
    /// <see cref="EvaluationContext.Digits"/> decimal digits, rounded outwards. $k = 0$ has lower limit $0$, $k = n$ upper limit $1$.
    /// </remarks>
    /// <exception cref="ArgumentException">Unless $0 \le k \le n$, $0 \lt n \le 2000$ and $0 \lt c \lt 1$.</exception>
    public static ConfidenceInterval ProportionClopperPearson(int successes, int trials, Rational confidence = default, EvaluationContext? context = null)
    {
        confidence = Level(confidence);
        if (trials is <= 0 or > 2000 || successes < 0 || successes > trials)
        {
            throw new ArgumentException("Need 0 <= successes <= trials and 0 < trials <= 2000");
        }

        using var _ = Steps.Section("Clopper-Pearson interval for a proportion");

        int digits = ProbabilityDistribution.DigitsOf(context);
        var tail = (Rational.One - confidence) / 2;
        int bits = digits * 10 / 3 + 8;
        var one = BigInteger.One << bits;

        // P(X >= k | p) >= tail, decided in integers for p = a / 2^bits
        bool UpperTailAtLeast(int k, BigInteger a)
            => EnclosedUpperTailAtLeast(trials, k, a, bits, tail) ?? ExactUpperTailAtLeast(k, a);

        bool ExactUpperTailAtLeast(int k, BigInteger a)
        {
            var b = one - a;
            // sum the shorter side
            bool complement = k <= trials / 2;
            int from = complement ? 0 : k, to = complement ? k - 1 : trials;
            var term = BigInteger.Pow(a, from) * BigInteger.Pow(b, trials - from);
            BigInteger sum = 0, choose = 1;
            for (int i = 1; i <= from; i++)
            {
                choose = choose * (trials - i + 1) / i;
            }

            for (int i = from; i <= to; i++)
            {
                sum += choose * term;
                if (i < to)
                {
                    choose = choose * (trials - i) / (i + 1);
                    term = term / b * a;
                }
            }

            var scale = BigInteger.One << (bits * trials);
            var probability = complement ? scale - sum : sum;
            return probability * tail.Denominator >= scale * tail.Numerator;
        }

        // the largest a with P(X >= k | a / 2^bits) below the tail probability
        BigInteger Below(int k)
        {
            BigInteger low = 0, high = one;
            while (high - low > 1)
            {
                var middle = (low + high) >> 1;
                if (UpperTailAtLeast(k, middle))
                {
                    high = middle;
                }
                else
                {
                    low = middle;
                }
            }

            return low;
        }

        var lower = successes == 0 ? Rational.Zero : new Rational(Below(successes), one);
        // P(X <= k | p) = P(n - X >= n - k | 1 - p)
        var upper = successes == trials ? Rational.One : Rational.One - new Rational(Below(trials - successes), one);
        Steps.AddFormula("Interval", $@"[{StatSteps.Decimal(lower)},\ {StatSteps.Decimal(upper)}]", "Clopper-Pearson interval", approximate: true);
        return new ConfidenceInterval(lower, upper, confidence, new Rational(successes, trials));
    }

    // P(X >= k | a / 2^bits) >= tail from an enclosure of the shorter binomial sum, null if the enclosure contains the bound.
    // The sum is t (1 + r_1 (1 + r_2 (1 + ...))) with its term t nearest to k and the ratios r of neighbouring terms. All
    // numbers are positive and only rounded down, each time by a relative error below 2^(1-w); there are fewer than 2^15 roundings.
    private static bool? EnclosedUpperTailAtLeast(int n, int k, BigInteger a, int bits, Rational tail)
    {
        int w = bits + 64;
        var b = (BigInteger.One << bits) - a;
        bool complement = k <= n / 2;
        int start = complement ? k - 1 : k;

        (BigInteger M, long E) Trim(BigInteger m, long e)
        {
            int drop = (int)(m.GetBitLength() - w - 1);
            return drop > 0 ? (m >> drop, e + drop) : (m, e);
        }

        (BigInteger M, long E) Power(BigInteger x, int exponent)
        {
            (BigInteger M, long E) result = (BigInteger.One, 0);
            for (int bit = 30; bit >= 0; bit--)
            {
                result = Trim(result.M * result.M, 2 * result.E);
                if ((exponent >> bit & 1) != 0)
                {
                    result = Trim(result.M * x, result.E);
                }
            }

            return result;
        }

        // the ratios grow from the far end towards k, so the nested sum never decreases and keeps at least w bits
        var nested = BigInteger.One << w;
        long shift = 0;
        int steps = complement ? k - 1 : n - k;
        for (int i = 1; i <= steps; i++)
        {
            // the terms i and i - 1, or n - i and n - i + 1
            nested = nested * (i * (complement ? b : a)) / ((n - i + 1) * (complement ? a : b));
            nested += shift <= w ? BigInteger.One << (int)(w - shift) : BigInteger.Zero;
            if (nested.GetBitLength() > 2 * w)
            {
                nested >>= w - 1;
                shift += w - 1;
            }
        }

        BigInteger choose = 1;
        for (int i = 1; i <= start; i++)
        {
            choose = choose * (n - i + 1) / i;
        }

        var (pa, ea) = Power(a, start);
        var (pb, eb) = Power(b, n - start);
        var (sum, exponent) = Trim(pa * pb, ea + eb);
        (sum, exponent) = Trim(sum * choose, exponent);
        (sum, exponent) = Trim(sum * nested, exponent + shift - w - ((long)bits * n));

        // the sum lies between sum 2^exponent and that value times 1 + 2^(20-w)
        var bound = complement ? Rational.One - tail : tail;
        var left = sum * bound.Denominator;
        var right = bound.Numerator;
        if (exponent >= 0)
        {
            left <<= (int)exponent;
        }
        else
        {
            right <<= (int)-exponent;
        }

        if (left > right)
        {
            return !complement;
        }

        return left + (left >> (w - 20)) + 1 < right ? complement : null;
    }

    private static Rational RationalExtensionsMax0(Rational v) => v < Rational.Zero ? Rational.Zero : v;

    /// <summary>
    /// Wald interval for a proportion: $\hat p \pm z\sqrt{\hat p(1-\hat p)/n}$ (the simple textbook interval; poor for small $n$ or extreme $\hat p$).
    /// </summary>
    public static ConfidenceInterval ProportionWald(int successes, int trials, Rational confidence = default, EvaluationContext? context = null)
    {
        confidence = Level(confidence);
        if (trials <= 0 || successes < 0 || successes > trials)
        {
            throw new ArgumentException("Need 0 <= successes <= trials and trials > 0");
        }

        using var _ = Steps.Section("Wald interval for a proportion");

        var pHat = new Rational(successes, trials);
        var z = NormalDistribution.Standard().Quantile(Rational.One - (Rational.One - confidence) / 2, context);
        var se = StatSteps.Sqrt(pHat * (Rational.One - pHat) / new Rational(trials), ProbabilityDistribution.DigitsOf(context));
        var margin = z * se;
        Steps.AddFormula("Interval", $@"\hat p \pm z\sqrt{{\hat p(1-\hat p)/n}} = {StatSteps.Num(pHat)} \pm {StatSteps.Num(margin)}", "Wald interval", approximate: true);
        return new ConfidenceInterval(RationalExtensionsMax0(pHat - margin), StatSteps.Min(Rational.One, pHat + margin), confidence, pHat);
    }

    /// <summary>
    /// Interval for the variance of a normal population:
    /// $\left[\frac{(n-1)s^2}{\chi^2_{1-\alpha/2;\,n-1}},\ \frac{(n-1)s^2}{\chi^2_{\alpha/2;\,n-1}}\right]$.
    /// </summary>
    public static ConfidenceInterval Variance(IEnumerable<Rational> sample, Rational confidence = default, EvaluationContext? context = null)
    {
        confidence = Level(confidence);
        var data = sample.ToList();
        if (data.Count < 2)
        {
            throw new ArgumentException("Need at least 2 observations");
        }

        using var _ = Steps.Section("Confidence interval for the variance");

        var variance = DescriptiveStatistics.VarianceCore(data, true).Variance;
        var chi = new ChiSquaredDistribution(data.Count - 1);
        var alpha = Rational.One - confidence;
        var upperQuantile = chi.Quantile(Rational.One - alpha / 2, context);
        var lowerQuantile = chi.Quantile(alpha / 2, context);
        var numerator = new Rational(data.Count - 1) * variance;
        Steps.AddFormula("Interval", $@"\left[\frac{{(n-1)s^2}}{{\chi^2_{{1-\alpha/2}}}},\ \frac{{(n-1)s^2}}{{\chi^2_{{\alpha/2}}}}\right] = [{StatSteps.Decimal(numerator / upperQuantile)},\ {StatSteps.Decimal(numerator / lowerQuantile)}]", "chi-squared interval", approximate: true);
        return new ConfidenceInterval(numerator / upperQuantile, numerator / lowerQuantile, confidence, variance);
    }
}
