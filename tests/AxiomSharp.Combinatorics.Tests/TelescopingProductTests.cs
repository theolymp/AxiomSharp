using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

// The reference is the product itself, multiplied out exactly for several upper bounds.
public class TelescopingProductTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");

    private static ClosedProduct Check(Expression f, int from, params (string Name, Rational Value)[] letters)
    {
        var product = FiniteProducts.ClosedForm(f, K, from, N);
        Assert.NotNull(product);
        var values = letters.ToDictionary(l => l.Name, l => l.Value);
        var expected = Rational.One;
        for (int n = from - 1; n < from + 7; n++)
        {
            if (n >= from)
            {
                values["k"] = n;
                expected *= f.Evaluate(values);
            }

            values["n"] = n;
            if (n >= product.ValidFrom)
            {
                double actual = product.Value.Evaluate(values).ToDouble();
                Assert.Equal(1, expected.IsZero ? 1 + actual : actual / expected.ToDouble(), 1e-10);
            }
        }

        return product;
    }

    [Fact]
    public void Factors_with_complex_zeros_telescope()
    {
        // (k^2 + k + 1)/(k^2 - k + 1) = p(k + 1)/p(k) with p(k) = k^2 - k + 1, so the product is p(n + 1)/p(1) = n^2 + n + 1
        var simple = Check((K * K + K + 1) / (K * K - K + 1), 1);
        Assert.Equal((N * N + N + 1).Simplify(), simple.Value);

        // (k - 1)/(k + 1) gives 2/(n (n + 1)) from k = 2 on, the quadratics (n^2 + n + 1)/3
        var cubes = Check((K.Power(3) - 1) / (K.Power(3) + 1), 2);
        Assert.DoesNotContain("gamma", cubes.Value.ToString());
        Check((K * K + 1) / ((K + 3) * (K + 3) + 1), 0);
        Check((K.Power(3) - 2) / ((K + 1).Power(3) - 2), 1);
        Check((K * K + 1).Power(2) / ((K * K + 2 * K + 2) * (K * K - 2 * K + 2)), 1);
    }

    [Fact]
    public void Irrational_zeros_that_differ_by_integers_need_no_gamma_values()
    {
        var product = Check((K * K - 2) / ((K + 1) * (K + 1) - 2), 1);
        Assert.DoesNotContain("gamma", product.Value.ToString());
        Check((K * K - 2) * ((K + 1) * (K + 1) - 2), 2);
    }

    [Fact]
    public void Letters_in_factors_of_higher_degree()
    {
        var product = Check((K * K + X) / ((K + 1) * (K + 1) + X), 1, ("x", new Rational(3, 7)));
        Assert.DoesNotContain("gamma", product.Value.ToString());
        Check((X * K * K + Y) / (X * (K - 2) * (K - 2) + Y), 1, ("x", new Rational(3, 7)), ("y", new Rational(5, 2)));
        Check((K.Power(3) + X) / ((K + 1).Power(3) + X), 0, ("x", new Rational(3, 7)));
        Check(2 * (K * K + X) * (K + Y) / (3 * Y * ((K + 1) * (K + 1) + X) * (K + 2)), 1, ("x", new Rational(3, 7)), ("y", new Rational(5, 2)));
    }

    [Fact]
    public void Expanded_products_of_linear_factors()
    {
        Check(1 - X * X / (K * K), 1, ("x", new Rational(3, 7)));
        Check(K * K + (X + Y) * K + X * Y, 2, ("x", new Rational(3, 7)), ("y", new Rational(5, 2)));
        // the factor (k - 3) vanishes at k = 3
        Assert.Equal(3, Check((K - 3) * (K * K - X * X), 1, ("x", new Rational(3, 7))).ValidFrom);
    }

    [Fact]
    public void A_quadratic_with_a_letter_needs_a_known_sign()
    {
        Assert.Null(FiniteProducts.ClosedForm(K * K - X, K, 1, N));
        Assert.Null(FiniteProducts.ClosedForm(K * K + 1 + X * X, K, 1, N));
        var p = Var.New("p", Domain.PositiveReals);
        var roots = Check(K * K - p, 1, ("p", new Rational(3, 7)));
        Assert.DoesNotContain("4", roots.Value.ToString());
        // k^2 + p has complex zeros, the upper bound inside a factor of higher degree is not supported
        Assert.Null(FiniteProducts.ClosedForm(K * K + p, K, 1, N));
        Assert.Null(FiniteProducts.ClosedForm((K * K + N) / ((K + 1) * (K + 1) + N), K, 1, N));
    }

    [Fact]
    public void Poles_and_conditions()
    {
        Assert.Throws<ArgumentException>(() => FiniteProducts.ClosedForm((K * K + X) / (K * K - 4), K, 1, N));
        var steps = Steps.Capture(() => FiniteProducts.ClosedForm((K * K + X) / ((K + 1) * (K + 1) + X), K, 1, N));
        Assert.Contains(steps.Steps, s => s.Rule == "condition" && s.Expression!.GetVariables().Contains("x"));
    }
}
