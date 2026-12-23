using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Integrals and inverse transforms with denominators whose roots have no simple closed form: exact sums over the roots.</summary>
public class RootSumTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression s = Expression.Variable("s");
    private static readonly Expression t = Expression.Variable("t");
    private static readonly Expression z = Expression.Variable("z");
    private static readonly Expression n = Expression.Variable("n");

    private static Expression P(Expression b, int k) => Expression.Pow(b, k);

    private static void Near(Rational expected, Rational actual, int digits = 25)
        => Assert.True(Rational.Abs(expected - actual) < Rational.One / Rational.Pow(10, digits), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    // F' = f at several points; the reference for the integral is an independent Gauss-like rule (composite Simpson)
    private static Expression Antiderivative(Expression f)
    {
        var F = Antiderivatives.TryIntegrate(f, "x");
        Assert.NotNull(F);
        var d = F.Differentiate("x");
        foreach (var p in new Rational[] { new(-5, 2), new(1, 3), 2 })
        {
            Near(f.Evaluate(("x", p)), d.Evaluate(("x", p)));
        }

        return F;
    }

    private static double Simpson(Expression f, double a, double b, int steps = 400)
    {
        double h = (b - a) / steps, sum = 0;
        for (int k = 0; k <= steps; k++)
        {
            sum += (k == 0 || k == steps ? 1 : k % 2 == 1 ? 4 : 2) * f.Evaluate(("x", Rational.FromDouble(a + k * h))).ToDouble();
        }

        return sum * h / 3;
    }

    [Fact]
    public void Integrals_with_irreducible_factors_of_high_degree()
    {
        foreach (var f in new[]
        {
            1 / (P(x, 4) + x + 1), x * x / (P(x, 4) + 2), 1 / (P(x, 6) + x + 3), (P(x, 3) + 1) / ((x * x + 1) * (P(x, 4) + x + 1)),
            1 / P(P(x, 4) + x + 1, 2),
        })
        {
            var F = Antiderivative(f);
            Assert.Equal(Simpson(f, -1, 2), (F.Evaluate(("x", 2)) - F.Evaluate(("x", -1))).ToDouble(), 1e-8);
        }
    }

    [Fact]
    public void Integral_with_a_cubic_denominator()
    {
        // x³ + x + 1 has one real root near -0.68: integrate on both sides of it
        var f = 1 / (P(x, 3) + x + 1);
        var F = Antiderivative(f);
        Assert.Equal(Simpson(f, 0, 2), (F.Evaluate(("x", 2)) - F.Evaluate(("x", 0))).ToDouble(), 1e-8);
        Assert.Equal(Simpson(f, -3, -1), (F.Evaluate(("x", -1)) - F.Evaluate(("x", -3))).ToDouble(), 1e-8);
    }

    [Fact]
    public void Improper_integral_up_to_infinity()
    {
        // ∫₀^∞ dx/(x⁴ + x + 1) = -F(0); the substitution x = u/(1 - u) gives a proper integral for Simpson's rule:
        // dx = du/(1 - u)², x⁴ + x + 1 = (u⁴ + u(1 - u)³ + (1 - u)⁴)/(1 - u)⁴
        var r = ImproperIntegrals.Evaluate(1 / (P(x, 4) + x + 1), x, 0, null);
        Assert.True(r is { Converges: true, IsExact: true }, r.ToString());
        Assert.Equal(Simpson(P(1 - x, 2) / (P(x, 4) + x * P(1 - x, 3) + P(1 - x, 4)), 0, 1), r.Value!.Value.ToDouble(), 1e-8);
    }

    [Fact]
    public void Two_factors_give_two_sums()
    {
        var f = 1 / ((P(x, 3) + x + 1) * (P(x, 5) - x - 1));
        Antiderivative(f);
    }

    [Fact]
    public void Simple_denominators_keep_their_closed_forms()
    {
        Assert.DoesNotContain("RootSum", Antiderivatives.TryIntegrate(1 / (P(x, 4) + 1), "x")!.ToString());
        Assert.DoesNotContain("RootSum", Transforms.Laplace.InverseTransform(1 / (P(s, 3) + s + 1), (VariableExpression)s, (VariableExpression)t).ToString());
        Assert.DoesNotContain("RootSum", Transforms.Laplace.InverseTransform(1 / (P(s, 4) + 1), (VariableExpression)s, (VariableExpression)t).ToString());
    }

    [Fact]
    public void Inverse_Laplace_transform()
    {
        // f = L⁻¹{1/(s⁴ + s + 1)} = Σ (-1)^k … : the series of 1/(s⁴ + s + 1) in 1/s is s⁻⁴ - s⁻⁷ - s⁻⁸ + s⁻¹⁰ + 2 s⁻¹¹ + s⁻¹² - …
        var f = Transforms.Laplace.InverseTransform(1 / (P(s, 4) + s + 1), (VariableExpression)s, (VariableExpression)t);
        Assert.IsType<RootSumExpression>(f);
        // coefficients c_k of s^-k from (s⁴ + s + 1) F = 1: c_{k+4} = -c_{k+1} - c_k; f(t) = Σ c_k t^{k-1}/(k-1)!
        var c = new Rational[60];
        c[4] = 1;
        for (int k = 5; k < 60; k++)
        {
            c[k] = -c[k - 3] - c[k - 4];
        }

        Rational series = 0, power = 1, factorial = 1, at = new(3, 2);
        for (int k = 1; k < 60; k++)
        {
            if (k > 1) { power *= at; factorial *= k - 1; }
            series += c[k] * power / factorial;
        }
        Near(series, f.Evaluate(("t", at)));
        Near(0, f.Evaluate(("t", 0)));
        // the initial values are traces: f(0) = f'(0) = f''(0) = 0, f'''(0) = 1
        Expression d = f;
        for (int k = 0; k < 4; k++)
        {
            Assert.Equal(Expression.Constant(k == 3 ? 1 : 0), d.Substitute("t", Expression.Constant(0)).Simplify());
            d = d.Differentiate("t");
        }
    }

    [Fact]
    public void Inverse_Laplace_transform_of_a_repeated_factor_with_further_poles()
    {
        // check by the forward definition: ∫₀^∞ f e^{-st} dt is not needed, the series in 1/s is compared instead
        var f = Transforms.Laplace.InverseTransform(1 / ((s - 1) * P(P(s, 4) + s + 1, 2)), (VariableExpression)s, (VariableExpression)t);
        // (s - 1)(s⁴ + s + 1)² F = 1 with the coefficients of the product, highest first
        var q = new[] { 1, -1, 0, 2, 0, -2, 1, 1, -1, -1 };
        // (s⁴+s+1)² = s⁸ + 2s⁵ + 2s⁴ + s² + 2s + 1, times (s - 1): s⁹ - s⁸ + 2s⁶ + 0s⁵ - 2s⁴ + s³ + s² - s - 1
        var c = new Rational[80];
        c[9] = 1;
        for (int k = 10; k < 80; k++)
        {
            for (int j = 1; j < q.Length; j++)
            {
                c[k] -= q[j] * c[k - j];
            }
        }

        Rational series = 0, power = 1, factorial = 1, at = 2;
        for (int k = 1; k < 80; k++)
        {
            if (k > 1) { power *= at; factorial *= k - 1; }
            series += c[k] * power / factorial;
        }
        Near(series, f.Evaluate(("t", at)), 20);
    }

    [Fact]
    public void Inverse_Z_transform()
    {
        // F = z⁴/(z⁴ - z - 1): x[n] = x[n-3] + x[n-4] with x[0] = 1
        var f = Transforms.ZTransform.InverseTransform(P(z, 4) / (P(z, 4) - z - 1), (VariableExpression)z, (VariableExpression)n);
        var sequence = new Rational[16];
        for (int k = 0; k < 16; k++)
        {
            sequence[k] = k == 0 ? 1 : (k >= 3 ? sequence[k - 3] : 0) + (k >= 4 ? sequence[k - 4] : 0);
            Assert.Equal(Expression.Constant(sequence[k]), f.Substitute("n", Expression.Constant(k)).Simplify());
        }
    }

    [Fact]
    public void Domains_of_fresh_symbols_survive()
    {
        var scope = new SymbolScope();
        scope.Positive(out var u);
        var F = (1 / (P(u, 4) + u + 1)).Integrate(u);
        Assert.Equal(u.Symbol, Assert.Single(F.GetSymbols()));
        Near((1 / (P(x, 4) + x + 1)).Evaluate(("x", 2)), F.Differentiate(u).Evaluate(u.Is(2)));
    }
}
