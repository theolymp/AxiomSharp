using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Tests;

public class ApproximateResultAccuracyTests
{
    [Fact]
    public void A_tiny_approximate_result_keeps_its_digits() // e^-100 = 3.7200759760208359629596958...E-44
    {
        var result = (ConstantExpression)Approximation.Result(Fn.Exp(-100));
        Assert.True(result.IsApproximate);
        Assert.Equal(3.720075976020836e-44, result.Value.ToDouble(), 1e-56);
    }
}
