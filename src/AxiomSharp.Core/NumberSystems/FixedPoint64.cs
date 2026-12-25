#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// High-performance 64-bit fixed-point number with configurable decimal places.
/// Provides higher precision than FixedPoint32 for financial and scientific calculations.
/// </summary>
/// <remarks>
/// The value is stored as the integer $r$ (<c>RawValue</c>) and denotes $a = r / 10^{d}$ with $d$ decimal places
///. Multiplication and division truncate towards zero;
/// operands of binary operations must have the same number of decimal places.
/// </remarks>
public readonly record struct FixedPoint64 :
    IComparable<FixedPoint64>,
    IEquatable<FixedPoint64>,
    IFormattable
{
    private readonly long _rawValue;
    private readonly byte _decimalPlaces;

    /// <summary>
    /// Gets the raw integer value.
    /// </summary>
    public long RawValue => _rawValue;

    /// <summary>
    /// Gets the number of decimal places.
    /// </summary>
    public byte DecimalPlaces => _decimalPlaces;

    /// <summary>
    /// Gets the scale factor (10^DecimalPlaces); also correct for <c>default</c>.
    /// </summary>
    public long ScaleFactor => PowerOfTen(_decimalPlaces);

    /// <summary>
    /// Creates a new FixedPoint64 from a raw value and decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FixedPoint64(long rawValue, byte decimalPlaces)
    {
        if (decimalPlaces > 18)
        {
            throw new ArgumentException("Decimal places must be between 0 and 18.", nameof(decimalPlaces));
        }

        _rawValue = rawValue;
        _decimalPlaces = decimalPlaces;
    }

    /// <summary>
    /// Creates a FixedPoint64 from a decimal value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 FromDecimal(decimal value, byte decimalPlaces)
    {
        if (decimalPlaces > 18)
        {
            throw new ArgumentException("Decimal places must be between 0 and 18.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);
        var rawValue = checked((long)(value * scale));
        return new FixedPoint64(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Creates a FixedPoint64 from a double value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 FromDouble(double value, byte decimalPlaces)
    {
        if (decimalPlaces > 18)
        {
            throw new ArgumentException("Decimal places must be between 0 and 18.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);
        // the decimal digits the double shows (0.29 stays 0.29), truncated toward zero
        var rawValue = checked((long)(Rational.FromShortestDecimal(value) * scale).WholePart);
        return new FixedPoint64(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Creates a FixedPoint64 from an integer value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 FromInt64(long value, byte decimalPlaces)
    {
        if (decimalPlaces > 18)
        {
            throw new ArgumentException("Decimal places must be between 0 and 18.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);
        var rawValue = checked(value * scale);
        return new FixedPoint64(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Converts this FixedPoint64 to a decimal.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public decimal ToDecimal() => (decimal)_rawValue / ScaleFactor;

    /// <summary>
    /// Converts this FixedPoint64 to a double.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ToDouble() => (double)_rawValue / ScaleFactor;

    /// <summary>
    /// Gets the integer part.
    /// </summary>
    public long IntegerPart
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _rawValue / ScaleFactor;
    }

    /// <summary>
    /// Gets the fractional part as an integer.
    /// </summary>
    public long FractionalPart
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Math.Abs(_rawValue % ScaleFactor);
    }

    #region Arithmetic Operations

    /// <summary>
    /// Adds two FixedPoint64 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 operator +(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot add FixedPoint64 values with different decimal places.");
        }

        return new FixedPoint64(checked(left._rawValue + right._rawValue), left._decimalPlaces);
    }

    /// <summary>
    /// Subtracts two FixedPoint64 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 operator -(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot subtract FixedPoint64 values with different decimal places.");
        }

        return new FixedPoint64(checked(left._rawValue - right._rawValue), left._decimalPlaces);
    }

    /// <summary>
    /// Multiplies two FixedPoint64 values using 128-bit intermediate.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 operator *(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot multiply FixedPoint64 values with different decimal places.");
        }

        // Use BigInteger for 128-bit intermediate to avoid overflow
        var result = new BigInteger(left._rawValue) * right._rawValue;
        result /= left.ScaleFactor;

        if (result > long.MaxValue || result < long.MinValue)
        {
            throw new OverflowException("Multiplication result exceeds FixedPoint64 range.");
        }

        return new FixedPoint64((long)result, left._decimalPlaces);
    }

    /// <summary>
    /// Divides two FixedPoint64 values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 operator /(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot divide FixedPoint64 values with different decimal places.");
        }

        if (right._rawValue == 0)
        {
            throw new DivideByZeroException();
        }

        // Use BigInteger for 128-bit intermediate
        var temp = new BigInteger(left._rawValue) * left.ScaleFactor;
        var result = temp / right._rawValue;

        if (result > long.MaxValue || result < long.MinValue)
        {
            throw new OverflowException("Division result exceeds FixedPoint64 range.");
        }

        return new FixedPoint64((long)result, left._decimalPlaces);
    }

    /// <summary>
    /// Negates a FixedPoint64 value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 operator -(FixedPoint64 value)
        => new(checked(-value._rawValue), value._decimalPlaces);

    /// <summary>
    /// Returns the absolute value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 Abs(FixedPoint64 value)
        => new(Math.Abs(value._rawValue), value._decimalPlaces);

    /// <summary>
    /// Returns the square root using Newton's method.
    /// </summary>
    public static FixedPoint64 Sqrt(FixedPoint64 value)
    {
        if (value._rawValue < 0)
        {
            throw new ArgumentException("Cannot take square root of negative number.");
        }

        if (value._rawValue == 0)
        {
            return new FixedPoint64(0, value._decimalPlaces);
        }

        // Newton's method for square root
        // Start with initial guess
        long x = value._rawValue;
        long scale = value.ScaleFactor;
        long scaledValue = x * scale;

        // Initial guess: half the value
        long guess = x / 2;
        if (guess == 0)
        {
            guess = 1;
        }

        // Iterate until convergence
        for (int i = 0; i < 20; i++)
        {
            long newGuess = (guess + scaledValue / guess) / 2;
            if (Math.Abs(newGuess - guess) <= 1)
            {
                break;
            }

            guess = newGuess;
        }

        return new FixedPoint64(guess, value._decimalPlaces);
    }

    #endregion

    #region Comparison Operations

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than <paramref name="right"/>; both operands must use the same number of decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator <(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint64 values with different decimal places.");
        }

        return left._rawValue < right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than or equal to <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator <=(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint64 values with different decimal places.");
        }

        return left._rawValue <= right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator >(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint64 values with different decimal places.");
        }

        return left._rawValue > right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than or equal to <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator >=(FixedPoint64 left, FixedPoint64 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint64 values with different decimal places.");
        }

        return left._rawValue >= right._rawValue;
    }

    /// <summary>
    /// Compares this value with <paramref name="other"/> and returns a negative number, zero or a positive number.
    /// </summary>
    public int CompareTo(FixedPoint64 other)
    {
        if (_decimalPlaces != other._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint64 values with different decimal places.");
        }

        return _rawValue.CompareTo(other._rawValue);
    }

    #endregion

    #region Constants

    /// <summary>
    /// Zero value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 Zero(byte decimalPlaces) => new(0, decimalPlaces);

    /// <summary>
    /// One value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 One(byte decimalPlaces) => new(PowerOfTen(decimalPlaces), decimalPlaces);

    /// <summary>
    /// Maximum value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 MaxValue(byte decimalPlaces) => new(long.MaxValue, decimalPlaces);

    /// <summary>
    /// Minimum value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint64 MinValue(byte decimalPlaces) => new(long.MinValue, decimalPlaces);

    /// <summary>
    /// Pi constant with specified decimal places.
    /// </summary>
    public static FixedPoint64 Pi(byte decimalPlaces)
    {
        return new FixedPoint64((long)Rational.Round(RationalMath.Pi(decimalPlaces + 5) * PowerOfTen(decimalPlaces)).Numerator, decimalPlaces);
    }

    /// <summary>
    /// E constant with specified decimal places.
    /// </summary>
    public static FixedPoint64 E(byte decimalPlaces)
    {
        return new FixedPoint64((long)Rational.Round(RationalMath.E(decimalPlaces + 5) * PowerOfTen(decimalPlaces)).Numerator, decimalPlaces);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Fast power of 10 calculation using lookup table.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long PowerOfTen(byte exponent)
    {
        return exponent switch
        {
            0 => 1L,
            1 => 10L,
            2 => 100L,
            3 => 1_000L,
            4 => 10_000L,
            5 => 100_000L,
            6 => 1_000_000L,
            7 => 10_000_000L,
            8 => 100_000_000L,
            9 => 1_000_000_000L,
            10 => 10_000_000_000L,
            11 => 100_000_000_000L,
            12 => 1_000_000_000_000L,
            13 => 10_000_000_000_000L,
            14 => 100_000_000_000_000L,
            15 => 1_000_000_000_000_000L,
            16 => 10_000_000_000_000_000L,
            17 => 100_000_000_000_000_000L,
            18 => 1_000_000_000_000_000_000L,
            _ => throw new ArgumentException("Exponent must be between 0 and 18.", nameof(exponent))
        };
    }

    /// <summary>
    /// Rounds to specified decimal places.
    /// </summary>
    public FixedPoint64 Round(byte decimalPlaces)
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
        return new FixedPoint64(rounded, decimalPlaces);
    }

    /// <summary>
    /// Truncates to specified decimal places.
    /// </summary>
    public FixedPoint64 Truncate(byte decimalPlaces)
    {
        if (decimalPlaces >= _decimalPlaces)
        {
            return this;
        }

        var oldScale = ScaleFactor;
        var newScale = PowerOfTen(decimalPlaces);
        var factor = oldScale / newScale;

        var truncated = _rawValue / factor;
        return new FixedPoint64(truncated, decimalPlaces);
    }

    /// <summary>
    /// Converts between different decimal place precisions.
    /// </summary>
    public FixedPoint64 ConvertPrecision(byte newDecimalPlaces)
    {
        if (newDecimalPlaces == _decimalPlaces)
        {
            return this;
        }

        if (newDecimalPlaces > _decimalPlaces)
        {
            // Increasing precision
            var factor = PowerOfTen((byte)(newDecimalPlaces - _decimalPlaces));
            return new FixedPoint64(checked(_rawValue * factor), newDecimalPlaces);
        }
        else
        {
            // Decreasing precision (with rounding)
            return Round(newDecimalPlaces);
        }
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
}
