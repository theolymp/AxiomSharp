using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>
/// A product takes the value 0 as soon as one factor takes it, also when the range of the other factor is only known as an
/// open interval (the enclosure of pi, or an open domain). The simplifier must not call "product ≠ 0" proved then.
/// </summary>
public class RangeZeroProductTests
{
    private static readonly Expression X = new SymbolScope().Variable("x", Domain.Reals);

    [Fact]
    public void ZeroTimesPiIsZero()
    {
        var product = new MultiplyExpression(Expression.Constant(Rational.Zero), Expression.Pi);
        Assert.NotEqual(Condition.True, product.NotEqualTo(0).Simplify());
        Assert.NotEqual(Condition.False, product.EqualTo(0).Simplify());
        Assert.NotEqual(Condition.True, (product > 0).Simplify());
    }

    // x² π is 0 at x = 0, so neither "≠ 0" nor "> 0" holds for every real x; "≥ 0" does.
    [Fact]
    public void SquareTimesPiCanVanish()
    {
        foreach (var product in new[] { new MultiplyExpression(Expression.Pow(X, 2), Expression.Pi), new MultiplyExpression(Expression.Pi, Expression.Pow(X, 2)) })
        {
            Assert.NotEqual(Condition.True, product.NotEqualTo(0).Simplify());
            Assert.NotEqual(Condition.True, (product > 0).Simplify());
            Assert.NotEqual(Condition.False, (product <= 0).Simplify());
            Assert.Equal(Condition.True, (product >= 0).Simplify());
        }
    }

    // e^x is positive and never 0, and so is π e^x: the open end at 0 must stay open.
    [Fact]
    public void PositiveFactorsKeepTheirOpenEnd()
    {
        var product = new MultiplyExpression(Expression.Pi, Expression.Exp(X));
        Assert.Equal(Condition.True, product.NotEqualTo(0).Simplify());
        Assert.Equal(Condition.True, (product > 0).Simplify());
    }
}
