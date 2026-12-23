using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ImproperIntegralTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static void Close(Rational expected, Rational? actual, Rational? tol = null) =>
        Assert.True(actual is { } a && Rational.Abs(expected - a) < (tol ?? Tol), $"expected {expected.ToDouble()}, got {actual?.ToDouble()}");

    [Fact]
    public void Limits_of_the_antiderivative()
    {
        // ∫_1^∞ x^-2 dx = [-1/x]_1^∞ = 0 - (-1) = 1
        var r = ImproperIntegrals.Evaluate(1 / (x * x), x, 1, null);
        Assert.True(r.Converges && r.IsExact);
        Assert.Equal(Rational.One, r.Value);
        // ∫_1^∞ dx/x = lim ln x = ∞
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(1 / x, x, 1, null).Convergence);
        // ∫_0^1 x^{-1/2} dx = [2√x]_0^1 = 2;  ∫_0^1 dx/x diverges (ln x → -∞)
        Assert.Equal(new Rational(2), ImproperIntegrals.Evaluate(1 / Expression.Sqrt(x), x, 0, 1).Value);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(1 / x, x, 0, 1).Convergence);
        // ∫_0^∞ e^{-x} dx = 1, ∫_0^∞ x e^{-x} dx = Γ(2) = 1
        Assert.Equal(Rational.One, ImproperIntegrals.Evaluate(Expression.Exp(-x), x, 0, null).Value);
        Close(Rational.One, ImproperIntegrals.Evaluate(x * Expression.Exp(-x), x, 0, null).Value);
        // ∫_0^1 ln x dx = [x ln x - x]_0^1 = -1 (x ln x → 0)
        Close(Rational.NegativeOne, ImproperIntegrals.Evaluate(Expression.Function("ln", x), x, 0, 1).Value);
    }

    [Fact]
    public void Both_ends_infinite_and_singularities_inside()
    {
        // ∫_{-∞}^{∞} dx/(1+x²) = π/2 - (-π/2) = π
        var r = ImproperIntegrals.Evaluate(1 / (1 + x * x), x, null, null);
        Assert.True(r.IsExact);
        Close(RationalMath.Pi(40), r.Value);
        // ∫_{-1}^{1} dx/x² diverges at the pole 0 (naive F(1) - F(-1) = -2 would be wrong)
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(1 / (x * x), x, -1, 1).Convergence);
        // ∫_0^∞ sin x dx: -cos x has no limit
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(Expression.Sin(x), x, 0, null).Convergence);
    }

    [Fact]
    public void Comparison_with_p_integrals()
    {
        // e^{-x²} has no elementary antiderivative: x² e^{-x²} → 0 proves convergence; value (√π/2) erfc(1)
        var g = ImproperIntegrals.Evaluate(Expression.Exp(-(x * x)), x, 1, null);
        Assert.Equal(Convergence.Convergent, g.Convergence);
        Assert.False(g.IsExact);
        Close(new Rational(13940279264, 100_000_000_000), g.Value, new Rational(1, 1_000_000));
        // 1/ln x on [2, ∞): x · (1/ln x) → ∞, divergent
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(1 / Expression.Function("ln", x), x, 2, null).Convergence);
        // 1/sqrt(x³ + 1) ~ x^{-3/2}, p = 3/2 > 1: convergent (limit comparison)
        var s = Steps.Capture(() => ImproperIntegrals.Evaluate(1 / Expression.Sqrt(x * x * x + 1), x, 0, null));
        Assert.Equal(Convergence.Convergent, s.Value.Convergence);
        // 1/sqrt(x² + 1) ~ 1/x: divergent
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(1 / Expression.Sqrt(x * x + 1) + 0 * x, x, 0, null).Convergence);
        // the old helper now answers rigorously
        Assert.True(ImproperIntegrals.TestConvergence(1 / (x * x), "x", 1));
        Assert.False(ImproperIntegrals.TestConvergence(1 / x, "x", 1));
    }

    [Fact]
    public void Dirichlet_test_decides_conditionally_convergent_integrals()
    {
        var quadrature = new Rational(1, 1_000_000_000);
        var pi = RationalMath.Pi(40);
        // ∫_0^∞ sin x / x dx = π/2: with I(s) = ∫_0^∞ e^{-st} sin t / t dt, I'(s) = -1/(1 + s²) and I(∞) = 0, so I(s) = π/2 - arctan s
        var si = Steps.Capture(() => ImproperIntegrals.Evaluate(Expression.Sin(x) / x, x, 0, null));
        Assert.Equal(Convergence.Convergent, si.Value.Convergence);
        Assert.Contains("Dirichlet", si.Value.Reason);
        Assert.True(si.Value.IsExact);
        Close(pi / 2, si.Value.Value, quadrature);
        Assert.Contains(si.Steps, st => st.Description.Contains("Dirichlet"));
        // substitution u = 2x leaves the value unchanged; the integrand is even, so over the whole line it is π
        Close(pi / 2, ImproperIntegrals.Evaluate(Expression.Sin(2 * x) / x, x, 0, null).Value, quadrature);
        Close(pi, ImproperIntegrals.Evaluate(Expression.Sin(x) / x, x, null, null).Value, quadrature);

        // ∫_1^∞ cos x / x dx = -Ci(1) with Ci(1) = γ + ln 1 + Σ_{k≥1} (-1)^k / (2k (2k)!) (power series of the cosine integral)
        double ci1 = 0.57721566490153286;
        double factorial = 1;
        for (int k = 1; k <= 10; k++)
        {
            factorial *= (2 * k - 1) * (2 * k);
            ci1 += (k % 2 == 0 ? 1 : -1) / (2 * k * factorial);
        }
        var cos = ImproperIntegrals.Evaluate(Expression.Cos(x) / x, x, 1, null);
        Assert.Equal(Convergence.Convergent, cos.Convergence);
        Assert.True(Math.Abs(cos.Value!.Value.ToDouble() + ci1) < 1e-9, $"got {cos.Value!.Value.ToDouble()}, expected {-ci1}");

        // (1 + 1/x) sin x does not tend to 0 fast enough: g_0 = 1 + 1/x -> 1, so each half period contributes about ±2
        var divergent = ImproperIntegrals.Evaluate((1 + 1 / x) * Expression.Sin(x), x, 1, null);
        Assert.Equal(Convergence.Divergent, divergent.Convergence);
    }

    [Fact]
    public void Dirichlet_test_with_polynomial_phase_and_logarithmic_factor()
    {
        // 1/ln x decreases to 0 (derivative -1/(x ln² x) < 0): ∫_2^∞ sin x/ln x converges
        Assert.Equal(Convergence.Convergent, ImproperIntegrals.Evaluate(Expression.Sin(x) / Expression.Function("ln", x), x, 2, null).Convergence);
        // u = x²: ∫_1^∞ sin x² dx = ∫ sin u/(2√u) du converges; its value is √(π/8) - S(1) with the Fresnel series
        // S(1) = ∫_0^1 sin x² dx = Σ_k (-1)^k/((4k + 3)(2k + 1)!)
        var fresnel = ImproperIntegrals.Evaluate(Expression.Sin(x * x), x, 1, null);
        Assert.Equal(Convergence.Convergent, fresnel.Convergence);
        double s1 = 0, factorial = 1;
        for (int k = 0; k < 12; k++)
        {
            if (k > 0)
            {
                factorial *= (2 * k) * (2 * k + 1);
            }

            s1 += (k % 2 == 0 ? 1 : -1) / ((4 * k + 3) * factorial);
        }
        double expected = Math.Sqrt(Math.PI / 8) - s1;
        Assert.True(Math.Abs(fresnel.Value!.Value.ToDouble() - expected) < 1e-8, $"got {fresnel.Value!.Value.ToDouble()}, expected {expected}");
        // x cos x³: h = x/(3x²) → 0, convergent; x² sin x²: h = x/2 → ∞, divergent (Cauchy criterion)
        Assert.Equal(Convergence.Convergent, ImproperIntegrals.Evaluate(x * Expression.Cos(Expression.Pow(x, 3)), x, 1, null).Convergence);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(x * x * Expression.Sin(x * x), x, 1, null).Convergence);
    }

    [Fact]
    public void Oscillating_integrals_outside_the_dirichlet_pattern_stay_undecided()
    {
        // documented limitation: the phase e^x is not a polynomial (∫_0^∞ sin e^x dx = ∫_1^∞ sin u/u du converges)
        Assert.Equal(Convergence.Undecided, ImproperIntegrals.Evaluate(Expression.Sin(Expression.Exp(x)), x, 0, null).Convergence);
    }

    [Fact]
    public void Logarithmic_factors_in_the_comparison()
    {
        // ∫_0^∞ ln x/(1+x²) dx: near 0 |f| ~ |ln x| (integrable), near ∞ f ~ x^{-2} ln x (p = 2 > 1);
        // x = 1/u maps the integral to ∫_0^∞ -ln u/(1+u²) du, its own negative, so the value is 0
        var r = ImproperIntegrals.Evaluate(Expression.Ln(x) / (1 + x * x), x, 0, null);
        Assert.Equal(Convergence.Convergent, r.Convergence);
        Assert.True(r.IsExact);
        Assert.Equal(Rational.Zero, r.Value);

        // ∫_0^∞ ln x/(1+x)² dx = 0 by the same substitution: f(1/u) u^{-2} = -ln u/(1+u)²
        var neighbour = ImproperIntegrals.Evaluate(Expression.Ln(x) / Expression.Pow(1 + x, 2), x, 0, null);
        Assert.Equal(Convergence.Convergent, neighbour.Convergence);
        Assert.Equal(Rational.Zero, neighbour.Value);

        // ∫_0^∞ ln²x/(1+x²) dx = π³/8 = 3.87578458503747... (x = e^t gives ∫ t² sech t dt / 2); no symmetry, numerical value
        var square = ImproperIntegrals.Evaluate(Expression.Pow(Expression.Ln(x), 2) / (1 + x * x), x, 0, null);
        Assert.Equal(Convergence.Convergent, square.Convergence);
        Close(new Rational(387578458503747, 100_000_000_000_000), square.Value, new Rational(1, 1_000_000_000));

        // divergent controls: ln x/(1+x) ~ x^{-1} ln x at ∞ (p = 1, k = 1 ≥ -1);
        // ln x/(x²+x) ~ x^{-1} ln x at 0 (t = x: power 1 is not below 1)
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(Expression.Ln(x) / (1 + x), x, 0, null).Convergence);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(Expression.Ln(x) / (x * x + x), x, 0, null).Convergence);
    }
}
