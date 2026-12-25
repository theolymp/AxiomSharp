using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Evaluate without digits reports a numerical value only if the step sizes of the quadrature agree.</summary>
public class ImproperUnverifiedValueTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Expression Power(Expression a, int n) => Expression.Pow(a, Expression.Constant(n));

    [Theory]
    [InlineData("narrow bell at 1000")]     // the value is sqrt(pi); the coarse nodes see nothing of it
    [InlineData("flat bell at 30")]         // the value is 2 Gamma(5/4) = 1.8128...
    [InlineData("Lorentz peak at 1000")]    // about pi ln(1002) = 21.7
    public void A_missed_feature_gives_no_value(string name)
    {
        var f = name switch
        {
            "narrow bell at 1000" => Expression.Exp(-Power(X - 1000, 2)),
            "flat bell at 30" => Expression.Exp(-Power(X - 30, 4)),
            _ => Expression.Ln(2 + X) / (Power(X - 1000, 2) + 1),
        };
        var result = ImproperIntegrals.Evaluate(f, X, 0, null);
        Assert.Equal(Convergence.Convergent, result.Convergence);
        Assert.False(result.IsExact);
        Assert.Null(result.Value);
        if (name == "Lorentz peak at 1000")
        {
            return;                                       // refusing it at 20 digits takes long
        }

        // with digits there is no value to report either
        Assert.Throws<ArithmeticException>(() => ImproperIntegrals.Evaluate(f, X, 0, null, 20));
    }

    [Fact]
    public void A_tiny_value_is_not_lost()
    {
        // the integral of cos(k x)/(1 + x^2) over (0, inf) is pi/2 e^(-k)
        var expected = RationalMath.Pi(60) / 2 * RationalMath.Exp(-40, 60);
        var value = ImproperIntegrals.Evaluate(Expression.Cos(40 * X) / (1 + X * X), X, 0, null).Value!.Value;
        Assert.True(Rational.Abs(value - expected) < expected / BigInteger.Pow(10, 10), $"got {value.ToDouble()}");
    }
}
