using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples on exact quantities and known units (docs/modules/units.md).</summary>
public class KnownUnitExamples
{
    [Fact]
    public void KnownUnitsAndExactQuantities()
    {
        #region ExactFromIntegers
        Length<Rational> zero = 0.Exact.Meters();       // 0.Meters() is a Length<double>
        Length<Rational> width = 2.5m.Exact.Meters();   // 5/2 m

        var units = PhysicalUnit.Known(Dimensions.LengthDimension);   // in, ft, yd, m, mi, nmi, au, ly, pc
        var inexact = units.Where(u => !u.IsExactInSi);               // pc: 648000/pi au
        #endregion

        Assert.Equal(0, zero.AsBaseUnit());
        Assert.Equal(new Rational(5, 2), width.AsBaseUnit());
        Assert.Equal("pc", Assert.Single(inexact).Unit.Symbol);
    }
}
