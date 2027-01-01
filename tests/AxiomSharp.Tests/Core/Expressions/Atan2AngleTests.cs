using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Expressions;

public class Atan2AngleTests
{
    private static Expression Surd(int sign, int radicand) => (sign * Expression.Sqrt(radicand)).Simplify();

    private static Expression PiTimes(int numerator, int denominator)
        => (Expression.Constant(new Rational(numerator, denominator)) * Expression.Pi).Simplify();

    // y = sy sqrt(b), x = sx sqrt(a): the reference angle is arctan(sqrt(b/a)), then moved into the quadrant of (x, y)
    [Theory]
    [InlineData(1, 3, 1, 1, 1, 3)]       // quadrant I
    [InlineData(1, 3, -1, 1, 2, 3)]      // II
    [InlineData(-1, 3, -1, 1, -2, 3)]    // III
    [InlineData(-1, 3, 1, 1, -1, 3)]     // IV
    [InlineData(1, 1, 1, 3, 1, 6)]
    [InlineData(1, 1, -1, 3, 5, 6)]
    [InlineData(-1, 1, -1, 1, -3, 4)]
    [InlineData(-1, 5, 1, 5, -1, 4)]
    public void TheQuadrantsUseTheTable(int signY, int radicandY, int signX, int radicandX, int numerator, int denominator)
        => Assert.Equal(PiTimes(numerator, denominator), Fn.Atan2(Surd(signY, radicandY), Surd(signX, radicandX)).Simplify());

    [Fact]
    public void TheAxes()
    {
        Assert.Equal(Expression.Constant(Rational.Zero), Fn.Atan2(0, 2).Simplify());
        Assert.Equal(Expression.Pi, Fn.Atan2(0, -2).Simplify());
        Assert.Equal(PiTimes(1, 2), Fn.Atan2(5, 0).Simplify());
        Assert.Equal(PiTimes(-1, 2), Fn.Atan2(-5, 0).Simplify());
    }

    [Fact]
    public void OtherArgumentsStay()
    {
        var x = Expression.Variable("x");
        foreach (var f in new[] { Fn.Atan2(0, 0), Fn.Atan2(1, 2), Fn.Atan2(1, x), Fn.Atan2(Expression.Pi, Expression.Pi) })
        {
            Assert.IsType<MultiArgFunctionExpression>(f.Simplify());
        }
    }
}
