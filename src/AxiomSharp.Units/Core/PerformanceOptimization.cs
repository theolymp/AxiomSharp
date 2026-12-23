using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Performance optimization utilities for high-frequency unit operations.
/// Based on performance-critical patterns from engineering simulation applications.
/// </summary>
public static class PerformanceOptimization
{
    /// <summary>
    /// Cache for frequently used conversion factors to avoid repeated calculations.
    /// Thread-safe for read operations which are the vast majority.
    /// </summary>
    private static readonly Dictionary<(Type fromUnit, object from, object to), double> ConversionFactorCache = new();
    private static readonly object CacheLock = new();

    /// <summary>
    /// Get cached conversion factor or calculate and cache it.
    /// Optimized for double numeric type which is most common in engineering.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double GetConversionFactor<TUnit>(TUnit fromUnit, TUnit toUnit) where TUnit : Enum
    {
        var key = (typeof(TUnit), (object)fromUnit, (object)toUnit);

        if (ConversionFactorCache.TryGetValue(key, out double factor))
        {
            return factor;
        }

        // Calculate conversion factor based on unit type
        factor = CalculateConversionFactor(fromUnit, toUnit);

        lock (CacheLock)
        {
            ConversionFactorCache.TryAdd(key, factor);
        }

        return factor;
    }

    /// <summary>
    /// Conversion factor $f_{\text{from}\to\text{to}}$ for every multiplicative unit enum of the module. It is derived
    /// from the typed quantity (<c>new Length&lt;double&gt;(1, from).As(to)</c>), so it always agrees with
    /// <c>ToUnit(...)</c> and uses the exact factors of the quantity structs. Temperature scales are affine
    /// and have no single factor: they throw <see cref="NotSupportedException"/>, as does any unknown enum type.
    /// </summary>
    private static double CalculateConversionFactor<TUnit>(TUnit fromUnit, TUnit toUnit) where TUnit : Enum
    {
        if (fromUnit.Equals(toUnit))
        {
            return 1.0;
        }

        object f = fromUnit, t = toUnit;
        return f switch
        {
            LengthUnit u => new Length<double>(1, u).As((LengthUnit)t),
            MassUnit u => new Mass<double>(1, u).As((MassUnit)t),
            DurationUnit u => new Duration<double>(1, u).As((DurationUnit)t),
            SpeedUnit u => new Speed<double>(1, u).As((SpeedUnit)t),
            ForceUnit u => new Force<double>(1, u).As((ForceUnit)t),
            PressureUnit u => new Pressure<double>(1, u).As((PressureUnit)t),
            EnergyUnit u => new Energy<double>(1, u).As((EnergyUnit)t),
            PowerUnit u => new Power<double>(1, u).As((PowerUnit)t),
            ElectricPotentialUnit u => new ElectricPotential<double>(1, u).As((ElectricPotentialUnit)t),
            ElectricCurrentUnit u => new ElectricCurrent<double>(1, u).As((ElectricCurrentUnit)t),
            ElectricChargeUnit u => new ElectricCharge<double>(1, u).As((ElectricChargeUnit)t),
            ElectricResistanceUnit u => new ElectricResistance<double>(1, u).As((ElectricResistanceUnit)t),
            AreaUnit u => new Area<double>(1, u).As((AreaUnit)t),
            VolumeUnit u => new Volume<double>(1, u).As((VolumeUnit)t),
            AccelerationUnit u => new Acceleration<double>(1, u).As((AccelerationUnit)t),
            VolumetricFlowRateUnit u => new VolumetricFlowRate<double>(1, u).As((VolumetricFlowRateUnit)t),
            TemperatureUnit => throw new NotSupportedException("Temperature scales are affine (offset and factor); use Temperature<T>.ToUnit."),
            _ => throw new NotSupportedException($"No conversion factor is defined for {typeof(TUnit).Name}.")
        };
    }

    /// <summary>
    /// High-performance batch conversion for arrays of values.
    /// Uses SIMD operations when available and optimized memory layout.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ConvertBatch<TUnit>(ReadOnlySpan<double> source, Span<double> destination, TUnit fromUnit, TUnit toUnit)
        where TUnit : Enum
    {
        if (source.Length != destination.Length)
        {
            throw new ArgumentException("Source and destination spans must have the same length");
        }

        var conversionFactor = GetConversionFactor(fromUnit, toUnit);

        // TensorPrimitives picks the widest available ISA (Vector512/256/128), handles the tail
        // and in-place (source == destination) calls; it replaces the former hand-written Vector<T> loop.
        System.Numerics.Tensors.TensorPrimitives.Multiply(source, conversionFactor, destination);
    }

    /// <summary>
    /// Memory pool for frequently allocated temporary arrays to reduce GC pressure.
    /// </summary>
    private static readonly ArrayPool<double> DoubleArrayPool = ArrayPool<double>.Shared;

    /// <summary>
    /// Rent a temporary array from the pool for high-frequency operations.
    /// Remember to return it with ReturnTemporaryArray.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double[] RentTemporaryArray(int minimumLength)
    {
        return DoubleArrayPool.Rent(minimumLength);
    }

    /// <summary>
    /// Return a rented array to the pool.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ReturnTemporaryArray(double[] array, bool clearArray = false)
    {
        DoubleArrayPool.Return(array, clearArray);
    }

    /// <summary>
    /// Clear conversion factor cache. Useful for testing or memory management.
    /// </summary>
    public static void ClearConversionCache()
    {
        lock (CacheLock)
        {
            ConversionFactorCache.Clear();
        }
    }

    /// <summary>
    /// Get cache statistics for performance monitoring.
    /// </summary>
    public static (int EntryCount, double HitRate) GetCacheStatistics()
    {
        lock (CacheLock)
        {
            // In a production system, you'd track hit/miss rates
            return (ConversionFactorCache.Count, 0.0);
        }
    }
}

/// <summary>
/// High-performance extensions for common quantity operations.
/// Optimized for engineering simulations with millions of calculations per second.
/// </summary>
public static class QuantityPerformanceExtensions
{
    /// <summary>
    /// High-performance conversion for double-based quantities.
    /// Bypasses generic overhead for maximum speed.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertFast<TUnit>(this double value, TUnit fromUnit, TUnit toUnit)
        where TUnit : Enum
    {
        return value * PerformanceOptimization.GetConversionFactor(fromUnit, toUnit);
    }

    /// <summary>
    /// Ultra-fast length conversion for double values - most common engineering use case.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertLengthFast(this double meters, LengthUnit toUnit)
    {
        return meters * PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, toUnit);
    }

    /// <summary>
    /// Ultra-fast mass conversion for double values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertMassFast(this double kilograms, MassUnit toUnit)
    {
        return kilograms * PerformanceOptimization.GetConversionFactor(MassUnit.Kilogram, toUnit);
    }

    /// <summary>
    /// Ultra-fast duration conversion for double values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertDurationFast(this double seconds, DurationUnit toUnit)
    {
        return seconds * PerformanceOptimization.GetConversionFactor(DurationUnit.Second, toUnit);
    }

    /// <summary>
    /// Batch convert array of lengths with SIMD optimization.
    /// </summary>
    public static void ConvertLengthsBatch(this ReadOnlySpan<double> meters, Span<double> result, LengthUnit toUnit)
    {
        PerformanceOptimization.ConvertBatch(meters, result, LengthUnit.Meter, toUnit);
    }

    /// <summary>
    /// Batch convert array of masses with SIMD optimization.
    /// </summary>
    public static void ConvertMassesBatch(this ReadOnlySpan<double> kilograms, Span<double> result, MassUnit toUnit)
    {
        PerformanceOptimization.ConvertBatch(kilograms, result, MassUnit.Kilogram, toUnit);
    }
}

/// <summary>
/// Performance-optimized struct for critical engineering calculations.
/// Uses value types and aggressive inlining for zero-allocation operations.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct FastLength
{
    private readonly double _meters;

    /// <summary>Creates a length from a value in meters.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FastLength(double meters) => _meters = meters;

    /// <summary>Creates a length from meters.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength FromMeters(double meters) => new(meters);

    /// <summary>Creates a length from feet (1 ft = 0.3048 m).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength FromFeet(double feet) => new(feet * 0.3048);

    /// <summary>Creates a length from inches (1 in = 0.0254 m).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength FromInches(double inches) => new(inches * 0.0254);

    /// <summary>Gets the length in meters.</summary>
    public double Meters => _meters;
    /// <summary>Gets the length in feet.</summary>
    public double Feet => _meters / 0.3048;
    /// <summary>Gets the length in inches.</summary>
    public double Inches => _meters / 0.0254;
    /// <summary>Gets the length in centimeters.</summary>
    public double Centimeters => _meters * 100.0;
    /// <summary>Gets the length in millimeters.</summary>
    public double Millimeters => _meters * 1000.0;

    /// <summary>Adds two lengths.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength operator +(FastLength left, FastLength right) => new(left._meters + right._meters);

    /// <summary>Subtracts two lengths.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength operator -(FastLength left, FastLength right) => new(left._meters - right._meters);

    /// <summary>Scales a length by a factor.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength operator *(FastLength left, double right) => new(left._meters * right);

    /// <summary>Divides a length by a scalar.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FastLength operator /(FastLength left, double right) => new(left._meters / right);

    /// <summary>Dimensionless ratio of two lengths.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double operator /(FastLength left, FastLength right) => left._meters / right._meters;

    /// <summary>Formats as meters, for example <c>5 m</c>.</summary>
    public override string ToString() => $"{_meters:G} m";
}
