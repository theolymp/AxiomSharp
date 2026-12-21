#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Optimization;
using Xunit;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>Like-term collection, factor merging, constant folding, record printing and the simplification cache.</summary>
public class SimplifyTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    [Theory]
    [InlineData("x + x", "(2 * x)")]
    [InlineData("x - x", "0")]
    [InlineData("3x - x", "(2 * x)")]
    [InlineData("x * x", "(x^2)")]
    [InlineData("2x * 3x", "(6 * (x^2))")]
    [InlineData("x * x^2", "(x^3)")]
    [InlineData("x + y + x", "((2 * x) + y)")]
    [InlineData("x*y + y*x", "(2 * (x * y))")]
    [InlineData("2x/2", "x")]
    [InlineData("(2x)^2", "(4 * (x^2))")]
    [InlineData("x + 1 + 2", "(x + 3)")]
    public void Simplify_CollectsLikeTermsAndFactors(string input, string expected)
    {
        Expression e = input switch
        {
            "x + x" => X + X,
            "x - x" => X - X,
            "3x - x" => 3 * X - X,
            "x * x" => X * X,
            "2x * 3x" => (2 * X) * (3 * X),
            "x * x^2" => X * Expression.Pow(X, 2),
            "x + y + x" => X + Y + X,
            "x*y + y*x" => X * Y + Y * X,
            "2x/2" => (2 * X) / 2,
            "(2x)^2" => Expression.Pow(2 * X, 2),
            "x + 1 + 2" => X + 1 + 2,
            _ => throw new ArgumentException(input)
        };
        Assert.Equal(expected, e.Simplify().ToString("G"));
    }

    [Fact]
    public void Simplify_FoldsExactRoots()
    {
        Assert.Equal(new Rational(2), ((ConstantExpression)Expression.Sqrt(4).Simplify()).Value);
        Assert.Equal(new Rational(4), ((ConstantExpression)Expression.Pow(8, new Rational(2, 3)).Simplify()).Value);
        // irrational roots stay symbolic
        Assert.IsType<PowerExpression>(Expression.Sqrt(2).Simplify());
    }

    [Fact]
    public void Simplify_PreservesTheValue()
    {
        var e = (X + 1) * (X + 1) - X * X - 2 * X + (Y - Y) * 7;
        var values = new Dictionary<string, Rational> { ["x"] = new Rational(5, 3), ["y"] = new Rational(-2) };
        Assert.Equal(e.Evaluate(values), e.Simplify().Evaluate(values));
    }

    [Fact]
    public void Simplify_ReportsSteps()
    {
        var solution = Steps.Capture(() => (X + X).Simplify());
        Assert.Contains(solution.Steps, s => s.Rule == "collect like terms");
    }

    [Fact]
    public void ToString_PrintsTheExpression_NotTheRecordMembers()
    {
        Assert.Equal("(x + 1)", (X + 1).ToString());
        Assert.Equal("(x^2)", Expression.Pow(X, 2).ToString());
        Assert.Equal("sin(x)", Expression.Sin(X).ToString());
        Assert.Equal("(-x)", (-X).ToString());
    }

    [Fact]
    public void Cache_DistinguishesExpressionsWithTheSameHash()
    {
        // Two different expressions must never share a cached result: simplify many near-identical
        // trees (hash collisions are likely among them) and check every result against its own input.
        ExpressionCache.ClearCache();
        for (int i = 0; i < 2000; i++)
        {
            var e = (X + i) + (X + (i + 1));
            var expected = new Rational(2) * new Rational(7) + new Rational(2 * i + 1);
            var values = new Dictionary<string, Rational> { ["x"] = new Rational(7) };
            Assert.Equal(expected, e.Simplify().Evaluate(values));
        }
    }

    [Fact]
    public void Complex_Magnitude_Argument_AndPolarForm()
    {
        var z = new ComplexOf<Rational>(new Rational(3), new Rational(4));
        Assert.Equal(new Rational(5), z.Magnitude);
        var (r, phi) = z.ToPolar();
        Assert.Equal(new Rational(5), r);
        // arg = atan(4/3) = 0.9272952180016122...
        Assert.True(Rational.Abs(phi - new Rational(9272952180016122L, 10_000_000_000_000_000L)) < new Rational(1, 1_000_000_000_000_000L));
        Assert.True(new ComplexOf<Rational>(new Rational(1), Rational.Zero).Magnitude < new ComplexOf<Rational>(new Rational(2), Rational.Zero).Magnitude);
        // |sqrt(-4)| = 2 and sqrt(-4) = 2i
        var root = ComplexOf<Rational>.Sqrt(new ComplexOf<Rational>(new Rational(-4), Rational.Zero));
        Assert.True(Rational.Abs(root.Im - 2) < new Rational(1, 1_000_000_000_000L));
        Assert.True(Rational.Abs(root.Re) < new Rational(1, 1_000_000_000_000L));
    }
}
