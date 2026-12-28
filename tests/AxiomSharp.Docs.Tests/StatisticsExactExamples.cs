using AxiomSharp.Statistics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/statistics.md: exact small-sample tests and time-series estimation.</summary>
public class StatisticsExactExamples
{
    [Fact]
    public void ExactSmallSampleTests()
    {
        #region ExactSmallSampleTests
        var fisher = ExactTests.Fisher(new[,] { { 3, 1 }, { 1, 3 } });              // p = 17/35

        Rational[] x = [1, 2, 2, 5], y = [2, 3, 3, 4, 6];
        var ranks = ExactTests.MannWhitney(x, y, Alternative.Less);                  // ties are handled exactly

        var interval = ConfidenceIntervals.ProportionClopperPearson(0, 10);          // 0 .. 0.3085...
        #endregion

        Assert.Equal(new Rational(17, 35), fisher.PValue);
        Assert.True(ranks.PValue > 0 && ranks.PValue < 1);
        Assert.Equal(Rational.Zero, interval.Lower);
        Assert.True(Math.Abs((double)interval.Upper.Numerator / (double)interval.Upper.Denominator - 0.308497) < 1e-5);
    }

    [Fact]
    public void SpearmanExact()
    {
        #region SpearmanExact
        Rational[] x = [1, 2, 3, 4, 5, 6];
        Rational[] y = [1, 3, 2, 5, 4, 6];
        var exact = StatisticalTests.SpearmanExactTest(x, y);
        // sum d^2 = 4, rho_S = 31/35. Of the 720 permutations, 12 have sum d^2 <= 4 (identity, 5 adjacent swaps,
        // 6 pairs of disjoint adjacent swaps) and, by symmetry, 12 have sum d^2 >= 66: p = 24/720 = 1/30 (exact).
        // The large-sample t approximation gives p ≈ 0.0188 for the same data.
        #endregion

        Assert.Equal(new Rational(31, 35), exact.TestStatistic);
        Assert.Equal(new Rational(1, 30), exact.PValue);
        Assert.True(exact.RejectNull);
    }

    [Fact]
    public void SpearmanEdgeworth()
    {
        #region SpearmanEdgeworth
        Rational[] x = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        Rational[] y = [3, 1, 7, 2, 5, 10, 4, 6, 12, 8, 16, 9, 14, 11, 13, 15];
        var exact = StatisticalTests.SpearmanExactTest(x, y);          // 16! permutations counted exactly
        var edgeworth = StatisticalTests.SpearmanEdgeworthTest(x, y);  // exact moments + Edgeworth series, any n
        // both give rho_S = 1 - 6 * 116 / (16 * 255) = 141/170; the two p-values agree to about 1e-3
        #endregion

        Assert.Equal(new Rational(141, 170), exact.TestStatistic);
        Assert.True(Rational.Abs(exact.PValue - edgeworth.PValue) < new Rational(2, 1000));
        Assert.True(exact.RejectNull && edgeworth.RejectNull);
    }

    [Fact]
    public void ArimaMaximumLikelihood()
    {
        #region ArimaMaximumLikelihood
        // a doubling series: conditional least squares fits an explosive AR(1) coefficient
        Rational[] x = [1, 2, 4, 8, 16, 32, 64, 128];
        var css = TimeSeriesAnalysis.FitARIMAModel(x, p: 1, d: 0, q: 0);
        bool cssStationary = css.IsStationary;                                   // false: phi > 1
        // the exact likelihood exists only for |phi| < 1, and its maximiser stays inside
        var ml = TimeSeriesAnalysis.FitARIMAModel(x, p: 1, d: 0, q: 0,
            method: ARIMAEstimationMethod.ExactMaximumLikelihood);
        bool mlStationary = ml.IsStationary;                                     // true
        #endregion

        Assert.False(cssStationary);
        Assert.True(mlStationary);
        Assert.True(ml.ARCoefficients[0] > new Rational(1, 2) && ml.ARCoefficients[0] < 1);
    }

    [Fact]
    public void ArimaFitAndForecast()
    {
        #region ArimaFitAndForecast
        // ARIMA(1,1,0): the differences 1,2,1,2,1,2 alternate around their mean 3/2
        Rational[] x = [0, 1, 3, 4, 6, 7, 9];
        var model = TimeSeriesAnalysis.FitARIMAModel(x, p: 1, d: 1, q: 0);
        // z_t = w_t - 3/2 = ∓1/2: the normal equation gives phi = sum z_t z_{t-1} / sum z_{t-1}^2 = -1, S = 0
        var forecast = TimeSeriesAnalysis.ForecastARIMA(model, x, 2);
        // w_hat = 3/2 + (-1)(1/2) = 1, then 2: x continues with 10 and 12
        #endregion

        Assert.Equal(-Rational.One, model.ARCoefficients[0]);
        Assert.Equal(new Rational(3, 2), model.Intercept);
        Assert.Equal([new Rational(10), new Rational(12)], forecast);
    }

    [Fact]
    public void ArimaIntervals()
    {
        #region ArimaIntervals
        // AR(1) of 1,3,2,4,3: phi = -29/126, sigma^2 = 299/504 (exact normal equations)
        Rational[] x = [1, 3, 2, 4, 3];
        var model = TimeSeriesAnalysis.FitARIMAModel(x, p: 1, d: 0, q: 0);
        bool stationary = model.IsStationary;            // |phi| < 1: true (exact Schur-Cohn test)

        // 95 % prediction intervals: psi_j = phi^j, Var_h = sigma^2 (1 + phi^2 + ... + phi^(2(h-1)))
        var intervals = TimeSeriesAnalysis.ForecastARIMAIntervals(model, x, horizon: 2);
        Rational var2 = intervals[1].Variance;            // 299/504 * (1 + 841/15876), exact
        double lower = intervals[0].Lower.ToDouble();     // 158/63 - 1.95996 * sqrt(299/504) = 0.998...
        #endregion

        Assert.True(stationary);
        Assert.Equal(new Rational(299, 504) * (1 + new Rational(841, 15876)), var2);
        Assert.True(Math.Abs(lower - (158.0 / 63 - 1.959963984540054 * Math.Sqrt(299.0 / 504))) < 1e-12);
        Assert.False(TimeSeriesAnalysis.IsStationaryAR([new Rational(1, 2), new Rational(1, 2)]));   // root z = 1
    }

    [Fact]
    public void ExactGroupTests()
    {
        #region ExactGroupTests
        // Kruskal-Wallis: two completely separated groups of three, H = 27/7
        var kw = ExactTests.KruskalWallis([[1, 2, 3], [4, 5, 6]]);          // p = 2/C(6,3) = 1/10
        // Friedman: four blocks that rank three treatments identically, Q = 8
        Rational[][] blocks = [[1, 2, 3], [4, 6, 9], [2, 3, 5], [1, 5, 7]];
        var friedman = ExactTests.Friedman(blocks);                        // p = 6/6^4 = 1/216
        #endregion

        Assert.Equal((new Rational(27, 7), new Rational(1, 10)), (kw.TestStatistic, kw.PValue));
        Assert.Equal((new Rational(8), new Rational(1, 216)), (friedman.TestStatistic, friedman.PValue));
    }

    [Fact]
    public void ExactCountTests()
    {
        #region ExactCountTests
        // permutation test for the difference of means: only the observed split is as large as -3
        var mean = ExactTests.Permutation([1, 2, 3], [4, 5, 6], Alternative.Less);   // difference -3, p = 1/20
        // binomial test of p0 = 1/3 with 3 successes in 5 trials
        var binomial = ExactTests.Binomial(3, 5, new Rational(1, 3), Alternative.Greater);
        // McNemar: 9 pairs changed from yes to no, 2 from no to yes
        var mcNemar = ExactTests.McNemar(9, 2);
        #endregion

        Assert.Equal((new Rational(-3), new Rational(1, 20)), (mean.TestStatistic, mean.PValue));
        Assert.Equal(new Rational(17, 81), binomial.PValue);
        Assert.Equal(new Rational(67, 1024), mcNemar.PValue);
    }

    [Fact]
    public void ExactKolmogorovSmirnov()
    {
        #region ExactKolmogorovSmirnov
        // P(D_2 >= 3/10) for two observations from a continuous distribution
        Rational tail = ExactTests.KolmogorovSmirnovTail(2, new Rational(3, 10));       // 49/50
        // one sample against the uniform distribution on [0, 1], F(x) = x
        var uniform = ExactTests.KolmogorovSmirnov(
            [new Rational(1, 10), new Rational(1, 5)], x => x);                        // D = 4/5, p = 2 (1/5)^2
        // two samples that do not overlap
        var two = ExactTests.KolmogorovSmirnov([1, 2, 3], [4, 5, 6]);                  // D = 1, p = 1/10
        #endregion

        Assert.Equal(new Rational(49, 50), tail);
        Assert.Equal((new Rational(4, 5), new Rational(2, 25)), (uniform.TestStatistic, uniform.PValue));
        Assert.Equal((Rational.One, new Rational(1, 10)), (two.TestStatistic, two.PValue));
    }

    [Fact]
    public void ExactKendall()
    {
        #region ExactKendall
        // 5 pairs with one swapped neighbour pair: S = 9 - 1 = 8
        var kendall = ExactTests.Kendall([1, 2, 3, 4, 5], [1, 2, 3, 5, 4], Alternative.Greater);   // p = (1 + 4)/5!
        var tied = ExactTests.Kendall([1, 1, 2, 2], [1, 2, 3, 3]);                                   // ties in both
        #endregion

        Assert.Equal((new Rational(8), new Rational(1, 24)), (kendall.TestStatistic, kendall.PValue));
        Assert.Equal(new Rational(4), tied.TestStatistic);
    }
}
