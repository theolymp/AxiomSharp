using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

/// <summary>
/// Hypothesis tests (statistic, p-value, critical value), descriptive statistics with roots, regression,
/// confidence intervals and recorded steps. References from closed forms or independent computations.
/// </summary>
public class InferenceTests
{
    private static readonly Rational Tight = Rational.Parse("1/1000000000000000000000000000"); // 1e-27

    private static void AssertWithin(Rational expected, Rational actual, Rational? tolerance = null)
        => Assert.True(Rational.Abs(expected - actual) < (tolerance ?? Tight),
            $"expected {expected.ToDouble():R}, got {actual.ToDouble():R}");

    private static void AssertClose(double expected, Rational actual, double tol = 1e-12)
        => Assert.True(Math.Abs(actual.ToDouble() - expected) < tol, $"expected {expected:R}, got {actual.ToDouble():R}");

    // ---- descriptive statistics ----

    private static readonly Rational[] Sample = [2, 4, 4, 4, 5, 5, 7, 9];

    [Fact]
    public void StandardDeviation_IsExactWhenVarianceIsASquare()
    {
        Assert.Equal(new Rational(2), DescriptiveStatistics.StandardDeviation(Sample, sample: false));  // population variance 4
        // sample variance 32/7: not a rational square
        AssertClose(Math.Sqrt(32.0 / 7), DescriptiveStatistics.StandardDeviation(Sample));
        AssertWithin(RationalMath.Sqrt(new Rational(32, 7), 40), DescriptiveStatistics.StandardDeviation(Sample, true, EvaluationContext.Empty.WithDigits(40)),
            Rational.Parse("1/10000000000000000000000000000000000000"));
    }

    [Fact]
    public void GeometricMean_IsTheNthRootOfTheProduct()
    {
        Assert.Equal(new Rational(2), DescriptiveStatistics.GeometricMean(new Rational[] { 1, 2, 4 }));
        Assert.Equal(new Rational(4), DescriptiveStatistics.GeometricMean(new Rational[] { 2, 8 }));
        AssertClose(Math.Pow(2 * 3 * 7, 1.0 / 3), DescriptiveStatistics.GeometricMean(new Rational[] { 2, 3, 7 }));
    }

    [Fact]
    public void Skewness_UsesSigmaCubed()
    {
        // {1, 1, 4}: m2 = 2, m3 = 2, g1 = 2 / 2^(3/2) = 1/sqrt 2
        AssertClose(1 / Math.Sqrt(2), DescriptiveStatistics.Skewness(new Rational[] { 1, 1, 4 }));
        Assert.Equal(Rational.Zero, DescriptiveStatistics.Skewness(new Rational[] { 1, 2, 3 }));
        // Sample: central moments m2 = 4, m3 = 42/8 = 21/4, sigma^3 = 8  ->  g1 = 21/32 (exact)
        Assert.Equal(new Rational(21, 32), DescriptiveStatistics.Skewness(Sample));
    }

    [Fact]
    public void Correlation_IsExactForPerfectAndSquareCases()
    {
        Assert.Equal(Rational.One, DescriptiveStatistics.Correlation(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 2, 4, 6, 8 }));
        Assert.Equal(Rational.NegativeOne, DescriptiveStatistics.Correlation(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 8, 6, 4, 2 }));
        // Sxx = Syy = 5, Sxy = 3  ->  r = 3/5
        Assert.Equal(new Rational(3, 5), DescriptiveStatistics.Correlation(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 2, 1, 4, 3 }));
        // a constant sample has S_yy = 0, so r = S_xy / sqrt(S_xx * 0) is undefined
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Correlation(new Rational[] { 1, 2, 3 }, new Rational[] { 5, 5, 5 }));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.SpearmanCorrelation(new Rational[] { 5, 5, 5 }, new Rational[] { 1, 2, 3 }));
    }

    [Fact]
    public void Spearman_UsesMidRanks()
    {
        // monotone relation: rho = 1 although r < 1
        Assert.Equal(Rational.One, DescriptiveStatistics.SpearmanCorrelation(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 1, 4, 9, 100 }));
        Assert.Equal(new Rational(3, 5), DescriptiveStatistics.SpearmanCorrelation(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 2, 1, 4, 3 }));
    }

    [Fact]
    public void ZScoresAndCoefficientOfVariation_UseTheStandardDeviation()
    {
        var z = DescriptiveStatistics.ZScores(Sample);
        AssertClose(4 / Math.Sqrt(32.0 / 7), z[7]);                     // (9 - 5) / s
        AssertClose(Math.Sqrt(32.0 / 7) / 5, DescriptiveStatistics.CoefficientOfVariation(Sample));
        // z-scores have mean 0 and sample variance 1
        var tol = Rational.Parse("1/10000000000000000000000000");
        Assert.True(Rational.Abs(DescriptiveStatistics.Mean(z)) < tol);
        Assert.True(Rational.Abs(DescriptiveStatistics.Variance(z) - 1) < tol);
    }

    [Fact]
    public async Task AsyncVariants_MatchTheSynchronousOnes()
    {
        Assert.Equal(DescriptiveStatistics.StandardDeviation(Sample), await DescriptiveStatistics.StandardDeviationAsync(Sample));
        Assert.Equal(DescriptiveStatistics.Skewness(new Rational[] { 1, 1, 4 }), await DescriptiveStatistics.SkewnessAsync(new Rational[] { 1, 1, 4 }));
        Assert.Equal(new Rational(3, 5), await DescriptiveStatistics.CorrelationAsync(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 2, 1, 4, 3 }));
    }

    // ---- t tests ----

    [Fact]
    public void OneSampleTTest_StatisticPValueAndCriticalValue()
    {
        // mean 12, s^2 = 5/2, se = sqrt(1/2), t = 2 sqrt 2, df = 4
        var result = StatisticalTests.OneSampleTTest(new Rational[] { 10, 12, 14, 11, 13 }, 10);
        AssertClose(2 * Math.Sqrt(2), result.TestStatistic);
        Assert.Equal(new Rational(4), result.DegreesOfFreedom);
        // closed form of the t(4) distribution function: F(t) = 1/2 + 3/8 u (1 - u^2/12), u = t / sqrt(1 + t^2/4)
        double t = 2 * Math.Sqrt(2), u = t / Math.Sqrt(1 + t * t / 4);
        double p = 2 * (1 - (0.5 + 3.0 / 8 * u * (1 - u * u / 12)));
        AssertClose(p, result.PValue);
        AssertClose(2.7764451051977987, result.CriticalValue!.Value);
        Assert.True(result.RejectNull);                                     // |t| = 2.83 > 2.776
    }

    [Fact]
    public void OneSampleTTest_OneSidedAlternatives()
    {
        var data = new Rational[] { 10, 12, 14, 11, 13 };
        var two = StatisticalTests.OneSampleTTest(data, 10);
        var greater = StatisticalTests.OneSampleTTest(data, 10, alternative: Alternative.Greater);
        var less = StatisticalTests.OneSampleTTest(data, 10, alternative: Alternative.Less);
        AssertWithin(two.PValue / 2, greater.PValue);
        AssertWithin(Rational.One - greater.PValue, less.PValue);
        AssertClose(2.1318467863266499, greater.CriticalValue!.Value);       // t(0.95; 4)
    }

    [Fact]
    public void TwoSampleTTest_PooledAndWelch_ExactStatistics()
    {
        // pooled: s_p^2 = 19/6, se^2 = 19/9, t = (8/3) / (sqrt 19 / 3) = 8 / sqrt 19, df = 4
        var pooled = StatisticalTests.TwoSampleTTest(new Rational[] { 10, 12, 14 }, new Rational[] { 8, 9, 11 });
        AssertClose(8 / Math.Sqrt(19), pooled.TestStatistic);
        Assert.Equal(new Rational(4), pooled.DegreesOfFreedom);

        // Welch: se^2 = 35/4, t = 8.5 / sqrt(8.75); nu = (35/4)^2 / ((25/3)^2/2 + (5/12)^2/3) from first principles
        var welch = StatisticalTests.TwoSampleTTest(new Rational[] { 10, 15, 20 }, new Rational[] { 5, 6, 7, 8 }, equalVariances: false);
        AssertClose(8.5 / Math.Sqrt(8.75), welch.TestStatistic);
        double v1 = 25.0 / 3, v2 = (5.0 / 3) / 4;
        double nu = Math.Pow(v1 + v2, 2) / (v1 * v1 / 2 + v2 * v2 / 3);
        AssertClose(nu, welch.DegreesOfFreedom!.Value);
        // p-value uses the fractional df: compare with the distribution directly
        var expected = 2 * new StudentTDistribution(welch.DegreesOfFreedom!.Value).SurvivalProbability(Rational.Abs(welch.TestStatistic));
        AssertWithin(expected, welch.PValue);
    }

    [Fact]
    public void PairedTTest_UsesDifferencesAndSign()
    {
        // d = (-2, -2, -3): mean -7/3, s^2 = 1/3, t = -7, df = 2; t(2): F(t) = 1/2 + t / (2 sqrt(2 + t^2))
        var result = StatisticalTests.PairedTTest(new Rational[] { 10, 12, 14 }, new Rational[] { 12, 14, 17 });
        Assert.Equal(new Rational(-7), result.TestStatistic);
        AssertClose(1 - 7 / Math.Sqrt(2 + 49), result.PValue);
    }

    // ---- other tests ----

    [Fact]
    public void ProportionAndZTests_ExactPValues()
    {
        var z = StatisticalTests.ZTest(new Rational[] { 98, 100, 102, 104, 106 }, 100, 5);
        // p = erfc(z / sqrt 2) with z = 2 / sqrt 5: z^2 / 2 = 2/5
        AssertClose(0.37109336952269756 /* = P(chi2_1 > 0.8) */, z.PValue, 1e-12);
        var proportion = StatisticalTests.ProportionTest(60, 100, new Rational(1, 2));
        Assert.Equal(new Rational(2), proportion.TestStatistic);                       // 0.1 / 0.05
        AssertClose(0.04550026389635842, proportion.PValue);                           // erfc(sqrt 2)
        Assert.True(proportion.RejectNull);
        AssertClose(1.959963984540054, proportion.CriticalValue!.Value);
    }

    [Fact]
    public void Anova_PValueIsExactForTwoNumeratorDegreesOfFreedom()
    {
        // F = 37 with (2, 6) degrees of freedom: P(F > x) = (1 + x/3)^-3 = (40/3)^-3 = 27/64000
        var groups = new List<IEnumerable<Rational>>
        {
            new Rational[] { 10, 12, 11 }, new Rational[] { 15, 16, 14 }, new Rational[] { 8, 9, 7 },
        };
        var result = StatisticalTests.OneWayANOVA(groups);
        Assert.Equal(new Rational(37), result.TestStatistic);
        AssertWithin(new Rational(27, 64000), result.PValue);
        AssertClose(5.143252849784718, result.CriticalValue!.Value, 1e-11);              // 3 (20^(1/3) - 1)
    }

    [Fact]
    public void ChiSquaredTests_PValues()
    {
        // [[20,30],[30,20]]: chi^2 = 4, df = 1, p = erfc(sqrt 2)
        var advanced = AdvancedHypothesisTesting.ChiSquareIndependenceTest(new[,] { { 20, 30 }, { 30, 20 } });
        AssertClose(0.04550026389635842, advanced.PValue);
        AssertClose(3.841458820694124, advanced.CriticalValue);
        Assert.Contains("Reject", advanced.Conclusion);

        // the Rational[,] variant works (it used to throw) and agrees
        var table = new Rational[,] { { 20, 30 }, { 30, 20 } };
        var basic = StatisticalTests.ChiSquaredTest(table);
        Assert.Equal(new Rational(4), basic.TestStatistic);
        AssertWithin(advanced.PValue, basic.PValue);
        Assert.True(basic.RejectNull);

        // goodness of fit: chi^2 = 2, df = 3 -> p = 0.5724067044708798
        var fit = AdvancedHypothesisTesting.ChiSquareGoodnessOfFit([20, 30, 25, 25], [new Rational(1, 4), new Rational(1, 4), new Rational(1, 4), new Rational(1, 4)]);
        AssertClose(0.5724067044708798, fit.PValue);
    }

    [Fact]
    public void KolmogorovSmirnov_CriticalValueScalesWithSquareRootOfN()
    {
        var uniform = new UniformDistribution(Rational.Zero, Rational.One);
        var sample = new Rational[] { new Rational(1, 10), new Rational(3, 10), new Rational(5, 10), new Rational(7, 10), new Rational(9, 10) };
        var result = StatisticalTests.KolmogorovSmirnovTest(sample, uniform);
        Assert.Equal(new Rational(1, 10), result.TestStatistic);
        // c_alpha / sqrt n with c_0.05 = sqrt(-ln(0.025) / 2) = 1.3581; the old formula gave 1.36 / 5 = 0.272
        AssertClose(Math.Sqrt(-Math.Log(0.025) / 2) / Math.Sqrt(5), result.CriticalValue!.Value, 1e-12);
        Assert.InRange(result.CriticalValue!.Value.ToDouble(), 1.358 / Math.Sqrt(5) - 1e-3, 1.36 / Math.Sqrt(5) + 1e-3);
        Assert.False(result.RejectNull);
        Assert.True(result.PValue > new Rational(99, 100));

        // 100 observations at a large distance: D = 0.2 > 1.358 / 10 -> reject; p = 2 sum (-1)^(k-1) exp(-2 k^2 * 100 * 0.04)
        var n100 = Enumerable.Range(1, 100).Select(i => new Rational(i, 100) * new Rational(4, 5)).ToArray();
        var far = StatisticalTests.KolmogorovSmirnovTest(n100, uniform);
        AssertClose(0.2, far.TestStatistic);
        double p = 0;
        for (int k = 1; k < 50; k++)
        {
            p += 2 * (k % 2 == 1 ? 1 : -1) * Math.Exp(-2 * k * k * 4.0);
        }

        AssertClose(p, far.PValue, 1e-12);
        Assert.True(far.RejectNull);
    }

    [Fact]
    public void KolmogorovSmirnov_WorksWithNormalDistribution()
    {
        // quantiles of N(0,1) at (i - 1/2)/n fit the distribution very well
        var normal = NormalDistribution.Standard();
        var sample = Enumerable.Range(1, 10).Select(i => normal.Quantile(new Rational(2 * i - 1, 20), EvaluationContext.Empty.WithDigits(15))).ToArray();
        var result = StatisticalTests.KolmogorovSmirnovTest(sample, normal, context: EvaluationContext.Empty.WithDigits(15));
        AssertClose(0.05, result.TestStatistic, 1e-10);
        Assert.False(result.RejectNull);
    }

    [Fact]
    public void MannWhitney_NormalApproximationAndExactVariants()
    {
        var low = new Rational[] { 1, 2, 3 };
        var high = new Rational[] { 4, 5, 6, 7 };
        // U = 0, E[U] = 6, Var = 3*4*8/12 = 8, z = -6/sqrt 8 -> p = erfc(1.5)
        var approx = StatisticalTests.MannWhitneyUTest(low, high);
        Assert.Equal(Rational.Zero, approx.TestStatistic);
        AssertClose(0.033894853524689274, approx.PValue);

        // exact: P(U <= 0) = 1 / C(7,3) = 1/35, two-sided 2/35
        var exact = AdvancedHypothesisTesting.MannWhitneyUTest(low, high);
        Assert.Equal(Rational.Zero, exact.TestStatistic);
        Assert.Equal(new Rational(2, 35), exact.PValue);
    }

    [Fact]
    public void Wilcoxon_ExactAndDefaultMedian()
    {
        // all five differences positive: W+ = 15, P(W+ >= 15) = 1/32, two-sided p = 1/16
        var result = AdvancedHypothesisTesting.WilcoxonSignedRankTest(new Rational[] { 1, 2, 3, 4, 5 });
        Assert.Equal(new Rational(15), result.TestStatistic);
        Assert.Equal(new Rational(1, 16), result.PValue);

        // W+ = 11 for {1,-2,3,4,5}: sums of subsets of {1..5} >= 11: count = 5 ({5,4,3}... computed by brute force below)
        var data = new Rational[] { 1, -2, 3, 4, 5 };
        int w = 1 + 3 + 4 + 5, countLow = 0, countHigh = 0;
        for (int mask = 0; mask < 32; mask++)
        {
            int sum = Enumerable.Range(0, 5).Where(b => (mask & (1 << b)) != 0).Sum(b => b + 1);
            if (sum <= w)
            {
                countLow++;
            }

            if (sum >= w)
            {
                countHigh++;
            }
        }
        var mixed = AdvancedHypothesisTesting.WilcoxonSignedRankTest(data);
        Assert.Equal(new Rational(w), mixed.TestStatistic);
        Assert.Equal(new Rational(2 * Math.Min(countLow, countHigh), 32), mixed.PValue);
    }

    [Fact]
    public void KruskalWallis_UsesChiSquaredTail()
    {
        // groups {1,2,3}, {4,5,6}, {7,8,9}: R = 6, 15, 24; H = 12/90 * (12 + 75 + 192) - 30 = 7.2, df 2, p = exp(-3.6)
        var result = AdvancedHypothesisTesting.KruskalWallisTest(new Rational[][] { [1, 2, 3], [4, 5, 6], [7, 8, 9] });
        Assert.Equal(new Rational(36, 5), result.TestStatistic);
        AssertClose(Math.Exp(-3.6), result.PValue);
        AssertClose(5.991464547107979, result.CriticalValue);
    }

    [Fact]
    public void AndersonDarling_DistinguishesNormalFromSkewedData()
    {
        var normal = NormalDistribution.Standard();
        var ctx = EvaluationContext.Empty.WithDigits(15);
        var nearlyNormal = Enumerable.Range(1, 15).Select(i => normal.Quantile(new Rational(2 * i - 1, 30), ctx)).ToArray();
        var fit = AdvancedHypothesisTesting.AndersonDarlingNormalityTest(nearlyNormal);
        Assert.True(fit.TestStatistic < new Rational(1, 4));
        Assert.True(fit.PValue > new Rational(5, 10));

        Rational[] skewed = [1, 1, 1, 2, 2, 3, 4, 8, 20, 60];
        var bad = AdvancedHypothesisTesting.AndersonDarlingNormalityTest(skewed);
        Assert.Contains("Reject", bad.Conclusion);
        Assert.True(bad.PValue < new Rational(1, 100));
    }

    // ---- regression, intervals ----

    [Fact]
    public void SimpleRegression_ExactCoefficientsAndFit()
    {
        var result = Regression.Simple(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 2, 3, 5, 4 });
        Assert.Equal([new Rational(3, 2), new Rational(4, 5)], result.Coefficients);   // a = 3.5 - 0.8*2.5, b = 4/5
        Assert.Equal(new Rational(9, 5), result.ResidualSumOfSquares);                 // 1.8
        Assert.Equal(new Rational(5), result.TotalSumOfSquares);
        Assert.Equal(new Rational(16, 25), result.RSquared);                           // 0.64
        Assert.Equal(2, result.DegreesOfFreedom);
        Assert.Equal(new Rational(9, 10), result.ResidualVariance);
        Assert.Equal(new Rational(47, 10), result.Predict(4));
        // se(b) = sqrt(s^2 / Sxx) = sqrt(0.9/5)
        AssertClose(Math.Sqrt(0.18), result.StandardErrors[1]);
        AssertClose(0.8 / Math.Sqrt(0.18), result.TStatistics[1]);
        Assert.InRange(result.PValues[1].ToDouble(), 0.0, 1.0);
        // t(2) closed form for the slope test
        double t = 0.8 / Math.Sqrt(0.18);
        AssertClose(1 - t / Math.Sqrt(2 + t * t), result.PValues[1]);
    }

    [Fact]
    public void MultipleRegression_RecoversAnExactLinearModel()
    {
        // y = 1 + 2 x1 + 3 x2 on non-collinear points: exact fit, R^2 = 1
        var x = new Rational[,] { { 1, 0 }, { 0, 1 }, { 2, 1 }, { 1, 3 }, { 3, 2 } };
        var y = Enumerable.Range(0, 5).Select(i => 1 + 2 * x[i, 0] + 3 * x[i, 1]).ToArray();
        var result = Regression.Multiple(x, y);
        Assert.Equal([new Rational(1), new Rational(2), new Rational(3)], result.Coefficients);
        Assert.Equal(Rational.Zero, result.ResidualSumOfSquares);
        Assert.Equal(Rational.One, result.RSquared);
        Assert.Equal(new Rational(1 + 2 * 5 + 3 * 7), result.Predict(5, 7));
    }

    [Fact]
    public void PolynomialRegression_FitsAParabolaExactly()
    {
        Rational[] xs = [-2, -1, 0, 1, 2, 3];
        var ys = xs.Select(v => 3 - 2 * v + 5 * v * v).ToArray();
        var result = Regression.Polynomial(xs, ys, 2);
        Assert.Equal([new Rational(3), new Rational(-2), new Rational(5)], result.Coefficients);
    }

    [Fact]
    public void Regression_RejectsLinearlyDependentPredictors()
    {
        var x = new Rational[,] { { 1, 2 }, { 2, 4 }, { 3, 6 }, { 4, 8 } };
        Assert.Throws<ArgumentException>(() => Regression.Multiple(x, new Rational[] { 1, 2, 3, 5 }));
    }

    [Fact]
    public void ConfidenceIntervals_UseTheExactQuantiles()
    {
        var mean = ConfidenceIntervals.Mean(new Rational[] { 10, 12, 14, 11, 13 });
        double margin = 2.7764451051977987 * Math.Sqrt(0.5);
        AssertClose(12 - margin, mean.Lower);
        AssertClose(12 + margin, mean.Upper);
        Assert.True(mean.Contains(12));

        var known = ConfidenceIntervals.MeanKnownSigma(new Rational[] { 98, 100, 102, 104, 106 }, 5);
        AssertClose(102 - 1.959963984540054 * 5 / Math.Sqrt(5), known.Lower);

        // Wilson interval for 8 of 10 at 95%
        var wilson = ConfidenceIntervals.ProportionWilson(8, 10);
        double z = 1.959963984540054, n = 10, ph = 0.8;
        double centre = ph + z * z / (2 * n), half = z * Math.Sqrt(ph * (1 - ph) / n + z * z / (4 * n * n)), den = 1 + z * z / n;
        AssertClose((centre - half) / den, wilson.Lower);
        AssertClose((centre + half) / den, wilson.Upper);

        var variance = ConfidenceIntervals.Variance(new Rational[] { 10, 12, 14, 11, 13 });          // s^2 = 5/2, chi2(4): 0.4844, 11.1433
        AssertClose(4 * 2.5 / 11.143286781877802, variance.Lower, 1e-9);
        AssertClose(4 * 2.5 / 0.48441855708793, variance.Upper, 1e-9);
    }

    [Fact]
    public void BayesianCredibleIntervals_AreExactPosteriorQuantiles()
    {
        var posterior = BayesianInference.BetaBinomialConjugate(1, 1, 7, 10);       // Beta(8, 4)
        var beta = new BetaDistribution(8, 4);
        AssertWithin(Rational.One * new Rational(25, 1000), beta.CumulativeProbability(posterior.CredibleIntervalLower), Rational.Parse("1/100000000000000000000"));
        AssertWithin(Rational.One * new Rational(975, 1000), beta.CumulativeProbability(posterior.CredibleIntervalUpper), Rational.Parse("1/100000000000000000000"));

        var gamma = BayesianInference.GammaPoissonConjugate(1, 1, [2, 3, 4]);
        Assert.True(gamma.CredibleIntervalLower > Rational.Zero && gamma.CredibleIntervalLower < gamma.PosteriorMean && gamma.PosteriorMean < gamma.CredibleIntervalUpper);

        var normal = BayesianInference.NormalNormalConjugate(0, 4, new Rational[] { 1, 2, 3 }, 2);
        Assert.True(normal.CredibleIntervalLower < normal.PosteriorMean && normal.PosteriorMean < normal.CredibleIntervalUpper);
    }

    // ---- steps ----

    [Fact]
    public void Steps_AreRecordedForTestsStatisticsAndRegression()
    {
        var test = Steps.Capture(() => StatisticalTests.OneSampleTTest(new Rational[] { 10, 12, 14, 11, 13 }, 10));
        var text = test.Steps.ToString();
        Assert.Contains("Hypotheses", text);
        Assert.Contains("Test statistic", text);
        Assert.Contains("critical value", text);
        Assert.Contains("p-value", text);
        Assert.True(test.Steps.Count >= 6);

        var sd = Steps.Capture(() => DescriptiveStatistics.StandardDeviation(Sample, false));
        Assert.Contains("standard deviation", sd.Steps.ToString());

        var fit = Steps.Capture(() => Regression.Simple(new Rational[] { 1, 2, 3, 4 }, new Rational[] { 2, 3, 5, 4 }));
        Assert.Contains("Normal equations", fit.Steps.ToString());
        Assert.Contains("pmatrix", fit.Steps.ToLatex());
    }
}
