using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests;

public class NestedSurdTests
{
    [Fact]
    public void LargeInnerRadicandStaysSymbolic()
    {
        // (a + sqrt 2)^(1/2) with a^2 - 2 too large to split into square and square-free part
        var a = Rational.Pow(10, 40) + 7;
        var root = Real.FromExpression(Expression.Sqrt(a + Expression.Sqrt(2)));

        Assert.Equal(1e20, root.ToDouble(), 1e6);
    }
}
