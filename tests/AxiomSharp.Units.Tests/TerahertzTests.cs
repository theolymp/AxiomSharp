using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class TerahertzTests
{
    [Fact]
    public void A_terahertz_is_a_million_million_hertz()
    {
        Assert.Equal(new Rational(1_500_000_000_000), new Rational(3, 2).Terahertz().Hertz);
        Assert.Equal((Rational)1000, new Rational(1).Terahertz().Gigahertz);
        Assert.Equal(2.0, 2.Terahertz().Terahertz);
        Assert.Equal(new Rational(1_000_000_000_000), PhysicalUnit.Terahertz.Factor);
        Assert.Equal(FrequencyUnit.Terahertz, 1.5m.Terahertz().Unit);
    }
}
