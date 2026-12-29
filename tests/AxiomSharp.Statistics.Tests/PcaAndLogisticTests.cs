using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class PcaAndLogisticTests
{
    private static Rational R(long n, long d) => new(n, d);

    [Fact]
    public void RationalEigenvalues()
    {
        var result = PrincipalComponents.Of(new Rational[,] { { 1, 1 }, { -1, -1 }, { 2, -2 }, { -2, 2 } });
        // covariance [[10/3, -2], [-2, 10/3]] has the eigenvalues 16/3 and 4/3
        Assert.Equal((R(20, 3), 2), (result.TotalVariance, result.Components.Length));
        Assert.True(result.Components.All(c => c.IsExact));
        Assert.Equal(RationalMath.Round(R(16, 3), 20), result.Components[0].VarianceValue);
        Assert.Equal(R(4, 5), result.Components[0].ExplainedRatio);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EigenvaluesSumToTheTraceAndSolveTheMatrix(bool large)
    {
        Rational[,] data = large
            ? new Rational[,] { { 1, 0, 0, 0, 2 }, { 0, 3, 1, 0, 0 }, { 0, 0, 5, 2, 1 }, { 1, 0, 0, 7, 0 }, { 0, 2, 0, 1, 11 }, { 4, 1, 1, 0, 0 } }
            : new Rational[,] { { 1, 0, 0 }, { 0, 3, 1 }, { 0, 0, 5 }, { 1, 1, 7 } };
        var result = PrincipalComponents.Of(data, 30);
        var sum = result.Components.Aggregate(Rational.Zero, (s, c) => s + c.Multiplicity * c.VarianceValue);
        Assert.True(Rational.Abs(sum - result.TotalVariance) < R(1, 1_000_000_000_000L) * R(1, 1_000_000_000_000L));
        var ratios = result.Components.Aggregate(Rational.Zero, (s, c) => s + c.ExplainedRatio);
        Assert.True(Rational.Abs(ratios - 1) < R(1, 1_000_000_000_000L));
        Assert.Equal(!large, result.Components.All(c => c.IsExact));
    }

    [Fact]
    public void LogisticFitSolvesTheScoreEquations()
    {
        Rational[,] x = { { 0, 1 }, { 1, 0 }, { 2, 1 }, { 3, 3 }, { 4, 0 }, { 5, 2 }, { 6, 1 } };
        bool[] y = [false, false, true, false, true, false, true];
        var fit = LogisticRegression.Fit(x, y, 30);
        var score = new Rational[3];
        for (int i = 0; i < y.Length; i++)
        {
            var residual = (y[i] ? 1 : 0) - fit.Probability([x[i, 0], x[i, 1]], 30);
            score[0] += residual;
            score[1] += residual * x[i, 0];
            score[2] += residual * x[i, 1];
        }

        Assert.All(score, s => Assert.True(Rational.Abs(s).ToDouble() < 1e-25));
    }

    [Fact]
    public void LogisticFitOfTwoGroupsIsTheLogOdds()
    {
        // one binary variable: beta0 = ln(1/3), beta0 + beta1 = ln(3)
        Rational[,] x = { { 0 }, { 0 }, { 0 }, { 0 }, { 1 }, { 1 }, { 1 }, { 1 } };
        var fit = LogisticRegression.Fit(x, [true, false, false, false, true, true, true, false]);
        Assert.Equal(-Math.Log(3), fit.Coefficients[0].ToDouble(), 1e-9);
        Assert.Equal(2 * Math.Log(3), fit.Coefficients[1].ToDouble(), 1e-9);
    }

    [Fact]
    public void SeparableAndDependentDataAreRejected()
    {
        Rational[,] x = { { 1 }, { 2 }, { 3 }, { 4 } };
        Assert.True(LogisticRegression.IsSeparable(x, [false, false, true, true]));
        Assert.Throws<InvalidOperationException>(() => LogisticRegression.Fit(x, [false, false, true, true]));
        Assert.Throws<InvalidOperationException>(() => LogisticRegression.Fit(x, [true, true, true, true]));
        // quasi-complete separation: both classes at x = 2
        Assert.True(LogisticRegression.IsSeparable(new Rational[,] { { 1 }, { 2 }, { 2 }, { 3 } }, [false, false, true, true]));
        Assert.False(LogisticRegression.IsSeparable(x, [false, true, false, true]));
        Assert.Throws<ArgumentException>(() => LogisticRegression.Fit(new Rational[,] { { 1, 2 }, { 2, 4 }, { 3, 6 } }, [true, false, true]));
    }
}
