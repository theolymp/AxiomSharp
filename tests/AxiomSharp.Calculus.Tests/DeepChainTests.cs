using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Long sums and products are left-deep trees, and functions can be nested deeply. The common operations must handle them on the 1 MB thread
/// stack that Windows gives to threads by default.
/// </summary>
public class DeepChainTests
{
    private const int Terms = 3000;

    private const int Factors = 4000;

    private const int Levels = 2000;

    // Simplifying a series re-collects every partial sum, so it is kept shorter for the run time.
    private const int SeriesTerms = 1000;

    [Fact]
    public void LongSum_CommonOperations_FitInAOneMegabyteStack() => OnSmallStack(() =>
    {
        var x = Expression.Variable("x");
        Expression sum = x;
        for (int i = 1; i <= Terms; i++)
        {
            sum += i;
        }

        // x + 1 + 2 + ... + n = x + n(n+1)/2
        var total = new Rational(Terms * (Terms + 1) / 2);
        sum.Simplify().Should().Be(x + Expression.Constant(total));
        SymbolicDifferentiation.Differentiate(sum, "x").Should().Be(Expression.Constant(Rational.One));
        Assert.Equal(total, sum.Compile(x).Invoke(Rational.Zero));
        sum.ToLatex().Should().StartWith("x + 1 + 2 + 3").And.EndWith($"+ {Terms}");
        sum.ToTypst().Should().StartWith("x + 1 + 2 + 3");
        sum.ContainsVariable("x").Should().BeTrue();
    });

    [Fact]
    public void LongSeries_DerivativeAndSimplify_FitInAOneMegabyteStack() => OnSmallStack(() =>
    {
        var x = Expression.Variable("x");
        Expression series = x;
        for (int i = 2; i <= SeriesTerms; i++)
        {
            series += Expression.Power(x, Expression.Constant(new Rational(i))) / i;
        }

        // d/dx x^i / i = x^(i-1), so the derivative at x = 1 counts the terms.
        var derivative = SymbolicDifferentiation.Differentiate(series, "x");
        Assert.Equal(new Rational(SeriesTerms), derivative.Compile(x).Invoke(Rational.One));
        Assert.Equal(Rational.Zero, series.Simplify().Compile(x).Invoke(Rational.Zero));
        series.ToLatex().Should().Contain($"x^{{{SeriesTerms}}}");
    });

    [Fact]
    public void LongSum_EqualAndHash_FitInAOneMegabyteStack() => OnSmallStack(() =>
    {
        Expression Build()
        {
            Expression e = Expression.Variable("x");
            for (int i = 1; i <= Terms; i++)
            {
                e += i;
            }

            return e;
        }

        var first = Build();
        var second = Build();
        second.GetHashCode().Should().Be(first.GetHashCode());
        second.Equals(first).Should().BeTrue();
        second.Equals(first + 1).Should().BeFalse();
    });

    [Fact]
    public void LongProduct_DerivativeAndTidy_FitInAOneMegabyteStack() => OnSmallStack(() =>
    {
        var x = Expression.Variable("x");
        Expression product = x;
        for (int i = 1; i <= Factors; i++)
        {
            product *= x;
        }

        // x * x * ... * x = x^(n+1), so the derivative at x = 1 is n + 1.
        Assert.Equal(Rational.One, product.Tidy().Compile(x).Invoke(Rational.One));
        var derivative = SymbolicDifferentiation.Differentiate(product, "x");
        Assert.Equal(new Rational(Factors + 1), derivative.Compile(x).Invoke(Rational.One));
    });

    [Fact]
    public void NestedFunctions_SimplifyAndTypeset_FitInAOneMegabyteStack() => OnSmallStack(() =>
    {
        Expression Build()
        {
            Expression e = Expression.Variable("x");
            for (int i = 0; i < Levels; i++)
            {
                e = Expression.Sin(e);
            }

            return e;
        }

        var nested = Build();
        nested.Simplify().Equals(Build()).Should().BeTrue();
        nested.GetVariables().Should().Equal("x");
        var opening = string.Concat(Enumerable.Repeat(@"\sin\left(", Levels - 1));
        var closing = string.Concat(Enumerable.Repeat(@"\right)", Levels - 1));
        nested.ToLatex().Should().Be(opening + @"\sin x" + closing);
        nested.ToTypst().Should().Be(
            string.Concat(Enumerable.Repeat("sin (", Levels - 1)) + "sin x" + new string(')', Levels - 1));
    });

    [Fact]
    public void Parse_DeeplyNestedText_ThrowsInsteadOfOverflowing() => OnSmallStack(() =>
    {
        const int deep = 100_000;
        string[] texts =
        [
            string.Concat(Enumerable.Repeat("sin(", deep)) + "x" + new string(')', deep),
            "sin " + new string('(', deep) + "x" + new string(')', deep),
            new string('-', deep) + "x",
            string.Join("^", Enumerable.Repeat("x", deep)),
            new string('√', deep) + "x",
        ];
        foreach (var text in texts)
        {
            Action parse = () => Expression.Parse(text);
            parse.Should().Throw<FormatException>().WithMessage("*nested more than 400 levels*");
            Expression.TryParse(text, out _).Should().BeFalse();
        }

        // 400 levels are still read.
        Expression.Parse(new string('(', 400) + "x" + new string(')', 400)).Should().Be(Expression.Variable("x"));
        Expression.Parse(string.Concat(Enumerable.Repeat("sin(", 400)) + "x" + new string(')', 400)).Should().NotBeNull();
    });

    private static void OnSmallStack(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            },
            1024 * 1024);
        thread.Start();
        thread.Join();
        failure.Should().BeNull();
    }
}
