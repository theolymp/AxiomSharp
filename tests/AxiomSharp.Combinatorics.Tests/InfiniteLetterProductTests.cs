using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class InfiniteLetterProductTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression A = Expression.Variable("a");
    private static readonly VariableExpression B = Expression.Variable("b");

    public InfiniteLetterProductTests() => SpecialFunctionRegistration.EnsureRegistered();

    // reference: partial products P(n) = P (1 + c1/n + c2/n^2 + ...) multiplied one by one, with three Richardson steps
    private static Expression Check(Expression f, int from = 1, params Binding[] values)
    {
        var product = InfiniteProducts.Evaluate(f, K, from);
        Assert.NotNull(product);
        Assert.Equal(ProductBehaviour.Converges, product.Behaviour);
        Assert.NotNull(product.Value);

        var at = values.Aggregate(f, (e, v) => e.Substitute(v.Name, Expression.Constant(v.Value)));
        var row = new List<double>();
        double partial = 1;
        for (int j = 0; j < 1600; j++)
        {
            partial *= at.Evaluate(K.Is(from + j)).ToDouble();
            if (j + 1 is 200 or 400 or 800 or 1600)
            {
                row.Add(partial);
            }
        }

        for (int step = 1; row.Count > 1; step++)
        {
            double weight = Math.Pow(2, step);
            row = [.. row.Zip(row.Skip(1), (coarse, fine) => (weight * fine - coarse) / (weight - 1))];
        }

        double value = product.Value.Evaluate(values).ToDouble();
        Assert.True(Math.Abs(value - row[0]) <= 1e-7 * Math.Max(1, Math.Abs(row[0])), $"{f}: {product.Value} = {value}, expected {row[0]}");
        return product.Value;
    }

    [Fact]
    public void SineCosineAndTheirHyperbolicForms()
    {
        var third = X.Is(new Rational(1, 3));
        var square = X * X / (K * K);
        Assert.Equal((Expression.Sin(Expression.Pi * X) / (Expression.Pi * X)).Simplify(), Check(1 - square, 1, third));
        Assert.Equal((Expression.Sinh(Expression.Pi * X) / (Expression.Pi * X)).Simplify(), Check(1 + square, 1, third));
        var odd = 4 * X * X / ((2 * K - 1) * (2 * K - 1));
        Assert.Equal(Expression.Cos(Expression.Pi * X).Simplify(), Check(1 - odd, 1, third));
        Assert.Equal(Expression.Cosh(Expression.Pi * X).Simplify(), Check(1 + odd, 1, third));

        // 1 - x^4/k^4 = (1 - x^2/k^2)(1 + x^2/k^2)
        Check(1 - Expression.Pow(X, 4) / Expression.Pow(K, 4), 1, third);
    }

    [Fact]
    public void OtherLowerBoundsAndCentres()
    {
        foreach (int from in (int[])[2, 3, 5])
        {
            Check(1 - X * X / (K * K), from, X.Is(new Rational(5, 2)));
            Check(1 + X * X / (K * K), from, X.Is(new Rational(5, 2)));
        }

        foreach (int from in (int[])[-3, -1, 0, 1, 2, 4])
        {
            Check(1 - 4 * X * X / ((2 * K - 1) * (2 * K - 1)), from, X.Is(new Rational(1, 3)));
            Check(1 + 4 * X * X / ((2 * K - 1) * (2 * K - 1)), from, X.Is(new Rational(1, 3)));

            // below the centre as well: zeros 1 +- x, poles 1/2 and 3/2
            Check((K - 1 - X) * (K - 1 + X) / ((K - R(1, 2)) * (K - R(3, 2))), from, X.Is(new Rational(1, 3)));
            Check(((K - 1) * (K - 1) + X * X) / ((K - R(1, 2)) * (K - R(3, 2))), from, X.Is(new Rational(1, 3)));
        }
    }

    [Fact]
    public void TelescopingAndGammaValues()
    {
        var values = new Binding[] { A.Is(new Rational(1, 3)), B.Is(new Rational(3, 4)) };
        // (k+a)(k+a+3) / ((k+a+1)(k+a+2)) leaves (a+1)/(a+3) ... in both directions
        Assert.Empty(Check((K + A) * (K + A + 3) / ((K + A + 1) * (K + A + 2)), 1, values).ToString()!.Split("gamma").Skip(1));
        Check((K + A + 1) * (K + A + 2) / ((K + A) * (K + A + 3)), 2, values);
        Check((K + A) * (K + B) / (K * (K + A + B)), 1, values);
        Check((A * K + 1) * (B * K + 1) / (K * (A * B * K + A + B)), 1, values);
        Check((K + A) * (K - A) / ((K + B) * (K - B)), 1, values);
        // the same factor twice: 2a is no integer for general a
        Check((K + A) * (K + A) / (K * (K + 2 * A)), 1, values);
    }

    [Fact]
    public void ALetterOfKnownSignMayStandUnderTheRoot()
    {
        var p = Var.New("p", Domain.PositiveReals);
        var value = Check(1 - p / (K * K), 1, p.Is(new Rational(1, 4)));
        Assert.Contains("sin", value.ToString());
        Assert.Contains("sinh", Check(1 + p / (K * K), 1, p.Is(new Rational(1, 4))).ToString());

        // without a domain the sign is open: the sine form is returned together with x > 0
        var open = InfiniteProducts.Evaluate(1 - X / (K * K), K, 1)!;
        Assert.Equal(ProductBehaviour.Converges, open.Behaviour);
        Assert.Contains("sin", open.Value!.ToString());
        Assert.Contains("x > 0", Assert.Single(open.Requirements).ToString());
    }

    [Fact]
    public void RejectedProductsAndZeroFactors()
    {
        // convergence depends on x, or the limit is 0
        Assert.Null(InfiniteProducts.Evaluate(1 + X / K, K, 1));
        Assert.Null(InfiniteProducts.Evaluate(X / K, K, 1));
        Assert.Null(InfiniteProducts.Evaluate(1 + Expression.Sin(X) / (K * K), K, 1));
        // no closed form through reflection: x^3
        Assert.Null(InfiniteProducts.Evaluate(1 + (X * X * X + 1) / (K * K * K), K, 1)!.Value);
        Assert.Equal(ProductBehaviour.ZeroFactor, InfiniteProducts.Evaluate((K - 2) * (K + 2 + X) / (K * (K + X)), K, 1)!.Behaviour);
        Assert.Throws<ArgumentException>(() => InfiniteProducts.Evaluate((K - X) * (K + X) / ((K - 2) * (K + 2)), K, 1));
    }

    private static Expression R(int p, int q) => Expression.Constant(new Rational(p, q));
}
