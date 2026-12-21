using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class GaussianQuadratureTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static void Close(Rational expected, Rational actual, Rational? tol = null) =>
        Assert.True(Rational.Abs(expected - actual) < (tol ?? Tol), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Rules_are_exact_up_to_degree_2n_minus_1()
    {
        // ∫_0^1 x^k dx = 1/(k+1); the n-point rule integrates degree 2n-1 exactly (to the 30-digit nodes), any n
        foreach (var n in new[] { 1, 2, 3, 4, 5, 6, 9, 12 })
        {
            int k = 2 * n - 1;
            var r = NumericalIntegration.GaussianQuadrature(Expression.Pow(x, k), "x", 0, 1, n);
            Close(new Rational(1, k + 1), r.Value);
        }
        // degree 2n is not exact: ∫_{-1}^{1} x² dx = 2/3, the 1-point (midpoint) rule gives 0
        Assert.Equal(Rational.Zero, NumericalIntegration.GaussianQuadrature(x * x, "x", -1, 1, 1).Value);
    }

    [Fact]
    public void Known_nodes_and_weights()
    {
        // n = 2: ±1/√3, weights 1;  n = 3: 0, ±√(3/5), weights 8/9, 5/9 (roots of P_3 = (5x³ - 3x)/2)
        var two = Integration.GaussianQuadrature(t => t * t * t * t, -1, 1, 2);
        // 2 · (1/√3)^4 = 2/9
        Close(new Rational(2, 9), two);
        var three = Integration.GaussianQuadrature(t => t * t * t * t, -1, 1, 3);
        // 2 · 5/9 · (3/5)² = 2/5 = ∫_{-1}^{1} x^4 dx (degree 4 ≤ 5: exact)
        Close(new Rational(2, 5), three);
    }

    [Fact]
    public void Smooth_integrand_converges_and_estimates_the_error()
    {
        // ∫_0^1 e^x dx = e - 1; the Gauss error for e^x on [0,1] is (1/2)^{2n+1} (n!)^4 / ((2n+1) ((2n)!)^3) · e^ξ, below 1e-21 for n = 10
        var r = NumericalIntegration.GaussianQuadrature(Expression.Exp(x), "x", 0, 1, 10);
        Close(RationalMath.E(40) - 1, r.Value, new Rational(1, BigInteger.Pow(10, 20)));
        Assert.True(r.ErrorEstimate < new Rational(1, BigInteger.Pow(10, 20)));
        Assert.Throws<ArgumentOutOfRangeException>(() => NumericalIntegration.GaussianQuadrature(x, "x", 0, 1, 0));
    }
}
