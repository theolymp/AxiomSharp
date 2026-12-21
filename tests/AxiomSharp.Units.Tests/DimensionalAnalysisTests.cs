using System;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class DimensionalAnalysisTests
{
    [Fact]
    public void Dimensions_BaseDimensions_HaveCorrectStructure()
    {
        // Test fundamental SI base dimensions
        Assert.Equal(new Dimensions { Length = 1 }, Dimensions.LengthDimension);
        Assert.Equal(new Dimensions { Mass = 1 }, Dimensions.MassDimension);
        Assert.Equal(new Dimensions { Time = 1 }, Dimensions.TimeDimension);
        Assert.Equal(new Dimensions { ElectricCurrent = 1 }, Dimensions.ElectricCurrentDimension);
        Assert.Equal(new Dimensions { Temperature = 1 }, Dimensions.TemperatureDimension);

        // Test dimensionless
        Assert.True(Dimensions.Dimensionless.IsDimensionless);
        Assert.False(Dimensions.LengthDimension.IsDimensionless);
    }

    [Fact]
    public void Dimensions_DerivedDimensions_CalculatedCorrectly()
    {
        // Area = L²
        Assert.Equal(new Dimensions { Length = 2 }, Dimensions.AreaDimension);

        // Volume = L³
        Assert.Equal(new Dimensions { Length = 3 }, Dimensions.VolumeDimension);

        // Speed = L·T⁻¹
        Assert.Equal(new Dimensions { Length = 1, Time = -1 }, Dimensions.SpeedDimension);

        // Force = M·L·T⁻²
        Assert.Equal(new Dimensions { Mass = 1, Length = 1, Time = -2 }, Dimensions.ForceDimension);

        // Energy = M·L²·T⁻²
        Assert.Equal(new Dimensions { Mass = 1, Length = 2, Time = -2 }, Dimensions.EnergyDimension);

        // Power = M·L²·T⁻³
        Assert.Equal(new Dimensions { Mass = 1, Length = 2, Time = -3 }, Dimensions.PowerDimension);

        // Pressure = M·L⁻¹·T⁻²
        Assert.Equal(new Dimensions { Mass = 1, Length = -1, Time = -2 }, Dimensions.PressureDimension);

        // Electric Potential = M·L²·T⁻³·I⁻¹
        Assert.Equal(new Dimensions { Mass = 1, Length = 2, Time = -3, ElectricCurrent = -1 },
                     Dimensions.ElectricPotentialDimension);
    }

    [Fact]
    public void Dimensions_ArithmeticOperations_WorkCorrectly()
    {
        var length = Dimensions.LengthDimension;
        var time = Dimensions.TimeDimension;
        var mass = Dimensions.MassDimension;

        // L × L = L²
        var area = length * length;
        Assert.Equal(Dimensions.AreaDimension, area);

        // L / T = LT⁻¹ (speed)
        var speed = length / time;
        Assert.Equal(Dimensions.SpeedDimension, speed);

        // M × L × T⁻² = MLT⁻² (force)
        var acceleration = length / (time * time); // LT⁻²
        var force = mass * acceleration;
        Assert.Equal(Dimensions.ForceDimension, force);

        // L² (area) raised to power 1.5 = L³ (volume)
        var volumeFromArea = area.Power(1) * length; // L² × L = L³
        Assert.Equal(Dimensions.VolumeDimension, volumeFromArea);
    }

    [Fact]
    public void Dimensions_PowerOperation_WorksCorrectly()
    {
        var length = Dimensions.LengthDimension;

        // L² = L raised to power 2
        Assert.Equal(Dimensions.AreaDimension, length.Power(2));

        // L³ = L raised to power 3
        Assert.Equal(Dimensions.VolumeDimension, length.Power(3));

        // L⁻¹ = L raised to power -1
        Assert.Equal(new Dimensions { Length = -1 }, length.Power(-1));

        // 1 = L raised to power 0 (dimensionless)
        Assert.Equal(Dimensions.Dimensionless, length.Power(0));
    }

    [Fact]
    public void Dimensions_CompatibilityCheck_WorksCorrectly()
    {
        var length1 = Dimensions.LengthDimension;
        var length2 = Dimensions.LengthDimension;
        var area = Dimensions.AreaDimension;

        // Same dimensions are compatible
        Assert.True(length1.IsCompatibleWith(length2));

        // Different dimensions are not compatible
        Assert.False(length1.IsCompatibleWith(area));
    }

    [Fact]
    public void Dimensions_StringRepresentation_IsReadable()
    {
        // Base dimensions
        Assert.Equal("L", Dimensions.LengthDimension.ToString());
        Assert.Equal("M", Dimensions.MassDimension.ToString());
        Assert.Equal("T", Dimensions.TimeDimension.ToString());
        Assert.Equal("1", Dimensions.Dimensionless.ToString());

        // Derived dimensions with positive exponents
        Assert.Equal("L²", Dimensions.AreaDimension.ToString());
        Assert.Equal("L³", Dimensions.VolumeDimension.ToString());

        // Derived dimensions with negative exponents
        Assert.Equal("L T⁻¹", Dimensions.SpeedDimension.ToString());
        Assert.Equal("L M T⁻²", Dimensions.ForceDimension.ToString());
        Assert.Equal("L² M T⁻³", Dimensions.PowerDimension.ToString());
        Assert.Equal("L⁻¹ M T⁻²", Dimensions.PressureDimension.ToString());
    }

    [Fact]
    public void QuantityTypes_ImplementIDimensional_Correctly()
    {
        var length = new Length<double>(5, LengthUnit.Meter);
        var area = new Area<double>(25, AreaUnit.SquareMeter);

        // Test that quantities report correct dimensions
        Assert.Equal(Dimensions.LengthDimension, length.GetDimensions());
        Assert.Equal(Dimensions.AreaDimension, area.GetDimensions());
    }

    [Fact]
    public void DimensionalAnalysis_AdditionCompatibility_ValidatesCorrectly()
    {
        var length1 = new Length<double>(5, LengthUnit.Meter);
        var length2 = new Length<double>(10, LengthUnit.Centimeter);
        var area = new Area<double>(25, AreaUnit.SquareMeter);

        // Same dimensions can be added
        Assert.True(DimensionalAnalysis.AreAdditionCompatible(length1, length2));

        // Different dimensions cannot be added
        Assert.False(DimensionalAnalysis.AreAdditionCompatible(length1, area));
    }

    [Fact]
    public void DimensionalAnalysis_MultiplicationResult_CalculatesCorrectly()
    {
        var length = new Length<double>(5, LengthUnit.Meter);
        var area = new Area<double>(25, AreaUnit.SquareMeter);

        // Length × Length = Area (L²)
        var lengthSquaredResult = DimensionalAnalysis.MultiplicationResult(length, length);
        Assert.Equal(Dimensions.AreaDimension, lengthSquaredResult);

        // Length × Area = Volume (L³)
        var volumeResult = DimensionalAnalysis.MultiplicationResult(length, area);
        Assert.Equal(Dimensions.VolumeDimension, volumeResult);
    }

    [Fact]
    public void DimensionalAnalysis_DivisionResult_CalculatesCorrectly()
    {
        var length = new Length<double>(5, LengthUnit.Meter);
        var area = new Area<double>(25, AreaUnit.SquareMeter);

        // Area ÷ Length = Length (L² ÷ L = L)
        var divisionResult = DimensionalAnalysis.DivisionResult(area, length);
        Assert.Equal(Dimensions.LengthDimension, divisionResult);

        // Length ÷ Length = Dimensionless (L ÷ L = 1)
        var ratioResult = DimensionalAnalysis.DivisionResult(length, length);
        Assert.Equal(Dimensions.Dimensionless, ratioResult);
    }

    [Fact]
    public void DimensionalAnalysis_PowerResult_CalculatesCorrectly()
    {
        var length = new Length<double>(5, LengthUnit.Meter);

        // Length² = Area
        var squaredResult = DimensionalAnalysis.PowerResult(length, 2);
        Assert.Equal(Dimensions.AreaDimension, squaredResult);

        // Length³ = Volume
        var cubedResult = DimensionalAnalysis.PowerResult(length, 3);
        Assert.Equal(Dimensions.VolumeDimension, cubedResult);

        // Length⁻¹ = Inverse Length
        var inverseResult = DimensionalAnalysis.PowerResult(length, -1);
        Assert.Equal(new Dimensions { Length = -1 }, inverseResult);
    }

    [Fact]
    public void DimensionalAnalysis_EquationValidation_WorksCorrectly()
    {
        var length1 = new Length<double>(5, LengthUnit.Meter);
        var length2 = new Length<double>(500, LengthUnit.Centimeter); // Same as 5m
        var area = new Area<double>(25, AreaUnit.SquareMeter);

        // Valid equation: Length = Length
        var validResult = DimensionalAnalysis.ValidateEquation(length1, length2);
        Assert.True(validResult.IsValid);
        Assert.Contains("consistent", validResult.Message);

        // Invalid equation: Length ≠ Area
        var invalidResult = DimensionalAnalysis.ValidateEquation(length1, area);
        Assert.False(invalidResult.IsValid);
        Assert.Contains("mismatch", invalidResult.Message);
    }

    [Fact]
    public void DimensionalAnalysis_TypeInference_IdentifiesCorrectResultTypes()
    {
        // Length × Length → Area
        var lengthAreaResult = DimensionalAnalysis.GetMultiplicationResultType(typeof(Length<double>), typeof(Length<double>));
        Assert.Equal(typeof(Area<>), lengthAreaResult);

        // Area × Length → Volume
        var areaVolumeResult = DimensionalAnalysis.GetMultiplicationResultType(typeof(Area<double>), typeof(Length<double>));
        Assert.Equal(typeof(Volume<>), areaVolumeResult);

        // Unknown combinations return null
        var unknownResult = DimensionalAnalysis.GetMultiplicationResultType(typeof(string), typeof(int));
        Assert.Null(unknownResult);
    }

    [Fact]
    public void DimensionalAnalysis_PhysicsEquations_ValidateCorrectly()
    {
        // Test physics equations for dimensional consistency

        // Example: Kinetic Energy = ½mv² should have energy dimensions
        var mass = new Mass<double>(10, MassUnit.Kilogram);
        var velocity = new Speed<double>(5, SpeedUnit.MeterPerSecond);

        // v² has dimensions of L²T⁻²
        var velocitySquaredDims = DimensionalAnalysis.PowerResult(velocity, 2);
        Assert.Equal(new Dimensions { Length = 2, Time = -2 }, velocitySquaredDims);

        // m × v gives force dimensions M × LT⁻¹ = MLT⁻¹ (not energy)
        // For kinetic energy we'd need m × v², but we're just testing m × v here
        var massByVelocityDims = DimensionalAnalysis.MultiplicationResult(mass, velocity);
        var expectedMassVelocity = new Dimensions { Mass = 1, Length = 1, Time = -1 }; // Mass × Velocity = MLT⁻¹
        Assert.Equal(expectedMassVelocity, massByVelocityDims);
    }

    [Fact]
    public void DimensionalAnalysis_EngineeringFormulas_ValidateCorrectly()
    {
        // Test common engineering formulas

        // Pressure = Force / Area → ML⁻¹T⁻²
        var force = CreateMockDimensional(Dimensions.ForceDimension);
        var area = CreateMockDimensional(Dimensions.AreaDimension);

        var pressureResult = DimensionalAnalysis.DivisionResult(force, area);
        Assert.Equal(Dimensions.PressureDimension, pressureResult);

        // Power = Voltage × Current → ML²T⁻³
        var voltage = CreateMockDimensional(Dimensions.ElectricPotentialDimension);
        var current = CreateMockDimensional(Dimensions.ElectricCurrentDimension);

        var powerResult = DimensionalAnalysis.MultiplicationResult(voltage, current);
        Assert.Equal(Dimensions.PowerDimension, powerResult);
    }

    // Helper method to create mock IDimensional objects for testing
    private static IDimensional CreateMockDimensional(Dimensions dimensions)
    {
        return new MockDimensional(dimensions);
    }

    private class MockDimensional : IDimensional
    {
        private readonly Dimensions _dimensions;

        public MockDimensional(Dimensions dimensions)
        {
            _dimensions = dimensions;
        }

        public Dimensions GetDimensions() => _dimensions;
    }
}
