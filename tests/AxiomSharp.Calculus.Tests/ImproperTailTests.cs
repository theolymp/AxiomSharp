using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Numerical integrals up to infinity.</summary>
public class ImproperTailTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    [Theory]
    [InlineData(-3)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    public void The_bound_may_have_any_sign(int bound)
    {
        // e^(-x) from a to infinity is e^(-a), e^x from minus infinity to b is e^b
        Assert.Equal(Math.Exp(-bound), ImproperIntegrals.IntegrateToInfinity(Expression.Exp(-X), X, bound).Value.ToDouble(), 1e-4);
        Assert.Equal(Math.Exp(bound), ImproperIntegrals.IntegrateFromNegativeInfinity(Expression.Exp(X), X, bound).Value.ToDouble(), 1e-4);
    }

    [Fact]
    public void A_divergent_integral_is_reported_at_once()
    {
        Assert.False(ImproperIntegrals.IntegrateToInfinity(Expression.Exp(2 * X) * X, X, 1).Converged);
        Assert.False(ImproperIntegrals.IntegrateToInfinity(1 / X, X, 1).Converged);
        Assert.False(ImproperIntegrals.IntegrateFromNegativeInfinity(X * X, X, 0).Converged);
    }
}
