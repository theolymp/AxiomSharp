using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class UnitObjectExamples
{
    [Fact]
    public void UnitsAsObjects()
    {
        #region UnitObjects
        var length = 100 * PhysicalUnit.Millimeter;
        Rational inches = length.In(PhysicalUnit.Inch);          // 500/127

        var velocity = VectorQuantity.Of(PhysicalUnit.KilometerPerHour, 36, 72, 0);
        Rational[] si = velocity.In(PhysicalUnit.MeterPerSecond); // 10, 20, 0

        var resistance = new PhysicalVariable<ElectricResistance>("R", "R", "resistance");
        #endregion

        // 100 mm / 25.4 mm
        Assert.Equal(new Rational(500, 127), inches);
        Assert.Equal([10, 20, 0], si);
        Assert.Equal(PhysicalUnit.Ohm.Dimensions, resistance.Unit.Dimensions);
    }

    [Fact]
    public void MisuseThrows()
    {
        Assert.Throws<ArgumentException>(() => VectorQuantity.Of(PhysicalUnit.DegreeCelsius, 1));
        Assert.Throws<ArgumentException>(() => VectorQuantity.Of("deg", 1));
        Assert.Throws<ArgumentException>(() => VectorQuantity.Of(PhysicalUnit.Kelvin, 1).In(PhysicalUnit.DegreeCelsius));
        Assert.Throws<ArgumentException>(() => new PhysicalVariable<Temperature>("T", "T", "temperature", PhysicalUnit.DegreeCelsius));
        Assert.Throws<ArgumentException>(() => new PhysicalVariable<Temperature>("T", "T", "temperature", "°C"));
        Assert.Throws<ArgumentException>(() => new PhysicalVariable<Length>("x", "x", "length", PhysicalUnit.Millimeter));
    }
}
