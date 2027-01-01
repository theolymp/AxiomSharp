using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Astronomy.Tests;

public class NominalConstantsTests
{
    // the values of IAU 2015 resolution B3, written as decimals
    [Fact]
    public void TheNominalValuesAreExact()
    {
        Check(NominalConstants.SolarGravitationalParameter.ToQuantity(), "132712440000000000000", "m^3/s^2");
        Check(NominalConstants.SolarRadius.ToQuantity(), "695700000", "m");
        Check(NominalConstants.SolarLuminosity.ToQuantity(), "382800000000000000000000000", "W");
        Check(NominalConstants.SolarEffectiveTemperature.ToQuantity(), "5772", "K");
        Check(NominalConstants.TerrestrialGravitationalParameter.ToQuantity(), "398600400000000", "m^3/s^2");
        Check(NominalConstants.TerrestrialEquatorialRadius.ToQuantity(), "6378100", "m");
        Check(NominalConstants.JovianGravitationalParameter.ToQuantity(), "126686530000000000", "m^3/s^2");
        Check(NominalConstants.JovianEquatorialRadius.ToQuantity(), "71492000", "m");
    }

    private static void Check(Quantity actual, string value, string unit)
        => Assert.Equal(new Quantity(Quantity.ParseExactNumber(value), unit), actual);
}
