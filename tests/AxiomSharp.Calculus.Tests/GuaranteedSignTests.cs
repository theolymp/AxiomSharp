using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class GuaranteedSignTests
{
    private static readonly Expression Tiny = new FunctionExpression("exp", Expression.Constant(-200));

    [Fact]
    public void A_tiny_multiple_is_not_identically_zero()
    {
        var x = Var.New();
        Assert.False(SymbolicIdentity.IsZero(Tiny * new FunctionExpression("sin", x)));
    }

    [Fact]
    public void A_tiny_positive_term_keeps_its_sign_along_a_sequence()
        => Assert.Equal(1, LimitAlgebra.SampleSign(new FunctionExpression("exp", Expression.Constant(-1000)), "n", Approach.Infinity(1)));
}
