using AxiomSharp.Core.Expressions;
using AxiomSharp.Statistics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/statistics.md: normality, sign, correlation and tie-corrected rank tests.</summary>
public class StatisticsTestsExamples
{
    [Fact]
    public void ShapiroWilk()
    {
        #region ShapiroWilk
        // n = 3: the coefficients are a = (-sqrt(1/2), 0, sqrt(1/2)), so W is exact
        var small = AdvancedHypothesisTesting.ShapiroWilkTest([1, 2, 4]);
        // W = ((4 - 1)^2 / 2) / (14/3) = 27/28,  p = (6/pi)(asin sqrt(W) - pi/3) ≈ 0.6369

        // n = 10: normal-score coefficients and the log-normal approximation of the p-value
        Rational[] heights = [148, 154, 158, 160, 161, 162, 166, 170, 182, 195];
        var test = AdvancedHypothesisTesting.ShapiroWilkTest(heights);
        // W ≈ 0.90805, p ≈ 0.2679 > 0.05: normality is not rejected
        Rational[] a = AdvancedHypothesisTesting.ShapiroWilkCoefficients(10);
        // a10 ≈ 0.5739, a9 ≈ 0.3291, ..., a1 = -a10; sum of squares 1
        #endregion

        Assert.Equal(new Rational(27, 28), small.TestStatistic);
        Assert.True(Math.Abs(small.PValue.ToDouble() - 0.6368868450) < 1e-9);
        Assert.True(Math.Abs(test.TestStatistic.ToDouble() - 0.9080491) < 1e-5);
        Assert.True(Math.Abs(test.PValue.ToDouble() - 0.2678576) < 1e-4);
        Assert.True(Math.Abs(a[9].ToDouble() - 0.5739) < 2e-3);
        Assert.Equal(-a[9], a[0]);
    }

    [Fact]
    public void ShapiroWilkMonteCarlo()
    {
        #region ShapiroWilkMonteCarlo
        // the null distribution of W for n = 10 by simulation: 10^6 standard normal samples, fixed seed
        var mc = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(90805.Over(100000), 10);
        // mc.PValue ≈ 0.27 ± mc.StandardError (≈ 4.4e-4); mc.Critical ≈ 0.845 is the simulated 5% point of W

        // or directly in the test, here with the original weights
        Rational[] heights = [148, 154, 158, 160, 161, 162, 166, 170, 182, 195];
        var test = AdvancedHypothesisTesting.ShapiroWilkTest(heights, exactCoefficients: true, monteCarloSamples: 200_000);
        #endregion

        Assert.True(Math.Abs(mc.PValue.ToDouble() - 0.2679) < 0.01);
        Assert.True(mc.StandardError.ToDouble() < 5e-4);
        Assert.True(Math.Abs(mc.Critical.ToDouble() - 0.845) < 4e-3);
        Assert.True(test.PValue > new Rational(5, 100));
        Assert.True(Math.Abs(test.CriticalValue.ToDouble() - 0.842) < 5e-3);
    }

    [Fact]
    public void SignTest()
    {
        #region SignTest
        // ten non-zero differences (the zero is dropped), two of them positive
        Rational[] differences = [-1, -2, -3, -4, -5, -6, -7, -8, 1, 2, 0];
        var sign = AdvancedHypothesisTesting.SignTest(differences);
        // K ~ B(10, 1/2): p = 2 P(K <= 2) = 2 (1 + 10 + 45) / 1024 = 7/64 (exact)
        #endregion

        Assert.Equal(new Rational(2), sign.TestStatistic);
        Assert.Equal(new Rational(7, 64), sign.PValue);
    }

    [Fact]
    public void CorrelationTests()
    {
        #region CorrelationTests
        Rational[] x = [1, 2, 3, 4, 5, 6, 7, 8];
        Rational[] y = [2, 1, 4, 3, 7, 8, 6, 5];

        // S_xy = 31, S_xx = S_yy = 42: r = 31/42, t^2 = 6 * 31^2 / (42^2 - 31^2) = 5766/803, df = 6
        var pearson = StatisticalTests.PearsonCorrelationTest(x, y);   // t ≈ 2.6797, p ≈ 0.0366: reject rho = 0

        // ranks of 1..6 against 1,3,2,5,4,6: rho_S = 1 - 6*4/(6*35) = 31/35, t^2 = 961/66
        var spearman = StatisticalTests.SpearmanCorrelationTest([1, 2, 3, 4, 5, 6], [1, 3, 2, 5, 4, 6]);
        #endregion

        Assert.True(Rational.Abs(pearson.TestStatistic * pearson.TestStatistic - new Rational(5766, 803)) < new Rational(1, 1_000_000_000_000));
        Assert.True(Math.Abs(pearson.PValue.ToDouble() - 0.0365527611) < 1e-9);
        Assert.True(pearson.RejectNull);
        Assert.True(Rational.Abs(spearman.TestStatistic * spearman.TestStatistic - new Rational(961, 66)) < new Rational(1, 1_000_000_000_000));
        Assert.True(Math.Abs(spearman.PValue.ToDouble() - 0.0188454810) < 1e-9);
    }

    [Fact]
    public void KruskalWallisTies()
    {
        #region KruskalWallisTies
        var kw = AdvancedHypothesisTesting.KruskalWallisTest(new Rational[][] { [1, 2, 2, 3], [2, 3, 4, 4], [4, 5, 5, 6] });
        // mid-ranks: R = 25/2, 49/2, 41 -> H = 63/8; ties 2,2,2 | 3,3 | 4,4,4 | 5,5: sum(t^3 - t) = 60
        // C = 1 - 60/(12^3 - 12) = 138/143, H* = H / C = 3003/368 ≈ 8.1603, p = exp(-H*/2) ≈ 0.0169 (2 df)
        #endregion

        Assert.Equal(new Rational(3003, 368), kw.TestStatistic);
        Assert.True(Math.Abs(kw.PValue.ToDouble() - Math.Exp(-3003.0 / 736)) < 1e-12);
    }
}
