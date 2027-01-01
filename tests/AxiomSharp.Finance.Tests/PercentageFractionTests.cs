using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Finance.Tests;

public class PercentageFractionTests
{
    [Fact]
    public void A_fraction_stays_exact()
    {
        var third = Percentage.FromFraction(new Rational(1, 3));
        Assert.Equal(new Rational(1, 3), third.Fraction);
        Assert.True(third.IsExact);
        Assert.Equal("≈33.3333 %", third.ToString());
        Assert.Equal(39.Percent(), Percentage.FromFraction(new Rational(39, 100)));
    }
}
