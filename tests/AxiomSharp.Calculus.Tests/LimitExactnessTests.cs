using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class LimitExactnessTests
{
    // (1 + 1/x)^x -> e: e is irrational, so Value can only be a rounding of it and must not be called exact.
    [Fact]
    public void A_rounded_value_of_an_irrational_limit_is_not_called_exact()
    {
        var x = Expression.Variable("x");
        var r = Limits.LimitAtInfinity(Fn.Pow(1 + 1 / x, x), x);
        Assert.True(r.IsFinite);
        Assert.False(r.IsExact);
        Assert.NotNull(r.Symbolic);
        Assert.True(Rational.Abs(r.Value!.Value - r.Symbolic!.Evaluate(30)) < new Rational(1, 1_000_000_000_000));
        Assert.Same(r.Symbolic, r.ToExpression());
    }

    // sin x / x -> 1 at 0: a rational value stays exact.
    [Fact]
    public void A_rational_limit_stays_exact()
    {
        var x = Expression.Variable("x");
        var r = Limits.Limit(Fn.Sin(x) / x, x, Rational.Zero);
        Assert.True(r.IsExact);
        Assert.Equal(Rational.One, r.Value);
    }
}
