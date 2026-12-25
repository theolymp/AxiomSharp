using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>The numeric fallback of the field integrals keeps the significant digits of tiny values.</summary>
public class TinyFieldIntegralTests
{
    [Fact]
    public void Numeric_line_integral_of_a_tiny_field()
    {
        var x = Expression.Variable("x");
        var t = Expression.Variable("t");
        var curve = new ParametricCurve([t], t, Expression.Constant(0), Expression.Constant(1));
        var tiny = new Rational(1, BigInteger.Pow(10, 40));
        // exp(x^2) has no elementary antiderivative; its integral over [0, 1] is sum 1/(k! (2k+1))
        var sum = Rational.Zero;
        BigInteger factorial = 1;
        for (int k = 0; k < 30; k++)
        {
            factorial *= Math.Max(k, 1);
            sum += new Rational(1, factorial * (2 * k + 1));
        }

        var result = FieldIntegrals.LineIntegral(Expression.Constant(tiny) * Expression.Exp(x * x), curve, x);
        var value = result.Value!.Value;
        Assert.False(result.IsExact);
        // the default tolerance of the Simpson rule gives about 8 relative digits here
        Assert.True(Rational.Abs(value / (tiny * sum) - 1) < new Rational(1, 100000), $"{value.ToDouble()}");
    }
}
