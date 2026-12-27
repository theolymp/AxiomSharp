using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class LaplaceWaveTests
{
    private static readonly VariableExpression t = (VariableExpression)E.Variable("t");
    private static readonly VariableExpression s = (VariableExpression)E.Variable("s");

    private static E Floor(E e) => E.Function("floor", e);
    private static E Abs(E e) => E.Function("abs", e);
    private static double At(E f, double value)
        => Transforms.Laplace.Transform(f, t, s).Evaluate(EvaluationContext.Empty.WithDigits(30).With("s", (Rational)(decimal)value)).ToDouble();

    // ∫_0^∞ e^{-st} f(t) dt by the midpoint rule, independent of the library
    private static double Numeric(Func<double, double> f, double value)
    {
        const double h = 1e-4;
        double sum = 0;
        for (int i = 0; i < 300_000; i++)
        {
            double x = (i + 0.5) * h;
            sum += Math.Exp(-value * x) * f(x) * h;
        }

        return sum;
    }

    // the distance to the nearest even integer
    private static double Zigzag(double x) => Math.Abs(x - 2 * Math.Floor((x + 1) / 2));

    [Fact]
    public void Waves_written_with_floor_and_abs()
    {
        var u = t - 2 * Floor((t + 1) / 2);
        Assert.Equal(Numeric(Zigzag, 1.5), At(Abs(u), 1.5), 5);
        Assert.Equal(Numeric(x => x - 2 * Math.Floor((x + 1) / 2), 1.5), At(u, 1.5), 3);
        Assert.Equal(Numeric(x => Math.Floor(x) % 2 == 0 ? 1 : -1, 1.5), At(E.Pow(E.Constant(-1), Floor(t)), 1.5), 3);
        // |t - floor t - 1/2| has its kink in the middle of the period
        Assert.Equal(Numeric(x => Math.Abs(x - Math.Floor(x) - 0.5), 1.5), At(Abs(t - Floor(t) - E.Constant(new Rational(1, 2))), 1.5), 5);
        // shifting theorem on a wave
        Assert.Equal(Numeric(x => Zigzag(x), 2.5), At(E.Exp(-t) * Abs(u), 1.5), 5);
    }

    [Fact]
    public void Waves_written_with_inverse_trigonometric_functions_and_sign()
    {
        var sin = E.Function("asin", E.Sin(2 * t));
        Assert.Equal(Numeric(x => Math.Asin(Math.Sin(2 * x)), 1.5), At(sin, 1.5), 5);
        Assert.Equal(Numeric(x => Math.Acos(Math.Cos(x)), 1.5), At(E.Function("acos", E.Cos(t)), 1.5), 5);
        Assert.Equal(Numeric(x => Math.Atan(Math.Tan(x)), 1.5), At(E.Function("atan", E.Function("tan", t)), 1.5), 3);
        Assert.Equal(Numeric(x => Math.Sign(Math.Cos(3 * x)), 1.5), At(E.Function("sign", E.Cos(3 * t)), 1.5), 3);
    }

    [Fact]
    public void Higher_powers_of_sine_and_non_periodic_floors()
    {
        // sin³t = (3 sin t - sin 3t)/4
        Assert.Equal(Numeric(x => Math.Pow(Math.Sin(x), 3), 1.5), At(E.Pow(E.Sin(t), E.Constant(3)), 1.5), 5);
        // |t - 2| is not periodic although abs occurs next to a floor: left unevaluated
        var open = Transforms.Laplace.Transform(Abs(t - 2 * Floor(t)), t, s);
        Assert.IsType<ImproperIntegralExpression>(open);
    }
}
