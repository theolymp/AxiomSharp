using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class SiResultProductTests
{
    [Fact]
    public void Length_and_angle_multiply_in_both_orders()
    {
        var radius = new SiResult<Length>(Expression.Constant(3));
        var angle = new SiResult<Angle>(Expression.Constant(2));

        Assert.Equal(6, ((Expression)(radius * angle)).Evaluate(20));
        Assert.Equal(6, ((Expression)(angle * radius)).Evaluate(20));
        Assert.Equal(9, ((Expression)(radius * radius)).Evaluate(20));
        Assert.Equal(4, ((Expression)(angle * angle)).Evaluate(20));
    }
}
