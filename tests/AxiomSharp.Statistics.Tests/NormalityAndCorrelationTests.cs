using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Shapiro-Wilk, sign test, correlation tests, Kruskal-Wallis tie correction and non-existent moments.</summary>
public class NormalityAndCorrelationTests
{
    private static void AssertClose(double expected, Rational actual, double tol)
        => Assert.True(Math.Abs(actual.ToDouble() - expected) < tol, $"expected {expected}, got {actual.ToDouble()}");

    // t is positive with t^2 equal to the exact value up to the 30-digit square root
    private static void AssertSquare(Rational square, Rational t)
    {
        Assert.True(t.IsPositive);
        Assert.True(Rational.Abs(t * t - square) < new Rational(1, 1_000_000_000_000_000_000), $"t^2 = {(t * t).ToDouble()}");
    }

    [Fact]
    public void ShapiroWilk_ThreeObservations_IsExact()
    {
        // n = 3: a = (-sqrt(1/2), 0, sqrt(1/2)). For 1, 2, 4: mean 7/3, SS = (16 + 1 + 25)/9 = 14/3,
        // b^2 = (4 - 1)^2 / 2 = 9/2, W = (9/2)/(14/3) = 27/28.
        // p = (6/pi)(asin sqrt(27/28) - pi/3) = 0.636886845... (SciPy gives 0.63688685)
        var result = AdvancedHypothesisTesting.ShapiroWilkTest(new Rational[] { 1, 2, 4 });
        Assert.Equal(new Rational(27, 28), result.TestStatistic);
        var expected = 6 / Math.PI * (Math.Asin(Math.Sqrt(27.0 / 28)) - Math.PI / 3);
        AssertClose(expected, result.PValue, 1e-12);
        // critical value: p(W) = alpha  <=>  W = sin^2(pi/3 + alpha pi/6) = 0.7723195175 for alpha = 0.05
        AssertClose(0.7723195175075134, result.CriticalValue, 1e-12);
    }

    [Theory]
    // References from SciPy's independent single-precision implementation of the same approximation (scipy.stats.shapiro).
    [InlineData(new[] { 1, 2, 3, 10 }, 0.8068856645677, 0.11515298175453625)]
    [InlineData(new[] { 2, 4, 5, 7, 13 }, 0.9119071054599384, 0.47913542910340745)]
    [InlineData(new[] { 1, 3, 4, 6, 9, 20 }, 0.8438686800996713, 0.14030210005711674)]
    [InlineData(new[] { 12, 15, 17, 18, 20, 21, 22, 24, 25, 27, 29, 30, 33, 36, 41 }, 0.9811129250255735, 0.9765262784172504)]
    public void ShapiroWilk_MatchesReferenceImplementation(int[] values, double w, double p)
    {
        var result = AdvancedHypothesisTesting.ShapiroWilkTest(values.Select(v => new Rational(v)));
        AssertClose(w, result.TestStatistic, 1e-5);
        AssertClose(p, result.PValue, 1e-4);
    }

    [Fact]
    public void ShapiroWilk_Outlier_IsRejected()
    {
        // 1..19 and an outlier 100: SciPy gives W = 0.48237285, p = 2.2107e-7
        var data = Enumerable.Range(1, 19).Select(i => new Rational(i)).Append(new Rational(100));
        var result = AdvancedHypothesisTesting.ShapiroWilkTest(data);
        AssertClose(0.4823728522377321, result.TestStatistic, 1e-5);
        Assert.True(Math.Abs(result.PValue.ToDouble() / 2.2107192818692187e-07 - 1) < 1e-3);
        Assert.True(result.TestStatistic < result.CriticalValue);
    }

    [Fact]
    public void ShapiroWilkCoefficients_AreNormalisedAndCloseToExactWeights()
    {
        // Exact best linear unbiased weights for n = 10 (classical table): 0.5739, 0.3291, 0.2141, 0.1224, 0.0399.
        // The normal-score approximation agrees to about three decimals.
        var a = AdvancedHypothesisTesting.ShapiroWilkCoefficients(10);
        double[] exact = [0.5739, 0.3291, 0.2141, 0.1224, 0.0399];
        for (int j = 0; j < 5; j++)
        {
            AssertClose(exact[j], a[9 - j], 2e-3);
            Assert.Equal(-a[9 - j], a[j]);
        }
        var sumSquares = a.Aggregate(Rational.Zero, (s, v) => s + v * v);
        AssertClose(1.0, sumSquares, 1e-15); // the construction makes sum a_i^2 = 1
    }

    [Theory]
    // classical 4-decimal tables of the best linear unbiased weights (computed there from the exact normal order statistics)
    // (the old table value 0.1677 for n = 4 is off in the fourth decimal; see the independent check below)
    [InlineData(5, new[] { 0.6646, 0.2413 })]
    [InlineData(10, new[] { 0.5739, 0.3291, 0.2141, 0.1224, 0.0399 })]
    [InlineData(20, new[] { 0.4734, 0.3211, 0.2565, 0.2085, 0.1686, 0.1334, 0.1013, 0.0711, 0.0422, 0.0140 })]
    public void ShapiroWilkExactCoefficients_MatchTheClassicalTables(int n, double[] expected)
    {
        var a = AdvancedHypothesisTesting.ShapiroWilkExactCoefficients(n);
        for (int j = 0; j < expected.Length; j++)
        {
            AssertClose(expected[j], a[n - 1 - j], 6e-5);   // tables are rounded to 4 decimals
            Assert.Equal(-a[n - 1 - j], a[j]);
        }
        var sumSquares = a.Aggregate(Rational.Zero, (s, v) => s + v * v);
        AssertClose(1.0, sumSquares, 1e-10);
    }

    [Fact]
    public void ShapiroWilkExactCoefficients_ThreeAndFifty()
    {
        // n = 3: by symmetry V^{-1} m is proportional to (-1, 0, 1), so a_3 = sqrt(1/2) to the 12 returned decimals
        // n = 4: an independent Python computation (trapezoid rule in x, Simpson rule in y - x, math.erfc, Gauss-Jordan solve;
        // its rows of V sum to 1 within 1e-10) gives a_4 = 0.68715512779, a_3 = 0.16678678110
        var a4 = AdvancedHypothesisTesting.ShapiroWilkExactCoefficients(4);
        AssertClose(0.68715512779, a4[3], 1e-9);
        AssertClose(0.16678678110, a4[2], 1e-9);
        var a3 = AdvancedHypothesisTesting.ShapiroWilkExactCoefficients(3);
        AssertClose(Math.Sqrt(0.5), a3[2], 1e-11);
        Assert.Equal(Rational.Zero, a3[1]);
        // n = 50: the normal-score approximation agrees to about three decimals, the weights decrease towards the middle
        var exact = AdvancedHypothesisTesting.ShapiroWilkExactCoefficients(50);
        var approx = AdvancedHypothesisTesting.ShapiroWilkCoefficients(50);
        for (int i = 25; i < 50; i++)
        {
            AssertClose(approx[i].ToDouble(), exact[i], 2e-3);
            if (i > 25)
            {
                Assert.True(exact[i] > exact[i - 1]);
            }
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => AdvancedHypothesisTesting.ShapiroWilkExactCoefficients(51));
    }

    [Fact]
    public void ShapiroWilkTest_WithExactCoefficients()
    {
        // same data as the SciPy reference above; W changes only in the fourth decimal
        int[] values = [12, 15, 17, 18, 20, 21, 22, 24, 25, 27, 29, 30, 33, 36, 41];
        var data = values.Select(v => new Rational(v)).ToArray();
        var approx = AdvancedHypothesisTesting.ShapiroWilkTest(data);
        var exact = AdvancedHypothesisTesting.ShapiroWilkTest(data, exactCoefficients: true);
        Assert.True(Rational.Abs(exact.TestStatistic - approx.TestStatistic) < new Rational(1, 1000));
        Assert.True(exact.TestStatistic <= Rational.One && exact.PValue > new Rational(9, 10));
        Assert.Throws<ArgumentException>(() =>
            AdvancedHypothesisTesting.ShapiroWilkTest(Enumerable.Range(1, 60).Select(i => new Rational(i * i)), exactCoefficients: true));
    }

    [Fact]
    public void ShapiroWilk_ReportsSteps()
    {
        var solution = Steps.Capture(() => AdvancedHypothesisTesting.ShapiroWilkTest(new Rational[] { 2, 4, 5, 7, 13 }));
        var text = solution.Steps.ToString();
        Assert.Contains("Statistic W", text);
        Assert.Contains("p-value", text);
    }

    [Fact]
    public void ShapiroWilk_RejectsInvalidInput()
    {
        Assert.Throws<ArgumentException>(() => AdvancedHypothesisTesting.ShapiroWilkTest(new Rational[] { 1, 2 }));
        Assert.Throws<ArgumentException>(() => AdvancedHypothesisTesting.ShapiroWilkTest(new Rational[] { 3, 3, 3, 3 }));
    }

    [Fact]
    public void KruskalWallis_TieCorrection()
    {
        // groups {1,2,2,3}, {2,3,4,4}, {4,5,5,6}; mid-ranks give R = 25/2, 49/2, 41, N = 12:
        // H = 12/156 (625/16 + 2401/16 + 1681/4) - 39 = 63/8.
        // ties: value 2 three times, 3, 4 (three times), 5 twice: sum(t^3 - t) = 24 + 6 + 24 + 6 = 60,
        // C = 1 - 60/1716 = 138/143, H* = 63/8 * 143/138 = 3003/368 (SciPy kruskal: 8.160326086956522, p = 0.0169047)
        var result = AdvancedHypothesisTesting.KruskalWallisTest(new Rational[][] { [1, 2, 2, 3], [2, 3, 4, 4], [4, 5, 5, 6] });
        Assert.Equal(new Rational(3003, 368), result.TestStatistic);
        // chi^2 with 2 df: p = exp(-H*/2)
        AssertClose(Math.Exp(-3003.0 / 736), result.PValue, 1e-12);
    }

    [Fact]
    public void SignTest_ExactBinomialPValue()
    {
        // differences: 8 negative, 2 positive -> k = 2, n = 10
        // p = 2 P(K <= 2) = 2 (1 + 10 + 45)/1024 = 7/64; critical c: 2 P(K <= 1) = 22/1024 <= 0.05, 2 P(K <= 2) > 0.05 -> c = 1
        var data = new Rational[] { -1, -2, -3, -4, -5, -6, -7, -8, 1, 2, 0 };
        var result = AdvancedHypothesisTesting.SignTest(data);
        Assert.Equal(new Rational(2), result.TestStatistic);
        Assert.Equal(new Rational(7, 64), result.PValue);
        Assert.Equal(new Rational(1), result.CriticalValue);
    }

    [Fact]
    public void PearsonCorrelationTest_ExactStatistic()
    {
        // x = 1..8, y = 2,1,4,3,7,8,6,5: S_xy = 31, S_xx = S_yy = 42, r = 31/42,
        // t^2 = 6 * 31^2 / (42^2 - 31^2) = 5766/803; df = 6; SciPy pearsonr: p = 0.036552761
        var x = Enumerable.Range(1, 8).Select(i => new Rational(i));
        var y = new Rational[] { 2, 1, 4, 3, 7, 8, 6, 5 };
        var result = StatisticalTests.PearsonCorrelationTest(x, y);
        AssertSquare(new Rational(5766, 803), result.TestStatistic);
        Assert.Equal(new Rational(6), result.DegreesOfFreedom);
        AssertClose(0.036552761052860906, result.PValue, 1e-12);
        Assert.True(result.RejectNull);
    }

    [Fact]
    public void PearsonCorrelationTest_RationalT()
    {
        // x = 1..5, y = 2,4,5,4,5: S_xy = 6, S_xx = 10, S_yy = 6, r^2 = 36/60 = 3/5,
        // t^2 = 3 * 36 / (60 - 36) = 9/2 (irrational t); SciPy: p = 0.12402706
        var result = StatisticalTests.PearsonCorrelationTest(new Rational[] { 1, 2, 3, 4, 5 }, new Rational[] { 2, 4, 5, 4, 5 });
        AssertSquare(new Rational(9, 2), result.TestStatistic);
        AssertClose(0.1240270626575546, result.PValue, 1e-12);
        Assert.False(result.RejectNull);
    }

    [Fact]
    public void SpearmanCorrelationTest_UsesRanks()
    {
        // ranks of y = 1,3,2,5,4,6: sum d^2 = 4, rho = 1 - 24/210 = 31/35;
        // t^2 = 4 rho^2/(1 - rho^2) = 4 * 961/264 = 961/66; SciPy spearmanr: p = 0.018845481
        var result = StatisticalTests.SpearmanCorrelationTest(new Rational[] { 1, 2, 3, 4, 5, 6 }, new Rational[] { 1, 3, 2, 5, 4, 6 });
        AssertSquare(new Rational(961, 66), result.TestStatistic);
        AssertClose(0.01884548104956266, result.PValue, 1e-12);
    }

    [Fact]
    public void SpearmanExactTest_CountsPermutations()
    {
        // n = 6, sum d^2 = 4, rho = 31/35. Permutations of 1..6 with sum d^2 <= 4: the identity (0), the 5 adjacent
        // transpositions (2), the 6 pairs of disjoint adjacent transpositions (4): 12 of 720. sum d^2 is symmetric about
        // n(n^2-1)/6 = 35, so the two-sided p is 24/720 = 1/30 and the one-sided p is 12/720 = 1/60.
        Rational[] x = [1, 2, 3, 4, 5, 6];
        Rational[] y = [1, 3, 2, 5, 4, 6];
        var two = StatisticalTests.SpearmanExactTest(x, y);
        Assert.Equal(new Rational(31, 35), two.TestStatistic);
        Assert.Equal(new Rational(1, 30), two.PValue);
        Assert.True(two.RejectNull);
        // the usual table value of the critical |rho_S| for n = 6, alpha = 0.05 two-sided is 0.886 = 31/35
        Assert.Equal(new Rational(31, 35), two.CriticalValue);
        Assert.Equal(new Rational(1, 60), StatisticalTests.SpearmanExactTest(x, y, alternative: Alternative.Greater).PValue);
        // the opposite direction: P(sum d^2 >= 4) = 1 - 6/720 (only sum d^2 in {0, 2} lie below)
        Assert.Equal(new Rational(714, 720), StatisticalTests.SpearmanExactTest(x, y, alternative: Alternative.Less).PValue);
    }

    [Fact]
    public void SpearmanExactTest_WithTies()
    {
        // x = 1,2,3 and y = 1,1,2: ranks a = 1,2,3, b = 3/2,3/2,3. T = sum a_i b_pi(i) = 9 + (3/2)k where k is the position
        // of the rank 3, each k with probability 1/3; observed k = 3 (T = 27/2), E T = 12.
        // two-sided: |T - 12| >= 3/2 for k = 1, 3: p = 2/3; greater: p = 1/3.
        // rho = S_ab / sqrt(S_aa S_bb) = (3/2) / sqrt(2 * 3/2) = sqrt(3)/2
        Rational[] x = [1, 2, 3];
        Rational[] y = [1, 1, 2];
        var two = StatisticalTests.SpearmanExactTest(x, y);
        Assert.Equal(new Rational(2, 3), two.PValue);
        Assert.Null(two.CriticalValue);   // no outcome has p < 0.05
        Assert.True(Rational.Abs(two.TestStatistic * two.TestStatistic - new Rational(3, 4)) < new Rational(1, 1_000_000_000_000));
        Assert.Equal(new Rational(1, 3), StatisticalTests.SpearmanExactTest(x, y, alternative: Alternative.Greater).PValue);
    }

    [Fact]
    public void SpearmanExactTest_LargerSampleMatchesTheSymmetry()
    {
        // without ties the null distribution of rho_S is symmetric about 0, so P(rho >= r) + P(rho <= r) = 1 + P(rho = r),
        // and the two-sided p is twice the smaller one-sided p (n = 10, 10! = 3628800 permutations)
        Rational[] x = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        Rational[] y = [2, 1, 4, 3, 7, 5, 6, 10, 8, 9];
        var greater = StatisticalTests.SpearmanExactTest(x, y, alternative: Alternative.Greater).PValue;
        var less = StatisticalTests.SpearmanExactTest(x, y, alternative: Alternative.Less).PValue;
        var two = StatisticalTests.SpearmanExactTest(x, y).PValue;
        Assert.Equal(2 * greater, two);
        Assert.True(greater + less > Rational.One);
        Assert.Equal(0, (two * 3628800).Denominator.CompareTo(System.Numerics.BigInteger.One));
        Assert.Throws<ArgumentException>(() => StatisticalTests.SpearmanExactTest(Enumerable.Range(1, 17).Select(i => new Rational(i)), Enumerable.Range(1, 17).Select(i => new Rational(i))));
    }

    [Theory]
    // reference fractions from an independent subset-DP implementation in Python (exact Fractions, 13! and 14! permutations)
    [InlineData(new[] { 2, 1, 4, 3, 6, 5, 8, 7, 13, 9, 10, 12, 11 }, 193L, 6081075L)]
    [InlineData(new[] { 3, 1, 2, 5, 4, 7, 6, 14, 8, 10, 9, 12, 11, 13 }, 1965013L, 21794572800L)]
    public void SpearmanExactTest_BeyondTwelve_MatchesIndependentCount(int[] y, long numerator, long denominator)
    {
        var x = Enumerable.Range(1, y.Length).Select(i => new Rational(i));
        var result = StatisticalTests.SpearmanExactTest(x, y.Select(v => new Rational(v)));
        Assert.Equal(new Rational(numerator, denominator), result.PValue);
        Assert.Equal(new Rational(numerator, 2 * denominator),
            StatisticalTests.SpearmanExactTest(x, y.Select(v => new Rational(v)), alternative: Alternative.Greater).PValue);
    }

    [Fact]
    public void SpearmanExactTest_TiesAtThirteen_MatchesIndependentCount()
    {
        // independent Python count over all 13! assignments of the mid-ranks
        Rational[] x = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13];
        Rational[] y = [1, 1, 2, 3, 3, 3, 5, 4, 6, 8, 7, 7, 9];
        Assert.Equal(new Rational(1, 1995840), StatisticalTests.SpearmanExactTest(x, y).PValue);
        Assert.Equal(new Rational(259459159, 259459200), StatisticalTests.SpearmanExactTest(x, y, alternative: Alternative.Less).PValue);
    }

    [Fact]
    public void SpearmanEdgeworthTest_AgreesWithExactDistributionAtSixteen()
    {
        // n = 16 without ties, a moderate association: the Edgeworth p-value is within 2e-3 of the exact one
        Rational[] x = [.. Enumerable.Range(1, 16).Select(i => new Rational(i))];
        Rational[] y = [1, 6, 9, 10, 5, 4, 7, 11, 3, 2, 8, 12, 13, 16, 14, 15];   // moderate association
        foreach (var alternative in new[] { Alternative.TwoSided, Alternative.Greater, Alternative.Less })
        {
            var exact = StatisticalTests.SpearmanExactTest(x, y, alternative: alternative);
            var edgeworth = StatisticalTests.SpearmanEdgeworthTest(x, y, alternative: alternative);
            Assert.True(Rational.Abs(exact.PValue - edgeworth.PValue) < new Rational(2, 1000),
                $"{alternative}: exact {exact.PValue.ToDouble()}, Edgeworth {edgeworth.PValue.ToDouble()}");
            Assert.True(Rational.Abs(exact.TestStatistic - edgeworth.TestStatistic) < new Rational(1, 1_000_000_000));
        }
    }

    [Fact]
    public void SpearmanEdgeworthTest_SymmetryAndCriticalValue()
    {
        // without ties gamma_1 = 0: the distribution is symmetric, two-sided p = 2 * one-sided p
        Rational[] x = [.. Enumerable.Range(1, 30).Select(i => new Rational(i))];
        Rational[] y = [.. Enumerable.Range(1, 30).Select(i => new Rational((i * 7) % 31))];
        var two = StatisticalTests.SpearmanEdgeworthTest(x, y);
        var greater = StatisticalTests.SpearmanEdgeworthTest(x, y, alternative: Alternative.Greater);
        var less = StatisticalTests.SpearmanEdgeworthTest(x, y, alternative: Alternative.Less);
        var smaller = greater.PValue < less.PValue ? greater.PValue : less.PValue;
        Assert.True(Rational.Abs(two.PValue - 2 * smaller) < new Rational(1, 1_000_000_000_000));
        // the critical |rho| for n = 30, alpha = 0.05 two-sided is about 0.362 (normal approximation 1.96/sqrt(29) = 0.364)
        Assert.NotNull(two.CriticalValue);
        AssertClose(0.362, two.CriticalValue!.Value, 0.004);
        // p at the critical value is alpha: a sample exactly at it is on the boundary
        Assert.Equal(two.RejectNull, Rational.Abs(two.TestStatistic) > two.CriticalValue.Value);
    }

    [Fact]
    public void CorrelationTest_RejectsPerfectCorrelation()
        => Assert.Throws<ArgumentException>(() => StatisticalTests.PearsonCorrelationTest(new Rational[] { 1, 2, 3 }, new Rational[] { 2, 4, 6 }));

    [Fact]
    public void NonExistentMoments_Throw()
    {
        // t with nu <= 2 has infinite variance, nu = 1 (Cauchy) has no mean; F needs d2 > 2 (mean) and d2 > 4 (variance)
        Assert.Throws<InvalidOperationException>(() => new StudentTDistribution(2).Variance);
        Assert.Throws<InvalidOperationException>(() => new StudentTDistribution(1).Mean);
        Assert.Equal(new Rational(3, 1), new StudentTDistribution(3).Variance);
        Assert.Throws<InvalidOperationException>(() => new FDistribution(3, 2).Mean);
        Assert.Throws<InvalidOperationException>(() => new FDistribution(3, 4).Variance);
        Assert.Equal(new Rational(3, 2), new FDistribution(3, 6).Mean);
    }
}
