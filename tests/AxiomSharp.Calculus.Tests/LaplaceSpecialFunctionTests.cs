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

    [Fact]
    public void Functions_of_the_square_root_of_t()
    {
        var root = Expression.Sqrt(t);
        Check(Expression.BesselJ(0, root), x => J(0, Math.Sqrt(x)));
        Check(Expression.BesselI(0, 2 * root), x => I(0, 2 * Math.Sqrt(x)));
        Check(Expression.Sin(root), x => Math.Sin(Math.Sqrt(x)));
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

    [Theory]
    [InlineData("ln(t + 1)")]        // needs the exponential integral
    [InlineData("1/(t + 1)")]
    [InlineData("cos(sqrt(t))")]     // needs erfi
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
}
