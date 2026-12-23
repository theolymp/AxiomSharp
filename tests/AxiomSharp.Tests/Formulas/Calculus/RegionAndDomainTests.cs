#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Tests.Formulas.Calculus;

/// <summary>Region bounds of iterated integrals, the domain check of definite integrals and simplified first derivatives.</summary>
public class RegionAndDomainTests
{
    private readonly SymbolicIntegral _integral = new();
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");

    [Fact]
    public void Iterated_integral_over_a_triangle()
    {
        // ∫_0^1 ∫_0^x y dy dx = ∫_0^1 x²/2 dx = 1/6
        var triangle = _integral.MultipleIntegral(y, [IntegrationBounds.Region("y", 0, x), new("x", 0, 1)]);
        Assert.Equal(new Rational(1, 6), triangle);
        // area between y = x² and y = x: ∫_0^1 (x - x²) dx = 1/2 - 1/3 = 1/6
        Assert.Equal(new Rational(1, 6), _integral.MultipleIntegral(1, [IntegrationBounds.Region("y", x * x, x), new("x", 0, 1)]));
        // quarter of the unit disk in polar-free form needs √(1 - x²): ∫_0^1 ∫_0^{√(1-x²)} x dy dx = ∫_0^1 x√(1-x²) dx = 1/3
        Assert.Equal(new Rational(1, 3), _integral.MultipleIntegral(x, [IntegrationBounds.Region("y", 0, Expression.Sqrt(1 - x * x)), new("x", 0, 1)]));
        // tetrahedron 0 ≤ z ≤ 1 - x - y, 0 ≤ y ≤ 1 - x, 0 ≤ x ≤ 1: volume 1/6
        var z = Expression.Variable("z");
        Assert.Equal(new Rational(1, 6), _integral.MultipleIntegral(1,
            [IntegrationBounds.Region("z", 0, 1 - x - y), IntegrationBounds.Region("y", 0, 1 - x), new("x", 0, 1)]));
        // an outer bound may not depend on an inner variable
        Assert.Throws<ArgumentException>(() => _integral.MultipleIntegral(1, [new("y", 0, 1), IntegrationBounds.Region("x", 0, y)]));
    }

    [Fact]
    public void Singularities_of_non_polynomial_functions_are_detected()
    {
        // ln x is undefined at 0 and below, tan x at π/2 ≈ 1.5708, √(x) for x < 0, 1/(e^x - 2) at ln 2 ≈ 0.693
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(Expression.Function("ln", x), "x", 0, 1));
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(Expression.Function("tan", x), "x", 0, 2));
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(Expression.Sqrt(x), "x", -1, 1));
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(1 / (Expression.Exp(x) - 2), "x", 0, 1));
        // tan x beyond the default window [-10, 10]: 7π/2 ≈ 10.996 lies in [10, 12]
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(Expression.Function("tan", x), "x", 10, 12));
        // proper integrals still work: ∫_1^e... ∫_1^2 1/x dx = ln 2, ∫_0^1 tan x dx = -ln cos 1, ∫_0^1 √x dx = 2/3
        Assert.True(Math.Abs(_integral.DefiniteIntegral(1 / x, "x", 1, 2).ToDouble() - Math.Log(2)) < 1e-15);
        Assert.True(Math.Abs(_integral.DefiniteIntegral(Expression.Function("tan", x), "x", 0, 1).ToDouble() + Math.Log(Math.Cos(1))) < 1e-15);
        Assert.Equal(new Rational(2, 3), _integral.DefiniteIntegral(Expression.Sqrt(x), "x", 0, 1));
    }

    [Fact]
    public void First_derivative_is_simplified()
    {
        // d/dx x³ = 3x², without the unreduced exponent 3 - 1
        var d = new SymbolicDerivative().Differentiate(Expression.Pow(x, 3), "x");
        Assert.DoesNotContain("3 - 1", d.ToString());
        Assert.Equal(new Rational(12), d.Evaluate(EvaluationContext.Empty.With("x", 2)));
        // d/dx (x + 5) = 1
        Assert.Equal(Expression.Constant(Rational.One), new SymbolicDerivative().Differentiate(x + 5, "x"));
    }

    [Fact]
    public void Removable_singularities_do_not_block_the_definite_integral()
    {
        // (x^2 - 1)/(x - 1) = x + 1 except at x = 1: ∫_0^2 (x + 1) dx = 2 + 2 = 4
        Assert.Equal(new Rational(4), _integral.DefiniteIntegral((x * x - 1) / (x - 1), "x", 0, 2));
        // reversed bounds change the sign
        Assert.Equal(new Rational(-4), _integral.DefiniteIntegral((x * x - 1) / (x - 1), "x", 2, 0));
        // removable point at the endpoint: (x^3 - x)/x = x^2 - 1, ∫_0^1 = 1/3 - 1 = -2/3
        Assert.Equal(new Rational(-2, 3), _integral.DefiniteIntegral((x * x * x - x) / x, "x", 0, 1));
        // a genuine pole is still rejected: 1/(x - 1) on [0, 2]
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(1 / (x - 1), "x", 0, 2));
        // (x^2 - 1)/(x - 1)^2 = (x + 1)/(x - 1) keeps a pole at 1
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral((x * x - 1) / ((x - 1) * (x - 1)), "x", 0, 2));
    }

    [Fact]
    public void Removable_singularity_at_an_irrational_point_does_not_block_the_definite_integral()
    {
        // (x^3 - 2x)/(x^2 - 2) = x(x^2 - 2)/(x^2 - 2) = x except at x = ±√2 (irrational): ∫_0^2 x dx = 2
        Assert.Equal(new Rational(2), _integral.DefiniteIntegral((x * x * x - 2 * x) / (x * x - 2), "x", 0, 2));
        // (x^2 - 2)^2/(x^2 - 2) = x^2 - 2: ∫_0^3 = 9 - 6 = 3
        var sq = (x * x - 2) * (x * x - 2);
        Assert.Equal(new Rational(3), _integral.DefiniteIntegral(sq / (x * x - 2), "x", 0, 3));
        // 1/(x^2 - 2) keeps its pole at √2
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral(1 / (x * x - 2), "x", 0, 2));
        // (x^2 - 2)/(x^2 - 2)^2 = 1/(x^2 - 2) as well
        Assert.Throws<ArgumentException>(() => _integral.DefiniteIntegral((x * x - 2) / (sq), "x", 0, 2));
    }

    [Fact]
    public void Multiple_integral_falls_back_to_quadrature()
    {
        // ∫_0^1 ∫_0^1 exp(x^2) dx dy has no elementary inner antiderivative; it equals ∫_0^1 e^{x^2} dx = 1.4626517459071816...
        // (series sum_n 1/(n! (2n + 1)), independent of the quadrature)
        double series = 0, factorial = 1;
        for (int n = 0; n < 30; n++) { if (n > 0) { factorial *= n; } series += 1 / (factorial * (2 * n + 1)); }
        var value = _integral.MultipleIntegral(Expression.Exp(x * x), [new("x", 0, 1), new("y", 0, 1)]);
        Assert.True(Math.Abs(value.ToDouble() - series) < 1e-12);
    }

    [Fact]
    public void Multiple_integral_quadrature_reports_an_error_estimate_and_refines_kinks()
    {
        // ∫_0^1 ∫_0^1 |x - 1/3| e^{x²} dx dy = ∫_0^1 |x - c| e^{x²} dx (c = 1/3), split at the kink:
        // with J₁(a, b) = ∫_a^b x e^{x²} dx = (e^{b²} - e^{a²})/2 and J₀(a, b) = ∫_a^b e^{x²} dx = Σ (b^{2n+1} - a^{2n+1})/(n!(2n+1)),
        // the value is J₁(c, 1) - cJ₀(c, 1) - J₁(0, c) + cJ₀(0, c). A fixed Gauss rule is only accurate to about 1e-4 here.
        const double c = 1.0 / 3;
        double J0(double a, double b)
        {
            double sum = 0, factorial = 1;
            for (int n = 0; n < 40; n++) { if (n > 0) { factorial *= n; } sum += (Math.Pow(b, 2 * n + 1) - Math.Pow(a, 2 * n + 1)) / (factorial * (2 * n + 1)); }
            return sum;
        }
        double J1(double a, double b) => (Math.Exp(b * b) - Math.Exp(a * a)) / 2;
        var reference = J1(c, 1) - c * J0(c, 1) - J1(0, c) + c * J0(0, c);
        var f = Expression.Abs(x - Expression.Constant(new Rational(1, 3))) * Expression.Exp(x * x);
        var (value, error) = _integral.MultipleIntegralWithError(f, [new("x", 0, 1), new("y", 0, 1)]);
        Assert.NotNull(error);
        var actual = Math.Abs(value.ToDouble() - reference);
        Assert.True(actual < 1e-10, $"error {actual}");
        Assert.True(error!.Value.ToDouble() < 1e-8 && error.Value.ToDouble() >= actual / 10);
        // exact results carry no estimate
        Assert.Null(_integral.MultipleIntegralWithError(x * x, [new("x", 0, 1)]).ErrorEstimate);
    }
}
