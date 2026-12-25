#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// High-performance 32-bit fixed-point number with configurable decimal places.
/// Optimized for zero heap allocations and SIMD operations.
/// </summary>
/// <remarks>
/// The value is stored as the integer $r$ (<c>RawValue</c>) and denotes $a = r / 10^{d}$ with $d$ decimal places
///. Multiplication and division truncate towards zero;
/// operands of binary operations must have the same number of decimal places.
/// </remarks>
public readonly record struct FixedPoint32 :
    IComparable<FixedPoint32>,
    IEquatable<FixedPoint32>,
    IFormattable
{
    private readonly int _rawValue;
    private readonly byte _decimalPlaces;

    /// <summary>
    /// Gets the raw integer value.
    /// </summary>
    public int RawValue => _rawValue;

    /// <summary>
    /// Gets the number of decimal places.
    /// </summary>
    public byte DecimalPlaces => _decimalPlaces;

    /// <summary>
    /// Gets the scale factor (10^DecimalPlaces); also correct for <c>default</c>.
    /// </summary>
    public int ScaleFactor => PowerOfTen(_decimalPlaces);

    /// <summary>
    /// Creates a new FixedPoint32 from a raw value and decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FixedPoint32(int rawValue, byte decimalPlaces)
    {
        if (decimalPlaces > 9)
        {
            throw new ArgumentException("Decimal places must be between 0 and 9.", nameof(decimalPlaces));
        }

        _rawValue = rawValue;
        _decimalPlaces = decimalPlaces;
    }

    /// <summary>
    /// Creates a FixedPoint32 from a decimal value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 FromDecimal(decimal value, byte decimalPlaces)
    {
        if (decimalPlaces > 9)
        {
            throw new ArgumentException("Decimal places must be between 0 and 9.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);
        var rawValue = checked((int)(value * scale));
        return new FixedPoint32(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Creates a FixedPoint32 from a double value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 FromDouble(double value, byte decimalPlaces)
    {
        if (decimalPlaces > 9)
        {
            throw new ArgumentException("Decimal places must be between 0 and 9.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);
        // the decimal digits the double shows (0.29 stays 0.29), truncated toward zero
        var rawValue = checked((int)(Rational.FromShortestDecimal(value) * scale).WholePart);
        return new FixedPoint32(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Creates a FixedPoint32 from an integer value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 FromInt32(int value, byte decimalPlaces)
    {
        if (decimalPlaces > 9)
        {
            throw new ArgumentException("Decimal places must be between 0 and 9.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);
        var rawValue = checked(value * scale);
        return new FixedPoint32(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Converts this FixedPoint32 to a decimal.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public decimal ToDecimal() => (decimal)_rawValue / ScaleFactor;

    /// <summary>
    /// Converts this FixedPoint32 to a double.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ToDouble() => (double)_rawValue / ScaleFactor;

    /// <summary>
    /// Gets the integer part.
    /// </summary>
    public int IntegerPart
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _rawValue / ScaleFactor;
    }

    /// <summary>
    /// Gets the fractional part as an integer.
    /// </summary>
    public int FractionalPart
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Math.Abs(_rawValue % ScaleFactor);
    }

    #region Arithmetic Operations

    /// <summary>
    /// Adds two FixedPoint32 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 operator +(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot add FixedPoint32 values with different decimal places.");
        }

        return new FixedPoint32(checked(left._rawValue + right._rawValue), left._decimalPlaces);
    }

    /// <summary>
    /// Subtracts two FixedPoint32 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 operator -(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot subtract FixedPoint32 values with different decimal places.");
        }

        return new FixedPoint32(checked(left._rawValue - right._rawValue), left._decimalPlaces);
    }

    /// <summary>
    /// Multiplies two FixedPoint32 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 operator *(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot multiply FixedPoint32 values with different decimal places.");
        }

        long result = (long)left._rawValue * right._rawValue;
        result /= left.ScaleFactor;
        return new FixedPoint32(checked((int)result), left._decimalPlaces);
    }

    /// <summary>
    /// Divides two FixedPoint32 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 operator /(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot divide FixedPoint32 values with different decimal places.");
        }

        if (right._rawValue == 0)
        {
            throw new DivideByZeroException();
        }

        long temp = (long)left._rawValue * left.ScaleFactor;
        return new FixedPoint32(checked((int)(temp / right._rawValue)), left._decimalPlaces);
    }

    /// <summary>
    /// Negates a FixedPoint32 value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 operator -(FixedPoint32 value)
        => new(checked(-value._rawValue), value._decimalPlaces);

    /// <summary>
    /// Returns the absolute value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 Abs(FixedPoint32 value)
        => new(Math.Abs(value._rawValue), value._decimalPlaces);

    #endregion

    #region Comparison Operations

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than <paramref name="right"/>; both operands must use the same number of decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator <(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint32 values with different decimal places.");
        }

        return left._rawValue < right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than or equal to <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator <=(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint32 values with different decimal places.");
        }

        return left._rawValue <= right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator >(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint32 values with different decimal places.");
        }

        return left._rawValue > right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than or equal to <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator >=(FixedPoint32 left, FixedPoint32 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint32 values with different decimal places.");
        }

        return left._rawValue >= right._rawValue;
    }

    /// <summary>
    /// Compares this value with <paramref name="other"/> and returns a negative number, zero or a positive number.
    /// </summary>
    public int CompareTo(FixedPoint32 other)
    {
        if (_decimalPlaces != other._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint32 values with different decimal places.");
        }

        return _rawValue.CompareTo(other._rawValue);
    }

    #endregion

    #region Constants

    /// <summary>
    /// Zero value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 Zero(byte decimalPlaces) => new(0, decimalPlaces);

    /// <summary>
    /// One value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 One(byte decimalPlaces) => new(PowerOfTen(decimalPlaces), decimalPlaces);

    /// <summary>
    /// Maximum value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 MaxValue(byte decimalPlaces) => new(int.MaxValue, decimalPlaces);

    /// <summary>
    /// Minimum value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint32 MinValue(byte decimalPlaces) => new(int.MinValue, decimalPlaces);

    #endregion

    #region Helper Methods

    /// <summary>
    /// Fast power of 10 calculation using lookup table.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int PowerOfTen(byte exponent)
    {
        return exponent switch
        {
            0 => 1,
            1 => 10,
            2 => 100,
            3 => 1_000,
            4 => 10_000,
            5 => 100_000,
            6 => 1_000_000,
            7 => 10_000_000,
            8 => 100_000_000,
            9 => 1_000_000_000,
            _ => throw new ArgumentException("Exponent must be between 0 and 9.", nameof(exponent))
        };
    }

    /// <summary>
    /// Rounds to specified decimal places.
    /// </summary>
    public FixedPoint32 Round(byte decimalPlaces)
    {
        if (decimalPlaces >= _decimalPlaces)
        {
            return this;
        }

        var oldScale = ScaleFactor;
        var newScale = PowerOfTen(decimalPlaces);
        var factor = oldScale / newScale;
        var halfFactor = factor / 2;

        var rounded = (_rawValue + (_rawValue >= 0 ? halfFactor : -halfFactor)) / factor;
        return new FixedPoint32(rounded, decimalPlaces);
    }

    /// <summary>
    /// Truncates to specified decimal places.
    /// </summary>
    public FixedPoint32 Truncate(byte decimalPlaces)
    {
        if (decimalPlaces >= _decimalPlaces)
        {
            return this;
        }

        var oldScale = ScaleFactor;
        var newScale = PowerOfTen(decimalPlaces);
        var factor = oldScale / newScale;

        var truncated = _rawValue / factor;
        return new FixedPoint32(truncated, decimalPlaces);
    }

    #endregion

    #region Formatting

    /// <inheritdoc/>
    public override string ToString() => ToString(null, CultureInfo.CurrentCulture);

    /// <summary>
    /// Formats the value with the given format string and the current culture.
    /// </summary>
    public string ToString(string? format) => ToString(format, CultureInfo.CurrentCulture);

    /// <summary>
    /// Formats the value through <see cref="decimal"/>; a <c>null</c> format prints exactly <c>DecimalPlaces</c> decimals.
    /// </summary>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        var value = ToDecimal();
        return value.ToString(format ?? $"F{_decimalPlaces}", formatProvider);
    }

    #endregion

    #region SIMD Support

    /// <summary>
    /// Adds arrays of FixedPoint32 values element-wise (overflow-checked).
    /// </summary>
    /// <remarks>
    /// The former implementation reinterpreted the span as raw <c>int</c> lanes with a stride of 2,
    /// but a FixedPoint32 occupies 12 bytes (value, decimal places, scale factor), so it added
    /// unrelated fields and skipped the overflow check. With an array-of-structs layout SIMD gives
    /// no benefit; a bounds-check-free scalar loop is both correct and fast.
    /// </remarks>
    public static void AddArrays(ReadOnlySpan<FixedPoint32> left, ReadOnlySpan<FixedPoint32> right, Span<FixedPoint32> result)
    {
        if (left.Length != right.Length || left.Length != result.Length)
        {
            throw new ArgumentException("Arrays must have the same length.");
        }

        if (left.IsEmpty)
        {
            return;
        }

        byte decimalPlaces = left[0]._decimalPlaces;
        for (int i = 0; i < left.Length; i++)
        {
            FixedPoint32 l = left[i], r = right[i];
            if (l._decimalPlaces != decimalPlaces || r._decimalPlaces != decimalPlaces)
            {
                throw new InvalidOperationException("All FixedPoint32 values must have the same decimal places.");
            }

            result[i] = new FixedPoint32(checked(l._rawValue + r._rawValue), decimalPlaces);
        }
    }

    #endregion
}
