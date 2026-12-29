using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class ReviewRegressionTests
{
    private static Rational R(long n, long d) => new(n, d);

    private static Rational Tenth(int k) => new(1, System.Numerics.BigInteger.Pow(10, k));

    [Fact]
    public void ZSampleSizeForAPowerCloseToOne()
    {
        // (1.95996 + 11.4640)^2 = 180.2, where 11.4640 is the normal quantile of 1 - 10^-30
        Assert.Equal(181, PowerAnalysis.ZTestSampleSize(1, 1 - Tenth(30), R(1, 20)));
        // (13.3 + 0.8416)^2 = 200: the level 10^-40 has the two-sided quantile 13.3
        Assert.InRange(PowerAnalysis.ZTestSampleSize(1, R(4, 5), Tenth(40)), 199, 203);
    }

    [Fact]
    public void ZSampleSizeForAPowerVeryCloseToOne()
    {
        // the normal quantile of 1 - 10^-60 is 16.40, and (1.96 + 16.40)^2 = 337
        Assert.InRange(PowerAnalysis.ZTestSampleSize(1, 1 - Tenth(60), R(1, 20)), 336, 339);
    }

    [Fact]
    public void TSampleSizeForAPowerCloseToOne()
    {
        var target = 1 - Tenth(25);
        int n = PowerAnalysis.TTestSampleSize(1, target, R(1, 20));
        // at least the size of the z-test, and the powers on both sides confirm it
        Assert.True(n >= PowerAnalysis.ZTestSampleSize(1, target, R(1, 20)));
        Assert.True(PowerAnalysis.TTest(1, n, R(1, 20), digits: 40) >= target);
        Assert.True(PowerAnalysis.TTest(1, n - 1, R(1, 20), digits: 40) < target);
    }

    [Fact]
    public void TSampleSizeForAHugeEffect()
    {
        // two observations: noncentrality 42, critical value 12.7; P(chi^2_1 < (32 / 12.7)^2) = 0.988
        Assert.Equal(2, PowerAnalysis.TTestSampleSize(30, R(4, 5), R(1, 20)));
        var error = Assert.Throws<InvalidOperationException>(() => PowerAnalysis.TTestSampleSize(15, R(4, 5), Tenth(9)));
        Assert.Contains("noncentrality", error.Message);
        Assert.DoesNotContain("More than 1 ", error.Message);
    }

    [Fact]
    public void LogisticProbabilityKeepsItsDigits()
    {
        Rational[,] x = { { 0 }, { 0 }, { 0 }, { 0 }, { 1 }, { 1 }, { 1 }, { 1 } };
        bool[] y = [true, false, false, false, true, true, true, false];
        var fit = LogisticRegression.Fit(x, y, 5);
        Assert.True(Rational.Abs(fit.Probability([1]) - R(3, 4)) <= Tenth(5));
        Assert.Equal(5, fit.Digits);
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.Probability([1], 20));
        // far outside the data the coefficient error is amplified
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.Probability([1_000_000], 5));
    }

    [Theory]
    [InlineData(-30)]
    [InlineData(30)]
    public void LogisticRegressionDoesNotDependOnTheUnit(int exponent)
    {
        var unit = exponent < 0 ? Tenth(-exponent) : Rational.One / Tenth(exponent);
        Rational[] values = [0, 1, 2, 3, 4, 5, 6];
        bool[] y = [false, false, true, false, true, false, true];
        Rational[,] plain = new Rational[7, 1], scaled = new Rational[7, 1], shifted = new Rational[7, 1];
        for (int i = 0; i < 7; i++)
        {
            (plain[i, 0], scaled[i, 0]) = (values[i], values[i] * unit);
            shifted[i, 0] = values[i] + (Rational.One / Tenth(30));
        }

        var expected = LogisticRegression.Fit(plain, y).Probability([1]);
        Assert.True(Rational.Abs(LogisticRegression.Fit(scaled, y).Probability([unit]) - expected) < Tenth(19));
        Assert.True(Rational.Abs(LogisticRegression.Fit(shifted, y).Probability([1 + (Rational.One / Tenth(30))]) - expected) < Tenth(19));
    }

    [Fact]
    public void ConstantPredictorIsNotSeparable()
    {
        Assert.False(LogisticRegression.IsSeparable(new Rational[,] { { 1 }, { 1 } }, [false, true]));
        Assert.True(LogisticRegression.IsSeparable(new Rational[,] { { 1, 2 }, { 2, 4 } }, [false, true]));
        Assert.Throws<ArgumentException>(() => LogisticRegression.Fit(new Rational[,] { { 1 }, { 1 } }, [false, true]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrincipalComponentsOfSmallData(bool irrational)
    {
        Rational[,] data = irrational
            ? new Rational[,] { { 1, 0, 0, 0, 2 }, { 0, 3, 1, 0, 0 }, { 0, 0, 5, 2, 1 }, { 1, 0, 0, 7, 0 }, { 0, 2, 0, 1, 11 }, { 4, 1, 1, 0, 0 } }
            : new Rational[,] { { 1, 1 }, { -1, -1 }, { 2, -2 }, { -2, 2 } };
        var expected = PrincipalComponents.Of(data);
        var small = (Rational[,])data.Clone();
        for (int i = 0; i < small.GetLength(0); i++)
        {
            for (int j = 0; j < small.GetLength(1); j++)
            {
                small[i, j] *= Tenth(30);
            }
        }

        var actual = PrincipalComponents.Of(small);
        for (int k = 0; k < expected.Components.Length; k++)
        {
            Assert.Equal(expected.Components[k].ExplainedRatio, actual.Components[k].ExplainedRatio);
            var variance = actual.Components[k].VarianceValue / Tenth(60);
            Assert.True(Rational.Abs(variance - expected.Components[k].VarianceValue) < Tenth(17));
        }
    }

    [Fact]
    public void EmptyChannelIsRejected()
    {
        Assert.Throws<ArgumentException>(() => ChannelCapacity.Bounds(new Rational[0, 2]));
        Assert.Throws<ArgumentException>(() => ChannelCapacity.Symmetric(new Rational[0, 2]));
    }

    [Fact]
    public void BootstrapEnumeratesUpToTwelveDistinctObservations()
    {
        static Rational[] Data(int n) => [.. Enumerable.Range(0, n).Select(i => (Rational)i)];
        Assert.True(Bootstrap.ExactMean(Data(12)).IsExact);
        Assert.Throws<ArgumentException>(() => Bootstrap.ExactMean(Data(13)));
    }
}
