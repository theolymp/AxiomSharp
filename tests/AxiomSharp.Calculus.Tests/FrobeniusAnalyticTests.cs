using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FrobeniusAnalyticTests
{
    private static readonly Expression x = Expression.Variable("x");

    [Fact]
    public void Exponential_coefficients_reproduce_a_known_solution()
    {
        // y'' - e^x y' - e^x y = 0 is (y' - e^x y)' = 0, solved by y = exp(e^x - 1) with y(0) = y'(0) = 1. Its coefficients
        // are the Bell numbers over n!: 1, 1, 1, 5/6, 5/8, 13/30. So y is the solution of r = 0 plus the one of r = 1.
        var p = -x * Expression.Exp(x);
        var q = -(x * x) * Expression.Exp(x);
        var s = BoundaryValueProblems.Frobenius(p, q, x, 6);
        Assert.Equal(2, s.Count);
        var (one, zero) = (s[0], s[1]);
        Assert.Equal(Rational.One, one.Exponent);
        Assert.Equal(Rational.Zero, zero.Exponent);
        Rational[] expected = [1, 1, 1, new(5, 6), new(5, 8), new(13, 30)];
        for (int k = 0; k < expected.Length; k++)
        {
            Assert.Equal(expected[k], zero.Coefficients[k] + (k == 0 ? Rational.Zero : one.Coefficients[k - 1]));
        }
    }

    [Fact]
    public void Quotient_logarithm_and_cosine_coefficients_leave_a_residual_of_high_order()
    {
        // p = sin x / x, q = ln(1 + x) - cos x / 4: p0 = 1, q0 = -1/4, roots ±1/2 (difference 1). With 9 terms the residual of
        // x² y'' + x p y' + q y is of order x^(r + 9), below 1e-16 at x = 1/100.
        var p = Expression.Sin(x) / x;
        var q = Expression.Ln(1 + x) - Expression.Cos(x) / 4;
        var first = BoundaryValueProblems.Frobenius(p, q, x, 9)[0];
        Assert.Equal(new Rational(1, 2), first.Exponent);
        var second = BoundaryValueProblems.FrobeniusSecondSolution(p, q, x, 9);
        var at = new Rational(1, 100);
        foreach (var y in new[] { first.Partial, second.Partial })
        {
            var residual = x * x * y.Differentiate("x").Differentiate("x") + x * p * y.Differentiate("x") + q * y;
            var value = residual.Evaluate(EvaluationContext.Empty.WithDigits(50).With("x", at));
            Assert.True(Rational.Abs(value) < Rational.Pow(10, -15), $"residual {value.ToDouble()}");
        }
    }

    [Fact]
    public void Coefficients_without_a_rational_series_are_refused()
    {
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.Frobenius(Expression.Exp(1 + x), 0, x));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.Frobenius(0, Expression.Ln(x), x));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.Frobenius(Expression.Cos(x) / Expression.Sin(x), 0, x));
    }
}
