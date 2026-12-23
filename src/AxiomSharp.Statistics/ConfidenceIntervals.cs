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
        var se = RationalMath.Sqrt(variance / new Rational(data.Count), digits);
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
        var se = RationalMath.Sqrt(standardDeviation * standardDeviation / new Rational(data.Count), digits);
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
        var root = RationalMath.Sqrt(pHat * (Rational.One - pHat) / n + z2 / (4 * n * n), digits);
        var denominator = Rational.One + z2 / n;
        var lower = (centre - z * root) / denominator;
        var upper = (centre + z * root) / denominator;
        Steps.AddFormula("Interval", $@"\frac{{\hat p + z^2/(2n) \pm z\sqrt{{\hat p(1-\hat p)/n + z^2/(4n^2)}}}}{{1+z^2/n}} = [{StatSteps.Decimal(lower)},\ {StatSteps.Decimal(upper)}]", "Wilson interval", approximate: true);
        return new ConfidenceInterval(RationalExtensionsMax0(lower), StatSteps.Min(Rational.One, upper), confidence, pHat);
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
        var se = RationalMath.Sqrt(pHat * (Rational.One - pHat) / new Rational(trials), ProbabilityDistribution.DigitsOf(context));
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
