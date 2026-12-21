using System;
using System.Reflection;
using AxiomSharp.Units.Attributes;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

/// <summary>
/// Tests for compile-time validation attributes to ensure they properly validate unit operations.
/// </summary>
public class CompileTimeValidationTests
{
    // The attributes are [Conditional("DEBUG")]: the compiler strips their uses from Release assemblies,
    // so the reflection checks of the applied attributes only make sense in Debug builds.
#if DEBUG
    [Fact]
    public void PhysicalQuantityAttribute_Length_HasCorrectMetadata()
    {
        var lengthType = typeof(Length<double>);
        var attribute = lengthType.GetCustomAttribute<PhysicalQuantityAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("Length", attribute.QuantityName);
        Assert.Equal("m", attribute.SIBaseUnit);
    }

    [Fact]
    public void ExpectedUnitAttribute_ToUnitMethod_HasCorrectValidation()
    {
        var toUnitMethod = typeof(Length<double>).GetMethod("ToUnit");
        Assert.NotNull(toUnitMethod);

        var parameters = toUnitMethod.GetParameters();
        Assert.Single(parameters);

        var unitParameter = parameters[0];
        var expectedUnitAttr = unitParameter.GetCustomAttribute<ExpectedUnitAttribute>();

        Assert.NotNull(expectedUnitAttr);
        Assert.Equal(typeof(LengthUnit), expectedUnitAttr.ExpectedUnit);
    }

    [Fact]
    public void DimensionallyValidatedAttribute_LengthMultiply_HasCorrectValidation()
    {
        var multiplyOperator = typeof(Length<double>).GetMethod("op_Multiply",
            new[] { typeof(Length<double>), typeof(Length<double>) });

        Assert.NotNull(multiplyOperator);

        var dimensionalAttr = multiplyOperator.GetCustomAttribute<DimensionallyValidatedAttribute>();
        Assert.NotNull(dimensionalAttr);
        Assert.Equal(typeof(Area<>), dimensionalAttr.ExpectedResultType);
        Assert.Equal("Area = Length × Length", dimensionalAttr.DimensionalRelationship);
        Assert.False(dimensionalAttr.PreservesUnits);
    }

    [Fact]
    public void ExpectedDimensionsAttribute_LengthMultiply_HasCorrectDimensions()
    {
        var multiplyOperator = typeof(Length<double>).GetMethod("op_Multiply",
            new[] { typeof(Length<double>), typeof(Length<double>) });

        Assert.NotNull(multiplyOperator);

        var returnParameter = multiplyOperator.ReturnParameter;
        var expectedDimAttr = returnParameter.GetCustomAttribute<ExpectedDimensionsAttribute>();

        Assert.NotNull(expectedDimAttr);
        Assert.Equal(new[] { 2, 0, 0, 0, 0, 0, 0 }, expectedDimAttr.ExpectedDimensions); // L²
        Assert.Equal("Area has dimensions L²", expectedDimAttr.Description);
    }

    [Fact]
    public void PerformanceCriticalAttribute_ToUnitMethod_HasPerformanceRequirements()
    {
        var toUnitMethod = typeof(Length<double>).GetMethod("ToUnit");
        Assert.NotNull(toUnitMethod);

        var perfAttr = toUnitMethod.GetCustomAttribute<PerformanceCriticalAttribute>();
        Assert.NotNull(perfAttr);
        Assert.Equal(1000000, perfAttr.ExpectedCallsPerSecond);
        Assert.True(perfAttr.RequiresZeroAllocation);
    }

    [Fact]
    public void UnitConversionAttribute_ToUnitMethod_HasConversionInfo()
    {
        var toUnitMethod = typeof(Length<double>).GetMethod("ToUnit");
        Assert.NotNull(toUnitMethod);

        var conversionAttr = toUnitMethod.GetCustomAttribute<UnitConversionAttribute>();
        Assert.NotNull(conversionAttr);
        Assert.Equal("Convert length between different units", conversionAttr.Description);
    }
#endif

    [Fact]
    public void AttributeConstructors_ValidateInputs_ThrowOnInvalidArguments()
    {
        // ExpectedUnitAttribute should reject non-enum types
        Assert.Throws<ArgumentException>(() => new ExpectedUnitAttribute(typeof(string)));
        Assert.Throws<ArgumentNullException>(() => new ExpectedUnitAttribute(null!));

        // PhysicalQuantityAttribute should reject null/empty names
        Assert.Throws<ArgumentException>(() => new PhysicalQuantityAttribute(""));
        Assert.Throws<ArgumentException>(() => new PhysicalQuantityAttribute(null!));

        // ReferenceStandardAttribute should reject null/empty standard names
        Assert.Throws<ArgumentException>(() => new ReferenceStandardAttribute(""));
        Assert.Throws<ArgumentException>(() => new ReferenceStandardAttribute(null!));
    }

    [Fact]
    public void AttributeDefaults_SetCorrectValues()
    {
        var dimensionsAttr = new ExpectedDimensionsAttribute();
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0 }, dimensionsAttr.ExpectedDimensions);

        var referenceAttr = new ReferenceStandardAttribute("NIST");
        Assert.Equal("NIST", referenceAttr.Standard);
        Assert.Equal(10, referenceAttr.RequiredAccuracyDigits);
    }

    [Fact]
    public void ExpectedDimensionsAttribute_SIBaseDimensions_CorrectConfiguration()
    {
        // Test all SI base dimensions
        var lengthDim = new ExpectedDimensionsAttribute(length: 1);
        Assert.Equal(new[] { 1, 0, 0, 0, 0, 0, 0 }, lengthDim.ExpectedDimensions);

        var massDim = new ExpectedDimensionsAttribute(mass: 1);
        Assert.Equal(new[] { 0, 1, 0, 0, 0, 0, 0 }, massDim.ExpectedDimensions);

        var timeDim = new ExpectedDimensionsAttribute(time: -1);
        Assert.Equal(new[] { 0, 0, -1, 0, 0, 0, 0 }, timeDim.ExpectedDimensions);

        var currentDim = new ExpectedDimensionsAttribute(electricCurrent: 1);
        Assert.Equal(new[] { 0, 0, 0, 1, 0, 0, 0 }, currentDim.ExpectedDimensions);

        var tempDim = new ExpectedDimensionsAttribute(temperature: 1);
        Assert.Equal(new[] { 0, 0, 0, 0, 1, 0, 0 }, tempDim.ExpectedDimensions);

        var amountDim = new ExpectedDimensionsAttribute(amountOfSubstance: 1);
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 1, 0 }, amountDim.ExpectedDimensions);

        var luminousIntensityDim = new ExpectedDimensionsAttribute(luminousIntensity: 1);
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 1 }, luminousIntensityDim.ExpectedDimensions);
    }

    [Fact]
    public void ExpectedDimensionsAttribute_ComplexPhysicalQuantities_CorrectConfiguration()
    {
        // Force = M L T⁻²
        var forceDim = new ExpectedDimensionsAttribute(length: 1, mass: 1, time: -2);
        Assert.Equal(new[] { 1, 1, -2, 0, 0, 0, 0 }, forceDim.ExpectedDimensions);

        // Energy = M L² T⁻²
        var energyDim = new ExpectedDimensionsAttribute(length: 2, mass: 1, time: -2);
        Assert.Equal(new[] { 2, 1, -2, 0, 0, 0, 0 }, energyDim.ExpectedDimensions);

        // Power = M L² T⁻³
        var powerDim = new ExpectedDimensionsAttribute(length: 2, mass: 1, time: -3);
        Assert.Equal(new[] { 2, 1, -3, 0, 0, 0, 0 }, powerDim.ExpectedDimensions);

        // Electric Potential = M L² T⁻³ I⁻¹
        var voltageDim = new ExpectedDimensionsAttribute(length: 2, mass: 1, time: -3, electricCurrent: -1);
        Assert.Equal(new[] { 2, 1, -3, -1, 0, 0, 0 }, voltageDim.ExpectedDimensions);
    }

    [Fact]
    public void CompileTimeAttributes_AreConditionalDebugOnly()
    {
        // Verify that all validation attributes are conditional on DEBUG
        // This ensures they don't impact release builds

        var expectedUnitType = typeof(ExpectedUnitAttribute);
        var conditionalAttrs = expectedUnitType.GetCustomAttributes<System.Diagnostics.ConditionalAttribute>();
        Assert.Contains(conditionalAttrs, attr => attr.ConditionString == "DEBUG");

        var dimensionsType = typeof(ExpectedDimensionsAttribute);
        conditionalAttrs = dimensionsType.GetCustomAttributes<System.Diagnostics.ConditionalAttribute>();
        Assert.Contains(conditionalAttrs, attr => attr.ConditionString == "DEBUG");

        var perfCriticalType = typeof(PerformanceCriticalAttribute);
        conditionalAttrs = perfCriticalType.GetCustomAttributes<System.Diagnostics.ConditionalAttribute>();
        Assert.Contains(conditionalAttrs, attr => attr.ConditionString == "DEBUG");
    }
}
