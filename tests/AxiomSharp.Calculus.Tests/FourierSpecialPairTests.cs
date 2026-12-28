using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FourierSpecialPairTests
{
    private static readonly VariableExpression t = new("t");
    private static readonly VariableExpression w = new("w");

    private static (double Re, double Im) At(Expression f, Rational omega)
    {
        var F = Transforms.Fourier.Transform(f, t, w);
        var context = EvaluationContext.Empty.WithDigits(30).With("w", omega);
        return (F.Real.Evaluate(context).ToDouble(), F.Imaginary.Evaluate(context).ToDouble());
    }

    // independent route: Simpson's rule in double precision
    private static double Simpson(Func<double, double> g, double a, double b, int n = 40000)
    {
        var h = (b - a) / n;
        var sum = g(a) + g(b);
        for (int i = 1; i < n; i++)
        {
            sum += (i % 2 == 0 ? 2 : 4) * g(a + i * h);
        }

        return sum * h / 3;
    }

    private static void Close(double expected, double actual)
        => Assert.True(Math.Abs(expected - actual) < 1e-8, $"expected {expected}, got {actual}");

    [Theory]
    [InlineData(1, 0, 3)]
    [InlineData(2, 1, 1)]
    [InlineData(-3, 2, -2)]
    public void Sech_matches_quadrature(int a, int b, int omega)
    {
        var (re, im) = At(3 / Expression.Cosh(a * (Expression)t + b), omega);
        Func<double, double> f = x => 3 / Math.Cosh(a * x + b);
        Close(Simpson(x => f(x) * Math.Cos(omega * x), -40, 40), re);
        Close(-Simpson(x => f(x) * Math.Sin(omega * x), -40, 40), im);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-2, 3)]
    public void Tanh_matches_quadrature(int a, int omega)
    {
        // tanh(at) - sgn(at) is integrable and F{sgn(at)} = sign(a) 2/(iω)
        var (re, im) = At(Expression.Tanh(a * (Expression)t), omega);
        var rest = -2 * Simpson(x => (Math.Tanh(Math.Abs(a) * x) - 1) * Math.Sin(omega * x), 0, 40);
        Close(0, re);
        Close(Math.Sign(a) * (rest - 2.0 / omega), im);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, -3)]
    public void Squared_sech_csch_and_the_companions_of_the_reciprocal_modulus(int a, int omega)
    {
        var x = a * (Expression)t;
        var (re, im) = At(1 / Expression.Pow(Expression.Cosh(x), 2), omega);
        Close(Simpson(s => Math.Cos(omega * s) / Math.Pow(Math.Cosh(a * s), 2), -30, 30), re);
        Close(0, im);
        // PV of an odd function: -2i ∫_0^∞ sin ωt / sinh at dt
        (re, im) = At(1 / Expression.Sinh(x), omega);
        Close(0, re);
        Close(-2 * Simpson(s => s == 0 ? (double)omega / a : Math.Sin(omega * s) / Math.Sinh(a * s), 0, 40), im);

        Assert.Equal(At(1 / Expression.Abs(x), omega), At(Expression.Sign(x) / x, omega));
        var square = At(Expression.Ln(Expression.Pow(x, 2)), omega);
        Close(-2 * Math.PI / Math.Abs(omega), square.Re);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Reciprocal_and_logarithm_of_the_absolute_value(int omega)
    {
        // finite part with the cut at 1: 2 ∫_0^1 (cos ωt - 1)/t dt + 2 ∫_1^∞ cos ωt / t dt, the tail integrated by parts twice
        const double far = 200;
        var near = Simpson(x => x == 0 ? 0 : (Math.Cos(omega * x) - 1) / x, 0, 1);
        var tail = Simpson(x => Math.Cos(omega * x) / x, 1, far, 400000)
                   - Math.Sin(omega * far) / (omega * far) + Math.Cos(omega * far) / (omega * omega * far * far);
        var (re, im) = At(1 / Expression.Abs(t), omega);
        Assert.True(Math.Abs(2 * (near + tail) - re) < 1e-6, $"{2 * (near + tail)} {re}");
        Close(0, im);

        // ln|t| is -π/|ω| away from ω = 0; shifted by 1 it gets the phase e^{-iω}
        var (lr, li) = At(Expression.Ln(Expression.Abs((Expression)t - 1)), omega);
        Close(-Math.PI / omega * Math.Cos(omega), lr);
        Close(Math.PI / omega * Math.Sin(omega), li);
    }

    [Fact]
    public void The_logarithm_is_recovered_by_the_inverse_transform()
    {
        var F = Transforms.Fourier.Transform(Expression.Ln(Expression.Abs(t)), t, w);
        var back = Transforms.Fourier.InverseTransform(F, w, t);
        var context = EvaluationContext.Empty.WithDigits(30).With("t", 3);
        Close(Math.Log(3), back.Real.Evaluate(context).ToDouble());
        Close(0, back.Imaginary.Evaluate(context).ToDouble());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-3)]
    public void Irrational_real_poles_are_principal_values(int omega)
    {
        // PV F{1/(t² - 2)} = -(π/√2) sin(√2 |ω|)
        var (re, im) = At(1 / ((Expression)t * t - 2), omega);
        Close(-Math.PI / Math.Sqrt(2) * Math.Sin(Math.Sqrt(2) * Math.Abs(omega)), re);
        Close(0, im);
        // PV F{t/(t² - 2)} = -iπ cos(√2 ω) sgn ω
        (re, im) = At((Expression)t / ((Expression)t * t - 2), omega);
        Close(0, re);
        Close(-Math.PI * Math.Cos(Math.Sqrt(2) * omega) * Math.Sign(omega), im);
    }
}
