using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Closed coefficients of rational and logarithmic functions of $\cos x$, $\sin x$, compared with the trapezoidal rule, which
/// converges geometrically for these periodic analytic integrands (400 points: error far below the tolerance).
/// </summary>
public class FourierSeriesRationalTests
{
    private static readonly VariableExpression x = new("x");

    private static double Value(Expression e, params (string, Rational)[] values)
    {
        var context = EvaluationContext.Empty.WithDigits(30);
        foreach (var (name, value) in values)
        {
            context = context.With(name, value);
        }

        return e.Evaluate(context).ToDouble();
    }

    private static double Trapezoid(Func<double, double> f, int n, bool cosine)
    {
        const int points = 400;
        var sum = 0.0;
        for (var i = 0; i < points; i++)
        {
            var at = -Math.PI + 2 * Math.PI * i / points;
            sum += f(at) * (cosine ? Math.Cos(n * at) : Math.Sin(n * at));
        }

        return sum * 2 / points;
    }

    private static void Check(FourierSeriesResult series, Func<double, double> f)
    {
        Assert.NotNull(series.An);
        for (var n = 0; n <= 7; n++)
        {
            Assert.Equal(Trapezoid(f, n, true), Value(series.A(n)), 1e-10);
            if (n > 0)
            {
                Assert.Equal(Trapezoid(f, n, false), Value(series.B(n)), 1e-10);
            }
        }
    }

    private static FourierSeriesResult Series(Expression f) => FourierSeries.Compute(f, x, Expression.Pi);

    [Fact]
    public void Reciprocal_of_a_linear_cosine_or_sine()
    {
        Check(Series(1 / (2 + Expression.Cos(x))), v => 1 / (2 + Math.Cos(v)));
        Check(Series(1 / (5 + 3 * Expression.Sin(x))), v => 1 / (5 + 3 * Math.Sin(v)));
        Check(Series(1 / (-3 + Expression.Cos(x))), v => 1 / (-3 + Math.Cos(v)));
        Check(Series(1 / (7 - 2 * Expression.Cos(x) + 3 * Expression.Sin(x))), v => 1 / (7 - 2 * Math.Cos(v) + 3 * Math.Sin(v)));
    }

    [Fact]
    public void Trigonometric_numerators_have_exceptional_first_terms()
    {
        var series = Series(Expression.Cos(3 * x) / (5 - 4 * Expression.Cos(x)));
        Assert.Equal([1, 2], series.ResonantIndices);
        Check(series, v => Math.Cos(3 * v) / (5 - 4 * Math.Cos(v)));
        Check(Series(Expression.Sin(x) / (5 - 4 * Expression.Cos(x))), v => Math.Sin(v) / (5 - 4 * Math.Cos(v)));
        Check(Series((1 + Expression.Pow(Expression.Sin(2 * x), 2)) / (3 + Expression.Sin(x))), v => (1 + Math.Sin(2 * v) * Math.Sin(2 * v)) / (3 + Math.Sin(v)));
    }

    [Fact]
    public void Logarithm_of_a_positive_linear_cosine()
    {
        // ln(5 - 4 cos x) = ln|2 - e^{ix}|² = ln 4 - 2 Σ cos nx/(n 2^n)
        var series = Series(Expression.Ln(5 - 4 * Expression.Cos(x)));
        Assert.Equal(-2.0 / (3 * 8), Value(series.A(3)), 1e-12);
        Check(series, v => Math.Log(5 - 4 * Math.Cos(v)));
        Check(Series(Expression.Ln(3 + Expression.Cos(x) + 2 * Expression.Sin(x))), v => Math.Log(3 + Math.Cos(v) + 2 * Math.Sin(v)));
    }

    [Fact]
    public void Letters_come_with_their_conditions()
    {
        var (a, b) = (new VariableExpression("a"), new VariableExpression("b"));
        var series = Series(1 / (a + b * Expression.Cos(x)));
        Assert.Single(series.Conditions);
        foreach (var (av, bv) in new[] { (new Rational(3), new Rational(2)), (new Rational(3), new Rational(-2)) })
        {
            var (ad, bd) = (av.ToDouble(), bv.ToDouble());
            for (var n = 0; n <= 5; n++)
            {
                Assert.Equal(Trapezoid(v => 1 / (ad + bd * Math.Cos(v)), n, true), Value(series.A(n), ("a", av), ("b", bv)), 1e-10);
            }
        }
    }

    [Fact]
    public void A_pole_on_the_real_axis_gets_no_closed_form()
    {
        Assert.Throws<NotSupportedException>(() => Series(1 / (1 + 2 * Expression.Cos(x))));
        Assert.Throws<NotSupportedException>(() => Series(1 / (1 - Expression.Sin(x))));
    }
}
