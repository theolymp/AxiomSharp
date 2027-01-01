using System.Numerics;
using AxiomSharp.Core.Extensions;

namespace AxiomSharp.Statistics;

/// <summary>
/// Advanced hypothesis testing methods including nonparametric tests
/// </summary>
/// <remarks>
/// Rank and frequency based statistics are exact rationals. p-values are exact permutation probabilities for the Wilcoxon and
/// Mann-Whitney tests of small samples without ties, and tail probabilities of the normal or $\chi^2$ distribution otherwise
/// (accurate to <c>context.Digits</c> digits, default 30). Every test reports its calculation through <see cref="Steps"/>.
/// </remarks>
public static partial class AdvancedHypothesisTesting
{
    /// <summary>
    /// Result of a nonparametric test
    /// </summary>
    public record NonparametricTestResult(
        Rational TestStatistic,
        Rational PValue,
        StatisticalTest TestName,
        string Conclusion,
        int DegreesOfFreedom = 0,
        Rational CriticalValue = default
    )
    {
        /// <summary>The test as readable text.</summary>
        public string Description { get => _description ?? TestName.Describe(); init => _description = value; }

        private readonly string? _description;

        /// <summary>True if the p-value (and what is derived from it) comes from an approximating distribution or a
        /// simulation, not from the exact null distribution.</summary>
        public bool IsApproximate { get; init; }
    }

    private static Rational DefaultAlpha(Rational alpha) => alpha == default ? new Rational(5, 100) : alpha;

    private static void Decide(Rational p, Rational alpha, string name)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula("p-value", $@"p = {StatSteps.Decimal(p, 8)}", approximate: true);
            Steps.Add(p < alpha ? $"p < α = {alpha}: reject H0 ({name})" : $"p ≥ α = {alpha}: do not reject H0 ({name})");
        }
    }

    // sum over tie groups of t^3 - t (for tie corrections)
    private static BigInteger TieSum(IEnumerable<Rational> values)
    {
        BigInteger sum = 0;
        foreach (var g in values.GroupBy(v => v))
        {
            BigInteger t = g.Count();
            sum += t * t * t - t;
        }
        return sum;
    }

    /// <summary>
    /// Wilcoxon signed-rank test for one sample or paired data
    /// Alternative to one-sample t-test for non-normal data
    /// </summary>
    /// <remarks>
    /// $W^+=\sum_{d_i \gt 0}\operatorname{rank}(|d_i|)$ with $d_i=x_i-m_0$ (zero differences removed, ties get mid-ranks); <c>hypothesizedMedian</c> defaults to $0$.
    /// For at most 20 non-zero differences without ties the two-sided p-value is exact ($2\min(P(W^+\le w),P(W^+\ge w))$ from the
    /// distribution of subset sums of $\{1,\dots,n\}$) and the statistic returned is $W^+$; with ties (or for $n \gt 20$) the normal approximation
    /// $z=\frac{W^+-n(n+1)/4\mp\frac12}{\sqrt{n(n+1)(2n+1)/24-\frac1{48}\sum(t^3-t)}}$ (continuity and tie correction) gives the p-value,
    /// and $z$ itself is returned for $n \gt 20$.
    /// </remarks>
    public static NonparametricTestResult WilcoxonSignedRankTest(
        IEnumerable<Rational> data,
        Rational? hypothesizedMedian = null,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);
        var median = hypothesizedMedian ?? Rational.Zero;

        var dataList = data.ToList();
        if (dataList.Count < 5)
        {
            throw new ArgumentException("Wilcoxon test requires at least 5 observations");
        }

        using var _ = Steps.Section("Wilcoxon signed-rank test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ \text{{median}} = {StatSteps.Num(median)} \qquad H_1:\ \text{{median}} \ne {StatSteps.Num(median)}");

        // Calculate differences from hypothesized median
        var differences = dataList.Select(x => x - median)
            .Where(d => !d.IsZero) // Exclude zero differences
            .ToList();

        if (differences.Count == 0)
        {
            return new NonparametricTestResult(
                Rational.Zero,
                Rational.One,
                StatisticalTest.WilcoxonSignedRank,
                "All differences are zero - cannot perform test"
            );
        }

        // Rank absolute differences
        var absolute = differences.Select(Rational.Abs).ToList();
        var absRanks = DescriptiveStatistics.ComputeRanks(absolute);

        // Calculate W+ (sum of ranks for positive differences)
        var wPlus = Rational.Zero;
        for (int i = 0; i < differences.Count; i++)
        {
            if (differences[i] > Rational.Zero)
            {
                wPlus += absRanks[i];
            }
        }

        int count = differences.Count;
        var n = new Rational(count);
        Steps.AddFormula("Signed-rank statistic", $@"W^+ = \sum_{{d_i>0}} \operatorname{{rank}}(|d_i|) = {StatSteps.Num(wPlus)}\quad(n = {count})", "Wilcoxon W+");

        var tieSum = TieSum(absolute);
        if (count <= 20 && tieSum.IsZero)
        {
            // exact distribution: W+ = sum of a random subset of {1..n}
            var ways = new BigInteger[count * (count + 1) / 2 + 1];
            ways[0] = 1;
            for (int r = 1; r <= count; r++)
            {
                for (int s = ways.Length - 1; s >= r; s--)
                {
                    ways[s] += ways[s - r];
                }
            }

            var total = BigInteger.Pow(2, count);
            int w = (int)wPlus.Numerator;
            BigInteger lower = 0, upper = 0;
            for (int s = 0; s < ways.Length; s++)
            {
                if (s <= w)
                {
                    lower += ways[s];
                }

                if (s >= w)
                {
                    upper += ways[s];
                }
            }
            var p = StatSteps.Min(Rational.One, new Rational(2 * BigInteger.Min(lower, upper), total));
            Decide(p, alpha, "exact");
            return new NonparametricTestResult(
                wPlus,
                p,
                StatisticalTest.WilcoxonSignedRank,
                $"{(p < alpha ? "Reject H₀" : "Fail to reject H₀")} (exact p = {StatSteps.Decimal(p, 6)}, α = {alpha})");
        }

        var expectedW = n * (n + Rational.One) / new Rational(4);
        var varianceW = n * (n + Rational.One) * (new Rational(2) * n + Rational.One) / new Rational(24)
                        - new Rational(tieSum, 48);
        var standardError = StatSteps.Sqrt(varianceW, ProbabilityDistribution.DigitsOf(context));

        // Continuity correction
        var z = ContinuityCorrected(wPlus - expectedW) / standardError;
        Steps.AddFormula("Normal approximation", $@"z = \frac{{W^+ - n(n+1)/4 \mp \frac12}}{{\sqrt{{\operatorname{{Var}}(W^+)}}}} = {StatSteps.Num(z)}", "normal approximation", approximate: true);

        var normal = NormalDistribution.Standard();
        var pValue = StatSteps.Min(Rational.One, new Rational(2) * normal.SurvivalProbability(Rational.Abs(z), context));
        Decide(pValue, alpha, "normal approximation");
        if (count <= 20)
        {
            return new NonparametricTestResult(
                wPlus,
                pValue,
                StatisticalTest.WilcoxonSignedRank,
                $"{(pValue < alpha ? "Reject H₀" : "Fail to reject H₀")} (p = {StatSteps.Decimal(pValue, 6)} from the normal approximation with tie correction, α = {alpha})")
            { IsApproximate = true };
        }

        return new NonparametricTestResult(
            z,
            pValue,
            StatisticalTest.WilcoxonSignedRank,
            $"{(pValue < alpha ? "Reject H₀" : "Fail to reject H₀")} (p = {StatSteps.Decimal(pValue, 6)}, α = {alpha})"
        )
        { Description = "Wilcoxon Signed-Rank Test (Normal Approximation)", IsApproximate = true };
    }

    /// <summary>
    /// Mann-Whitney U test (Wilcoxon rank-sum test) for two independent samples
    /// Alternative to two-sample t-test
    /// </summary>
    /// <remarks>
    /// $U_1=R_1-\frac{n_1(n_1+1)}{2}$, $U=\min(U_1,U_2)$ with mid-ranks for ties. If both samples have at most 20 observations and there are no ties,
    /// the two-sided p-value is exact ($\min(1,2P(U\le u))$ from the distribution of rank sums of $n_1$-subsets of $\{1,\dots,n_1+n_2\}$) and $U$ is returned;
    /// with ties or larger samples the normal approximation with continuity and tie correction gives the p-value
    /// ($z$ is returned if a sample has more than 20 observations).
    /// </remarks>
    public static NonparametricTestResult MannWhitneyUTest(
        IEnumerable<Rational> sample1,
        IEnumerable<Rational> sample2,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var s1 = sample1.ToList();
        var s2 = sample2.ToList();

        if (s1.Count == 0 || s2.Count == 0)
        {
            throw new ArgumentException("Both samples must have at least one observation");
        }

        using var _ = Steps.Section("Mann-Whitney U test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{same distribution} \qquad H_1:\ \text{the distributions differ in location}");

        int n1i = s1.Count, n2i = s2.Count;
        var n1 = new Rational(n1i);
        var n2 = new Rational(n2i);

        var all = s1.Concat(s2).ToList();
        var ranks = DescriptiveStatistics.ComputeRanks(all);
        var r1 = Rational.Zero;
        for (int i = 0; i < n1i; i++)
        {
            r1 += ranks[i];
        }

        // Calculate U statistics
        var u1 = r1 - n1 * (n1 + Rational.One) / new Rational(2);
        var u2 = n1 * n2 - u1;
        var u = RationalExtensions.Min(u1, u2);
        Steps.AddFormula("U statistics", $@"R_1 = {StatSteps.Num(r1)},\quad U_1 = {StatSteps.Num(u1)},\ U_2 = {StatSteps.Num(u2)},\quad U = {StatSteps.Num(u)}", "Mann-Whitney U");

        var tieSum = TieSum(all);
        if (n1i <= 20 && n2i <= 20 && tieSum.IsZero)
        {
            // number of n1-subsets of {1..N} with rank sum s (no ties: ranks are 1..N)
            int total = n1i + n2i;
            int maxSum = n1i * (2 * total - n1i + 1) / 2;
            var ways = new BigInteger[n1i + 1][];
            for (int j = 0; j <= n1i; j++)
            {
                ways[j] = new BigInteger[maxSum + 1];
            }

            ways[0][0] = 1;
            for (int r = 1; r <= total; r++)
            {
                for (int j = Math.Min(r, n1i); j >= 1; j--)
                {
                    for (int s = maxSum; s >= r; s--)
                    {
                        ways[j][s] += ways[j - 1][s - r];
                    }
                }
            }

            int offset = n1i * (n1i + 1) / 2;               // U1 = rank sum - offset
            int uInt = (int)u.Numerator;
            BigInteger lower = 0, all2 = 0;
            for (int s = offset; s <= maxSum; s++)
            {
                all2 += ways[n1i][s];
                if (s - offset <= uInt)
                {
                    lower += ways[n1i][s];
                }
            }
            var p = StatSteps.Min(Rational.One, new Rational(2 * lower, all2));
            Decide(p, alpha, "exact");
            return new NonparametricTestResult(
                u,
                p,
                StatisticalTest.MannWhitneyU,
                $"{(p < alpha ? "Reject H₀" : "Fail to reject H₀")} (exact p = {StatSteps.Decimal(p, 6)}, α = {alpha})");
        }

        // Normal approximation with tie and continuity correction
        var nTotal = n1 + n2;
        var meanU = n1 * n2 / new Rational(2);
        var varU = n1 * n2 / new Rational(12)
                   * ((nTotal + Rational.One) - new Rational(tieSum) / (nTotal * (nTotal - Rational.One)));
        var stdU = StatSteps.Sqrt(varU, ProbabilityDistribution.DigitsOf(context));

        var z = ContinuityCorrected(u - meanU) / stdU;
        Steps.AddFormula("Normal approximation", $@"z = \frac{{U - n_1n_2/2 \pm \frac12}}{{\sqrt{{\operatorname{{Var}}(U)}}}} = {StatSteps.Num(z)}", "normal approximation", approximate: true);

        var pValue = StatSteps.Min(Rational.One, new Rational(2) * NormalDistribution.Standard().SurvivalProbability(Rational.Abs(z), context));
        Decide(pValue, alpha, "normal approximation");
        if (n1i <= 20 && n2i <= 20)
        {
            return new NonparametricTestResult(
                u,
                pValue,
                StatisticalTest.MannWhitneyU,
                $"{(pValue < alpha ? "Reject H₀" : "Fail to reject H₀")} (p = {StatSteps.Decimal(pValue, 6)} from the normal approximation with tie correction, α = {alpha})")
            { IsApproximate = true };
        }

        return new NonparametricTestResult(
            z,
            pValue,
            StatisticalTest.MannWhitneyU,
            $"{(pValue < alpha ? "Reject H₀" : "Fail to reject H₀")} (p = {StatSteps.Decimal(pValue, 6)}, α = {alpha})"
        )
        { Description = "Mann-Whitney U Test (Normal Approximation)", IsApproximate = true };
    }

    /// <summary>
    /// Kruskal-Wallis test for k independent groups
    /// Nonparametric alternative to one-way ANOVA
    /// </summary>
    /// <remarks>
    /// $H=\frac{12}{N(N+1)}\sum_j\frac{R_j^2}{n_j}-3(N+1)$ with $k-1$ degrees of freedom (mid-ranks for ties). With tie groups of sizes $t_1,t_2,\dots$
    /// the statistic is divided by $C=1-\frac{\sum(t^3-t)}{N^3-N}$ (tie correction; $C=1$ without ties). The statistic is exact;
    /// $p$ is the upper tail of the $\chi^2_{k-1}$ distribution (asymptotic).
    /// </remarks>
    public static NonparametricTestResult KruskalWallisTest(
        IEnumerable<IEnumerable<Rational>> groups,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var groupList = groups.Select(g => g.ToList()).ToList();
        if (groupList.Count < 2)
        {
            throw new ArgumentException("Need at least 2 groups");
        }

        if (groupList.Any(g => g.Count == 0))
        {
            throw new ArgumentException("All groups must have at least one observation");
        }

        using var _ = Steps.Section("Kruskal-Wallis test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{all groups have the same distribution} \qquad H_1:\ \text{at least one differs}");

        var k = new Rational(groupList.Count);
        var n = new Rational(groupList.Sum(g => g.Count));

        // Combine all observations with group labels and rank them
        var labels = groupList.SelectMany((group, i) => group.Select(_ => i)).ToList();
        var ranks = DescriptiveStatistics.ComputeRanks(groupList.SelectMany(g => g));

        // Calculate rank sums for each group
        var rankSums = new Rational[groupList.Count];
        Array.Fill(rankSums, Rational.Zero);
        for (int i = 0; i < ranks.Count; i++)
        {
            rankSums[labels[i]] += ranks[i];
        }

        // Calculate H statistic
        var h = Rational.Zero;
        for (int i = 0; i < groupList.Count; i++)
        {
            var ni = new Rational(groupList[i].Count);
            var ri = rankSums[i];
            h += (ri * ri) / ni;
        }

        h = (new Rational(12) / (n * (n + Rational.One))) * h - new Rational(3) * (n + Rational.One);

        var df = (int)(k - Rational.One).Numerator;
        Steps.AddFormula("Test statistic", $@"H = \frac{{12}}{{N(N+1)}}\sum_j \frac{{R_j^2}}{{n_j}} - 3(N+1) = {StatSteps.Num(h)},\quad \nu = {df}", "Kruskal-Wallis H");

        var tieSum = TieSum(groupList.SelectMany(g => g));
        if (!tieSum.IsZero)
        {
            var correction = Rational.One - new Rational(tieSum) / (n * n * n - n);
            if (correction.IsZero)
            {
                throw new ArgumentException("All observations are equal: the Kruskal-Wallis statistic is undefined");
            }

            h /= correction;
            Steps.AddFormula("Tie correction",
                $@"C = 1 - \frac{{\sum (t^3 - t)}}{{N^3 - N}} = {StatSteps.Num(correction)},\quad H^* = H / C = {StatSteps.Num(h)}", "tie correction");
        }

        var dist = new ChiSquaredDistribution(df);
        var pValue = dist.SurvivalProbability(h, context);
        var critical = dist.Quantile(Rational.One - alpha, context);
        Decide(pValue, alpha, "chi-squared approximation");
        var conclusion = pValue < alpha ? "Reject H₀" : "Fail to reject H₀";

        return new NonparametricTestResult(
            h,
            pValue,
            StatisticalTest.KruskalWallis,
            $"{conclusion} (H = {h}, df = {df}, p = {StatSteps.Decimal(pValue, 6)}, α = {alpha})",
            df,
            critical
        )
        { IsApproximate = true };
    }

    /// <summary>
    /// Chi-square goodness of fit test
    /// Tests if data follows a specified distribution
    /// </summary>
    /// <remarks>
    /// $\chi^2=\sum_i\frac{(O_i-E_i)^2}{E_i}$ with $E_i=Np_i$ and $k-1$ degrees of freedom; requires all $E_i \ge 5$. The statistic is exact;
    /// $p$ is the upper tail of the $\chi^2_{k-1}$ distribution and the critical value its $1-\alpha$ quantile.
    /// </remarks>
    public static NonparametricTestResult ChiSquareGoodnessOfFit(
        IEnumerable<int> observedFrequencies,
        IEnumerable<Rational> expectedProbabilities,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var observed = observedFrequencies.ToList();
        var expectedProbs = expectedProbabilities.ToList();

        if (observed.Count != expectedProbs.Count)
        {
            throw new ArgumentException("Observed frequencies and expected probabilities must have same length");
        }

        if (observed.Count == 0)
        {
            throw new ArgumentException("Must have at least one category");
        }

        var totalObserved = new Rational(observed.Sum());
        var probSum = expectedProbs.Aggregate(Rational.Zero, (acc, p) => acc + p);

        if (Rational.Abs(probSum - Rational.One) > new Rational(1, 1000))
        {
            throw new ArgumentException("Expected probabilities must sum to 1");
        }

        using var _ = Steps.Section("Chi-squared goodness-of-fit test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{the data follow the given distribution} \qquad H_1:\ \text{they do not}");

        // Calculate expected frequencies
        var expected = expectedProbs.Select(p => p * totalObserved).ToList();

        // Check minimum expected frequency requirement
        if (expected.Any(e => e < new Rational(5)))
        {
            throw new ArgumentException("All expected frequencies should be at least 5");
        }

        // Calculate chi-square statistic: Σ((Oᵢ - Eᵢ)² / Eᵢ)
        var chiSquare = Rational.Zero;
        for (int i = 0; i < observed.Count; i++)
        {
            var diff = new Rational(observed[i]) - expected[i];
            chiSquare += (diff * diff) / expected[i];
        }

        var df = observed.Count - 1; // Degrees of freedom
        Steps.AddFormula("Test statistic", $@"\chi^2 = \sum_i \frac{{(O_i-E_i)^2}}{{E_i}} = {StatSteps.Num(chiSquare)},\quad \nu = {df}", "chi-squared statistic");
        return ChiSquareResult(StatisticalTest.ChiSquareGoodnessOfFit, chiSquare, df, alpha, context);
    }

    private static NonparametricTestResult ChiSquareResult(StatisticalTest test, Rational chiSquare, int df, Rational alpha, EvaluationContext? context)
    {
        var name = test.Describe();
        var dist = new ChiSquaredDistribution(df);
        var pValue = dist.SurvivalProbability(chiSquare, context);
        var critical = dist.Quantile(Rational.One - alpha, context);
        Steps.AddFormula("Critical value", $@"\chi^2_{{1-\alpha;\,{df}}} = {StatSteps.Num(critical)}", "chi-squared quantile", approximate: true);
        Decide(pValue, alpha, "chi-squared tail");
        var conclusion = pValue < alpha ? "Reject H₀" : "Fail to reject H₀";

        return new NonparametricTestResult(
            chiSquare,
            pValue,
            test,
            $"{conclusion} (χ² = {chiSquare}, df = {df}, p = {StatSteps.Decimal(pValue, 6)}, α = {alpha})",
            df,
            critical
        )
        { IsApproximate = true };
    }

    /// <summary>
    /// Chi-square test of independence for contingency tables
    /// Tests association between categorical variables
    /// </summary>
    /// <remarks>
    /// $\chi^2=\sum_{i,j}\frac{(O_{ij}-E_{ij})^2}{E_{ij}}$, $E_{ij}=\frac{R_iC_j}{N}$, $(r-1)(c-1)$ degrees of freedom; requires all $E_{ij} \ge 5$. The statistic is exact;
    /// $p$ is the upper tail of the $\chi^2$ distribution.
    /// </remarks>
    public static NonparametricTestResult ChiSquareIndependenceTest(
        int[,] contingencyTable,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        int rows = contingencyTable.GetLength(0);
        int cols = contingencyTable.GetLength(1);

        if (rows < 2 || cols < 2)
        {
            throw new ArgumentException("Contingency table must be at least 2×2");
        }

        using var _ = Steps.Section("Chi-squared test of independence");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{the variables are independent} \qquad H_1:\ \text{they are associated}");

        // Calculate row and column totals
        var rowTotals = new int[rows];
        var colTotals = new int[cols];
        var grandTotal = 0;

        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                rowTotals[i] += contingencyTable[i, j];
                colTotals[j] += contingencyTable[i, j];
                grandTotal += contingencyTable[i, j];
            }
        }

        if (grandTotal == 0)
        {
            throw new ArgumentException("Contingency table cannot be empty");
        }

        // Calculate expected frequencies and chi-square statistic
        var chiSquare = Rational.Zero;
        var grandTotalRational = new Rational(grandTotal);

        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                var expected = (new Rational(rowTotals[i]) * new Rational(colTotals[j])) / grandTotalRational;

                if (expected < new Rational(5))
                {
                    throw new ArgumentException("All expected frequencies should be at least 5");
                }

                var observed = new Rational(contingencyTable[i, j]);
                var diff = observed - expected;
                chiSquare += (diff * diff) / expected;
            }
        }

        var df = (rows - 1) * (cols - 1);
        Steps.AddFormula("Test statistic", $@"\chi^2 = \sum_{{i,j}}\frac{{(O_{{ij}}-E_{{ij}})^2}}{{E_{{ij}}}} = {StatSteps.Num(chiSquare)},\quad \nu = {df}", "chi-squared statistic");
        return ChiSquareResult(StatisticalTest.ChiSquareIndependence, chiSquare, df, alpha, context);
    }

    /// <summary>
    /// Anderson-Darling test for normality
    /// More sensitive to tail behavior than Kolmogorov-Smirnov
    /// </summary>
    /// <remarks>
    /// The data are standardised with the sample mean and standard deviation $s$; with $z_{(1)}\le\dots\le z_{(n)}$ and the exact normal distribution function $\Phi$,
    /// $A^2=-n-\frac1n\sum_{i=1}^n(2i-1)\bigl[\ln\Phi(z_{(i)})+\ln(1-\Phi(z_{(n+1-i)}))\bigr]$, adjusted to $A^{*2}=A^2\bigl(1+\frac{0.75}{n}+\frac{2.25}{n^2}\bigr)$
    /// (parameters estimated). The critical values are the usual table values ($0.631,\,0.752,\,0.873,\,1.035$ for $\alpha=10\%,5\%,2.5\%,1\%$) and the
    /// p-value uses the standard piecewise approximation of the null distribution of $A^{*2}$ (about three correct digits).
    /// </remarks>
    public static NonparametricTestResult AndersonDarlingNormalityTest(
        IEnumerable<Rational> data,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        alpha = DefaultAlpha(alpha);

        var dataList = data.OrderBy(x => x).ToList();
        if (dataList.Count < 5)
        {
            throw new ArgumentException("Anderson-Darling test requires at least 5 observations");
        }

        using var _ = Steps.Section("Anderson-Darling normality test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{the data are normally distributed} \qquad H_1:\ \text{they are not}");

        int digits = Math.Min(ProbabilityDistribution.DigitsOf(context), 20);
        var ctx = (context ?? EvaluationContext.Empty).WithDigits(digits);
        int count = dataList.Count;
        var n = new Rational(count);
        var (variance, mean, _) = DescriptiveStatistics.VarianceCore(dataList, true);
        var stdDev = StatSteps.Sqrt(variance, digits);
        if (stdDev.IsZero)
        {
            throw new ArgumentException("All observations are equal");
        }

        // Standardize data
        var standardized = dataList.Select(x => (x - mean) / stdDev).ToList();
        var normal = NormalDistribution.Standard();

        // A² = -n - (1/n) Σ (2i-1) [ln Φ(z_i) + ln(1 - Φ(z_{n+1-i}))]
        var sum = Rational.Zero;
        for (int i = 0; i < count; i++)
        {
            // ln Φ(z) and ln(1 - Φ(z)) = ln Φ(-z)
            sum += new Rational(2 * i + 1) * (LogNormalCdf(normal, standardized[i], ctx) + LogNormalCdf(normal, -standardized[count - 1 - i], ctx));
        }
        var aSquared = -n - sum / n;
        Steps.AddFormula("Statistic A²", $@"A^2 = -n - \frac{{1}}{{n}}\sum (2i-1)[\ln\Phi(z_{{(i)}}) + \ln(1-\Phi(z_{{(n+1-i)}}))] = {StatSteps.Decimal(aSquared, 6)}", "Anderson-Darling", approximate: true);

        // Adjust for estimated parameters
        var aStar = aSquared * (Rational.One + new Rational(75, 100) / n + new Rational(225, 100) / (n * n));
        Steps.AddFormula("Adjustment for estimated parameters", $@"A^{{*2}} = A^2\left(1 + \frac{{0.75}}{{n}} + \frac{{2.25}}{{n^2}}\right) = {StatSteps.Decimal(aStar, 6)}", approximate: true);

        // Critical values for the Anderson-Darling test with estimated mean and variance
        var criticalValue = alpha <= new Rational(1, 100) ? new Rational(1035, 1000) :  // 1% level
                           alpha <= new Rational(25, 1000) ? new Rational(873, 1000) :   // 2.5% level
                           alpha <= new Rational(5, 100) ? new Rational(752, 1000) :     // 5% level
                           new Rational(631, 1000);                                      // 10% level

        var pValue = AndersonDarlingPValue(aStar);
        Steps.AddFormula("Critical value", $@"A^{{*2}}_{{\text{{crit}}}} = {StatSteps.Num(criticalValue)}", approximate: true);
        Decide(pValue, alpha, "Anderson-Darling");
        var reject = pValue < alpha;

        return new NonparametricTestResult(
            aStar,
            pValue,
            StatisticalTest.AndersonDarling,
            $"{(reject ? "Reject H₀" : "Fail to reject H₀")} (A*² = {StatSteps.Decimal(aStar, 4)}, critical = {criticalValue}, α = {alpha})",
            0,
            criticalValue
        )
        { IsApproximate = true };
    }

    // moves the difference of a statistic and its mean by 1/2 towards zero, never beyond it
    private static Rational ContinuityCorrected(Rational difference)
    {
        var half = new Rational(1, 2);
        return Rational.Abs(difference) <= half ? Rational.Zero
            : difference.IsPositive ? difference - half : difference + half;
    }

    // ln Φ(z). Far in the lower tail Φ(z) is smaller than the working precision, so the asymptotic series
    // Φ(-t) = φ(t)/t · (1 - 1/t² + 3/t⁴ - 15/t⁶ + ...) is used on the logarithmic scale.
    private static Rational LogNormalCdf(NormalDistribution normal, Rational z, EvaluationContext context)
    {
        double t = -z.ToDouble();
        if (t <= 7)
        {
            return RationalMath.Ln(normal.CumulativeProbability(z, context), context.Digits);
        }

        double series = 1, term = 1;
        for (int k = 1; 2 * k - 1 < t * t && Math.Abs(term) > 1e-17; k++)
        {
            term *= -(2 * k - 1) / (t * t);
            series += term;
        }

        return Rational.FromDouble(-t * t / 2 - Math.Log(t) - 0.5 * Math.Log(2 * Math.PI) + Math.Log(series), 1e-12);
    }

    // Piecewise approximation of the null distribution of the adjusted statistic A*² (parameters estimated).
    private static Rational AndersonDarlingPValue(Rational a)
    {
        // the last branch turns upwards again far out; from 13 on p is zero to the returned precision
        double x = Math.Min(a.ToDouble(), 13);
        double p;
        if (x >= 0.6)
        {
            p = Math.Exp(1.2937 - 5.709 * x + 0.0186 * x * x);
        }
        else if (x >= 0.34)
        {
            p = Math.Exp(0.9177 - 4.279 * x - 1.38 * x * x);
        }
        else if (x > 0.2)
        {
            p = 1 - Math.Exp(-8.318 + 42.796 * x - 59.938 * x * x);
        }
        else
        {
            p = 1 - Math.Exp(-13.436 + 101.14 * x - 223.73 * x * x);
        }

        p = Math.Clamp(p, 0.0, 1.0);
        return Rational.FromDouble(p, 1e-9);
    }

    // exact rational value of a decimal literal such as "-0.147981"
    private static Rational Dec(string text)
    {
        bool negative = text.StartsWith('-');
        if (negative)
        {
            text = text[1..];
        }

        int dot = text.IndexOf('.');
        var digits = dot < 0 ? text : text.Remove(dot, 1);
        int scale = dot < 0 ? 0 : text.Length - dot - 1;
        var value = new Rational(BigInteger.Parse(digits, System.Globalization.CultureInfo.InvariantCulture), BigInteger.Pow(10, scale));
        return negative ? -value : value;
    }

    // c0 + c1 x + c2 x^2 + ...
    private static Rational Poly(Rational x, int digits, params string[] coefficients)
    {
        var sum = Rational.Zero;
        for (int i = coefficients.Length - 1; i >= 0; i--)
        {
            sum = RationalMath.Round(sum * x + Dec(coefficients[i]), digits);
        }

        return sum;
    }

    // Polynomial corrections of the two largest coefficients (in u = 1/sqrt(n)) and the constants of the null distribution of W.
    private static readonly string[] SwA1 = ["0", "0.221157", "-0.147981", "-2.071190", "4.434685", "-2.706056"];
    private static readonly string[] SwA2 = ["0", "0.042981", "-0.293762", "-1.752461", "5.682633", "-3.582633"];
    private static readonly string[] SwGamma = ["-2.273", "0.459"];
    private static readonly string[] SwMuSmall = ["0.5440", "-0.39978", "0.025054", "-0.0006714"];
    private static readonly string[] SwSigmaSmall = ["1.3822", "-0.77857", "0.062767", "-0.0020322"];
    private static readonly string[] SwMuLarge = ["-1.5861", "-0.31082", "-0.083751", "0.0038915"];
    private static readonly string[] SwSigmaLarge = ["-0.4803", "-0.082676", "0.0030302"];

    /// <summary>
    /// Coefficients $a_1,\dots,a_n$ of the Shapiro-Wilk statistic for a sample of size $n$ (approximation of the normalised best linear
    /// unbiased weights of the normal order statistics).
    /// </summary>
    /// <remarks>
    /// The coefficients are antisymmetric, $a_{n+1-i}=-a_i$ (the middle one is $0$ for odd $n$), and $\sum a_i^2=1$.
    /// For $n=3$ they are exact: $a_3=-a_1=\sqrt{1/2}$, $a_2=0$. For $n \ge 4$ the approximate normal scores
    /// $m_i=\Phi^{-1}\!\left(\frac{i-3/8}{n+1/4}\right)$ with $M=\sum_i m_i^2$ and $u=1/\sqrt n$ give
    /// $$a_n = \frac{m_n}{\sqrt M} + 0.221157u - 0.147981u^2 - 2.071190u^3 + 4.434685u^4 - 2.706056u^5,$$
    /// for $n \gt 5$ also
    /// $$a_{n-1} = \frac{m_{n-1}}{\sqrt M} + 0.042981u - 0.293762u^2 - 1.752461u^3 + 5.682633u^4 - 3.582633u^5,$$
    /// and the remaining coefficients are $a_i = m_i/\sqrt{\varepsilon}$ with
    /// $\varepsilon=\frac{M-2m_n^2-2m_{n-1}^2}{1-2a_n^2-2a_{n-1}^2}$ ($n \gt 5$) or $\varepsilon=\frac{M-2m_n^2}{1-2a_n^2}$ ($n = 4, 5$),
    /// which makes $\sum a_i^2=1$. Accurate to <c>min(context.Digits, 20)</c> digits of the approximation (the approximation itself
    /// agrees with the exact weights to about three decimals).
    /// </remarks>
    public static Rational[] ShapiroWilkCoefficients(int n, EvaluationContext? context = null)
    {
        if (n < 3 || n > 5000)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The Shapiro-Wilk test is defined for 3 <= n <= 5000.");
        }

        int digits = Math.Min(ProbabilityDistribution.DigitsOf(context), 20);
        int work = digits + 5;
        var a = new Rational[n];
        Array.Fill(a, Rational.Zero);
        int half = n / 2;
        if (n == 3)
        {
            var r = StatSteps.Sqrt(Rational.Half, digits);
            a[2] = r;
            a[0] = -r;
            return a;
        }

        // upper normal scores m_{n+1-j}, j = 1..half (the lower ones are their negatives)
        var ctx = (context ?? EvaluationContext.Empty).WithDigits(work);
        var normal = NormalDistribution.Standard();
        var nr = new Rational(n);
        var denominator = nr + new Rational(1, 4);
        var m = new Rational[half];
        var sumSquares = Rational.Zero;
        for (int j = 0; j < half; j++)
        {
            m[j] = normal.Quantile((nr - j - new Rational(3, 8)) / denominator, ctx);
            sumSquares += 2 * m[j] * m[j];
        }
        sumSquares = RationalMath.Round(sumSquares, work);
        var rootM = StatSteps.Sqrt(sumSquares, work);
        var u = StatSteps.Sqrt(Rational.One / nr, work);

        var upper = new Rational[half];
        upper[0] = RationalMath.Round(m[0] / rootM, work) + Poly(u, work, SwA1);
        int first;
        Rational epsilon;
        if (n > 5)
        {
            upper[1] = RationalMath.Round(m[1] / rootM, work) + Poly(u, work, SwA2);
            epsilon = (sumSquares - 2 * m[0] * m[0] - 2 * m[1] * m[1]) / (1 - 2 * upper[0] * upper[0] - 2 * upper[1] * upper[1]);
            first = 2;
        }
        else
        {
            epsilon = (sumSquares - 2 * m[0] * m[0]) / (1 - 2 * upper[0] * upper[0]);
            first = 1;
        }
        var rootEpsilon = StatSteps.Sqrt(RationalMath.Round(epsilon, work), work);
        for (int j = first; j < half; j++)
        {
            upper[j] = m[j] / rootEpsilon;
        }

        for (int j = 0; j < half; j++)
        {
            var value = RationalMath.Round(upper[j], digits);
            a[n - 1 - j] = value;
            a[j] = -value;
        }
        return a;
    }

    /// <summary>Largest sample size for which <see cref="ShapiroWilkExactCoefficients"/> computes the weights from the moments of the normal order statistics.</summary>
    public const int ShapiroWilkExactMaxN = 50;

    /// <summary>
    /// The original Shapiro-Wilk weights $a = \frac{V^{-1}m}{\lVert V^{-1}m\rVert}$ from the expected values $m$ and the covariance
    /// matrix $V$ of the standard normal order statistics, computed by numerical integration ($3 \le n \le 50$).
    /// </summary>
    /// <remarks>
    /// With $\Phi$, $\varphi$ the standard normal distribution function and density,
    /// $$m_i = \frac{n!}{(i-1)!\,(n-i)!}\int_{-\infty}^{\infty} x\,\Phi(x)^{i-1}\bigl(1-\Phi(x)\bigr)^{n-i}\varphi(x)\,dx,$$
    /// $$E X_{(i)}X_{(j)} = \frac{n!}{(i-1)!\,(j-i-1)!\,(n-j)!}\iint_{x \lt y} x\,y\,\Phi(x)^{i-1}\bigl(\Phi(y)-\Phi(x)\bigr)^{j-i-1}\bigl(1-\Phi(y)\bigr)^{n-j}\varphi(x)\varphi(y)\,dx\,dy$$
    /// for $i \lt j$ (with $y = x + s$, $s \gt 0$, the region becomes a strip) and $V_{ij} = E X_{(i)}X_{(j)} - m_i m_j$. Both
    /// integrals use composite 8-point Gauss–Legendre rules on panels of width $1/4$ over $[-9, 9]$ in double precision; $Vz = m$
    /// is solved by Cholesky decomposition. The weights are antisymmetric, $\sum a_i^2 = 1$, and they are returned rounded to
    /// 12 decimals (the quadrature is accurate to about $10^{-11}$). The results are cached per $n$.
    /// </remarks>
    public static Rational[] ShapiroWilkExactCoefficients(int n)
    {
        if (n < 3 || n > ShapiroWilkExactMaxN)
        {
            throw new ArgumentOutOfRangeException(nameof(n), $"Exact Shapiro-Wilk weights are computed for 3 <= n <= {ShapiroWilkExactMaxN}.");
        }

        var (m, v) = NormalOrderStatistics.Moments(n);
        // Cholesky V = L L^T, then z = V^{-1} m
        var l = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                double sum = v[i, j];
                for (int k = 0; k < j; k++)
                {
                    sum -= l[i, k] * l[j, k];
                }

                l[i, j] = i == j ? Math.Sqrt(sum) : sum / l[j, j];
            }
        }

        var z = new double[n];
        for (int i = 0; i < n; i++)
        {
            double sum = m[i];
            for (int k = 0; k < i; k++)
            {
                sum -= l[i, k] * z[k];
            }

            z[i] = sum / l[i, i];
        }
        for (int i = n - 1; i >= 0; i--)
        {
            double sum = z[i];
            for (int k = i + 1; k < n; k++)
            {
                sum -= l[k, i] * z[k];
            }

            z[i] = sum / l[i, i];
        }
        // enforce the exact antisymmetry and normalise
        int half = n / 2;
        var upper = new double[half];
        double norm = 0;
        for (int j = 0; j < half; j++)
        {
            upper[j] = (z[n - 1 - j] - z[j]) / 2;
            norm += 2 * upper[j] * upper[j];
        }
        norm = Math.Sqrt(norm);
        var a = new Rational[n];
        Array.Fill(a, Rational.Zero);
        var scale = new System.Numerics.BigInteger(1_000_000_000_000);
        for (int j = 0; j < half; j++)
        {
            var value = new Rational(new System.Numerics.BigInteger(Math.Round(upper[j] / norm * 1e12)), scale);
            a[n - 1 - j] = value;
            a[j] = -value;
        }
        return a;
    }

    /// <summary>
    /// Shapiro-Wilk test of normality for $3 \le n \le 5000$ observations.
    /// </summary>
    /// <remarks>
    /// <para>
    /// $W=\frac{\left(\sum_{i=1}^n a_i x_{(i)}\right)^2}{\sum_{i=1}^n (x_i-\bar x)^2}$ with the ordered sample $x_{(1)}\le\dots\le x_{(n)}$ and the
    /// coefficients of <see cref="ShapiroWilkCoefficients"/>; $0 \lt W \le 1$, and small values speak against normality. For $n=3$, $W$ is exact
    /// and $p=\frac{6}{\pi}\left(\arcsin\sqrt W-\frac{\pi}{3}\right)$ is the exact null distribution.
    /// </para>
    /// <para>
    /// For $n \ge 4$ the p-value uses a normalising transformation of $1-W$: for $4 \le n \le 11$ with $\gamma=-2.273+0.459n$,
    /// $y=-\ln\bigl(\gamma-\ln(1-W)\bigr)$, $\mu=0.5440-0.39978n+0.025054n^2-0.0006714n^3$ and
    /// $\sigma=\exp(1.3822-0.77857n+0.062767n^2-0.0020322n^3)$; for $n \ge 12$ with $\ell=\ln n$, $y=\ln(1-W)$,
    /// $\mu=-1.5861-0.31082\ell-0.083751\ell^2+0.0038915\ell^3$ and $\sigma=\exp(-0.4803-0.082676\ell+0.0030302\ell^2)$.
    /// Then $p=1-\Phi\left(\frac{y-\mu}{\sigma}\right)$ (for $n \le 11$ and $\ln(1-W) \ge \gamma$ the p-value is below $10^{-99}$ and reported as $0$).
    /// The critical value is the $W$ whose p-value is $\alpha$; $H_0$ is rejected for $W$ below it. The approximation is accurate to
    /// about three decimals of $p$; the arithmetic uses <c>min(context.Digits, 20)</c> digits.
    /// </para>
    /// </remarks>
    /// <param name="data">The sample.</param>
    /// <param name="alpha">Significance level (default 0.05).</param>
    /// <param name="context">Working accuracy.</param>
    /// <param name="exactCoefficients">
    /// Use the original weights of <see cref="ShapiroWilkExactCoefficients"/> ($n \le 50$) instead of the normal-score
    /// approximation. The p-value transformation is the same in both cases.
    /// </param>
    /// <param name="monteCarloSamples">
    /// If positive, the p-value and the critical value come from this many simulated normal samples
    /// (<see cref="ShapiroWilkMonteCarloPValue"/>) instead of the normalising transformation.
    /// </param>
    public static NonparametricTestResult ShapiroWilkTest(
        IEnumerable<Rational> data,
        Rational alpha = default,
        EvaluationContext? context = null,
        bool exactCoefficients = false,
        int monteCarloSamples = 0)
    {
        alpha = DefaultAlpha(alpha);
        var x = data.OrderBy(v => v).ToList();
        int count = x.Count;
        if (count < 3 || count > 5000)
        {
            throw new ArgumentException("The Shapiro-Wilk test requires 3 to 5000 observations");
        }

        using var _ = Steps.Section("Shapiro-Wilk normality test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \text{the data are normally distributed} \qquad H_1:\ \text{they are not}");

        int digits = Math.Min(ProbabilityDistribution.DigitsOf(context), 20);
        int work = digits + 5;
        var ctx = (context ?? EvaluationContext.Empty).WithDigits(work);
        var (variance, _, _) = DescriptiveStatistics.VarianceCore(x, true);
        var ss = variance * (count - 1);
        if (ss.IsZero)
        {
            throw new ArgumentException("All observations are equal");
        }

        Steps.AddFormula("Sum of squares", $@"\sum (x_i - \bar x)^2 = {StatSteps.Num(ss)}");

        Rational w;
        if (count == 3)
        {
            // a = (-sqrt(1/2), 0, sqrt(1/2)): b^2 = (x3 - x1)^2 / 2 exactly
            var range = x[2] - x[0];
            w = range * range / (2 * ss);
            Steps.AddFormula("Statistic W (exact for n = 3)", $@"W = \frac{{(x_{{(3)}} - x_{{(1)}})^2/2}}{{\sum (x_i - \bar x)^2}} = {StatSteps.Num(w)}", "Shapiro-Wilk W");
        }
        else
        {
            if (exactCoefficients && count > ShapiroWilkExactMaxN)
            {
                throw new ArgumentException($"Exact coefficients are available for n <= {ShapiroWilkExactMaxN}");
            }

            var a = exactCoefficients ? ShapiroWilkExactCoefficients(count) : ShapiroWilkCoefficients(count, context);
            if (Steps.IsRecording)
            {
                Steps.AddFormula(exactCoefficients ? "Coefficients (from the moments of normal order statistics)" : "Coefficients (normal-score approximation)",
                    $@"a_{{{count}}} = {StatSteps.Decimal(a[count - 1])},\ a_{{{count - 1}}} = {StatSteps.Decimal(a[count - 2])},\ \dots", "Shapiro-Wilk coefficients", approximate: true);
            }

            var b = Rational.Zero;
            for (int j = 0; j < count / 2; j++)
            {
                b += a[count - 1 - j] * (x[count - 1 - j] - x[j]);
            }

            w = RationalMath.Round(b * b / ss, digits);
            if (w > Rational.One)
            {
                w = Rational.One;
            }

            Steps.AddFormula("Statistic W", $@"W = \frac{{\left(\sum_i a_i x_{{(i)}}\right)^2}}{{\sum (x_i - \bar x)^2}} = {StatSteps.Decimal(w, 8)}", "Shapiro-Wilk W", approximate: true);
        }

        Rational pValue, critical;
        if (monteCarloSamples > 0)
        {
            var mc = ShapiroWilkMonteCarloPValue(w, count, monteCarloSamples, alpha, exactCoefficients && count > 3);
            (pValue, critical) = (mc.PValue, RationalMath.Round(mc.Critical, 6));
        }
        else
        {
            (pValue, critical) = ShapiroWilkPValue(w, count, alpha, digits, work, ctx);
        }

        Steps.AddFormula("Critical value", $@"W_{{\alpha}} = {StatSteps.Decimal(critical, 6)}", "W with p-value alpha", approximate: true);
        Decide(pValue, alpha, "Shapiro-Wilk");
        var reject = pValue < alpha;
        return new NonparametricTestResult(
            w,
            pValue,
            StatisticalTest.ShapiroWilk,
            $"{(reject ? "Reject H₀" : "Fail to reject H₀")} (W = {StatSteps.Decimal(w, 4)}, p = {StatSteps.Decimal(pValue, 6)}, α = {alpha})",
            0,
            critical)
        { IsApproximate = true };
    }

    private static (Rational P, Rational Critical) ShapiroWilkPValue(Rational w, int count, Rational alpha, int digits, int work, EvaluationContext ctx)
    {
        var pi = RationalMath.Pi(work);
        if (count == 3)
        {
            // P(W <= w) = (6/pi)(asin sqrt(w) - pi/3) on [3/4, 1]
            var p3 = 6 / pi * (RationalMath.Asin(StatSteps.Sqrt(w, work), work) - pi / 3);
            if (p3.IsNegative)
            {
                p3 = Rational.Zero;
            }

            if (p3 > Rational.One)
            {
                p3 = Rational.One;
            }

            Steps.AddFormula("Exact null distribution (n = 3)", @"p = \frac{6}{\pi}\left(\arcsin\sqrt{W} - \frac{\pi}{3}\right)", "Shapiro-Wilk n = 3");
            var sine = RationalMath.Sin(pi / 3 + alpha * pi / 6, work);
            return (RationalMath.Round(p3, digits), RationalMath.Round(sine * sine, digits));
        }

        var nr = new Rational(count);
        Rational mu, sigma;
        Rational? gamma = null;
        if (count <= 11)
        {
            gamma = Poly(nr, work, SwGamma);
            mu = Poly(nr, work, SwMuSmall);
            sigma = RationalMath.Exp(Poly(nr, work, SwSigmaSmall), work);
            Steps.AddFormula("Transformation (4 ≤ n ≤ 11)",
                $@"y = -\ln\bigl(\gamma - \ln(1-W)\bigr),\ \gamma = {StatSteps.Decimal(gamma.Value, 4)},\ \mu = {StatSteps.Decimal(mu, 6)},\ \sigma = {StatSteps.Decimal(sigma, 6)}",
                "Shapiro-Wilk p-value", approximate: true);
        }
        else
        {
            var ell = RationalMath.Ln(nr, work);
            mu = Poly(ell, work, SwMuLarge);
            sigma = RationalMath.Exp(Poly(ell, work, SwSigmaLarge), work);
            Steps.AddFormula("Transformation (n ≥ 12)",
                $@"y = \ln(1-W),\ \mu = {StatSteps.Decimal(mu, 6)},\ \sigma = {StatSteps.Decimal(sigma, 6)}", "Shapiro-Wilk p-value", approximate: true);
        }

        var normal = new NormalDistribution(mu, sigma);
        // critical value: y_alpha = mu + sigma z_{1-alpha}, mapped back to W
        var yCritical = normal.Quantile(Rational.One - alpha, ctx);
        var lnCritical = gamma is { } g0 ? g0 - RationalMath.Exp(-yCritical, work) : yCritical;
        var critical = RationalMath.Round(1 - RationalMath.Exp(lnCritical, work), digits);

        if (w >= Rational.One)
        {
            return (Rational.One, critical);
        }

        var y = RationalMath.Ln(1 - w, work);
        if (gamma is { } g)
        {
            if (y >= g)
            {
                return (Rational.Zero, critical);
            }

            y = -RationalMath.Ln(g - y, work);
        }
        var p = normal.SurvivalProbability(RationalMath.Round(y, work), ctx);
        Steps.AddFormula("p-value", $@"p = 1 - \Phi\left(\frac{{y - \mu}}{{\sigma}}\right),\quad y = {StatSteps.Decimal(y, 6)}", "upper normal tail", approximate: true);
        return (RationalMath.Round(p, digits), critical);
    }

    /// <summary>
    /// Sign test for the median of one sample (or of paired differences).
    /// </summary>
    /// <remarks>
    /// The differences $d_i=x_i-m_0$ that are zero are dropped; under $H_0:\ \text{median}=m_0$ the number $K$ of positive differences among the
    /// remaining $n$ is binomial $B(n,\frac12)$. The two-sided p-value $p=\min\bigl(1,\,2\min(P(K\le k),P(K\ge k))\bigr)$ with
    /// $P(K\le k)=2^{-n}\sum_{j=0}^{k}\binom{n}{j}$ is an exact rational; the statistic returned is $k$. The critical value is the largest $c$
    /// with $2P(K \le c) \le \alpha$ ($-1$ if there is none): $H_0$ is rejected at level $\alpha$ if $\min(k, n-k) \le c$.
    /// </remarks>
    public static NonparametricTestResult SignTest(
        IEnumerable<Rational> data,
        Rational? hypothesizedMedian = null,
        Rational alpha = default)
    {
        alpha = DefaultAlpha(alpha);
        var median = hypothesizedMedian ?? Rational.Zero;
        var differences = data.Select(v => v - median).Where(d => !d.IsZero).ToList();
        if (differences.Count == 0)
        {
            throw new ArgumentException("All differences are zero - cannot perform the sign test");
        }

        using var _ = Steps.Section("Sign test");
        Steps.AddFormula("Hypotheses", $@"H_0:\ \text{{median}} = {StatSteps.Num(median)} \qquad H_1:\ \text{{median}} \ne {StatSteps.Num(median)}");
        int n = differences.Count;
        int k = differences.Count(d => d.IsPositive);
        Steps.AddFormula("Number of positive differences", $@"k = {k},\quad n = {n},\quad K \sim B\left(n, \tfrac12\right)", "sign test");

        BigInteger lower = 0, upper = 0, binomial = 1, cumulative = 0;
        var total = BigInteger.Pow(2, n);
        int criticalK = -1; // largest c with 2 P(K <= c) <= alpha
        for (int j = 0; j <= n; j++)
        {
            if (j <= k)
            {
                lower += binomial;
            }

            if (j >= k)
            {
                upper += binomial;
            }

            cumulative += binomial;
            if (new Rational(2 * cumulative, total) <= alpha)
            {
                criticalK = j;
            }

            binomial = binomial * (n - j) / (j + 1);
        }
        var p = StatSteps.Min(Rational.One, new Rational(2 * BigInteger.Min(lower, upper), total));
        Steps.AddFormula("Exact p-value", $@"p = \min\bigl(1,\ 2\min(P(K \le k), P(K \ge k))\bigr) = {StatSteps.Num(p)}", "binomial tail");
        Decide(p, alpha, "exact binomial");
        return new NonparametricTestResult(
            new Rational(k),
            p,
            StatisticalTest.Sign,
            $"{(p < alpha ? "Reject H₀" : "Fail to reject H₀")} (k = {k}, n = {n}, exact p = {StatSteps.Decimal(p, 6)}, α = {alpha})",
            0,
            new Rational(criticalK));
    }
}
