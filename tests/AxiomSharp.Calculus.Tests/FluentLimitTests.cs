using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FluentLimitTests
{
    [Fact]
    public void Limit_extension_delegates_to_Limits()
    {
        var x = Expression.Variable("x");
        // (x^2 - 1)/(x - 1) -> 2 as x -> 1 (factor x - 1 cancels)
        Assert.Equal(new Rational(2), ((x * x - 1) / (x - 1)).Limit(x, 1).Value);
        // x e^-x -> 0 as x -> infinity
        Assert.Equal(Rational.Zero, (x * Expression.Exp(-x)).LimitAtInfinity(x).Value);
    }
}
