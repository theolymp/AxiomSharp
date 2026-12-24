using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>An integral without a closed form must never turn into a value: F(b) - F(a) of an unknown F is not 0.</summary>
public class UnevaluatedIntegralTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");

    [Fact]
    public void Step_by_step_double_integral_of_the_gaussian_is_not_zero()
    {
        var f = Expression.Exp(-X * X - Y * Y);
        var twice = f.Integrate(X, 0, 1).Integrate(Y, 0, 1);
        Assert.Throws<NotSupportedException>(() => twice.Evaluate());
        Assert.Throws<NotSupportedException>(() => twice.Simplify().Evaluate());
        using (Assumptions.That(X > 0))     // switches the assumption rewriting on
        {
            Assert.Throws<NotSupportedException>(() => twice.Simplify().Evaluate());
        }

        // the iterated integral computes the value numerically: (sqrt(pi)/2 erf 1)^2
        var value = f.Integrate((X, 0, 1), (Y, 0, 1));
        Assert.False(value.IsExact);
        Assert.Equal(0.5577462853510337, value.Value.ToDouble(), 1e-12);
    }

    [Fact]
    public void Limits_substituted_into_an_unknown_antiderivative_do_not_cancel()
    {
        var antiderivative = Integration.Antiderivative(Expression.Exp(-X * X), X);
        var difference = antiderivative.Substitute("x", 1) - antiderivative.Substitute("x", 0);
        Assert.NotEqual("0", difference.Simplify().ToString());
        Assert.Throws<NotSupportedException>(() => difference.Simplify().Evaluate());
    }
}
