using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>The continuity condition of the fundamental theorem also holds for limits such as multiples of pi.</summary>
public class DefiniteIntegralBoundsTests
{
    private static readonly Expression X = Expression.Variable("x");

    private static Expression Compute(Expression f, Expression a, Expression b) =>
        new DefiniteIntegral(f, (VariableExpression)X, a, b).Compute();

    [Fact]
    public void A_pole_between_irrational_limits_is_rejected()
    {
        Expression pi = Expression.Pi;
        var cos = Expression.Cos(X);
        // the integrals diverge: poles of 1/x at 0, of 1/(x-1)^2 at 1, of 1/cos^2 at pi/2 (inside and as a limit)
        Assert.Throws<ArgumentException>(() => Compute(1 / X, 0 - pi, pi / 2));
        Assert.Throws<ArgumentException>(() => Compute(1 / ((X - 1) * (X - 1)), 0, 2 * pi));
        Assert.Throws<ArgumentException>(() => Compute(1 / (cos * cos), 0, pi));
        Assert.Throws<ArgumentException>(() => Compute(1 / (cos * cos), 0, pi / 2));
        Assert.Throws<ArgumentException>(() => Compute(1 / (cos * cos), pi / 2, 3));
    }

    [Fact]
    public void Continuous_integrands_with_irrational_limits_are_computed()
    {
        Expression pi = Expression.Pi;
        // int_0^pi sin = 2, int_pi^4 dx/x = ln(4/pi), int_0^{pi/4} 1/cos^2 = tan(pi/4) = 1
        Assert.Equal(2, Compute(Expression.Sin(X), 0, pi).Evaluate().ToDouble(), 12);
        Assert.Equal(Math.Log(4 / Math.PI), Compute(1 / X, pi, 4).Evaluate().ToDouble(), 12);
        Assert.Equal(1, Compute(1 / (Expression.Cos(X) * Expression.Cos(X)), 0, pi / 4).Evaluate().ToDouble(), 12);
    }
}
