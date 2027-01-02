using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

public class LogarithmQuotientAndGammaTests
{
    private static readonly VariableExpression X = (VariableExpression)Expression.Variable("x");

    private static Expression Ln(int n) => Fn.Ln(Expression.Constant(n));

    [Fact]
    public void QuotientsOfLogarithmsOfPowersAreRational()
    {
        // 16 = 2^4, 8 = 2^3, 4 = 2^2
        Assert.Equal(Expression.Constant(2), (Ln(16) / (2 * Ln(2))).Simplify());
        Assert.Equal(Expression.Constant(new Rational(1, 2)), (2 * Ln(2) / Ln(16)).Simplify());
        Assert.Equal(Expression.Constant(new Rational(-9, 2)), (3 * Ln(8) / -Ln(4)).Simplify());
        Assert.Equal(Expression.Constant(2), ((Ln(2) + Ln(8)) / (2 * Ln(2))).Simplify());
    }

    [Fact]
    public void IndependentLogarithmsStay()
        => Assert.IsNotType<ConstantExpression>((Ln(3) / (2 * Ln(2))).Simplify());

    [Theory]
    [InlineData(2, 3)]
    [InlineData(6, 4)]
    [InlineData(100, 0)]
    public void GammaTakesAValueTwiceOnThePositiveAxis(int value, int exactRoot)
    {
        var result = (Fn.Gamma(X).EqualTo(value) & X > 0).Solve(X);
        var points = result.Solution.Intervals.Select(i => i.Lower!).ToList();
        Assert.Equal(2, points.Count);
        if (exactRoot != 0)
        {
            Assert.Equal(Expression.Constant(exactRoot), points[1]);
        }

        // inserted with the double Gamma function as the independent route
        foreach (var root in points)
        {
            double r = root.Evaluate(20).ToDouble();
            Assert.Equal(value, Math.Exp(LogGamma(r)), 1e-9 * value);
        }
    }

    [Fact]
    public void GammaEqualToOneHasTheRootsOneAndTwo()
        => Assert.Equal("{1} ∪ {2}", (Fn.Gamma(X).EqualTo(1) & X > 0).Solve(X).ToString());

    [Fact]
    public void WithoutThePositiveAxisTheEquationStaysRefused()
        => Assert.Throws<NotSupportedException>(() => (Fn.Gamma(X).EqualTo(2) & X > -1).Solve(X));

    // Stirling after shifting the argument above 20
    private static double LogGamma(double x)
    {
        double shift = 0;
        while (x < 20)
        {
            shift += Math.Log(x);
            x++;
        }

        return (x - 0.5) * Math.Log(x) - x + 0.5 * Math.Log(2 * Math.PI) + 1 / (12 * x) - 1 / (360 * x * x * x) - shift;
    }
}
