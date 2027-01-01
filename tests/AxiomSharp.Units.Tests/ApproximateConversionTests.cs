using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class ApproximateConversionTests
{
    // 10/3 m rounded to 3 digits stays a rounded value when it becomes a typed quantity
    [Fact]
    public void A_typed_quantity_keeps_the_approximation_mark()
    {
        Si<Length> length = new Quantity(new Rational(3333, 1000), "m") { ApproximateDigits = 3 };

        Assert.True(Assert.IsType<ConstantExpression>(length.Value).IsApproximate);
    }
}
