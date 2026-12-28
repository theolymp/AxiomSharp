using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FourierFurtherTests
{
    private static readonly VariableExpression t = Expression.Variable("t");
    private static readonly VariableExpression w = Expression.Variable("w");

    private static (double Re, double Im) At(Expression f, double omega)
    {
        var r = Transforms.Fourier.Transform(f.Tidy(), t, w);
        var context = EvaluationContext.Empty.WithDigits(30).With("w", (Rational)(decimal)omega);
        return (r.Real.Evaluate(context).ToDouble(), r.Imaginary.Evaluate(context).ToDouble());
    }

    private static void Is(Expression f, Func<double, (double, double)> expected)
    {
        foreach (var omega in new[] { -2.75, -0.5, 0.75, 1.5, 3.25 })
        {
            var (re, im) = At(f, omega);
            var (er, ei) = expected(omega);
            Assert.Equal(er, re, 9);
            Assert.Equal(ei, im, 9);
        }
    }

    [Fact]
    public void Odd_powers_of_the_absolute_value()
    {
        Is(Expression.Abs(t), o => (-2 / (o * o), 0));
        Is(Expression.Pow(Expression.Abs(t), 3), o => (12 / Math.Pow(o, 4), 0));
        // 2 (a² - ω²)/(a² + ω²)²
        Is(Expression.Abs(t) * Expression.Exp(-2 * Expression.Abs(t)), o => (2 * (4 - o * o) / Math.Pow(4 + o * o, 2), 0));
        Is(Expression.Sign(t) * Expression.Exp(-(Expression.Abs(t))), o => (0, -2 * o / (1 + o * o)));
    }

    [Fact]
    public void Improper_rational_functions_split_off_the_polynomial_part()
        // 1 - 1/(1 + t²): the delta impulse vanishes away from ω = 0
        => Is(t * t / (1 + t * t), o => (-Math.PI * Math.Exp(-Math.Abs(o)), 0));

    [Fact]
    public void Sine_and_cosine_over_polynomials()
    {
        Is(Expression.Sin(t) / t, o => (Math.Abs(o) < 1 ? Math.PI : 0, 0));
        Is(Expression.Cos(2 * t) / (1 + t * t), o => (Math.PI / 2 * (Math.Exp(-Math.Abs(o - 2)) + Math.Exp(-Math.Abs(o + 2))), 0));
        // triangle π (1 - |ω|/2) on |ω| < 2
        Is(Expression.Pow(Expression.Sin(t), 2) / (t * t), o => (Math.Max(0, Math.PI * (1 - Math.Abs(o) / 2)), 0));
    }
}
