using System;
using System.Diagnostics;

namespace AxiomSharp.Units.Attributes;

/// <summary>
/// Validates that a method parameter or return value has the expected unit type at compile time.
/// This attribute works with static analysis tools to catch unit mismatches during development.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.ReturnValue | AttributeTargets.Property | AttributeTargets.Field)]
[Conditional("DEBUG")]
public sealed class ExpectedUnitAttribute : Attribute
{
    /// <summary>
    /// The expected unit type for this parameter/return value.
    /// </summary>
    public Type ExpectedUnit { get; }

    /// <summary>
    /// Optional description of why this unit is expected.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Initialize a new ExpectedUnitAttribute.
    /// </summary>
    /// <param name="expectedUnit">The expected unit enum type (e.g., typeof(LengthUnit))</param>
    public ExpectedUnitAttribute(Type expectedUnit)
    {
        if (expectedUnit == null)
        {
            throw new ArgumentNullException(nameof(expectedUnit));
        }

        if (!expectedUnit.IsEnum)
        {
            throw new ArgumentException("Expected unit must be an enum type", nameof(expectedUnit));
        }

        ExpectedUnit = expectedUnit;
    }
}

/// <summary>
/// Validates that a method parameter has the expected dimension at compile time.
/// This is useful for validating that arithmetic operations maintain dimensional consistency.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.ReturnValue | AttributeTargets.Property | AttributeTargets.Field)]
[Conditional("DEBUG")]
public sealed class ExpectedDimensionsAttribute : Attribute
{
    /// <summary>
    /// Expected dimensions in SI base units: [L, M, T, I, Θ, N, J]
    /// Length, Mass, Time, Electric Current, Temperature, Amount of Substance, Luminous Intensity
    /// </summary>
    public int[] ExpectedDimensions { get; }

    /// <summary>
    /// Optional description of the expected physical quantity.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Initialize with SI base dimensions.
    /// </summary>
    /// <param name="length">Length dimension exponent</param>
    /// <param name="mass">Mass dimension exponent</param>
    /// <param name="time">Time dimension exponent</param>
    /// <param name="electricCurrent">Electric current dimension exponent</param>
    /// <param name="temperature">Temperature dimension exponent</param>
    /// <param name="amountOfSubstance">Amount of substance dimension exponent</param>
    /// <param name="luminousIntensity">Luminous intensity dimension exponent</param>
    public ExpectedDimensionsAttribute(
        int length = 0,
        int mass = 0,
        int time = 0,
        int electricCurrent = 0,
        int temperature = 0,
        int amountOfSubstance = 0,
        int luminousIntensity = 0)
    {
        ExpectedDimensions = new[] { length, mass, time, electricCurrent, temperature, amountOfSubstance, luminousIntensity };
    }
}

/// <summary>
/// Indicates that a method performs unit conversion and should be validated for correctness.
/// This attribute can be used by static analysis tools to verify conversion factors.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
[Conditional("DEBUG")]
public sealed class UnitConversionAttribute : Attribute
{
    /// <summary>
    /// The source unit type being converted from.
    /// </summary>
    public Type? FromUnit { get; set; }

    /// <summary>
    /// The target unit type being converted to.
    /// </summary>
    public Type? ToUnit { get; set; }

    /// <summary>
    /// Optional conversion factor for validation.
    /// </summary>
    public double? ConversionFactor { get; set; }

    /// <summary>
    /// Optional description of the conversion.
    /// </summary>
    public string? Description { get; set; }
}

/// <summary>
/// Indicates that a method is performance-critical and should be optimized for high-frequency calls.
/// This attribute can guide JIT optimization and code generation strategies.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor)]
[Conditional("DEBUG")]
public sealed class PerformanceCriticalAttribute : Attribute
{
    /// <summary>
    /// Expected call frequency per second.
    /// </summary>
    public int ExpectedCallsPerSecond { get; set; }

    /// <summary>
    /// Maximum acceptable execution time in nanoseconds.
    /// </summary>
    public long MaxExecutionTimeNanos { get; set; }

    /// <summary>
    /// Whether this method should avoid memory allocations.
    /// </summary>
    public bool RequiresZeroAllocation { get; set; }

    /// <summary>
    /// Optional performance requirements description.
    /// </summary>
    public string? Description { get; set; }
}

/// <summary>
/// Indicates that a quantity type should be dimensionally validated against expected physical laws.
/// This helps catch errors in quantity definitions during development.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
[Conditional("DEBUG")]
public sealed class PhysicalQuantityAttribute : Attribute
{
    /// <summary>
    /// The physical quantity name (e.g., "Force", "Energy", "Velocity").
    /// </summary>
    public string QuantityName { get; }

    /// <summary>
    /// SI base unit symbol (e.g., "N" for Newton, "J" for Joule).
    /// </summary>
    public string? SIBaseUnit { get; set; }

    /// <summary>
    /// Wikipedia or reference URL for this quantity.
    /// </summary>
    public string? ReferenceUrl { get; set; }

    /// <summary>
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Initialize a physical quantity attribute.
    /// </summary>
    /// <param name="quantityName">Name of the physical quantity</param>
    public PhysicalQuantityAttribute(string quantityName)
    {
        if (string.IsNullOrEmpty(quantityName))
        {
            throw new ArgumentException("Quantity name cannot be null or empty", nameof(quantityName));
        }

        QuantityName = quantityName;
    }
}

/// <summary>
/// Validates that arithmetic operations between quantities produce the correct result type.
/// This attribute is used on operator overloads to ensure dimensional analysis correctness.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
[Conditional("DEBUG")]
public sealed class DimensionallyValidatedAttribute : Attribute
{
    /// <summary>
    /// The expected result type from the operation.
    /// </summary>
    public Type? ExpectedResultType { get; set; }

    /// <summary>
    /// Description of the dimensional relationship (e.g., "Force = Mass × Acceleration").
    /// </summary>
    public string? DimensionalRelationship { get; set; }

    /// <summary>
    /// Whether this operation should preserve units (like addition) or transform them (like multiplication).
    /// </summary>
    public bool PreservesUnits { get; set; }
}

/// <summary>
/// Indicates that a conversion method should be verified against known reference standards.
/// This attribute helps ensure conversion accuracy in critical engineering applications.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
[Conditional("DEBUG")]
public sealed class ReferenceStandardAttribute : Attribute
{
    /// <summary>
    /// The reference standard used for validation (e.g., "NIST", "ISO", "BIPM").
    /// </summary>
    public string Standard { get; }

    /// <summary>
    /// Reference document or URL.
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Required accuracy in significant digits.
    /// </summary>
    public int RequiredAccuracyDigits { get; set; } = 10;

    /// <summary>
    /// Last verification date.
    /// </summary>
    public string? LastVerified { get; set; }

    /// <summary>
    /// Initialize with a reference standard.
    /// </summary>
    /// <param name="standard">The reference standard name</param>
    public ReferenceStandardAttribute(string standard)
    {
        if (string.IsNullOrEmpty(standard))
        {
            throw new ArgumentException("Standard name cannot be null or empty", nameof(standard));
        }

        Standard = standard;
    }
}
