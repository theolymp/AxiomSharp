using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class DefiniteContinuityTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    [Fact]
    public void A_pole_inside_the_interval_stops_the_fundamental_theorem()
    {
        // F = ln|x| would give ln 1 - ln 1 = 0, but 1/x is not integrable over [-1, 1]: the integral diverges
        var e = Assert.Throws<ArgumentException>(() => new DefiniteIntegral(1 / X, X, -1, 1).Compute());
        Assert.Contains("x = 0", e.Message);
        // 1/(x - 1/3)^2 is not defined at 1/3 (F = -1/(x - 1/3) would even give a negative value for a positive integrand)
        Assert.Throws<ArgumentException>(() => new DefiniteIntegral(1 / ((X - new Rational(1, 3)) * (X - new Rational(1, 3))), X, 0, 1).Compute());
    }

    [Fact]
    public void Continuity_is_proved_or_refuted_with_intervals()
    {
        Assert.True(CertifiedRoots.IsContinuousOn(1 / (X * X + 1), X, -10, 10, out _));
        Assert.True(CertifiedRoots.IsContinuousOn(Expression.Function("ln", X), X, new Rational(1, 2), 3, out _));
        Assert.False(CertifiedRoots.IsContinuousOn(Expression.Function("tan", X), X, 1, 2, out var gap));   // pi/2 lies in [1, 2]
        Assert.NotNull(gap);
        Assert.InRange(gap!.Value.ToDouble(), 1.5707963, 1.5707964);
        // a continuous integrand still gives the exact value: x^2 from 0 to 3 is 9
        Assert.Equal(Expression.Constant(9), new DefiniteIntegral(X * X, X, 0, 3).Compute().Tidy());
    }
}
