using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class KnownUnitTests
{
    [Fact]
    public void UnitsOfADimensionWithExactnessMarked()
    {
        var length = PhysicalUnit.Known(Dimensions.LengthDimension);
        var symbols = length.Select(u => u.Unit.Symbol).ToList();

        Assert.Equal(["in", "ft", "yd", "m", "mi", "nmi", "au", "ly", "pc"], symbols);
        Assert.False(length.Single(u => u.Unit.Symbol == "pc").IsExactInSi);
        Assert.True(length.Single(u => u.Unit.Symbol == "mi").IsExactInSi);
        Assert.Contains("kg", PhysicalUnit.Known(Dimensions.MassDimension).Select(u => u.Unit.Symbol));
        var angle = PhysicalUnit.Known(Dimensions.Dimensionless).Single(u => u.Unit.Symbol == "°");
        Assert.False(angle.IsExactInSi);
        Assert.Equal("° (times pi)", angle.ToString());
        Assert.Equal(PhysicalUnit.Known(Dimensions.LengthDimension), PhysicalUnit.Parse("km").SameDimensionUnits().ToArray());
    }

    [Fact]
    public void ExactQuantitiesFromWholeNumbers()
    {
        Length<Rational> zero = 0.Exact.Meters();
        Length<Rational> half = 2.5m.Exact.Meters();

        Assert.Equal(Rational.Zero, zero.AsBaseUnit());
        Assert.Equal(new Rational(5, 2), half.AsBaseUnit());
        Assert.IsType<Length<double>>(0.Meters());
    }
}
