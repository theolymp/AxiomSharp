using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;
using System.Reflection;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class UnitObjectTests
{
    [Fact]
    public void EveryStaticUnitMemberResolves()
    {
        // Reading each member parses its symbol; an unknown symbol would throw here.
        var units = typeof(PhysicalUnit).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(PhysicalUnit)).ToList();
        Assert.All(units, p => Assert.NotNull(p.GetValue(null)));
        Assert.True(units.Count > 90);
    }

    [Fact]
    public void ObjectFormsAgreeWithStringForms()
    {
        var length = 100 * PhysicalUnit.Millimeter;
        Assert.Equal(new Quantity(100, "mm"), length);
        Assert.Equal(new Rational(1, 10), length.In(PhysicalUnit.Meter));
        Assert.Equal(length.In("in"), length.In(PhysicalUnit.Inch));
        // 90 km/h = 25 m/s
        Assert.Equal(25, (90 * PhysicalUnit.KilometerPerHour).In(PhysicalUnit.MeterPerSecond));
        // 25 °C = 298.15 K (the zero of the Celsius scale is 273.15 K)
        Assert.Equal(new Rational(29815, 100), (25 * PhysicalUnit.DegreeCelsius).In(PhysicalUnit.Kelvin));
    }

    [Fact]
    public void ConversionBetweenDimensionsThrows()
        => Assert.ThrowsAny<Exception>(() => (1 * PhysicalUnit.Meter).In(PhysicalUnit.Second));
}
