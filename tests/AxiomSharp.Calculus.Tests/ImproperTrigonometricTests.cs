using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Products, powers and sums of oscillating factors over infinite intervals.</summary>
public class ImproperTrigonometricTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Expression Sin(Expression a) => Expression.Sin(a);

    private static Expression Cos(Expression a) => Expression.Cos(a);

    private static Expression Power(Expression a, int n) => Expression.Pow(a, Expression.Constant(n));

    private static Rational Pi => RationalMath.Pi(60);

    private static Rational E(int k) => RationalMath.Exp(k, 60);

    private static void Agrees(Rational expected, Rational actual, int places = 23)
        => Assert.True(Rational.Abs(expected - actual) < new Rational(1, BigInteger.Pow(10, places)),
            $"expected {expected.ToDouble()}, got {actual.ToDouble()}, difference {(expected - actual).ToDouble()}");

    private static Rational Integral(Expression f, Rational? a, Rational? b) => ImproperIntegrals.Quadrature(f, X, a, b, 25);

    // The integral of cos(k x)/(1 + x^2) over (0, inf) is pi/2 e^(-|k|) (residue at i); all cases below are sums of these.
    private static Rational Lorentz(int k) => Pi / 2 * E(-Math.Abs(k));

    [Fact]
    public void Product_of_sines()
        // sin x sin 2x = (cos x - cos 3x)/2
        => Agrees((Lorentz(1) - Lorentz(3)) / 2, Integral(Sin(X) * Sin(2 * X) / (1 + X * X), 0, null));

    [Fact]
    public void Square_of_the_sine()
        // sin^2 x = (1 - cos 2x)/2: pi/4 (1 - e^-2)
        => Agrees((Lorentz(0) - Lorentz(2)) / 2, Integral(Power(Sin(X), 2) / (1 + X * X), 0, null));

    [Fact]
    public void Square_of_the_cosine()
        // cos^2 x = (1 + cos 2x)/2
        => Agrees((Lorentz(0) + Lorentz(2)) / 2, Integral(Power(Cos(X), 2) / (1 + X * X), 0, null));

    [Fact]
    public void Cube_of_the_sine_over_x()
        // sin^3 x = (3 sin x - sin 3x)/4 and the integral of sin(k x)/x is pi/2 for k > 0: (3 - 1)/4 pi/2 = pi/4
        => Agrees(Pi / 4, Integral(Power(Sin(X), 3) / X, 0, null));

    [Fact]
    public void Square_over_square_keeps_the_head_whole()
        // integrating by parts, the integral of sin^2 x/x^2 is that of sin(2x)/x, pi/2
        => Agrees(Pi / 2, Integral(Power(Sin(X), 2) / (X * X), 0, null));

    [Fact]
    public void Whole_line()
    {
        // twice the half line for even integrands
        Agrees(Lorentz(0) - Lorentz(2), Integral(Power(Sin(X), 2) / (1 + X * X), null, null));
        Agrees(Lorentz(1) + Lorentz(3), Integral(Cos(X) * Cos(2 * X) / (1 + X * X), null, null));
        Agrees(Pi, Integral(Power(Sin(X), 2) / (X * X), null, null));
    }

    [Fact]
    public void Linear_times_quadratic_phase()
    {
        // sin x cos x^2 = (sin(x^2 + x) - sin(x^2 - x))/2. With x^2 ± x = (x ± 1/2)^2 - 1/4 and t = x ± 1/2 the difference of
        // the two integrals of sin(x^2 ± x)/x is compared with the same terms computed one by one.
        var one = Integral(Sin(X) * Cos(X * X) / X, 0, null);
        var head = ImproperIntegrals.Quadrature(Sin(X) * Cos(X * X) / X, X, 0, 2, 30);
        var tail = (Integral(Sin(X * X + X) / X, 2, null) - Integral(Sin(X * X - X) / X, 2, null)) / 2;
        Agrees(head + tail, one, 22);
    }

    [Fact]
    public void Evaluate_decides_and_gives_a_value()
    {
        var result = ImproperIntegrals.Evaluate(Power(Sin(X), 2) / (1 + X * X), X, 0, null);
        Assert.True(result.Converges, result.Reason);
        Agrees((Lorentz(0) - Lorentz(2)) / 2, result.Value!.Value, 11);
        var digits = ImproperIntegrals.Evaluate(Power(Sin(X), 3) / X, X, 0, null, 30);
        Assert.True(digits.Converges, digits.Reason);
        Agrees(Pi / 4, digits.Value!.Value, 28);
    }

    [Theory]
    [InlineData("square over x")]
    [InlineData("too high a power")]
    [InlineData("oscillating denominator")]
    public void Divergent_or_unsupported_products_are_refused(string name)
    {
        var f = name switch
        {
            // sin^2 x/x = 1/(2x) - cos(2x)/(2x): the first term diverges
            "square over x" => Power(Sin(X), 2) / X,
            "too high a power" => Power(Sin(X), 40) / (1 + X * X),
            _ => Sin(X) / ((2 + Cos(X)) * X),
        };
        Assert.Throws<ArithmeticException>(() => Integral(f, 0, null));
    }

    // the integral of sin x/(1 + x^2) over (0, inf), by the method for one oscillating factor
    private static Rational SineOverLorentz() => Integral(Sin(X) / (1 + X * X), 0, null);

    [Fact]
    public void Sum_of_two_frequencies()
        => Agrees(SineOverLorentz() + Lorentz(3), Integral((Sin(X) + Cos(3 * X)) / (1 + X * X), 0, null));

    [Fact]
    public void Constant_plus_oscillation()
        // the integral of 1/(1 + x^2) over (0, inf) is pi/2
        => Agrees(Pi / 2 + SineOverLorentz(), Integral((1 + Sin(X)) / (1 + X * X), 0, null));

    [Fact]
    public void Removable_singularity_is_not_split_at_the_end_point()
    {
        // by parts the integral of (1 - cos x)/x^2 is that of sin x/x, pi/2
        Agrees(Pi / 2, Integral((1 - Cos(X)) / (X * X), 0, null));
        // the integral of (cos ax - cos bx)/x^2 is pi (b - a)/2
        Agrees(Pi / 2, Integral((Cos(X) - Cos(2 * X)) / (X * X), 0, null));
        // Frullani: the integral of (cos ax - cos bx)/x is ln(b/a); each term alone diverges at 0
        Agrees(RationalMath.Ln(2, 60), Integral((Cos(X) - Cos(2 * X)) / X, 0, null));
        Agrees(Pi, Integral((1 - Cos(X)) / (X * X), null, null));
    }

    [Fact]
    public void Terms_with_one_phase_are_combined_first()
        // x sin x/(x + 1) - sin x = -sin x/(x + 1); the two parts alone do not converge
        => Agrees(-Integral(Sin(X) / (X + 1), 0, null), Integral(X * Sin(X) / (X + 1) - Sin(X), 0, null));

    [Theory]
    [InlineData("square over x")]
    [InlineData("constant plus sine over x")]
    public void One_divergent_term_among_convergent_ones_proves_divergence(string name)
    {
        // 1/(2x) - cos(2x)/(2x) and 1/x + sin(x)/x
        var f = name == "square over x" ? Power(Sin(X), 2) / X : (1 + Sin(X)) / X;
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(f, X, 0, null).Convergence);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(f, X, 0, null, 20).Convergence);
        Assert.Throws<ArithmeticException>(() => Integral(f, 0, null));
    }

    [Fact]
    public void Terms_that_diverge_separately_give_no_value()
    {
        // sin(x + 1) - sin x does not tend to 0; neither term converges, so nothing is concluded from them
        var f = (Sin(X + 1) - Sin(X)) * X / (X + 1);
        Assert.NotEqual(Convergence.Convergent, ImproperIntegrals.Evaluate(f, X, 0, null).Convergence);
        Assert.Throws<ArithmeticException>(() => Integral(f, 0, null));
    }
}
