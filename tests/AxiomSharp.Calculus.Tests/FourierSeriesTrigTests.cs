using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FourierSeriesTrigTests
{
    private readonly VariableExpression x = Expression.Variable("x");

    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    // midpoint rule for (1/pi) int_{-pi}^{pi} f(x) cos/sin(nx) dx, independent of the closed forms
    private static double Quadrature(Func<double, double> f, int n, bool cosine)
    {
        const int Steps = 40000;
        double h = 2 * Math.PI / Steps, sum = 0;
        for (int i = 0; i < Steps; i++)
        {
            var t = -Math.PI + (i + 0.5) * h;
            sum += f(t) * (cosine ? Math.Cos(n * t) : Math.Sin(n * t));
        }

        return sum * h / Math.PI;
    }

    private static void Check(FourierSeriesResult series, Func<double, double> f)
    {
        Assert.NotNull(series.An);
        Assert.NotNull(series.Bn);
        for (int n = 1; n <= 5; n++)
        {
            Assert.Equal(Quadrature(f, n, cosine: true), Value(series.A(n)), 6);
            Assert.Equal(Quadrature(f, n, cosine: false), Value(series.B(n)), 6);
            if (!series.ResonantIndices.Contains(n))
            {
                Assert.Equal(Value(series.A(n)), Value(series.An!.Substitute("n", Expression.Constant(new Rational(n)))), 12);
                Assert.Equal(Value(series.B(n)), Value(series.Bn!.Substitute("n", Expression.Constant(new Rational(n)))), 12);
            }
        }
    }

    [Fact]
    public void Polynomials_times_sine_and_cosine()
    {
        var first = FourierSeries.Compute(x * Expression.Sin(x), x, Expression.Pi);
        Check(first, t => t * Math.Sin(t));
        Assert.Equal([1], first.ResonantIndices);

        // x sin x = 1 - cos x / 2 - 2 sum_{n>=2} (-1)^n cos(nx) / (n^2 - 1)
        Assert.Equal(-0.5, Value(first.A(1)), 14);
        Assert.Equal(-2.0 / 3, Value(first.A(2)), 14);

        var second = FourierSeries.Compute(x * x * Expression.Cos(2 * x) + Expression.Sin(3 * x + 1), x, Expression.Pi);
        Check(second, t => t * t * Math.Cos(2 * t) + Math.Sin(3 * t + 1));
        Assert.Equal([2, 3], second.ResonantIndices);
    }

    [Fact]
    public void Absolute_value_of_sine_and_a_non_resonant_frequency()
    {
        // |sin x| = 2/pi - (4/pi) sum cos(2kx)/(4k^2 - 1)
        var rectified = FourierSeries.Compute(Expression.Abs(Expression.Sin(x)), x, Expression.Pi);
        Check(rectified, t => Math.Abs(Math.Sin(t)));
        Assert.Equal(-4 / (3 * Math.PI), Value(rectified.A(2)), 14);
        Assert.Equal(0, Value(rectified.A(1)), 14);

        var half = FourierSeries.Compute(Expression.Sin(x / 2), x, Expression.Pi);
        Check(half, t => Math.Sin(t / 2));
        Assert.Empty(half.ResonantIndices);
    }

    [Fact]
    public void Other_arguments_have_no_closed_form()
    {
        var mixed = FourierSeries.Compute(Expression.Exp(x) * Expression.Sin(x), x, Expression.Pi);
        Assert.Null(mixed.An);
        Assert.Empty(mixed.ResonantIndices);
    }
}
