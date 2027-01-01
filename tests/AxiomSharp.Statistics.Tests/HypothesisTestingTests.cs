using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

// Adapted to the real API: StatisticalTests (parametric / KS / Mann-Whitney) and
// AdvancedHypothesisTesting (Wilcoxon, chi-square goodness of fit).
public class HypothesisTestingTests
{
    private static void AssertClose(double expected, Rational actual, double tol = 1e-3)
        => Assert.True(Math.Abs(actual.ToDouble() - expected) < tol, $"expected {expected}, got {actual.ToDouble()}");

    private static void AssertValidPValue(Rational p)
        => Assert.InRange(p.ToDouble(), 0.0, 1.0);

    [Fact]
    public void OneSampleTTest_ValidData_ReturnsResult()
    {
        var sample = new[] { new Rational(10), new Rational(12), new Rational(14), new Rational(11), new Rational(13) };
        var result = StatisticalTests.OneSampleTTest(sample, new Rational(10));

        Assert.Equal(StatisticalTest.OneSampleT, result.TestName);
        AssertValidPValue(result.PValue);
        Assert.True(result.TestStatistic > Rational.Zero); // mean 12 > mu0 10
    }

    [Fact]
    public void OneSampleTTest_ValidData_TestStatisticValue()
    {
        // mean 12, s^2 = 2.5, t = (12-10)/(s/sqrt(5)) = 2.8284, df = 4
        var result = StatisticalTests.OneSampleTTest(new[] { new Rational(10), new Rational(12), new Rational(14), new Rational(11), new Rational(13) }, new Rational(10));
        AssertClose(2.8284, result.TestStatistic);
    }

    [Fact]
    public void TwoSampleTTest_EqualVariances_ReturnsResult()
    {
        var result = StatisticalTests.TwoSampleTTest(new[] { new Rational(10), new Rational(12), new Rational(14) }, new[] { new Rational(8), new Rational(9), new Rational(11) }, equalVariances: true);

        Assert.Equal(StatisticalTest.TwoSampleT, result.TestName);
        AssertValidPValue(result.PValue);
        Assert.True(result.TestStatistic > Rational.Zero); // mean1 12 > mean2 28/3
    }

    [Fact]
    public void TwoSampleTTest_EqualVariances_TestStatisticValue()
    {
        // s1^2 = 4, s2^2 = 7/3, pooled = 19/6, se = sqrt(19/6 * 2/3) = 1.4530, t = (8/3)/se = 1.8353
        var result = StatisticalTests.TwoSampleTTest(new[] { new Rational(10), new Rational(12), new Rational(14) }, new[] { new Rational(8), new Rational(9), new Rational(11) }, equalVariances: true);
        AssertClose(1.8353, result.TestStatistic);
    }

    [Fact]
    public void TwoSampleTTest_UnequalVariances_UsesWelchTest()
    {
        var result = StatisticalTests.TwoSampleTTest(new[] { new Rational(10), new Rational(15), new Rational(20) }, new[] { new Rational(5), new Rational(6), new Rational(7), new Rational(8) }, equalVariances: false);

        Assert.Equal(StatisticalTest.WelchT, result.TestName);
        AssertValidPValue(result.PValue);
        Assert.True(result.TestStatistic > Rational.Zero);
    }

    [Fact]
    public void TwoSampleTTest_UnequalVariances_TestStatisticValue()
    {
        // s1^2 = 25, s2^2 = 5/3, se = sqrt(25/3 + (5/3)/4) = sqrt(8.75), t = 8.5/se = 2.8735
        var result = StatisticalTests.TwoSampleTTest(new[] { new Rational(10), new Rational(15), new Rational(20) }, new[] { new Rational(5), new Rational(6), new Rational(7), new Rational(8) }, equalVariances: false);
        AssertClose(2.8735, result.TestStatistic);
    }

    [Fact]
    public void PairedTTest_ValidPairs_ReturnsResult()
    {
        var result = StatisticalTests.PairedTTest(new[] { new Rational(10), new Rational(12), new Rational(14) }, new[] { new Rational(12), new Rational(14), new Rational(17) });

        Assert.Equal(StatisticalTest.OneSampleT, result.TestName); // paired test delegates to one-sample test on differences
        AssertValidPValue(result.PValue);
        Assert.True(result.TestStatistic < Rational.Zero); // before < after
    }

    [Fact]
    public void PairedTTest_ValidPairs_TestStatisticValue()
    {
        // d = (-2,-2,-3): mean -7/3, s^2 = 1/3, t = (-7/3)/(sqrt(1/3)/sqrt(3)) = -7, df = 2
        var result = StatisticalTests.PairedTTest(new[] { new Rational(10), new Rational(12), new Rational(14) }, new[] { new Rational(12), new Rational(14), new Rational(17) });
        AssertClose(-7.0, result.TestStatistic);
    }

    [Fact]
    public void ChiSquareGoodnessOfFit_ObservedExpected_ReturnsStatistic()
    {
        // Observed 20,30,25,25; expected uniform 25 each (p = 1/4)
        var result = AdvancedHypothesisTesting.ChiSquareGoodnessOfFit(
            new[] { 20, 30, 25, 25 },
            new[] { new Rational(1, 4), new Rational(1, 4), new Rational(1, 4), new Rational(1, 4) });

        AssertValidPValue(result.PValue);
        Assert.Equal(3, result.DegreesOfFreedom);
        // chi^2 = sum (O-E)^2/E = (25+25+0+0)/25 = 2
        Assert.Equal(new Rational(2), result.TestStatistic);
    }

    [Fact]
    public void ChiSquaredTest_ContingencyTable_ReturnsStatistic()
    {
        // 2x2 table [[10,20],[20,10]]: expected 15 everywhere, chi^2 = 4 * 25/15 = 20/3
        var table = new Rational[,] { { new Rational(10), new Rational(20) }, { new Rational(20), new Rational(10) } };
        var result = StatisticalTests.ChiSquaredTest(table);

        Assert.Equal(new Rational(20, 3), result.TestStatistic);
        AssertValidPValue(result.PValue);
    }

    [Fact]
    public void FTest_TwoSamples_ReturnsTestStatistic()
    {
        // s1^2 = 80/3 (values 1,5,9,13: mean 7, SS = 80), s2^2 = 5/2 (values 1..5) -> F = (80/3)/(5/2) = 32/3
        var result = StatisticalTests.FTest(
            new Rational[] { 1, 5, 9, 13 },
            new Rational[] { 1, 2, 3, 4, 5 });

        Assert.Equal(new Rational(32, 3), result.TestStatistic);
        Assert.Equal(new Rational(3), result.DegreesOfFreedom);
        AssertValidPValue(result.PValue);
        // F = 10.67 exceeds the upper 2.5% point F(3,4) = 9.979 of the reference distribution
        AssertClose(9.9792, result.CriticalValue!.Value, 1e-3);
        Assert.True(result.RejectNull);
    }

    [Fact]
    public void OneWayANOVA_MultipleGroups_ReturnsFStatistic()
    {
        IList<IEnumerable<Rational>> groups = new List<IEnumerable<Rational>>
        {
            new[] { new Rational(10), new Rational(12), new Rational(11) },
            new[] { new Rational(15), new Rational(16), new Rational(14) },
            new[] { new Rational(8), new Rational(9), new Rational(7) }
        };

        var result = StatisticalTests.OneWayANOVA(groups);

        // SSB = 74, SSW = 6, df = (2, 6): F = (74/2)/(6/6) = 37
        Assert.Equal(new Rational(37), result.TestStatistic);
        AssertValidPValue(result.PValue);
        Assert.True(result.RejectNull);
    }

    [Fact]
    public void ZTest_LargeSample_ReturnsTestStatistic()
    {
        // mean 102, sigma 5, n = 5: z = (102 - 100) / (5 / sqrt 5) = 2 / sqrt 5 = 0.894427
        var result = StatisticalTests.ZTest(new Rational[] { 98, 100, 102, 104, 106 }, 100, 5);
        AssertClose(2 / Math.Sqrt(5), result.TestStatistic, 1e-12);
        Assert.False(result.RejectNull);
    }

    [Fact]
    public void ProportionTest_BinomialData_ReturnsTestStatistic()
    {
        // p-hat = 0.45, se = sqrt(0.25/100) = 1/20 exactly, z = -1
        var result = StatisticalTests.ProportionTest(45, 100, new Rational(1, 2));
        Assert.Equal(new Rational(-1), result.TestStatistic);
        // two-sided p = 2 (1 - Phi(1)) = 0.317310507862914
        AssertClose(0.317310507862914, result.PValue, 1e-12);
    }

    [Fact]
    public void TwoProportionTest_TwoSamples_ReturnsTestStatistic()
    {
        var result = StatisticalTests.TwoProportionTest(40, 100, 35, 100);
        AssertClose(0.05 / Math.Sqrt(0.375 * 0.625 * 0.02), result.TestStatistic, 1e-12);
    }

    [Fact]
    public void MannWhitneyUTest_NonParametric_ReturnsUStatistic()
    {
        // Combined ranks: 5(1) 10(2) 12(3) 15(4) 18(5) 20(6) 25(7)
        // R1 = 2+4+6 = 12, U1 = 12 - 3*4/2 = 6; R2 = 16, U2 = 16 - 4*5/2 = 6; U = min = 6
        var result = StatisticalTests.MannWhitneyUTest(new[] { new Rational(10), new Rational(15), new Rational(20) }, new[] { new Rational(5), new Rational(12), new Rational(18), new Rational(25) });

        Assert.Equal(StatisticalTest.MannWhitneyU, result.TestName);
        Assert.Equal(new Rational(6), result.TestStatistic);
        AssertValidPValue(result.PValue);
    }

    [Fact]
    public void WilcoxonSignedRankTest_PairedData_ReturnsWStatistic()
    {
        // |d| = 1,1,2,2,3 -> ranks 1.5,1.5,3.5,3.5,5
        // W+ = 3.5 (2) + 5 (3) + 1.5 (1) = 10 (W- = 5); the library's small-sample branch returns W+
        var result = AdvancedHypothesisTesting.WilcoxonSignedRankTest(new[] { new Rational(2), new Rational(-1), new Rational(3), new Rational(1), new Rational(-2) }, Rational.Zero);

        AssertValidPValue(result.PValue);
        Assert.Equal(new Rational(10), result.TestStatistic);
    }

    [Fact]
    public void WilcoxonSignedRankTest_DefaultMedian_UsesZero()
    {
        var result = AdvancedHypothesisTesting.WilcoxonSignedRankTest(
            new[] { new Rational(2), new Rational(-1), new Rational(3), new Rational(1), new Rational(-2) });
        Assert.Equal(new Rational(10), result.TestStatistic);
    }

    [Fact]
    public void KolmogorovSmirnovTest_GoodnessOfFit_ReturnsDStatistic()
    {
        // Sample against U(0,1): D = 0.1
        var result = StatisticalTests.KolmogorovSmirnovTest(
            new[] { new Rational(1, 10), new Rational(3, 10), new Rational(5, 10), new Rational(7, 10), new Rational(9, 10) },
            new UniformDistribution(Rational.Zero, Rational.One));

        Assert.Equal(new Rational(1, 10), result.TestStatistic);
        AssertValidPValue(result.PValue);
    }

    [Fact]
    public void ShapiroWilkTest_NormalityTest_ReturnsTestStatistic()
    {
        // Reference: an independent implementation of the same published normal-score approximation
        // (the single-precision Fortran routine shipped with SciPy, scipy.stats.shapiro 1.18):
        // W = 0.9080491, p = 0.2678576 for these ten heights.
        var data = new Rational[] { 148, 154, 158, 160, 161, 162, 166, 170, 182, 195 };
        var result = AdvancedHypothesisTesting.ShapiroWilkTest(data);

        Assert.Equal(StatisticalTest.ShapiroWilk, result.TestName);
        AssertClose(0.9080491141243593, result.TestStatistic, 1e-5);
        AssertClose(0.26785755768238645, result.PValue, 1e-4);
        Assert.True(result.CriticalValue < result.TestStatistic); // p > 0.05: not rejected
    }
}
