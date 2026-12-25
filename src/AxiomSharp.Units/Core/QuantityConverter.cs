using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Utility class for converting quantities between different unit systems and performing batch conversions.
/// </summary>
public static class QuantityConverter
{
    /// <summary>
    /// Convert a collection of quantities to a target unit system.
    /// </summary>
    public static IEnumerable<T> ConvertAll<T, TUnit, TNumber>(
        IEnumerable<T> quantities,
        TUnit targetUnit)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        return quantities.Select(q => q.ToUnit(targetUnit));
    }

    /// <summary>
    /// Convert quantities to their base units for consistent calculations.
    /// </summary>
    public static IEnumerable<T> ToBaseUnits<T, TUnit, TNumber>(
        IEnumerable<T> quantities)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        return quantities.Select(q => q.ToUnit(q.BaseUnit));
    }

    /// <summary>
    /// Convert a quantity between numeric types while preserving its unit.
    /// The caller supplies a factory that builds the target quantity from the converted value and the unit.
    /// </summary>
    public static TTargetQuantity ConvertNumericType<TSourceQuantity, TUnit, TSource, TTarget, TTargetQuantity>(
        TSourceQuantity source,
        Func<TTarget, TUnit, TTargetQuantity> factory)
        where TSourceQuantity : IQuantity<TSourceQuantity, TUnit, TSource>
        where TSource : struct, INumber<TSource>, IComparable<TSource>
        where TTarget : struct, INumber<TTarget>, IComparable<TTarget>
        where TUnit : Enum
    {
        ArgumentNullException.ThrowIfNull(factory);
        var targetValue = ConvertValue<TSource, TTarget>(source.Value);
        return factory(targetValue, source.Unit);
    }

    private static TTarget ConvertValue<TSource, TTarget>(TSource value)
        where TSource : struct, IComparable<TSource>
        where TTarget : struct, IComparable<TTarget>
    {
        // Common numeric conversions
        if (typeof(TSource) == typeof(TTarget))
        {
            return (TTarget)(object)value;
        }

        // Exact sources (integers, BigInteger, decimal) keep all their digits; the double route below would not
        if (TryConvertExact(value, out TTarget exact))
        {
            return exact;
        }

        // Convert through double for most numeric types
        if (value is IConvertible convertible)
        {
            try
            {
                var doubleValue = convertible.ToDouble(null);

                if (typeof(TTarget) == typeof(float))
                {
                    return (TTarget)(object)(float)doubleValue;
                }

                if (typeof(TTarget) == typeof(double))
                {
                    return (TTarget)(object)doubleValue;
                }

                if (typeof(TTarget) == typeof(decimal))
                {
                    return (TTarget)(object)(decimal)doubleValue;
                }

                if (typeof(TTarget) == typeof(int))
                {
                    return (TTarget)(object)(int)Math.Round(doubleValue);
                }

                if (typeof(TTarget) == typeof(long))
                {
                    return (TTarget)(object)(long)Math.Round(doubleValue);
                }

                if (typeof(TTarget) == typeof(Rational))
                {
                    return (TTarget)(object)Rational.FromShortestDecimal(doubleValue);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidCastException($"Cannot convert {typeof(TSource).Name} to {typeof(TTarget).Name}", ex);
            }
        }

        // Fallback: use Convert.ChangeType
        try
        {
            return (TTarget)Convert.ChangeType(value, typeof(TTarget));
        }
        catch (Exception ex)
        {
            throw new NotSupportedException($"Conversion from {typeof(TSource).Name} to {typeof(TTarget).Name} not supported", ex);
        }
    }

    /// <summary>
    /// Converts exactly between <see cref="Rational"/>, <see cref="BigInteger"/> and <see cref="decimal"/>, and from the
    /// built-in integer types. Returns false for any other pair, and for a non-integer value headed to
    /// <see cref="BigInteger"/> or <see cref="decimal"/> or a value outside <see cref="decimal"/>'s range, so the caller
    /// keeps its existing behaviour for those.
    /// </summary>
    private static bool TryConvertExact<TTarget>(object value, out TTarget result)
        where TTarget : struct
    {
        result = default;
        var target = typeof(TTarget);
        if (target != typeof(Rational) && target != typeof(BigInteger) && target != typeof(decimal))
        {
            return false;
        }

        Rational exact;
        switch (value)
        {
            case decimal d:
                exact = Rational.FromDecimal(d);
                break;
            case BigInteger b:
                exact = new Rational(b);
                break;
            case ulong u:
                exact = new Rational((BigInteger)u);
                break;
            case long or int or short or sbyte or byte or ushort or uint:
                exact = new Rational(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            default:
                return false;
        }

        if (target == typeof(Rational))
        {
            result = (TTarget)(object)exact;
            return true;
        }

        if (exact.Denominator != BigInteger.One)
        {
            return false;
        }

        if (target == typeof(BigInteger))
        {
            result = (TTarget)(object)exact.Numerator;
            return true;
        }

        try
        {
            result = (TTarget)(object)(decimal)exact.Numerator;
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <summary>
    /// Create a unit conversion table showing equivalent values across different units.
    /// </summary>
    public static Dictionary<TUnit, TNumber> CreateConversionTable<T, TUnit, TNumber>(
        T referenceQuantity,
        params TUnit[] targetUnits)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        var table = new Dictionary<TUnit, TNumber>();

        foreach (var unit in targetUnits)
        {
            table[unit] = referenceQuantity.As(unit);
        }

        return table;
    }

    /// <summary>
    /// Find the most appropriate unit for display based on the magnitude of the value.
    /// </summary>
    public static TUnit FindBestUnit<T, TUnit, TNumber>(
        T quantity,
        TUnit[] availableUnits,
        Func<TNumber, double> toDouble)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        var baseValue = toDouble(quantity.AsBaseUnit());
        var absValue = Math.Abs(baseValue);

        TUnit bestUnit = quantity.BaseUnit;
        double bestRatio = double.MaxValue;

        foreach (var unit in availableUnits)
        {
            var convertedValue = Math.Abs(toDouble(quantity.As(unit)));

            // Prefer units where the value is between 0.1 and 1000
            double ratio;
            if (convertedValue >= 0.1 && convertedValue <= 1000)
            {
                ratio = Math.Min(convertedValue / 1.0, 1.0 / convertedValue);
            }
            else if (convertedValue > 1000)
            {
                ratio = convertedValue / 1000.0;
            }
            else
            {
                ratio = 0.1 / convertedValue;
            }

            if (ratio < bestRatio)
            {
                bestRatio = ratio;
                bestUnit = unit;
            }
        }

        return bestUnit;
    }

    /// <summary>
    /// Perform unit consistency checks across a collection of quantities.
    /// </summary>
    public static bool AreUnitsConsistent<T, TUnit, TNumber>(
        IEnumerable<T> quantities)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        var quantityList = quantities.ToList();
        if (quantityList.Count <= 1)
        {
            return true;
        }

        var firstUnit = quantityList[0].Unit;
        return quantityList.All(q => q.Unit.Equals(firstUnit));
    }

    /// <summary>
    /// Convert all quantities in a collection to use the same unit (the most common one).
    /// </summary>
    public static IEnumerable<T> NormalizeUnits<T, TUnit, TNumber>(
        IEnumerable<T> quantities)
        where T : IQuantity<T, TUnit, TNumber>
        where TUnit : Enum
        where TNumber : INumber<TNumber>
    {
        var quantityList = quantities.ToList();
        if (quantityList.Count == 0)
        {
            return quantityList;
        }

        // Find the most common unit
        var unitCounts = quantityList
            .GroupBy(q => q.Unit)
            .ToDictionary(g => g.Key, g => g.Count());

        var mostCommonUnit = unitCounts
            .OrderByDescending(kv => kv.Value)
            .First().Key;

        return quantityList.Select(q => q.ToUnit(mostCommonUnit));
    }
}
