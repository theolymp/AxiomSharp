using System.Linq;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class WorkingConversionTests
{
    [Fact]
    public void QuantityConverter_ConvertAll_WithExplicitTypes_Works()
    {
        // Arrange - Mixed length units
        var lengths = new[]
        {
            new Length<double>(100, LengthUnit.Centimeter),
            new Length<double>(2, LengthUnit.Meter)
        };

        // Act - Convert all to meters with explicit generic types
        var metersCollection = QuantityConverter.ConvertAll<Length<double>, LengthUnit, double>(lengths, LengthUnit.Meter).ToArray();

        // Assert - Use Convert.ToDouble to ensure compatibility
        Assert.Equal(1.0, Convert.ToDouble(metersCollection[0].Value), 6);
        Assert.Equal(2.0, Convert.ToDouble(metersCollection[1].Value), 6);
        Assert.All(metersCollection, length => Assert.Equal(LengthUnit.Meter, length.Unit));
    }

    [Fact]
    public void UnitSystemConverter_ImperialToSI_BasicConversion()
    {
        // Arrange
        var lengthFeet = new Length<double>(6, LengthUnit.Foot);

        // Act
        var lengthSI = UnitSystemConverter.ImperialToSI.ConvertLength(lengthFeet);

        // Assert
        Assert.Equal(1.8288, lengthSI.Meters, 4);
    }

    [Fact]
    public void UnitSystemConverter_ToBestDisplayUnit_BasicTest()
    {
        // Arrange
        var smallLength = new Length<double>(0.5, LengthUnit.Meter);

        // Act
        var displayLength = UnitSystemConverter.ToBestDisplayUnit<Length<double>, LengthUnit, double>(smallLength);

        // Assert
        Assert.Equal(LengthUnit.Centimeter, displayLength.Unit);
        Assert.Equal(50.0, Convert.ToDouble(displayLength.Value), 6);
    }

    [Fact]
    public void UnitSystemConverter_ConvertToEngineering_BasicTest()
    {
        // Arrange
        var length = new Length<double>(500, LengthUnit.Centimeter);

        // Act
        var lengthEng = UnitSystemConverter.ConvertToEngineering<Length<double>, LengthUnit, double>(length);

        // Assert
        Assert.Equal(LengthUnit.Meter, lengthEng.Unit);
        Assert.Equal(5.0, Convert.ToDouble(lengthEng.Value), 6);
    }

    [Fact]
    public void QuantityConverter_ToBaseUnits_BasicTest()
    {
        // Arrange
        var pressures = new[]
        {
            new Pressure<double>(1, PressureUnit.Bar),
            new Pressure<double>(2, PressureUnit.Bar)
        };

        // Act
        var pascalCollection = QuantityConverter.ToBaseUnits<Pressure<double>, PressureUnit, double>(pressures).ToArray();

        // Assert
        Assert.All(pascalCollection, pressure => Assert.Equal(PressureUnit.Pascal, pressure.Unit));
        Assert.Equal(100000, Convert.ToDouble(pascalCollection[0].Value), 1);
        Assert.Equal(200000, Convert.ToDouble(pascalCollection[1].Value), 1);
    }

    [Fact]
    public void QuantityConverter_CreateConversionTable_BasicTest()
    {
        // Arrange
        var voltage = ElectricPotential<double>.FromVolts(12);
        var targetUnits = new[]
        {
            ElectricPotentialUnit.Volt,
            ElectricPotentialUnit.Millivolt
        };

        // Act
        var conversionTable = QuantityConverter.CreateConversionTable<ElectricPotential<double>, ElectricPotentialUnit, double>(voltage, targetUnits);

        // Assert
        Assert.Equal(12.0, Convert.ToDouble(conversionTable[ElectricPotentialUnit.Volt]), 6);
        Assert.Equal(12000.0, Convert.ToDouble(conversionTable[ElectricPotentialUnit.Millivolt]), 6);
    }

    [Fact]
    public void QuantityConverter_AreUnitsConsistent_BasicTest()
    {
        // Arrange - Consistent units
        var consistentLengths = new[]
        {
            new Length<double>(1, LengthUnit.Meter),
            new Length<double>(2, LengthUnit.Meter)
        };

        var inconsistentLengths = new[]
        {
            new Length<double>(1, LengthUnit.Meter),
            new Length<double>(200, LengthUnit.Centimeter)
        };

        // Act & Assert
        Assert.True(QuantityConverter.AreUnitsConsistent<Length<double>, LengthUnit, double>(consistentLengths));
        Assert.False(QuantityConverter.AreUnitsConsistent<Length<double>, LengthUnit, double>(inconsistentLengths));
    }

    [Fact]
    public void QuantityConverter_NormalizeUnits_BasicTest()
    {
        // Arrange - 2 meters, 1 centimeter - meters should be most common
        var mixedLengths = new[]
        {
            new Length<double>(1, LengthUnit.Meter),
            new Length<double>(200, LengthUnit.Centimeter),
            new Length<double>(3, LengthUnit.Meter)
        };

        // Act
        var normalizedLengths = QuantityConverter.NormalizeUnits<Length<double>, LengthUnit, double>(mixedLengths).ToArray();

        // Assert
        Assert.All(normalizedLengths, length => Assert.Equal(LengthUnit.Meter, length.Unit));
        Assert.Equal(1.0, Convert.ToDouble(normalizedLengths[0].Value), 6);
        Assert.Equal(2.0, Convert.ToDouble(normalizedLengths[1].Value), 6); // 200 cm = 2 m
        Assert.Equal(3.0, Convert.ToDouble(normalizedLengths[2].Value), 6);
    }

    [Fact]
    public void UnitSystemConverter_EngineeringUnits_HaveCorrectPreferences()
    {
        // Assert - Verify some engineering unit preferences are reasonable
        Assert.Contains(LengthUnit.Meter, UnitSystemConverter.Engineering.Mechanical.PreferredLengthUnits);
        Assert.Contains(ElectricCurrentUnit.Ampere, UnitSystemConverter.Engineering.Electrical.PreferredCurrentUnits);
        Assert.Contains(VolumeUnit.Liter, UnitSystemConverter.Engineering.FluidThermal.PreferredVolumeUnits);

        // Check that arrays are not empty
        Assert.NotEmpty(UnitSystemConverter.Engineering.Mechanical.PreferredForceUnits);
        Assert.NotEmpty(UnitSystemConverter.Engineering.Electrical.PreferredPowerUnits);
        Assert.NotEmpty(UnitSystemConverter.Engineering.FluidThermal.PreferredFlowRateUnits);
    }

    [Fact]
    public void UnitSystemConverter_SIToImperial_RoundTrip_MaintainsPrecision()
    {
        // Arrange
        var originalLength = new Length<double>(100, LengthUnit.Inch);

        // Act - Convert to SI and back
        var siLength = UnitSystemConverter.ImperialToSI.ConvertLength(originalLength);
        var backToImperial = UnitSystemConverter.SIToImperial.ConvertLength(siLength);

        // Assert - Should be very close to original
        Assert.Equal(100.0, backToImperial.Inches, 10);
    }
}
