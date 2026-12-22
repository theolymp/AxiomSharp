using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units;
using AxiomSharp.Units.Core;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class QuantityOfOtherNumberTests
{
    [Fact]
    public void A_number_type_outside_the_built_in_list_still_converts()
    {
        // 3/4 has no dedicated conversion path for Rational<BigInteger>; the round trip must give 3/4 again
        var value = Rational<BigInteger>.CreateChecked(3) / Rational<BigInteger>.CreateChecked(4);
        var quantity = new Quantity<Rational<BigInteger>>(value, null);
        Assert.Equal(new Rational(3, 4), quantity.ToQuantity().Value);
        Assert.Equal(value, Quantity<Rational<BigInteger>>.From(quantity.ToQuantity()).Value);
    }
}
