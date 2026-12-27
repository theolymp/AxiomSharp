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

    private static void Check(FourierSeriesResult series, Func<double, double> f, int places = 6)
    {
        Assert.NotNull(series.An);
        Assert.NotNull(series.Bn);
        for (int n = 1; n <= 5; n++)
        {
            Assert.Equal(Quadrature(f, n, cosine: true), Value(series.A(n)), places);
            Assert.Equal(Quadrature(f, n, cosine: false), Value(series.B(n)), places);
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

    // S = sinh(pi)/pi. int_{-pi}^{pi} e^x sin(mx) dx = -2 m (-1)^m sinh(pi)/(1+m^2) and
    // int_{-pi}^{pi} e^x cos(mx) dx = 2 (-1)^m sinh(pi)/(1+m^2); with 2 sin x cos nx = sin (1+n)x + sin (1-n)x and
    // 2 sin x sin nx = cos (n-1)x - cos (n+1)x:
    // a_n = S (-1)^n [(1+n)/(1+(1+n)^2) + (1-n)/(1+(1-n)^2)], b_n = -S (-1)^n [1/(1+(n-1)^2) - 1/(1+(n+1)^2)]
    [Fact]
    public void Exponential_times_sine_has_a_closed_form()
    {
        var series = FourierSeries.Compute(Expression.Exp(x) * Expression.Sin(x), x, Expression.Pi);
        Assert.NotNull(series.An);
        Assert.NotNull(series.Bn);
        Assert.Empty(series.ResonantIndices);

        var s = Math.Sinh(Math.PI) / Math.PI;
        Assert.Equal(s, Value(series.A0), 12);
        for (int n = 1; n <= 6; n++)
        {
            var sign = n % 2 == 0 ? 1 : -1;
            var a = s * sign * ((1.0 + n) / (1 + (1.0 + n) * (1 + n)) + (1.0 - n) / (1 + (1.0 - n) * (1 - n)));
            var b = -s * sign * (1.0 / (1 + (n - 1.0) * (n - 1)) - 1.0 / (1 + (n + 1.0) * (n + 1)));
            Assert.Equal(a, Value(series.A(n)), 12);
            Assert.Equal(b, Value(series.B(n)), 12);
            Assert.Equal(a, Value(series.An!.Substitute("n", Expression.Constant(new Rational(n)))), 12);
            Assert.Equal(b, Value(series.Bn!.Substitute("n", Expression.Constant(new Rational(n)))), 12);
        }
    }

    // only the term x sin x, without an exponential factor, is resonant (at n = 1); e^{x/2} cos 2x never divides by zero
    [Fact]
    public void Products_of_polynomial_exponential_and_cosine_keep_resonances_apart()
    {
        var f = x * x * Expression.Exp(x / 2) * Expression.Cos(2 * x) + x * Expression.Sin(x);
        var series = FourierSeries.Compute(f, x, Expression.Pi);
        Assert.Equal([1], series.ResonantIndices);
        Check(series, t => t * t * Math.Exp(t / 2) * Math.Cos(2 * t) + t * Math.Sin(t), 5);
    }

    // two pieces with their own exponential factors; only the term sin 2x without one divides by zero, at n = 2.
    // The expected values are midpoint-rule integrals; 0 is a cell boundary, so the jump does not spoil the rule.
    [Fact]
    public void Piecewise_products_with_exponentials_have_closed_forms()
    {
        var series = FourierSeries.Compute(
        [
            new FourierPiece(-Expression.Pi, 0, Expression.Exp(x) * Expression.Sin(x) + Expression.Sin(2 * x)),
            new FourierPiece(0, Expression.Pi, x * Expression.Exp(x) * Expression.Cos(x)),
        ], x, Expression.Pi);
        Assert.Equal([2], series.ResonantIndices);
        Check(series, t => t < 0 ? Math.Exp(t) * Math.Sin(t) + Math.Sin(2 * t) : t * Math.Exp(t) * Math.Cos(t), 5);
    }

    [Fact]
    public void A_quotient_has_no_closed_form()
    {
        var other = FourierSeries.Compute(1 / (x + 4), x, Expression.Pi);
        Assert.Null(other.An);
        Assert.Empty(other.ResonantIndices);
    }
}
