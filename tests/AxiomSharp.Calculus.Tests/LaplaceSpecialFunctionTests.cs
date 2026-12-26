using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Every transform is compared with a double quadrature of $\int_0^\infty e^{-st}f(t)\,dt$ in which $f$ is computed by the
/// test itself (Bessel functions from their integral representations, erf from its defining integral).
/// </summary>
public class LaplaceSpecialFunctionTests
{
    private static readonly VariableExpression t = new("t");
    private static readonly VariableExpression s = new("s");

    // composite 5-point Gauss rule
    private static double Gauss(Func<double, double> f, double a, double b, int panels)
    {
        double[] x = [-0.906179845938664, -0.538469310105683, 0, 0.538469310105683, 0.906179845938664];
        double[] w = [0.236926885056189, 0.478628670499366, 0.568888888888889, 0.478628670499366, 0.236926885056189];
        var h = (b - a) / panels;
        var sum = 0.0;
        for (var i = 0; i < panels; i++)
        {
            var mid = a + (i + 0.5) * h;
            for (var k = 0; k < 5; k++)
            {
                sum += w[k] * f(mid + h / 2 * x[k]);
            }
        }

        return sum * h / 2;
    }

    // t = u⁴ removes the singularities of √t, t^{-3/2}·sin t and ln t at 0
    private static double Quadrature(Func<double, double> f, double s0)
        => Gauss(u => 4 * u * u * u * Math.Exp(-s0 * u * u * u * u) * f(u * u * u * u), 0, Math.Pow(45 / (s0 - 1), 0.25), 600);

    private static double J(int n, double x) => Gauss(a => Math.Cos(n * a - x * Math.Sin(a)), 0, Math.PI, 20) / Math.PI;

    private static double I(int n, double x) => Gauss(a => Math.Exp(x * Math.Cos(a)) * Math.Cos(n * a), 0, Math.PI, 20) / Math.PI;

    private static double Erf(double x) => 2 / Math.Sqrt(Math.PI) * Gauss(u => Math.Exp(-u * u), 0, Math.Min(x, 7), 20);

    private static void Check(Expression f, Func<double, double> reference, double s0 = 3)
    {
        var F = Transforms.Laplace.Transform(f, t, s);
        Assert.DoesNotContain("∫", F.ToString());
        var value = F.Evaluate(EvaluationContext.Empty.WithDigits(30).With("s", (Rational)(int)s0)).ToDouble();
        var expected = Quadrature(reference, s0);
        Assert.True(Math.Abs(value - expected) < 1e-7 * (1 + Math.Abs(expected)), $"{f}: {F} = {value}, quadrature {expected}");
    }

    [Fact]
    public void Bessel_functions_of_a_linear_argument()
    {
        Check(Expression.BesselJ(0, t), x => J(0, x));
        Check(Expression.BesselJ(1, 2 * t), x => J(1, 2 * x));
        Check(Expression.BesselJ(3, -t), x => J(3, -x));
        Check(Expression.BesselI(0, t), x => I(0, x));
        Check(Expression.BesselI(2, t), x => I(2, x));
        Check(Expression.BesselJ(1, t) / t, x => J(1, x) / x);
        Check(Expression.BesselI(2, t) / t, x => I(2, x) / x);
        // through the general rules: first shifting theorem and multiplication by t
        Check(Expression.Exp(-t) * Expression.BesselJ(0, t), x => Math.Exp(-x) * J(0, x));
        Check(t * Expression.BesselJ(0, t), x => x * J(0, x));
    }

    // s = 3 against quadrature of the defining integral; 1/(t+c) gives e^{cs} E1(cs), ln(t+c) by parts (ln c + L{1/(t+c)})/s
    [Fact]
    public void Reciprocals_and_logarithms_of_a_shifted_argument()
    {
        Check(1 / (t + 1), x => 1 / (x + 1));
        Check(3 / (2 * t + 5), x => 3 / (2 * x + 5));
        Check(1 / Expression.Pow(t + 2, 2), x => 1 / ((x + 2) * (x + 2)));
        Check(Expression.Ln(t + 1), x => Math.Log(x + 1));
        Check(Expression.Ln(2 * t + 3), x => Math.Log(2 * x + 3));
        Check(Expression.Exp(-t) / (t + 1), x => Math.Exp(-x) / (x + 1));
        Check(t / (t + 1), x => x / (x + 1));
    }

    // values of Ei: Ei(1) = 1.8951178163559367..., E1(1) = -Ei(-1) = 0.2193839343955202...; large negative x keeps significant digits
    [Fact]
    public void Exponential_and_imaginary_error_function_values()
    {
        var digits = EvaluationContext.Empty.WithDigits(30);
        Rational Value(string name, Rational x) => Expression.Function(name, Expression.Constant(x)).Evaluate(digits);
        Assert.Equal(1.8951178163559367, Value("Ei", 1).ToDouble(), 14);
        Assert.Equal(-0.2193839343955202, Value("Ei", -1).ToDouble(), 14);
        // asymptotic E1(x) = e^{-x}/x (1 - 1/x + 2/x^2 - ...)
        var tail = Value("Ei", -100).ToDouble();
        Assert.InRange(tail / (-Math.Exp(-100) / 100), 0.99, 0.9902);
        // erfi(1) = 1.6504257587975428...
        Assert.Equal(1.6504257587975428, Value("erfi", 1).ToDouble(), 14);
    }

    [Fact]
    public void Inverse_of_the_exponential_integral_image()
    {
        var F = Transforms.Laplace.Transform(1 / (t + 2), t, s);
        var f = Transforms.Laplace.InverseTransform(F, s, t);
        Assert.Equal(new Rational(1, 5), f.Evaluate(t.Is(3)));
    }

    [Fact]
    public void Functions_of_the_square_root_of_t()
    {
        var root = Expression.Sqrt(t);
        Check(Expression.BesselJ(0, root), x => J(0, Math.Sqrt(x)));
        Check(Expression.BesselI(0, 2 * root), x => I(0, 2 * Math.Sqrt(x)));
        Check(Expression.Sin(root), x => Math.Sin(Math.Sqrt(x)));
        // images with erfi (circular) and erf (hyperbolic)
        Check(Expression.Cos(root), x => Math.Cos(Math.Sqrt(x)));
        Check(Expression.Cos(2 * root), x => Math.Cos(2 * Math.Sqrt(x)));
        Check(Expression.Sin(root) / root, x => Math.Sin(Math.Sqrt(x)) / Math.Sqrt(x));
        Check(Expression.Function("sinh", root) / root, x => Math.Sinh(Math.Sqrt(x)) / Math.Sqrt(x));
        Check(Expression.Function("cosh", root), x => Math.Cosh(Math.Sqrt(x)));
        Check(Expression.Sin(Expression.Sqrt(2 * t)), x => Math.Sin(Math.Sqrt(2 * x)));
        Check(Expression.Sinh(root), x => Math.Sinh(Math.Sqrt(x)));
        Check(Expression.Cos(2 * root) / root, x => Math.Cos(2 * Math.Sqrt(x)) / Math.Sqrt(x));
        Check(Expression.Cosh(root) / root, x => Math.Cosh(Math.Sqrt(x)) / Math.Sqrt(x));
        Check(Expression.Sin(root) / t, x => Math.Sin(Math.Sqrt(x)) / x);
        Check(Expression.Erf(1 / root), x => Erf(1 / Math.Sqrt(x)));
        Check(Expression.Erfc(1 / root), x => 1 - Erf(1 / Math.Sqrt(x)));
    }

    [Fact]
    public void Exponentials_of_minus_c_over_t_and_Gaussians()
    {
        Check(Expression.Exp(-1 / t) / Expression.Sqrt(t), x => Math.Exp(-1 / x) / Math.Sqrt(x));
        Check(Expression.Exp(-2 / t) * Expression.Pow(t, new Rational(-3, 2)), x => Math.Exp(-2 / x) * Math.Pow(x, -1.5));
        Check(Expression.Exp(-t * t), x => Math.Exp(-x * x));
        Check(Expression.Exp(-2 * t * t + t - 1), x => Math.Exp(-2 * x * x + x - 1));
        Check(t * Expression.Exp(-t * t), x => x * Math.Exp(-x * x));
    }

    [Fact]
    public void Shifted_and_scaled_Gaussians()
    {
        // e^{-(t-1)^2} = e^{-t^2 + 2t - 1} and e^{-t^2/2}; u(t-1) e^{-t^2} by the second shifting theorem
        Check(Expression.Exp(-Expression.Pow(t - 1, 2)), x => Math.Exp(-(x - 1) * (x - 1)));
        Check(3 * Expression.Exp(-t * t / 2), x => 3 * Math.Exp(-x * x / 2));
        // the jump at 1 spoils the common quadrature, so ∫_1^∞ e^{-3t - t^2} dt is integrated from 1
        var late = Transforms.Laplace.Transform(Expression.Function("heaviside", t - 1) * Expression.Exp(-t * t), t, s);
        var at3 = late.Evaluate(EvaluationContext.Empty.WithDigits(30).With("s", (Rational)3)).ToDouble();
        Assert.Equal(Gauss(x => Math.Exp((-3 * x) - (x * x)), 1, 10, 200), at3, 12);
    }

    [Fact]
    public void Gaussians_with_a_positive_parameter()
    {
        var a = new VariableExpression("a");
        var f = Expression.Exp(-a * t * t);
        // the integral diverges for a < 0, so nothing is claimed while the sign of a is unknown
        Assert.IsType<ImproperIntegralExpression>(Transforms.Laplace.Transform(f, t, s));
        using var positive = Assumptions.That(a > 0);
        var F = Transforms.Laplace.Transform(f, t, s);
        Assert.IsNotType<ImproperIntegralExpression>(F);
        // a = 2, s = 3 against quadrature of the integrand itself
        var value = F.Evaluate(EvaluationContext.Empty.WithDigits(30).With("s", (Rational)3).With("a", (Rational)2)).ToDouble();
        Assert.Equal(Quadrature(x => Math.Exp(-2 * x * x), 3), value, 7);
    }

    [Fact]
    public void Non_integer_powers_and_logarithms()
    {
        Check(Expression.Sqrt(t) * Expression.Sin(t), x => Math.Sqrt(x) * Math.Sin(x));
        Check(Expression.Sin(2 * t) / Expression.Sqrt(t), x => Math.Sin(2 * x) / Math.Sqrt(x));
        Check(Expression.Cos(t) / Expression.Sqrt(t), x => Math.Cos(x) / Math.Sqrt(x));
        Check(Expression.Sin(t) * Expression.Pow(t, new Rational(-3, 2)), x => Math.Sin(x) * Math.Pow(x, -1.5));
        Check(Expression.Sqrt(t) * Expression.Ln(t), x => Math.Sqrt(x) * Math.Log(x));
        Check(Expression.Ln(2 * t) / Expression.Sqrt(t), x => Math.Log(2 * x) / Math.Sqrt(x));
        Check(Expression.Pow(Expression.Ln(t), 2), x => Math.Log(x) * Math.Log(x));
        Check(Expression.Pow(Expression.Ln(3 * t), 2), x => Math.Log(3 * x) * Math.Log(3 * x));
        Check(Expression.Erf(-t), x => -Erf(x));
    }

    [InlineData("sin(sqrt(t))/sqrt(t)")]
    [InlineData("exp(1/t)/sqrt(t)")] // diverges at 0
    [InlineData("exp(t^2)")]         // grows too fast
    [InlineData("cos(t)/t^(3/2)")]   // diverges at 0
    [InlineData("exp(-t^3)")]
    public void Terms_without_a_closed_form_stay_unevaluated(string text)
    {
        var F = Transforms.Laplace.Transform(Expression.Parse(text), t, s);
        Assert.IsType<ImproperIntegralExpression>(F);
    }

    // γ + ln x + ∫₀ˣ (g(u) - 1)/u du is Ci(x) for g = cos and Ei(-x) for g(u) = e^{-u}
    private static double LogIntegral(Func<double, double> g, double x)
        => 0.5772156649015329 + Math.Log(x) + Gauss(u => (g(u) - 1) / u, 0, x, 60);

    // s F(s) = L{f'} + f(0): 1/s - L{erf} for erfc; arctan(a/s)/s from f' = sin(at)/t; the logarithms from f' = cos(at)/t resp. e^{-at}/t
    [Fact]
    public void Complementary_error_function_and_the_trigonometric_and_exponential_integrals()
    {
        Check(Expression.Function("erfc", 2 * t), x => 1 - Erf(2 * x));
        Check(Expression.Function("erfc", Expression.Sqrt(t)), x => 1 - Erf(Math.Sqrt(x)));
        Check(Expression.Function("erfc", 1 / Expression.Sqrt(t)), x => 1 - Erf(1 / Math.Sqrt(x)));
        Check(Expression.Function("Si", 2 * t), x => Gauss(u => Math.Sin(u) / u, 0, 2 * x, 60));
        Check(Expression.Function("Si", -t), x => -Gauss(u => Math.Sin(u) / u, 0, x, 60));
        Check(Expression.Function("Ci", 2 * t), x => LogIntegral(Math.Cos, 2 * x));
        Check(Expression.Function("Ei", -3 * t), x => LogIntegral(u => Math.Exp(-u), 3 * x));
    }

    // the jumps and kinks lie at multiples of the given length, so every piece is integrated by itself
    private static void CheckPiecewise(Expression f, Func<double, double> reference, double piece)
    {
        var F = Transforms.Laplace.Transform(f, t, s);
        Assert.DoesNotContain("∫", F.ToString());
        var value = F.Evaluate(EvaluationContext.Empty.WithDigits(30).With("s", (Rational)3)).ToDouble();
        var expected = Enumerable.Range(0, (int)(12 / piece) + 1)
            .Sum(k => Gauss(x => Math.Exp(-3 * x) * reference(x), k * piece, (k + 1) * piece, 8));
        Assert.True(Math.Abs(value - expected) < 1e-9, $"{f}: {F} = {value}, quadrature {expected}");
    }

    // period formula L{f} = ∫₀ᵀ e^{-st} f dt / (1 - e^{-sT}), and ⌊at⌋ = Σ u(t - k/a)
    [Fact]
    public void Periodic_functions_and_the_floor_function()
    {
        CheckPiecewise(Expression.Abs(Expression.Sin(2 * t)), x => Math.Abs(Math.Sin(2 * x)), Math.PI / 2);
        CheckPiecewise(Expression.Abs(Expression.Cos(t)), x => Math.Abs(Math.Cos(x)), Math.PI / 2);
        CheckPiecewise(Expression.Function("sign", Expression.Sin(2 * t)), x => Math.Sign(Math.Sin(2 * x)), Math.PI / 2);
        CheckPiecewise(Expression.Function("sign", Expression.Sin(-t)), x => -Math.Sign(Math.Sin(x)), Math.PI);
        CheckPiecewise(Expression.Floor(2 * t), x => Math.Floor(2 * x), 0.5);
    }
}
