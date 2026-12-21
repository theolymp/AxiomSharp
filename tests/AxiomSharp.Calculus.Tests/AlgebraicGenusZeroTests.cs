using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class AlgebraicGenusZeroTests
{
    private static readonly VariableExpression x = Variable("x");

    // F' = f at three points of the real domain, tolerance 1e-10 (derivative of F evaluated symbolically)
    private static void Decided(Expression f, params double[] points)
    {
        var r = RischIntegration.Integrate(f, "x");
        Assert.Equal(RischOutcome.Elementary, r.Outcome);
        var dF = r.Antiderivative!.Differentiate("x");
        Assert.Equal(3, points.Length);
        foreach (var p in points)
        {
            double At(Expression e) => e.Substitute(x, Rational.FromDouble(p)).Evaluate().ToDouble();
            Assert.Equal(At(f), At(dF), 1e-10);
        }
    }

    [Fact]
    public void Square_root_of_a_quadratic()
    {
        // y = t - x (Euler): 1/(x√(x²+1)) = -arsinh(1/x) = (1/2) ln((√(x²+1) - 1)/(√(x²+1) + 1))
        Decided(1 / (x * Sqrt(x * x + 1)), 0.5, 2, 3.5);
        // ∫√(x²+2x+3)dx: with u = x+1, ((x+1)/2)√(x²+2x+3) + ln(x+1+√(x²+2x+3))
        Decided(Sqrt(x * x + 2 * x + 3), -2, 0.5, 3);
        // x/√(1-x²) = -√(1-x²) on (-1, 1)
        Decided(x / Sqrt(1 - x * x), -0.6, 0.1, 0.8);
        // ∫√(x²-1)/x dx = √(x²-1) - arctan √(x²-1), |x| > 1
        Decided(Sqrt(x * x - 1) / x, 1.5, 2, 4);
        // rationalising the denominator: 1/(x + √(x²+1)) = √(x²+1) - x
        Decided(1 / (x + Sqrt(x * x + 1)), -1.5, 0.3, 2);
        // x/(x+√(1-x²)): rationalised by (x-√(1-x²)), the pole of the result is at 2x² = 1, irrational (needs √2 in the logarithm)
        Decided(x / (x + Sqrt(1 - x * x)), -0.7, 0.2, 0.9);
        // 1/(x√(2x-x²)) = -√(2x-x²)/x² · 1/(2-x)... checked by F = -√((2-x)/x), 0 < x < 2
        Decided(1 / (x * Sqrt(2 * x - x * x)), 0.3, 1, 1.8);
    }

    [Fact]
    public void Root_of_a_linear_fraction()
    {
        // t² = (x+1)/(x-1): x = (t²+1)/(t²-1), dx = -4t/(t²-1)² dt, integrand t
        Decided(Sqrt((x + 1) / (x - 1)), 1.5, 3, 7);
        // t² = x/(x+1) on x > 0
        Decided(Sqrt(x / (x + 1)), 0.4, 1, 5);
        // t³ = (x+1)/(x-1)
        Decided(Function("cbrt", (x + 1) / (x - 1)), 1.5, 3, 7);
        // u = x^(1/6): √x/(1+∛x)
        Decided(Sqrt(x) / (1 + Function("cbrt", x)), 0.3, 1, 4);
        // t = √x: 1/(1+√x) = 2t/(1+t) dt
        Decided(1 / (1 + Sqrt(x)), 0.3, 1, 4);
    }

    [Fact]
    public void Letters_with_a_known_sign()
    {
        var a = Variable("a");
        using (Assumptions.That(a > 0))
        {
            // 1/(x√(x²+a)) = -(1/√a) arsinh(√a/x) for a > 0
            var f = 1 / (x * Sqrt(x * x + a));
            var r = RischIntegration.Integrate(f, "x");
            Assert.Equal(RischOutcome.Elementary, r.Outcome);
            var dF = r.Antiderivative!.Differentiate("x");
            foreach (var p in new[] { 0.5, 2, 4 })
            {
                double At(Expression e) => e.Substitute(x, Rational.FromDouble(p)).Substitute(a, new Rational(3, 2)).Evaluate().ToDouble();
                Assert.Equal(At(f), At(dF), 1e-10);
            }
        }
    }
}
