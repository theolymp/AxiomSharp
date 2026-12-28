using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

/// <summary>Trigonometric, hyperbolic and dyadic infinite products, checked against partial products.</summary>
public class TelescopingFamilyProductTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly Expression Two = Expression.Constant(new Rational(2));
    private static readonly Expression Three = Expression.Constant(new Rational(3));
    private static readonly Expression One = Expression.Constant(Rational.One);

    private static Expression Halving(Expression x) => x / Expression.Pow(Two, K);

    public static TheoryData<int> Families => [.. Enumerable.Range(0, 9)];

    private static Expression Factor(int family, Expression x)
    {
        var sin = Expression.Sin(x / Expression.Pow(Three, K));
        var sinh = Expression.Sinh(x / Expression.Pow(Three, K));
        var tan = Expression.Function("tan", Halving(x));
        var tanh = Expression.Tanh(Halving(x));
        var four = Expression.Constant(new Rational(4, 3));
        return family switch
        {
            0 => Expression.Cos(Halving(x)),
            1 => Expression.Cosh(Halving(x)),
            2 => Two * Expression.Cos(Halving(x)) - One,
            3 => Two * Expression.Cosh(Halving(x)) - One,
            4 => One - four * Expression.Pow(sin, Two),
            5 => One + four * Expression.Pow(sinh, Two),
            6 => One - Expression.Pow(tan, Two),
            7 => One + Expression.Pow(tanh, Two),
            _ => Expression.Cos(x * Expression.Pow(Two, -K)),
        };
    }

    private static double Partial(Expression f, int from, int count, Rational x)
    {
        double product = 1;
        for (int k = from; k < from + count; k++)
        {
            product *= f.Evaluate(("k", new Rational(k)), ("x", x)).ToDouble();
        }

        return product;
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void Value_agrees_with_the_partial_product(int family)
    {
        foreach (int from in new[] { 0, 2 })
        {
            var f = Factor(family, X);
            var result = InfiniteProducts.Evaluate(f, K, from);
            Assert.NotNull(result);
            Assert.Equal(ProductBehaviour.Converges, result.Behaviour);
            var at = new Rational(7, 10);
            double value = result.Value!.Evaluate(("x", at)).ToDouble();
            Assert.Equal(Partial(f, from, 30, at), value, 10);
        }
    }

    [Fact]
    public void Requirements_and_constants()
    {
        var cos = InfiniteProducts.Evaluate(Expression.Cos(Halving(X)), K, 1)!;
        Assert.Equal(2, cos.Requirements.Length);
        Assert.Equal("(sin(x) / x)", cos.Value!.ToString());
        Assert.Empty(InfiniteProducts.Evaluate(Expression.Cos(Halving(One)), K, 1)!.Requirements);
        // Viete: prod_{k >= 1} cos(pi / 2^(k+1)) = 2 / pi
        var viete = InfiniteProducts.Evaluate(Expression.Cos(Expression.Pi / Expression.Pow(Two, K + One)), K, 1)!;
        Assert.Equal(2 / Math.PI, viete.Value!.Evaluate().ToDouble(), 12);
        // cos(pi/2) is a factor
        var zero = InfiniteProducts.Evaluate(Expression.Cos(Halving(Expression.Pi)), K, 0)!;
        Assert.Equal(ProductBehaviour.ZeroFactor, zero.Behaviour);
        // 1 - 4/3 sin^2(pi/3) = 0 is the second factor
        var third = Expression.Pow(Expression.Sin(Expression.Pi / Expression.Pow(Three, K)), Two);
        var sinZero = InfiniteProducts.Evaluate(One - Expression.Constant(new Rational(4, 3)) * third, K, 0)!;
        Assert.Equal(ProductBehaviour.ZeroFactor, sinZero.Behaviour);
        Assert.Null(InfiniteProducts.Evaluate(Expression.Cos(Halving(Expression.Sqrt(Two))), K, 0));
        Assert.Null(InfiniteProducts.Evaluate(Expression.Cos(X / Expression.Pow(Three, K)), K, 0));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(5, false)]
    [InlineData(2, true)]
    public void Dyadic_products(int b, bool alternating)
    {
        var power = Expression.Pow(X, Expression.Pow(Expression.Constant(new Rational(b)), K));
        Expression f = alternating
            ? One - power + Expression.Pow(power, Two)
            : Enumerable.Range(1, b - 1).Aggregate(One, (s, t) => s + Expression.Pow(power, Expression.Constant(new Rational(t))));
        foreach (int from in new[] { 0, 1 })
        {
            var result = InfiniteProducts.Evaluate(f, K, from)!;
            Assert.Equal(2, result.Requirements.Length);
            var at = new Rational(2, 5);
            Assert.Equal(Partial(f, from, 6, at), result.Value!.Evaluate(("x", at)).ToDouble(), 10);
        }
    }

    [Fact]
    public void Dyadic_boundary_and_constants()
    {
        InfiniteProduct At(int x, int from = 0)
            => InfiniteProducts.Evaluate(One + Expression.Pow(Expression.Constant(new Rational(x)), Expression.Pow(Two, K)), K, from)!;

        var half = InfiniteProducts.Evaluate(One + Expression.Pow(Expression.Constant(new Rational(1, 2)), Expression.Pow(Two, K)), K, 0)!;
        Assert.Equal(Expression.Constant(new Rational(2)).Evaluate(), half.Value!.Evaluate());
        Assert.Equal(ProductBehaviour.DivergesToInfinity, At(2).Behaviour);
        Assert.Equal(ProductBehaviour.DivergesToInfinity, At(1).Behaviour);
        Assert.Equal(ProductBehaviour.ZeroFactor, At(-1).Behaviour);
        Assert.Equal(ProductBehaviour.DivergesToInfinity, At(-1, 1).Behaviour);
    }

    public static TheoryData<int, int> SpecialPoints
    {
        get
        {
            var data = new TheoryData<int, int>();
            for (int family = 0; family < 8; family++)
            {
                data.Add(family, 0);
                data.Add(family, 1);
            }

            return data;
        }
    }

    // x = q pi with q in steps of 1/12: wherever all requirements hold, the partial products tend to the value, which is not 0
    [Theory]
    [MemberData(nameof(SpecialPoints))]
    public void Requirements_exclude_zero_factors(int family, int from)
    {
        var result = InfiniteProducts.Evaluate(Factor(family, X), K, from)!;
        for (int twelfths = -48; twelfths <= 48; twelfths++)
        {
            var at = twelfths * Math.PI / 12;
            double product = 1;
            for (int k = from; k < from + 40; k++)
            {
                product *= Numeric(family, at, k);
            }

            var x = new Rational((long)Math.Round(at * 1e12), 1_000_000_000_000);
            bool excluded = result.Requirements.Any(r => !HoldsNumerically(r.Condition, x));
            if (Math.Abs(product) < 1e-9 || (family == 6 && Math.Abs(at / Math.Pow(2, from)) >= Math.PI / 2))
            {
                Assert.True(excluded, $"family {family}, x = {twelfths} pi/12");
            }
            else if (twelfths != 0 || !excluded) // at 0 the formulas that divide by theta are excluded
            {
                Assert.False(excluded, $"family {family}, x = {twelfths} pi/12");
                double value = result.Value!.Evaluate(("x", x)).ToDouble();
                Assert.True(Math.Abs(value - product) <= 1e-7 * Math.Max(1, Math.Abs(product)), $"family {family}, x = {twelfths} pi/12: {value} {product}");
            }
        }
    }

    // the requirements involve multiples of pi, so sides closer than 1e-8 count as equal
    private static bool HoldsNumerically(Condition condition, Rational x)
    {
        var relation = Assert.IsType<Condition.Relation>(condition);
        double difference = relation.Left.Evaluate(("x", x)).ToDouble() - relation.Right.Evaluate(("x", x)).ToDouble();
        int sign = Math.Abs(difference) < 1e-8 ? 0 : Math.Sign(difference);
        var zero = Expression.Constant(Rational.Zero);
        return new Condition.Relation(Expression.Constant(new Rational(sign)), relation.Kind, zero).Holds();
    }

    private static double Numeric(int family, double x, int k)
    {
        double half = x / Math.Pow(2, k), third = x / Math.Pow(3, k);
        return family switch
        {
            0 => Math.Cos(half),
            1 => Math.Cosh(half),
            2 => 2 * Math.Cos(half) - 1,
            3 => 2 * Math.Cosh(half) - 1,
            4 => 1 - 4.0 / 3 * Math.Pow(Math.Sin(third), 2),
            5 => 1 + 4.0 / 3 * Math.Pow(Math.Sinh(third), 2),
            6 => 1 - Math.Pow(Math.Tan(half), 2),
            _ => 1 + Math.Pow(Math.Tanh(half), 2),
        };
    }
}
