namespace AxiomSharp.Statistics;

/// <summary>Direction of the alternative hypothesis $H_1$.</summary>
public enum Alternative
{
    /// <summary>$H_1$: the parameter differs from the hypothesised value ($\ne$).</summary>
    TwoSided,
    /// <summary>$H_1$: the parameter is larger than the hypothesised value ($\gt$).</summary>
    Greater,
    /// <summary>$H_1$: the parameter is smaller than the hypothesised value ($\lt$).</summary>
    Less,
}

/// <summary>
/// Statistical hypothesis tests.
/// Provides parametric and non-parametric tests.
/// </summary>
/// <remarks>
/// <para>
/// The test statistics are exact rationals whenever the formula allows it (a square root is taken only for the
/// standard error and is exact if it is rational). p-values are tail probabilities of the exact sampling distribution
/// (Student t, normal, $\chi^2$, F), critical values are quantiles of it; both are accurate to <c>context.Digits</c>
/// decimal digits (default 30). $H_0$ is rejected if $p \lt \alpha$ (default $\alpha=0.05$).
/// </para>
/// <para>
/// Every test reports its calculation through <see cref="Steps"/>: hypotheses, statistic, critical value, p-value and decision.
/// </para>
/// </remarks>
public static class StatisticalTests
{
    /// <summary>
    /// Test result containing test statistic, p-value, and decision
    /// </summary>
    /// <param name="TestStatistic">The value of the test statistic.</param>
    /// <param name="PValue">The p-value (probability of a statistic at least as extreme under $H_0$).</param>
    /// <param name="RejectNull"><c>true</c> if $p \lt \alpha$.</param>
    /// <param name="TestName">Name of the test.</param>
    /// <param name="Conclusion">Verbal conclusion.</param>
    /// <param name="CriticalValue">Critical value of the statistic at level $\alpha$ (upper critical value for two-sided tests), if the test has one.</param>
    /// <param name="DegreesOfFreedom">Degrees of freedom of the reference distribution (the first one for the F test), if it has any.</param>
    public record TestResult(
        Rational TestStatistic,
        Rational PValue,
        bool RejectNull,
        StatisticalTest TestName,
        string Conclusion,
        Rational? CriticalValue = null,
        Rational? DegreesOfFreedom = null)
    {
        /// <summary>The test as readable text.</summary>
        public string Description { get => _description ?? TestName.Describe(); init => _description = value; }

        private readonly string? _description;

        /// <summary><c>true</c> if <see cref="TestStatistic"/> is proven to be the exact value; <c>false</c> means it may be a rounded approximation of a root or a series.</summary>
        public bool IsStatisticExact { get; init; }

        /// <summary><c>true</c> if <see cref="PValue"/> is proven to be the exact probability (permutation tests); <c>false</c> means it is a value of a distribution function rounded to the chosen digits.</summary>
        public bool IsPValueExact { get; init; }
    }

    private static Rational DefaultAlpha(Rational alpha) => alpha == default ? new Rational(5, 100) : alpha;

    private static string AlternativeSymbol(Alternative a) => a switch
    {
        Alternative.Greater => ">",
        Alternative.Less => "<",
        _ => @"\ne",
    };

    private static string TestOutcome(bool reject, Alternative alternative, string rejected, string kept)
        => reject ? $"Reject null hypothesis: {rejected}" : $"Fail to reject null hypothesis: {kept}";

    /// <summary>
    /// Common finish of a test with a symmetric reference distribution (t or normal): p-value, critical value, decision.
    /// </summary>
    private static TestResult ConcludeSymmetric(
        StatisticalTest test, string statSymbol, Rational statistic, ProbabilityDistribution distribution, Rational? df,
        Alternative alternative, Rational alpha, EvaluationContext? context, string criticalSymbol,
        Func<bool, string> conclusion)
    {
        var name = test.Describe();
        Rational p, critical;
        switch (alternative)
        {
            case Alternative.Greater:
                p = distribution.SurvivalProbability(statistic, context);
                critical = distribution.Quantile(Rational.One - alpha, context);
                break;
            case Alternative.Less:
                p = distribution.CumulativeProbability(statistic, context);
                critical = distribution.Quantile(alpha, context);
                break;
            default:
                p = StatSteps.Min(Rational.One, new Rational(2) * distribution.SurvivalProbability(Rational.Abs(statistic), context));
                critical = distribution.Quantile(Rational.One - alpha / 2, context);
                break;
        }
        var reject = p < alpha;

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Significance level", $@"\alpha = {StatSteps.Num(alpha)}");
            var dfText = df is { } f ? $";\\,{StatSteps.Num(f)}" : "";
            var cmp = alternative switch
            {
                Alternative.Greater => $@"{statSymbol} = {StatSteps.Num(statistic)} \;{(statistic > critical ? ">" : "\\le")}\; {criticalSymbol}_{{1-\alpha{dfText}}} = {StatSteps.Num(critical)}",
                Alternative.Less => $@"{statSymbol} = {StatSteps.Num(statistic)} \;{(statistic < critical ? "<" : "\\ge")}\; {criticalSymbol}_{{\alpha{dfText}}} = {StatSteps.Num(critical)}",
                _ => $@"|{statSymbol}| = {StatSteps.Num(Rational.Abs(statistic))} \;{(Rational.Abs(statistic) > critical ? ">" : "\\le")}\; {criticalSymbol}_{{1-\alpha/2{dfText}}} = {StatSteps.Num(critical)}",
            };
            Steps.AddFormula("Compare the statistic with the critical value", cmp, "critical value", approximate: true);
            Steps.AddFormula("p-value", $@"p = {StatSteps.Decimal(p, 8)}", "tail probability", approximate: true);
            Steps.Add(reject ? $"p < α: reject H0 ({name})" : $"p ≥ α: do not reject H0 ({name})");
        }
        return new TestResult(statistic, p, reject, test, conclusion(reject), critical, df);
    }

    /// <summary>Finish of a right-tailed test with a non-negative statistic ($\chi^2$, F).</summary>
    private static TestResult ConcludeRightTailed(
        StatisticalTest test, string statSymbol, Rational statistic, ProbabilityDistribution distribution, Rational? df,
        Rational alpha, EvaluationContext? context, string criticalSymbol, string conclusionIfRejected, string conclusionIfKept)
    {
        var name = test.Describe();
        var p = distribution.SurvivalProbability(statistic, context);
        var critical = distribution.Quantile(Rational.One - alpha, context);
        var reject = p < alpha;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Significance level", $@"\alpha = {StatSteps.Num(alpha)}");
            Steps.AddFormula("Compare the statistic with the critical value",
                $@"{statSymbol} = {StatSteps.Num(statistic)} \;{(statistic > critical ? ">" : "\\le")}\; {criticalSymbol}_{{1-\alpha}} = {StatSteps.Num(critical)}",
                "critical value", approximate: true);
            Steps.AddFormula("p-value", $@"p = {StatSteps.Decimal(p, 8)}", "upper tail probability", approximate: true);
            Steps.Add(reject ? $"p < α: reject H0 ({name})" : $"p ≥ α: do not reject H0 ({name})");
        }
        return new TestResult(statistic, p, reject, test, reject ? conclusionIfRejected : conclusionIfKept, critical, df);
    }

    /// <summary>
    /// One-sample t-test
    /// Tests if sample mean differs from hypothesized mean
    /// </summary>
    /// <remarks>
    /// $t=\frac{\bar{x}-\mu_0}{s/\sqrt{n}}$ with $n-1$ degrees of freedom; $p$ is the tail probability of the Student t distribution,
    /// the critical value its $1-\alpha/2$ quantile (two-sided). The statistic is exact if $s^2/n$ is a rational square.
    /// </remarks>
    public static TestResult OneSampleTTest(
        IEnumerable<Rational> sample,
        Rational hypothesizedMean,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        var data = sample.ToList();
        var n = data.Count;

        if (n < 2)
        {
            throw new ArgumentException("Need at least 2 observations for t-test");
        }

        using var _ = Steps.Section("One-sample t-test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ \mu = {StatSteps.Num(hypothesizedMean)} \qquad H_1:\ \mu {AlternativeSymbol(alternative)} {StatSteps.Num(hypothesizedMean)}");

        var (sampleVariance, sampleMean, _) = DescriptiveStatistics.VarianceCore(data, true);
        var digits = ProbabilityDistribution.DigitsOf(context);

        // t = (x̄ - μ) / (s/√n) = (x̄ - μ) / √(s²/n)
        var standardError = StatSteps.Sqrt(sampleVariance / new Rational(n), digits);
        var tStatistic = (sampleMean - hypothesizedMean) / standardError;
        Steps.AddFormula("Test statistic",
            $@"t = \frac{{\bar{{x}} - \mu_0}}{{s/\sqrt{{n}}}} = \frac{{{StatSteps.Num(sampleMean)} - {StatSteps.Num(hypothesizedMean)}}}{{\sqrt{{{StatSteps.Num(sampleVariance)}/{n}}}}} = {StatSteps.Num(tStatistic)}",
            "one-sample t statistic", approximate: standardError * standardError != sampleVariance / new Rational(n));

        var df = new Rational(n - 1);
        return ConcludeSymmetric(StatisticalTest.OneSampleT, "t", tStatistic, new StudentTDistribution(n - 1), df, alternative, alpha, context, "t",
            reject => TestOutcome(reject, alternative, $"mean differs from {hypothesizedMean}", $"mean does not differ from {hypothesizedMean}")) with
        { IsStatisticExact = standardError * standardError == sampleVariance / new Rational(n) };
    }

    /// <summary>
    /// Two-sample t-test (independent samples)
    /// Tests if two sample means differ
    /// </summary>
    /// <remarks>
    /// Pooled: $t=\frac{\bar{x}_1-\bar{x}_2}{s_p\sqrt{1/n_1+1/n_2}}$ with $s_p^2=\frac{(n_1-1)s_1^2+(n_2-1)s_2^2}{n_1+n_2-2}$ and $n_1+n_2-2$ degrees of freedom.
    /// Welch: $t=\frac{\bar{x}_1-\bar{x}_2}{\sqrt{s_1^2/n_1+s_2^2/n_2}}$ with the (exact, in general fractional) Welch-Satterthwaite degrees of freedom
    /// $\nu=\frac{(s_1^2/n_1+s_2^2/n_2)^2}{\frac{(s_1^2/n_1)^2}{n_1-1}+\frac{(s_2^2/n_2)^2}{n_2-1}}$.
    /// </remarks>
    public static TestResult TwoSampleTTest(
        IEnumerable<Rational> sample1,
        IEnumerable<Rational> sample2,
        bool equalVariances = true,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);

        var data1 = sample1.ToList();
        var data2 = sample2.ToList();

        if (data1.Count < 2 || data2.Count < 2)
        {
            throw new ArgumentException("Each sample needs at least 2 observations");
        }

        var test = equalVariances ? StatisticalTest.TwoSampleT : StatisticalTest.WelchT;
        var testName = test.Describe();
        using var _ = Steps.Section(testName);
        Steps.AddFormula("Hypotheses", $@"H_0:\ \mu_1 = \mu_2 \qquad H_1:\ \mu_1 {AlternativeSymbol(alternative)} \mu_2");

        var n1 = data1.Count;
        var n2 = data2.Count;
        var (var1, mean1, _) = DescriptiveStatistics.VarianceCore(data1, true);
        var (var2, mean2, _) = DescriptiveStatistics.VarianceCore(data2, true);
        var digits = ProbabilityDistribution.DigitsOf(context);

        Rational tStatistic;
        Rational df;
        bool statisticExact;

        if (equalVariances)
        {
            // Pooled variance
            var pooledVar = (new Rational(n1 - 1) * var1 + new Rational(n2 - 1) * var2) / new Rational(n1 + n2 - 2);
            var squaredError = pooledVar * (Rational.One / new Rational(n1) + Rational.One / new Rational(n2));
            var standardError = StatSteps.Sqrt(squaredError, digits);
            tStatistic = (mean1 - mean2) / standardError;
            statisticExact = standardError * standardError == squaredError;
            df = new Rational(n1 + n2 - 2);
            Steps.AddFormula("Pooled variance", $@"s_p^2 = \frac{{(n_1-1)s_1^2+(n_2-1)s_2^2}}{{n_1+n_2-2}} = {StatSteps.Num(pooledVar)}");
            Steps.AddFormula("Test statistic",
                $@"t = \frac{{\bar{{x}}_1-\bar{{x}}_2}}{{s_p\sqrt{{1/n_1+1/n_2}}}} = \frac{{{StatSteps.Num(mean1 - mean2)}}}{{\sqrt{{{StatSteps.Num(squaredError)}}}}} = {StatSteps.Num(tStatistic)}",
                "pooled t statistic", approximate: standardError * standardError != squaredError);
        }
        else
        {
            // Welch's t-test
            var v1 = var1 / new Rational(n1);
            var v2 = var2 / new Rational(n2);
            var squaredError = v1 + v2;
            var standardError = StatSteps.Sqrt(squaredError, digits);
            tStatistic = (mean1 - mean2) / standardError;
            statisticExact = standardError * standardError == squaredError;

            // Welch-Satterthwaite degrees of freedom (exact rational, not rounded)
            var dfDen = (v1 * v1) / new Rational(n1 - 1) + (v2 * v2) / new Rational(n2 - 1);
            df = squaredError * squaredError / dfDen;
            Steps.AddFormula("Test statistic",
                $@"t = \frac{{\bar{{x}}_1-\bar{{x}}_2}}{{\sqrt{{s_1^2/n_1+s_2^2/n_2}}}} = \frac{{{StatSteps.Num(mean1 - mean2)}}}{{\sqrt{{{StatSteps.Num(squaredError)}}}}} = {StatSteps.Num(tStatistic)}",
                "Welch t statistic", approximate: standardError * standardError != squaredError);
            Steps.AddFormula("Welch-Satterthwaite degrees of freedom", $@"\nu = {StatSteps.Num(df)}", "Welch-Satterthwaite");
        }

        return ConcludeSymmetric(test, "t", tStatistic, new StudentTDistribution(df), df, alternative, alpha, context, "t",
            reject => TestOutcome(reject, alternative, "means differ", "means do not differ")) with
        { IsStatisticExact = statisticExact };
    }

    /// <summary>
    /// Paired t-test
    /// Tests if paired differences have mean zero
    /// </summary>
    /// <remarks>
    /// One-sample t-test of the differences $d_i=x_i-y_i$ against $0$.
    /// </remarks>
    public static TestResult PairedTTest(
        IEnumerable<Rational> sample1,
        IEnumerable<Rational> sample2,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        var data1 = sample1.ToList();
        var data2 = sample2.ToList();

        if (data1.Count != data2.Count)
        {
            throw new ArgumentException("Paired samples must have same size");
        }

        // Compute differences
        var differences = data1.Zip(data2, (x, y) => x - y).ToList();
        Steps.Add("Form the differences d = x - y of the pairs");

        // Test if mean difference is zero
        return OneSampleTTest(differences, Rational.Zero, alpha, context, alternative);
    }

    /// <summary>
    /// One-sample z-test for the mean of a normal population with known standard deviation
    /// </summary>
    /// <remarks>
    /// $z=\frac{\bar{x}-\mu_0}{\sigma/\sqrt{n}}$, compared with the standard normal distribution.
    /// </remarks>
    public static TestResult ZTest(
        IEnumerable<Rational> sample,
        Rational hypothesizedMean,
        Rational knownStandardDeviation,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        var data = sample.ToList();
        if (data.Count < 1)
        {
            throw new ArgumentException("Need at least 1 observation for z-test");
        }

        if (knownStandardDeviation <= Rational.Zero)
        {
            throw new ArgumentException("The standard deviation must be positive");
        }

        using var _ = Steps.Section("One-sample z-test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ \mu = {StatSteps.Num(hypothesizedMean)} \qquad H_1:\ \mu {AlternativeSymbol(alternative)} {StatSteps.Num(hypothesizedMean)}");

        var mean = DescriptiveStatistics.MeanCore(data);
        var standardError = StatSteps.Sqrt(knownStandardDeviation * knownStandardDeviation / new Rational(data.Count), ProbabilityDistribution.DigitsOf(context));
        var z = (mean - hypothesizedMean) / standardError;
        Steps.AddFormula("Test statistic",
            $@"z = \frac{{\bar{{x}} - \mu_0}}{{\sigma/\sqrt{{n}}}} = \frac{{{StatSteps.Num(mean)} - {StatSteps.Num(hypothesizedMean)}}}{{{StatSteps.Num(knownStandardDeviation)}/\sqrt{{{data.Count}}}}} = {StatSteps.Num(z)}", "z statistic");

        return ConcludeSymmetric(StatisticalTest.OneSampleZ, "z", z, NormalDistribution.Standard(), null, alternative, alpha, context, "z",
            reject => TestOutcome(reject, alternative, $"mean differs from {hypothesizedMean}", $"mean does not differ from {hypothesizedMean}")) with
        { IsStatisticExact = standardError * standardError == knownStandardDeviation * knownStandardDeviation / new Rational(data.Count) };
    }

    /// <summary>
    /// One-sample proportion test (normal approximation)
    /// </summary>
    /// <remarks>
    /// $z=\frac{\hat{p}-p_0}{\sqrt{p_0(1-p_0)/n}}$ with $\hat{p}=x/n$; valid if $np_0$ and $n(1-p_0)$ are large enough (rule of thumb: both $\ge 10$).
    /// </remarks>
    public static TestResult ProportionTest(
        int successes,
        int trials,
        Rational hypothesizedProportion,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        if (trials <= 0 || successes < 0 || successes > trials)
        {
            throw new ArgumentException("Need 0 <= successes <= trials and trials > 0");
        }

        if (hypothesizedProportion <= Rational.Zero || hypothesizedProportion >= Rational.One)
        {
            throw new ArgumentException("The hypothesised proportion must lie strictly between 0 and 1");
        }

        using var _ = Steps.Section("One-sample proportion test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ p = {StatSteps.Num(hypothesizedProportion)} \qquad H_1:\ p {AlternativeSymbol(alternative)} {StatSteps.Num(hypothesizedProportion)}");

        var pHat = new Rational(successes, trials);
        var se = StatSteps.Sqrt(hypothesizedProportion * (Rational.One - hypothesizedProportion) / new Rational(trials), ProbabilityDistribution.DigitsOf(context));
        var z = (pHat - hypothesizedProportion) / se;
        Steps.AddFormula("Test statistic",
            $@"z = \frac{{\hat p - p_0}}{{\sqrt{{p_0(1-p_0)/n}}}} = \frac{{{StatSteps.Num(pHat)} - {StatSteps.Num(hypothesizedProportion)}}}{{{StatSteps.Num(se)}}} = {StatSteps.Num(z)}", "proportion z statistic");

        return ConcludeSymmetric(StatisticalTest.OneProportionZ, "z", z, NormalDistribution.Standard(), null, alternative, alpha, context, "z",
            reject => TestOutcome(reject, alternative, $"proportion differs from {hypothesizedProportion}", $"proportion does not differ from {hypothesizedProportion}")) with
        { IsStatisticExact = se * se == hypothesizedProportion * (Rational.One - hypothesizedProportion) / new Rational(trials) };
    }

    /// <summary>
    /// Two-sample proportion test (pooled normal approximation)
    /// </summary>
    /// <remarks>
    /// $z=\frac{\hat{p}_1-\hat{p}_2}{\sqrt{\hat{p}(1-\hat{p})\left(\frac{1}{n_1}+\frac{1}{n_2}\right)}}$ with the pooled proportion $\hat{p}=\frac{x_1+x_2}{n_1+n_2}$.
    /// </remarks>
    public static TestResult TwoProportionTest(
        int successes1, int trials1,
        int successes2, int trials2,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        if (trials1 <= 0 || trials2 <= 0 || successes1 < 0 || successes2 < 0 || successes1 > trials1 || successes2 > trials2)
        {
            throw new ArgumentException("Need 0 <= successes <= trials and trials > 0 in both samples");
        }

        using var _ = Steps.Section("Two-sample proportion test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ p_1 = p_2 \qquad H_1:\ p_1 {AlternativeSymbol(alternative)} p_2");

        var p1 = new Rational(successes1, trials1);
        var p2 = new Rational(successes2, trials2);
        var pooled = new Rational(successes1 + successes2, trials1 + trials2);
        var squaredError = pooled * (Rational.One - pooled) * (Rational.One / new Rational(trials1) + Rational.One / new Rational(trials2));
        if (squaredError.IsZero)
        {
            throw new ArgumentException("The pooled proportion is 0 or 1: the test statistic is undefined");
        }

        var se = StatSteps.Sqrt(squaredError, ProbabilityDistribution.DigitsOf(context));
        var z = (p1 - p2) / se;
        Steps.AddFormula("Pooled proportion", $@"\hat p = \frac{{x_1+x_2}}{{n_1+n_2}} = {StatSteps.Num(pooled)}");
        Steps.AddFormula("Test statistic",
            $@"z = \frac{{\hat p_1 - \hat p_2}}{{\sqrt{{\hat p(1-\hat p)(1/n_1+1/n_2)}}}} = \frac{{{StatSteps.Num(p1 - p2)}}}{{{StatSteps.Num(se)}}} = {StatSteps.Num(z)}", "two-proportion z statistic");

        return ConcludeSymmetric(StatisticalTest.TwoProportionZ, "z", z, NormalDistribution.Standard(), null, alternative, alpha, context, "z",
            reject => TestOutcome(reject, alternative, "proportions differ", "proportions do not differ")) with
        { IsStatisticExact = se * se == squaredError };
    }

    /// <summary>
    /// F-test for the equality of two variances
    /// </summary>
    /// <remarks>
    /// $F=s_1^2/s_2^2$ with $(n_1-1,\,n_2-1)$ degrees of freedom; two-sided $p=2\min\bigl(P(F_{\nu_1,\nu_2}\le F),\,P(F_{\nu_1,\nu_2}\ge F)\bigr)$,
    /// critical value: the upper $1-\alpha/2$ quantile. The test is sensitive to non-normality.
    /// </remarks>
    public static TestResult FTest(
        IEnumerable<Rational> sample1,
        IEnumerable<Rational> sample2,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);
        var data1 = sample1.ToList();
        var data2 = sample2.ToList();
        if (data1.Count < 2 || data2.Count < 2)
        {
            throw new ArgumentException("Each sample needs at least 2 observations");
        }

        using var _ = Steps.Section("F-test for two variances");
        Steps.AddFormula("Hypotheses", @"H_0:\ \sigma_1^2 = \sigma_2^2 \qquad H_1:\ \sigma_1^2 \ne \sigma_2^2");

        var var1 = DescriptiveStatistics.VarianceCore(data1, true).Variance;
        var var2 = DescriptiveStatistics.VarianceCore(data2, true).Variance;
        if (var2.IsZero)
        {
            throw new ArgumentException("The second sample has variance zero");
        }

        var f = var1 / var2;
        Steps.AddFormula("Test statistic", $@"F = \frac{{s_1^2}}{{s_2^2}} = \frac{{{StatSteps.Num(var1)}}}{{{StatSteps.Num(var2)}}} = {StatSteps.Num(f)}", "variance ratio");

        var dist = new FDistribution(data1.Count - 1, data2.Count - 1);
        var upper = dist.SurvivalProbability(f, context);
        var lower = dist.CumulativeProbability(f, context);
        var p = StatSteps.Min(Rational.One, new Rational(2) * StatSteps.Min(upper, lower));
        var critical = dist.Quantile(Rational.One - alpha / 2, context);
        var reject = p < alpha;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Significance level", $@"\alpha = {StatSteps.Num(alpha)}");
            Steps.AddFormula("Critical value", $@"F_{{1-\alpha/2;\,{data1.Count - 1},\,{data2.Count - 1}}} = {StatSteps.Num(critical)}", "F quantile", approximate: true);
            Steps.AddFormula("p-value", $@"p = {StatSteps.Decimal(p, 8)}", "two-sided tail probability", approximate: true);
            Steps.Add(reject ? "p < α: reject H0 (variances differ)" : "p ≥ α: do not reject H0");
        }
        return new TestResult(f, p, reject, StatisticalTest.FVariance,
            reject ? "Reject null hypothesis: variances differ" : "Fail to reject null hypothesis: variances do not differ",
            critical, new Rational(data1.Count - 1)) with
        { IsStatisticExact = true };
    }

    /// <summary>
    /// One-way ANOVA (Analysis of Variance)
    /// Tests if multiple group means are equal
    /// </summary>
    /// <remarks>
    /// $F=\frac{SS_B/(k-1)}{SS_W/(N-k)}$ with $SS_B=\sum_j n_j(\bar{x}_j-\bar{x})^2$ and $SS_W=\sum_j\sum_i(x_{ij}-\bar{x}_j)^2$. The statistic is exact;
    /// $p$ is the upper tail of the F distribution with $(k-1,\,N-k)$ degrees of freedom.
    /// </remarks>
    public static TestResult OneWayANOVA(
        IList<IEnumerable<Rational>> groups,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        if (groups.Count < 2)
        {
            throw new ArgumentException("Need at least 2 groups for ANOVA");
        }

        var groupLists = groups.Select(g => g.ToList()).ToList();

        // Check minimum group sizes
        if (groupLists.Any(g => g.Count < 2))
        {
            throw new ArgumentException("Each group needs at least 2 observations");
        }

        using var _ = Steps.Section("One-way ANOVA");
        Steps.AddFormula("Hypotheses", @"H_0:\ \mu_1 = \dots = \mu_k \qquad H_1:\ \text{at least one mean differs}");

        // Calculate overall mean
        var allData = groupLists.SelectMany(g => g).ToList();
        var grandMean = DescriptiveStatistics.MeanCore(allData);
        var N = allData.Count;
        var k = groupLists.Count;

        // Sum of squares between groups (SSB) and within groups (SSW)
        var ssb = Rational.Zero;
        var ssw = Rational.Zero;
        foreach (var group in groupLists)
        {
            var groupMean = DescriptiveStatistics.MeanCore(group);
            var diff = groupMean - grandMean;
            ssb += new Rational(group.Count) * diff * diff;
            foreach (var value in group)
            {
                var d = value - groupMean;
                ssw += d * d;
            }
        }

        // Degrees of freedom
        var dfBetween = k - 1;
        var dfWithin = N - k;

        // Mean squares
        var msb = ssb / new Rational(dfBetween);
        var msw = ssw / new Rational(dfWithin);
        if (msw.IsZero)
        {
            throw new ArgumentException("All groups are constant: the F statistic is undefined");
        }

        // F-statistic
        var fStatistic = msb / msw;
        Steps.AddFormula("Sums of squares", $@"SS_B = {StatSteps.Num(ssb)},\quad SS_W = {StatSteps.Num(ssw)}");
        Steps.AddFormula("Test statistic",
            $@"F = \frac{{SS_B/(k-1)}}{{SS_W/(N-k)}} = \frac{{{StatSteps.Num(ssb)}/{dfBetween}}}{{{StatSteps.Num(ssw)}/{dfWithin}}} = {StatSteps.Num(fStatistic)}", "ANOVA F statistic");

        return ConcludeRightTailed(StatisticalTest.OneWayAnova, "F", fStatistic, new FDistribution(dfBetween, dfWithin), new Rational(dfBetween), alpha, context, "F",
            "Reject null hypothesis: at least one group mean differs",
            "Fail to reject null hypothesis: all group means are equal") with
        { IsStatisticExact = true };
    }

    /// <summary>
    /// Chi-squared test for independence
    /// Tests if two categorical variables are independent
    /// </summary>
    /// <remarks>
    /// $\chi^2=\sum_{i,j}\frac{(O_{ij}-E_{ij})^2}{E_{ij}}$ with $E_{ij}=\frac{R_iC_j}{N}$ and $(r-1)(c-1)$ degrees of freedom (exact statistic).
    /// Unlike <see cref="AdvancedHypothesisTesting.ChiSquareIndependenceTest"/> it accepts rational counts and does not insist on expected counts of at least 5.
    /// </remarks>
    public static TestResult ChiSquaredTest(
        Rational[,] contingencyTable,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var rows = contingencyTable.GetLength(0);
        var cols = contingencyTable.GetLength(1);

        if (rows < 2 || cols < 2)
        {
            throw new ArgumentException("Need at least 2x2 contingency table");
        }

        using var _ = Steps.Section("Chi-squared test of independence");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{the two variables are independent} \qquad H_1:\ \text{they are dependent}");

        // Calculate row and column totals
        var rowTotals = new Rational[rows];
        var colTotals = new Rational[cols];
        Array.Fill(rowTotals, Rational.Zero);
        Array.Fill(colTotals, Rational.Zero);
        var grandTotal = Rational.Zero;

        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                rowTotals[i] += contingencyTable[i, j];
                colTotals[j] += contingencyTable[i, j];
                grandTotal += contingencyTable[i, j];
            }
        }
        if (grandTotal.IsZero)
        {
            throw new ArgumentException("Contingency table cannot be empty");
        }

        // Calculate expected frequencies and chi-squared statistic
        var chiSquared = Rational.Zero;
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                var expected = (rowTotals[i] * colTotals[j]) / grandTotal;
                if (expected > Rational.Zero)
                {
                    var diff = contingencyTable[i, j] - expected;
                    chiSquared += (diff * diff) / expected;
                }
            }
        }

        // Degrees of freedom
        var df = (rows - 1) * (cols - 1);
        Steps.AddFormula("Test statistic", $@"\chi^2 = \sum_{{i,j}}\frac{{(O_{{ij}}-E_{{ij}})^2}}{{E_{{ij}}}} = {StatSteps.Num(chiSquared)},\quad \nu = {df}", "chi-squared statistic");

        return ConcludeRightTailed(StatisticalTest.ChiSquared, "\\chi^2", chiSquared, new ChiSquaredDistribution(df), new Rational(df), alpha, context, "\\chi^2",
            "Reject null hypothesis: variables are dependent",
            "Fail to reject null hypothesis: variables are independent") with
        { IsStatisticExact = true };
    }

    /// <summary>
    /// Kolmogorov-Smirnov test
    /// Tests if sample follows a specified distribution
    /// </summary>
    /// <remarks>
    /// Statistic $D_n=\sup_x|F_n(x)-F(x)|$ (exact if the distribution function is exact). Asymptotic critical value
    /// $c_\alpha/\sqrt{n}$ with $c_\alpha=\sqrt{-\tfrac12\ln(\alpha/2)}$ ($c_{0.05}\approx1.358$, often rounded to $1.36$), asymptotic p-value
    /// $p=2\sum_{k\ge1}(-1)^{k-1}e^{-2k^2nD_n^2}$. The asymptotic law is conservative for small $n$ and assumes a fully specified distribution
    /// (no parameters estimated from the sample).
    /// </remarks>
    public static TestResult KolmogorovSmirnovTest(
        IEnumerable<Rational> sample,
        ProbabilityDistribution distribution,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var data = sample.OrderBy(x => x).ToList();
        var n = data.Count;

        if (n < 5)
        {
            throw new ArgumentException("Need at least 5 observations for KS test");
        }

        using var _ = Steps.Section("Kolmogorov-Smirnov test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{the sample comes from the given distribution} \qquad H_1:\ \text{it does not}");
        var digits = ProbabilityDistribution.DigitsOf(context);

        // Calculate maximum difference between empirical and theoretical CDF
        var dMax = Rational.Zero;
        var nn = new Rational(n);

        // one step of F_n per distinct value: compare F_n(x) with F(x) and the left limits F_n(x-) with F(x-)
        for (int i = 0, next; i < n; i = next)
        {
            var x = data[i];
            next = i + 1;
            while (next < n && data[next] == x)
            {
                next++;
            }

            var theoreticalCdf = distribution.CumulativeProbability(x, context);
            var leftLimit = distribution is DiscreteDistribution discrete
                ? theoreticalCdf - discrete.ProbabilityMass(x)
                : theoreticalCdf;
            var diff1 = Rational.Abs(new Rational(next) / nn - theoreticalCdf);
            var diff2 = Rational.Abs(new Rational(i) / nn - leftLimit);
            if (diff1 > dMax)
            {
                dMax = diff1;
            }

            if (diff2 > dMax)
            {
                dMax = diff2;
            }
        }
        Steps.AddFormula("Test statistic", $@"D_n = \sup_x |F_n(x) - F(x)| = {StatSteps.Num(dMax)}", "Kolmogorov-Smirnov statistic", approximate: !dMax.IsInteger && dMax.Denominator > 10_000);

        // Critical value c_alpha / sqrt(n) with c_alpha = sqrt(-ln(alpha/2)/2)
        var cAlpha = StatSteps.Sqrt(-RationalMath.Ln(alpha / 2, digits + 4) / 2, digits + 4);
        var criticalValue = RationalMath.Round(cAlpha / StatSteps.Sqrt(nn, digits + 4), digits);

        // Asymptotic p-value (Kolmogorov distribution)
        var pValue = KolmogorovPValue(dMax, n, digits);

        var reject = pValue < alpha;
        Steps.AddFormula("Critical value", $@"D_{{n,\alpha}} = \frac{{\sqrt{{-\tfrac12\ln(\alpha/2)}}}}{{\sqrt{{n}}}} = {StatSteps.Num(criticalValue)}", "Kolmogorov critical value", approximate: true);
        Steps.AddFormula("p-value", $@"p = {StatSteps.Decimal(pValue, 8)}", "asymptotic Kolmogorov distribution", approximate: true);
        Steps.Add(reject ? "p < α: reject H0" : "p ≥ α: do not reject H0");

        var conclusion = reject
            ? "Reject null hypothesis: sample does not follow the distribution"
            : "Fail to reject null hypothesis: sample follows the distribution";

        return new TestResult(dMax, pValue, reject, StatisticalTest.KolmogorovSmirnov, conclusion, criticalValue);
    }

    /// <summary>Asymptotic Kolmogorov p-value $2\sum_{k\ge1}(-1)^{k-1}e^{-2k^2\lambda^2}$ with $\lambda=\sqrt{n}D$.</summary>
    internal static Rational KolmogorovPValue(Rational d, int n, int digits)
    {
        var lambdaSquared = new Rational(n) * d * d;
        if (lambdaSquared < new Rational(1, 100))
        {
            return Rational.One;   // lambda < 0.1: p = 1 up to 1e-40
        }

        var eps = new Rational(System.Numerics.BigInteger.One, System.Numerics.BigInteger.Pow(10, digits + 2));
        var sum = Rational.Zero;
        for (int k = 1; k < 10_000; k++)
        {
            var term = RationalMath.Exp(-new Rational(2 * k * k) * lambdaSquared, digits + 4);
            sum += (k % 2 == 1) ? term : -term;
            if (term < eps)
            {
                break;
            }
        }
        var p = new Rational(2) * sum;
        return RationalMath.Round(StatSteps.Min(Rational.One, p), digits);
    }

    /// <summary>
    /// Mann-Whitney U test (Wilcoxon rank-sum test)
    /// Tests if two samples come from same distribution
    /// </summary>
    /// <remarks>
    /// $U=\min(U_1,U_2)$ with $U_i=R_i-\frac{n_i(n_i+1)}{2}$ (rank sums with mid-ranks for ties); under $H_0$: $E[U]=\frac{n_1n_2}{2}$,
    /// $\operatorname{Var}(U)=\frac{n_1n_2(n_1+n_2+1)}{12}$. The reported $p$ is the two-sided normal-approximation value of
    /// $z=\frac{U-E[U]}{\sqrt{\operatorname{Var}(U)}}$ (no continuity or tie correction); for exact small-sample p-values use
    /// <see cref="AdvancedHypothesisTesting.MannWhitneyUTest"/>. The statistic $U$ is exact.
    /// </remarks>
    public static TestResult MannWhitneyUTest(
        IEnumerable<Rational> sample1,
        IEnumerable<Rational> sample2,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var data1 = sample1.ToList();
        var data2 = sample2.ToList();
        var n1 = data1.Count;
        var n2 = data2.Count;

        if (n1 < 3 || n2 < 3)
        {
            throw new ArgumentException("Each sample needs at least 3 observations");
        }

        using var _ = Steps.Section("Mann-Whitney U test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{both samples come from the same distribution} \qquad H_1:\ \text{they differ in location}");

        // Combine and rank all observations (mid-ranks for ties)
        var combined = data1.Select(x => (Value: x, Group: 1))
            .Concat(data2.Select(x => (Value: x, Group: 2)))
            .ToList();
        var ranks = DescriptiveStatistics.ComputeRanks(combined.Select(c => c.Value));

        // Sum of ranks for each group
        var r1 = Rational.Zero;
        var r2 = Rational.Zero;
        for (int i = 0; i < combined.Count; i++)
        {
            if (combined[i].Group == 1)
            {
                r1 += ranks[i];
            }
            else
            {
                r2 += ranks[i];
            }
        }

        // U statistics
        var u1 = r1 - new Rational(n1) * (n1 + 1) / new Rational(2);
        var u2 = r2 - new Rational(n2) * (n2 + 1) / new Rational(2);
        var u = u1 < u2 ? u1 : u2;
        Steps.AddFormula("Rank sums and U statistics", $@"R_1 = {StatSteps.Num(r1)},\ R_2 = {StatSteps.Num(r2)},\quad U_1 = {StatSteps.Num(u1)},\ U_2 = {StatSteps.Num(u2)},\quad U = {StatSteps.Num(u)}", "Mann-Whitney U");

        // Expected value and variance under null hypothesis
        var expectedU = new Rational(n1) * n2 / new Rational(2);
        var varU = new Rational(n1) * n2 * (n1 + n2 + 1) / new Rational(12);

        // Normal approximation z = (U - E[U]) / sqrt(Var U)
        var z = (u - expectedU) / StatSteps.Sqrt(varU, ProbabilityDistribution.DigitsOf(context));
        Steps.AddFormula("Normal approximation", $@"z = \frac{{U - E[U]}}{{\sqrt{{\operatorname{{Var}}(U)}}}} = \frac{{{StatSteps.Num(u)} - {StatSteps.Num(expectedU)}}}{{\sqrt{{{StatSteps.Num(varU)}}}}} = {StatSteps.Num(z)}", "normal approximation", approximate: true);

        var normal = NormalDistribution.Standard();
        var pValue = StatSteps.Min(Rational.One, new Rational(2) * normal.SurvivalProbability(Rational.Abs(z), context));
        var critical = normal.Quantile(Rational.One - alpha / 2, context);

        var reject = pValue < alpha;
        Steps.AddFormula("Critical value", $@"z_{{1-\alpha/2}} = {StatSteps.Num(critical)}", "normal quantile", approximate: true);
        Steps.AddFormula("p-value", $@"p = {StatSteps.Decimal(pValue, 8)}", "two-sided normal tail", approximate: true);
        Steps.Add(reject ? "p < α: reject H0" : "p ≥ α: do not reject H0");
        var conclusion = reject
            ? "Reject null hypothesis: distributions differ"
            : "Fail to reject null hypothesis: distributions are similar";

        return new TestResult(u, pValue, reject, StatisticalTest.MannWhitneyU, conclusion, critical) with { IsStatisticExact = true };
    }

    /// <summary>
    /// Test of $H_0:\ \rho = 0$ (no linear correlation) with Pearson's correlation coefficient.
    /// </summary>
    /// <remarks>
    /// With $r=\frac{S_{xy}}{\sqrt{S_{xx}S_{yy}}}$ the statistic $t=r\sqrt{\frac{n-2}{1-r^2}}$ follows the Student t distribution with
    /// $n-2$ degrees of freedom if $(X,Y)$ is bivariate normal with $\rho=0$. Because $r^2=\frac{S_{xy}^2}{S_{xx}S_{yy}}$ is rational,
    /// $t^2=\frac{(n-2)S_{xy}^2}{S_{xx}S_{yy}-S_{xy}^2}$ is exact and $t$ is exact whenever $t^2$ is a rational square.
    /// Requires $n \ge 3$, non-constant data and $|r| \lt 1$.
    /// </remarks>
    public static TestResult PearsonCorrelationTest(
        IEnumerable<Rational> x,
        IEnumerable<Rational> y,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        using var _ = Steps.Section("Pearson correlation test");
        return CorrelationTTest(StatisticalTest.PearsonCorrelation, "r", x.ToList(), y.ToList(), alpha, context, alternative);
    }

    /// <summary>
    /// Test of $H_0$: no monotone association, with Spearman's rank correlation $\rho_S$.
    /// </summary>
    /// <remarks>
    /// The observations are replaced by their (mid-)ranks and the Pearson test is applied to the ranks:
    /// $t=\rho_S\sqrt{\frac{n-2}{1-\rho_S^2}}$ with $n-2$ degrees of freedom (the usual large-sample approximation; for $n \le 16$
    /// <see cref="SpearmanExactTest"/> gives the exact permutation p-value and <see cref="SpearmanEdgeworthTest"/> a more
    /// accurate approximation for any $n$).
    /// Without ties $\rho_S=1-\frac{6\sum d_i^2}{n(n^2-1)}$ with the rank differences $d_i$.
    /// </remarks>
    public static TestResult SpearmanCorrelationTest(
        IEnumerable<Rational> x,
        IEnumerable<Rational> y,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        using var _ = Steps.Section("Spearman rank correlation test");
        var xr = DescriptiveStatistics.ComputeRanks(x);
        var yr = DescriptiveStatistics.ComputeRanks(y);
        Steps.Add("Replace the observations by their ranks (ties get the mean rank)");
        return CorrelationTTest(StatisticalTest.SpearmanCorrelation, @"\rho_S", xr, yr, alpha, context, alternative);
    }

    /// <summary>Largest sample size for which <see cref="SpearmanExactTest"/> enumerates the permutation distribution.</summary>
    public const int SpearmanExactMaxN = 16;

    /// <summary>
    /// Spearman rank correlation test with the <b>exact</b> permutation distribution of $\rho_S$ (small samples, ties allowed).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Under $H_0$ (independence) every one of the $n!$ assignments of the $y$-ranks to the $x$-ranks is equally likely. With the
    /// (mid-)ranks $a_i$ of $x$ and $b_i$ of $y$ the sums $\sum a_i$, $\sum b_i$, $S_{aa}$ and $S_{bb}$ do not depend on the
    /// assignment, so $\rho_S = \frac{T - n\bar a\bar b}{\sqrt{S_{aa}S_{bb}}}$ is an increasing function of $T=\sum_i a_i b_{\pi(i)}$.
    /// The distribution of $T$ is counted exactly by dynamic programming over the subsets of already used $y$-ranks
    /// ($2^n$ subsets, each with one count array over its attainable partial sums, $n \le 16$); the p-value is a fraction with denominator $n!$:
    /// </para>
    /// <para>
    /// $p = P(T \ge t)$ for $H_1:\rho\gt 0$, $p = P(T \le t)$ for $H_1:\rho\lt 0$ and
    /// $p = P\big(|T - E T| \ge |t - E T|\big)$ with $E T = n\bar a\bar b$ for the two-sided test.
    /// Without ties $\rho_S = 1 - \frac{6\sum d_i^2}{n(n^2-1)}$ is rational; with ties it is the Pearson coefficient of the
    /// mid-ranks (accurate to <c>context.Digits</c> digits). The critical value is the smallest $|\rho_S|$ (two-sided), the
    /// smallest $\rho_S$ (greater) or the largest $\rho_S$ (less) whose exact p-value is below $\alpha$, or <c>null</c> if no
    /// outcome reaches the level.
    /// </para>
    /// </remarks>
    public static TestResult SpearmanExactTest(
        IEnumerable<Rational> x,
        IEnumerable<Rational> y,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        var a = DescriptiveStatistics.ComputeRanks(x);
        var b = DescriptiveStatistics.ComputeRanks(y);
        int n = a.Count;
        if (n != b.Count)
        {
            throw new ArgumentException("X and Y must have the same number of observations");
        }

        if (n < 3)
        {
            throw new ArgumentException("A correlation test needs at least 3 pairs");
        }

        if (n > SpearmanExactMaxN)
        {
            throw new ArgumentException($"The exact distribution is enumerated for n <= {SpearmanExactMaxN}; use SpearmanCorrelationTest");
        }

        using var _ = Steps.Section("Exact Spearman rank correlation test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ \text{{X, Y independent}} \qquad H_1:\ \rho_S {AlternativeSymbol(alternative)} 0");
        Steps.Add("Replace the observations by their ranks (ties get the mean rank)");

        // mid-ranks are multiples of 1/2: work with the integers 2a_i, 2b_i, so 4T is an integer
        var ai = a.Select(r => (long)(r * 2).Numerator).ToArray();
        var bi = b.Select(r => (long)(r * 2).Numerator).ToArray();
        long tObs = 0;
        for (int i = 0; i < n; i++)
        {
            tObs += ai[i] * bi[i];
        }

        var distribution = SpearmanPermutationDistribution(ai, bi);   // 4T -> number of permutations
        long total = 1;
        for (int k = 2; k <= n; k++)
        {
            total *= k;
        }

        var mean = DescriptiveStatistics.MeanCore(a);
        var meanB = DescriptiveStatistics.MeanCore(b);
        Rational saa = Rational.Zero, sbb = Rational.Zero;
        for (int i = 0; i < n; i++) { saa += (a[i] - mean) * (a[i] - mean); sbb += (b[i] - meanB) * (b[i] - meanB); }
        if (saa.IsZero || sbb.IsZero)
        {
            throw new ArgumentException("One variable is constant: the correlation is undefined");
        }

        var expected4 = new Rational(n) * mean * meanB * 4;               // E[4T]

        Rational Rho(long t4)
        {
            var sxy = new Rational(t4, 4) - expected4 / 4;
            var r2 = sxy * sxy / (saa * sbb);
            var root = StatSteps.Sqrt(r2, ProbabilityDistribution.DigitsOf(context));
            return sxy.IsNegative ? -root : root;
        }

        Rational PValue(long t4)
        {
            long count = 0;
            var dev = Rational.Abs(new Rational(t4) - expected4);
            foreach (var (value, ways) in distribution)
            {
                bool extreme = alternative switch
                {
                    Alternative.Greater => value >= t4,
                    Alternative.Less => value <= t4,
                    _ => Rational.Abs(new Rational(value) - expected4) >= dev,
                };
                if (extreme)
                {
                    count += ways;
                }
            }
            return new Rational(count, total);
        }

        var rho = Rho(tObs);
        var p = PValue(tObs);
        Steps.AddFormula("Rank correlation", $@"T = \sum a_i b_i = {StatSteps.Num(new Rational(tObs, 4))},\quad \rho_S = {StatSteps.Num(rho)}", "Spearman's rho");
        Steps.AddFormula("Exact p-value",
            $@"p = \frac{{\#\{{\pi:\ T_\pi \text{{ at least as extreme}}\}}}}{{{n}!}} = {StatSteps.Num(p)}", "permutation distribution of T");

        // critical value: the least extreme attainable outcome that still rejects
        Rational? critical = null;
        var values = distribution.Keys.OrderBy(v => v).ToList();
        IEnumerable<long> order = alternative switch
        {
            Alternative.Greater => values.AsEnumerable().Reverse(),
            Alternative.Less => values,
            _ => values.OrderByDescending(v => Rational.Abs(new Rational(v) - expected4)),
        };
        foreach (var v in order)
        {
            if (PValue(v) >= alpha)
            {
                break;
            }

            critical = alternative == Alternative.TwoSided ? Rational.Abs(Rho(v)) : Rho(v);
        }

        var reject = p < alpha;
        Steps.Add(reject ? "p < α: reject H0" : "p ≥ α: do not reject H0");
        return new TestResult(rho, p, reject, StatisticalTest.SpearmanExact,
            TestOutcome(reject, alternative, "the variables are monotonically associated", "no monotone association detected"),
            critical)
        {
            IsStatisticExact = rho * rho == (new Rational(tObs, 4) - expected4 / 4) * (new Rational(tObs, 4) - expected4 / 4) / (saa * sbb),
            IsPValueExact = true,
        };
    }

    /// <summary>
    /// Spearman rank correlation test for any sample size with the permutation distribution of $\rho_S$ approximated by an
    /// <b>Edgeworth expansion</b> with its exact first four moments (ties allowed).
    /// </summary>
    /// <remarks>
    /// <para>
    /// With the centred mid-ranks $c_i = a_i - \bar a$, $d_j = b_j - \bar b$ and the power sums $C_r = \sum c_i^r$, $D_r = \sum d_j^r$,
    /// the statistic $S = \sum_i c_i d_{\pi(i)} = \rho_S\sqrt{C_2 D_2}$ has under random permutation $\pi$ the exact moments
    /// $$E S = 0,\quad E S^2 = \frac{C_2 D_2}{n-1},\quad E S^3 = \frac{n\,C_3 D_3}{(n-1)(n-2)},$$
    /// $$E S^4 = \frac{n(n+1)\,C_4 D_4 - 3(n-1)\left(C_4 D_2^2 + C_2^2 D_4\right) + \frac{3(n^2-3n+3)}{n}\,C_2^2 D_2^2}{(n-1)(n-2)(n-3)}.$$
    /// With $\sigma^2 = E S^2$, the skewness $\gamma_1 = E S^3/\sigma^3$ (zero without ties) and the excess
    /// $\gamma_2 = E S^4/\sigma^4 - 3$ the distribution function is
    /// $$F(z) \approx \Phi(z) - \varphi(z)\left[\frac{\gamma_1}{6}He_2(z) + \frac{\gamma_2}{24}He_3(z) + \frac{\gamma_1^2}{72}He_5(z)\right]$$
    /// with the Hermite polynomials $He_2 = z^2-1$, $He_3 = z^3-3z$, $He_5 = z^5-10z^3+15z$. A continuity correction of half the
    /// lattice step $h$ of $S$ ($h = 1$ without ties) is applied: $P(S \ge s) \approx 1 - F\bigl((s - h/2)/\sigma\bigr)$,
    /// $P(S \le s) \approx F\bigl((s + h/2)/\sigma\bigr)$; the two-sided p-value is $P(S \ge |s|) + P(S \le -|s|)$ (at most $1$).
    /// </para>
    /// <para>
    /// The error is $O(n^{-2})$ and shrinks quickly with $n$; for $n \le$ <see cref="SpearmanExactMaxN"/>
    /// <see cref="SpearmanExactTest"/> gives the exact value. The critical value is the $\rho_S$ (two-sided: $|\rho_S|$) at which
    /// the approximate p-value equals $\alpha$ (bisection), or <c>null</c> if even $|\rho_S| = 1$ does not reach the level.
    /// The arithmetic uses <c>min(context.Digits, 20)</c> digits.
    /// </para>
    /// </remarks>
    public static TestResult SpearmanEdgeworthTest(
        IEnumerable<Rational> x,
        IEnumerable<Rational> y,
        Rational alpha = default,
        EvaluationContext? context = null,
        Alternative alternative = Alternative.TwoSided)
    {
        alpha = DefaultAlpha(alpha);
        var a = DescriptiveStatistics.ComputeRanks(x);
        var b = DescriptiveStatistics.ComputeRanks(y);
        int n = a.Count;
        if (n != b.Count)
        {
            throw new ArgumentException("X and Y must have the same number of observations");
        }

        if (n < 4)
        {
            throw new ArgumentException("The Edgeworth expansion needs at least 4 pairs");
        }

        using var _ = Steps.Section("Spearman rank correlation test (Edgeworth expansion)");
        Steps.AddFormula("Hypotheses", $@"H_0:\ \text{{X, Y independent}} \qquad H_1:\ \rho_S {AlternativeSymbol(alternative)} 0");
        Steps.Add("Replace the observations by their ranks (ties get the mean rank)");
        int digits = Math.Min(ProbabilityDistribution.DigitsOf(context), 20);
        int work = digits + 5;
        var ctx = (context ?? EvaluationContext.Empty).WithDigits(work);

        var meanA = DescriptiveStatistics.MeanCore(a);
        var meanB = DescriptiveStatistics.MeanCore(b);
        Rational c2 = Rational.Zero, c3 = Rational.Zero, c4 = Rational.Zero, d2 = Rational.Zero, d3 = Rational.Zero, d4 = Rational.Zero;
        var sObs = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            var c = a[i] - meanA;
            var d = b[i] - meanB;
            var cc = c * c;
            var dd = d * d;
            c2 += cc; c3 += cc * c; c4 += cc * cc;
            d2 += dd; d3 += dd * d; d4 += dd * dd;
            sObs += c * d;
        }
        if (c2.IsZero || d2.IsZero)
        {
            throw new ArgumentException("One variable is constant: the correlation is undefined");
        }

        var nr = new Rational(n);
        var m2 = c2 * d2 / (nr - 1);
        var m3 = nr * c3 * d3 / ((nr - 1) * (nr - 2));
        var m4 = (nr * (nr + 1) * c4 * d4 - 3 * (nr - 1) * (c4 * d2 * d2 + c2 * c2 * d4)
                  + 3 * (nr * nr - 3 * nr + 3) / nr * c2 * c2 * d2 * d2) / ((nr - 1) * (nr - 2) * (nr - 3));
        var sigma = StatSteps.Sqrt(m2, work);
        var gamma1 = RationalMath.Round(m3 / (m2 * sigma), work);
        var gamma2 = m4 / (m2 * m2) - 3;
        var scale = StatSteps.Sqrt(c2 * d2, work);                       // S = rho_S * sqrt(C2 D2)
        var step = LatticeStep(a) * LatticeStep(b);
        Steps.AddFormula("Exact permutation moments of S",
            $@"\sigma^2 = {StatSteps.Num(m2)},\quad \gamma_1 = {StatSteps.Decimal(gamma1, 6)},\quad \gamma_2 = {StatSteps.Decimal(gamma2, 6)}",
            "moments of a linear permutation statistic", approximate: !gamma1.IsZero);

        var normal = NormalDistribution.Standard();
        Rational Cdf(Rational z)
        {
            z = RationalMath.Round(z, work);
            var z2 = z * z;
            var he2 = z2 - 1;
            var he3 = z * (z2 - 3);
            var he5 = z * (z2 * z2 - 10 * z2 + 15);
            var correction = gamma1 / 6 * he2 + gamma2 / 24 * he3 + gamma1 * gamma1 / 72 * he5;
            var f = normal.CumulativeProbability(z, ctx) - normal.ProbabilityDensity(z, ctx) * correction;
            if (f.IsNegative)
            {
                return Rational.Zero;
            }

            return f > Rational.One ? Rational.One : f;
        }
        Rational Upper(Rational sv) => 1 - Cdf((sv - step / 2) / sigma);
        Rational Lower(Rational sv) => Cdf((sv + step / 2) / sigma);
        Rational PValue(Rational sv)
        {
            var value = alternative switch
            {
                Alternative.Greater => Upper(sv),
                Alternative.Less => Lower(sv),
                _ => Upper(Rational.Abs(sv)) + Lower(-Rational.Abs(sv)),
            };
            return value > Rational.One ? Rational.One : value;
        }

        var rho = RationalMath.Round(sObs / scale, digits);
        var p = RationalMath.Round(PValue(sObs), digits);
        Steps.AddFormula("Rank correlation",
            $@"S = \sum c_i d_i = {StatSteps.Num(sObs)},\quad \rho_S = \frac{{S}}{{\sqrt{{C_2 D_2}}}} = {StatSteps.Decimal(rho, 8)}",
            "Spearman's rho", approximate: true);
        Steps.AddFormula("p-value (Edgeworth expansion)",
            @"F(z) \approx \Phi(z) - \varphi(z)\left[\tfrac{\gamma_1}{6}He_2 + \tfrac{\gamma_2}{24}He_3 + \tfrac{\gamma_1^2}{72}He_5\right],\quad p = "
            + StatSteps.Decimal(p, 8), "Edgeworth expansion", approximate: true);

        // critical value: bisection for p(s) = alpha on [0, sqrt(C2 D2)] (mirrored for H1: rho < 0)
        Rational? critical = null;
        int sign = alternative == Alternative.Less ? -1 : 1;
        if (PValue(sign * scale) < alpha)
        {
            Rational low = Rational.Zero, high = scale;
            var resolution = scale / System.Numerics.BigInteger.Pow(10, digits);
            for (int iteration = 0; iteration < 200 && high - low > resolution; iteration++)
            {
                var mid = RationalMath.Round((low + high) / 2, work);
                if (PValue(sign * mid) < alpha)
                {
                    high = mid;
                }
                else
                {
                    low = mid;
                }
            }
            critical = RationalMath.Round(sign * high / scale, digits);
        }

        var reject = p < alpha;
        Steps.Add(reject ? "p < α: reject H0" : "p ≥ α: do not reject H0");
        return new TestResult(rho, p, reject, StatisticalTest.SpearmanEdgeworth,
            TestOutcome(reject, alternative, "the variables are monotonically associated", "no monotone association detected"),
            critical);
    }

    // gcd of the differences of the mid-ranks: the step of the lattice on which sum c_i d_pi(i) moves (1 without ties)
    private static Rational LatticeStep(List<Rational> ranks)
    {
        var twice = ranks.Select(r => (r * 2).Numerator).ToArray();
        System.Numerics.BigInteger g = 0;
        foreach (var v in twice)
        {
            g = System.Numerics.BigInteger.GreatestCommonDivisor(g, v - twice[0]);
        }

        return g.IsZero ? Rational.One : new Rational(g, 2);
    }

    /// <summary>
    /// Distribution of $\sum_i a_i b_{\pi(i)}$ over all permutations $\pi$: subset dynamic programming, one layer per position,
    /// with the scores reduced to $a_i = a_{\min} + g_a\alpha_i$, $b_j = b_{\min} + g_b\beta_j$ and one dense count array per
    /// subset covering only the attainable range of the partial sums.
    /// </summary>
    private static Dictionary<long, long> SpearmanPermutationDistribution(long[] a, long[] b)
    {
        int n = a.Length;
        var (alpha, aMin, ga) = ReduceScores(a);
        var (beta, bMin, gb) = ReduceScores(b);
        Array.Sort(alpha);
        long sumAlpha = alpha.Sum(), sumBeta = beta.Sum();
        long constant = n * aMin * bMin + aMin * gb * sumBeta + bMin * ga * sumAlpha, scale = ga * gb;

        int full = (1 << n) - 1;
        // attainable range [lo, hi] of sum_{i < k} alpha_i beta_{pi(i)} for the set "mask" of k used beta indices
        var lo = new long[full + 1];
        var hi = new long[full + 1];
        for (int mask = 1; mask <= full; mask++)
        {
            long ak = alpha[System.Numerics.BitOperations.PopCount((uint)mask) - 1];
            long min = long.MaxValue, max = long.MinValue;
            for (int rest = mask; rest != 0; rest &= rest - 1)
            {
                int j = System.Numerics.BitOperations.TrailingZeroCount(rest);
                int prev = mask & ~(1 << j);
                min = Math.Min(min, lo[prev] + ak * beta[j]);
                max = Math.Max(max, hi[prev] + ak * beta[j]);
            }
            lo[mask] = min;
            hi[mask] = max;
        }

        var counts = new long[full + 1][];
        counts[0] = [1];
        // layer by layer (masks with k bits in Gosper order), so only two layers are alive at a time
        for (int k = 0; k < n; k++)
        {
            for (int mask = (1 << k) - 1; mask < full; mask = NextSameBitCount(mask))
            {
                var source = counts[mask];
                if (source is null)
                {
                    continue;
                }

                long ak = alpha[k];
                for (int j = 0; j < n; j++)
                {
                    if ((mask & (1 << j)) != 0)
                    {
                        continue;
                    }

                    int target = mask | (1 << j);
                    var destination = counts[target] ??= new long[hi[target] - lo[target] + 1];
                    int shift = (int)(lo[mask] + ak * beta[j] - lo[target]);
                    var span = destination.AsSpan(shift, source.Length);
                    for (int i = 0; i < source.Length; i++)
                    {
                        span[i] += source[i];
                    }
                }
                counts[mask] = null!;   // every successor is done: free the layer as it is consumed
            }
        }

        var result = new Dictionary<long, long>();
        var last = counts[full];
        for (int i = 0; i < last.Length; i++)
        {
            if (last[i] != 0)
            {
                result[constant + scale * (lo[full] + i)] = last[i];
            }
        }

        return result;
    }

    // next larger integer with the same number of one bits (Gosper's hack); int.MaxValue after the last one
    private static int NextSameBitCount(int v)
    {
        if (v == 0)
        {
            return int.MaxValue;
        }

        int c = v & -v, r = v + c;
        return (((r ^ v) >> 2) / c) | r;
    }

    private static (long[] Reduced, long Min, long Gcd) ReduceScores(long[] v)
    {
        long min = v.Min(), g = 0;
        foreach (var x in v)
        {
            g = (long)System.Numerics.BigInteger.GreatestCommonDivisor(g, x - min);
        }

        if (g == 0)
        {
            g = 1;
        }

        return (v.Select(x => (x - min) / g).ToArray(), min, g);
    }

    private static TestResult CorrelationTTest(StatisticalTest test, string symbol, List<Rational> x, List<Rational> y,
        Rational alpha, EvaluationContext? context, Alternative alternative)
    {
        if (x.Count != y.Count)
        {
            throw new ArgumentException("X and Y must have the same number of observations");
        }

        int n = x.Count;
        if (n < 3)
        {
            throw new ArgumentException("A correlation test needs at least 3 pairs");
        }

        Steps.AddFormula("Hypotheses", $@"H_0:\ \rho = 0 \qquad H_1:\ \rho {AlternativeSymbol(alternative)} 0");
        var xm = DescriptiveStatistics.MeanCore(x);
        var ym = DescriptiveStatistics.MeanCore(y);
        Rational sxy = Rational.Zero, sxx = Rational.Zero, syy = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            var dx = x[i] - xm;
            var dy = y[i] - ym;
            sxy += dx * dy;
            sxx += dx * dx;
            syy += dy * dy;
        }
        if (sxx.IsZero || syy.IsZero)
        {
            throw new ArgumentException("One variable is constant: the correlation is undefined");
        }

        var rest = sxx * syy - sxy * sxy;
        if (rest.IsZero)
        {
            throw new ArgumentException("Perfect correlation (|r| = 1): the t statistic is infinite");
        }

        int digits = ProbabilityDistribution.DigitsOf(context);
        var r2 = sxy * sxy / (sxx * syy);
        var rAbs = StatSteps.Sqrt(r2, digits);
        var r = sxy.IsNegative ? -rAbs : rAbs;
        var t2 = new Rational(n - 2) * sxy * sxy / rest;
        var tAbs = StatSteps.Sqrt(t2, digits);
        var t = sxy.IsNegative ? -tAbs : tAbs;
        Steps.AddFormula("Correlation coefficient",
            $@"{symbol} = \frac{{S_{{xy}}}}{{\sqrt{{S_{{xx}}S_{{yy}}}}}} = \frac{{{StatSteps.Num(sxy)}}}{{\sqrt{{{StatSteps.Num(sxx)}\cdot {StatSteps.Num(syy)}}}}} = {StatSteps.Num(r)}",
            "correlation coefficient", approximate: rAbs * rAbs != r2);
        Steps.AddFormula("Test statistic",
            $@"t = {symbol}\sqrt{{\frac{{n-2}}{{1-{symbol}^2}}}},\quad t^2 = \frac{{(n-2)S_{{xy}}^2}}{{S_{{xx}}S_{{yy}}-S_{{xy}}^2}} = {StatSteps.Num(t2)},\quad t = {StatSteps.Num(t)}",
            "t statistic of a correlation", approximate: tAbs * tAbs != t2);

        var df = new Rational(n - 2);
        return ConcludeSymmetric(test, "t", t, new StudentTDistribution(n - 2), df, alternative, alpha, context, "t",
            reject => TestOutcome(reject, alternative, "the variables are correlated", "no correlation detected")) with
        { IsStatisticExact = tAbs * tAbs == t2 };
    }
}
