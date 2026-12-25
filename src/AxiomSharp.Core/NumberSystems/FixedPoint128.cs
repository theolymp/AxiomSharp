#nullable enable

using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// High-precision 128-bit fixed-point number implementation using BigInteger internally.
/// Supports up to 38 decimal places with arbitrary precision arithmetic.
/// </summary>
/// <remarks>
/// The value is stored as the integer $r$ (<c>RawValue</c>) and denotes $a = r / 10^{d}$ with $d$ decimal places
///. Multiplication and division truncate towards zero;
/// operands of binary operations must have the same number of decimal places.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct FixedPoint128 :
    IComparable<FixedPoint128>,
    IEquatable<FixedPoint128>,
    IFormattable,
    IFixedPoint<FixedPoint128>
{
    // Internal representation using BigInteger for arbitrary precision
    private readonly BigInteger _rawValue;
    private readonly byte _decimalPlaces;

    /// <summary>
    /// Gets the raw BigInteger value.
    /// </summary>
    public BigInteger RawValue => _rawValue;

    /// <summary>
    /// Gets the number of decimal places.
    /// </summary>
    public byte DecimalPlaces => _decimalPlaces;

    /// <summary>
    /// Gets the high 64 bits (for compatibility with tests).
    /// </summary>
    public long HighBits => (long)(_rawValue >> 64);

    /// <summary>
    /// Gets the low 64 bits (for compatibility with tests).
    /// </summary>
    public ulong LowBits => (ulong)(_rawValue & 0xFFFFFFFFFFFFFFFF);

    /// <summary>
    /// Creates a new FixedPoint128 from a raw BigInteger value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FixedPoint128(BigInteger rawValue, byte decimalPlaces)
    {
        if (decimalPlaces > 38)
        {
            throw new ArgumentException("Decimal places must be between 0 and 38.", nameof(decimalPlaces));
        }

        _rawValue = rawValue;
        _decimalPlaces = decimalPlaces;
    }

    /// <summary>
    /// Creates a new FixedPoint128 from high and low bits (for compatibility).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FixedPoint128(long highBits, ulong lowBits, byte decimalPlaces)
    {
        if (decimalPlaces > 38)
        {
            throw new ArgumentException("Decimal places must be between 0 and 38.", nameof(decimalPlaces));
        }

        _rawValue = ((BigInteger)highBits << 64) | lowBits;
        _decimalPlaces = decimalPlaces;
    }

    /// <summary>
    /// Creates a FixedPoint128 from a decimal value.
    /// </summary>
    public static FixedPoint128 FromDecimal(decimal value, byte decimalPlaces)
    {
        if (decimalPlaces > 38)
        {
            throw new ArgumentException("Decimal places must be between 0 and 38.", nameof(decimalPlaces));
        }

        var scale = PowerOfTen(decimalPlaces);

        // Convert decimal to BigInteger properly preserving fractional parts
        var bits = decimal.GetBits(value);
        var isNegative = (bits[3] & 0x80000000) != 0;
        var decimalScale = (byte)((bits[3] >> 16) & 0x7F);

        // Combine the mantissa (96-bit unsigned integer)
        var mantissa = new BigInteger((uint)bits[0]) |
                      (new BigInteger((uint)bits[1]) << 32) |
                      (new BigInteger((uint)bits[2]) << 64);

        // Apply the sign after building the mantissa
        if (isNegative)
        {
            mantissa = -mantissa;
        }

        // Apply both the decimal's internal scale and our target scale
        BigInteger rawValue;
        if (decimalScale == 0)
        {
            // No decimal scaling needed, just apply our scale
            rawValue = mantissa * scale;
        }
        else if (decimalScale <= decimalPlaces)
        {
            // Scale up to our precision
            var extraScale = PowerOfTen((byte)(decimalPlaces - decimalScale));
            rawValue = mantissa * extraScale;
        }
        else
        {
            // Scale down from decimal's precision to ours
            var divisor = PowerOfTen((byte)(decimalScale - decimalPlaces));
            rawValue = mantissa / divisor;
        }

        return new FixedPoint128(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Creates a FixedPoint128 from a double value.
    /// </summary>
    public static FixedPoint128 FromDouble(double value, byte decimalPlaces)
    {
        if (decimalPlaces > 38)
        {
            throw new ArgumentException("Decimal places must be between 0 and 38.", nameof(decimalPlaces));
        }

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ArgumentException("Cannot convert NaN or Infinity to FixedPoint128.");
        }

        var scale = PowerOfTen(decimalPlaces);
        // the decimal digits the double shows (0.29 stays 0.29), truncated toward zero
        var rawValue = (Rational.FromShortestDecimal(value) * scale).WholePart;

        return new FixedPoint128(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Creates a FixedPoint128 from an integer value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint128 FromInt64(long value, byte decimalPlaces)
    {
        var scale = PowerOfTen(decimalPlaces);
        var rawValue = new BigInteger(value) * scale;
        return new FixedPoint128(rawValue, decimalPlaces);
    }

    /// <summary>
    /// Converts this FixedPoint128 to a decimal.
    /// </summary>
    public decimal ToDecimal()
    {
        var scale = PowerOfTen(_decimalPlaces);

        // Check if conversion is possible
        var quotient = BigInteger.DivRem(_rawValue, scale, out var remainder);

        if (quotient > new BigInteger(decimal.MaxValue) || quotient < new BigInteger(decimal.MinValue))
        {
            throw new OverflowException("Value exceeds decimal range.");
        }

        var integerPart = (decimal)quotient;
        var fractionalPart = (decimal)remainder / (decimal)scale;

        return integerPart + fractionalPart;
    }

    /// <summary>
    /// Converts this FixedPoint128 to a double.
    /// </summary>
    public double ToDouble()
    {
        var scale = PowerOfTen(_decimalPlaces);
        return (double)_rawValue / (double)scale;
    }

    #region Arithmetic Operations

    /// <summary>
    /// Adds two FixedPoint128 values.
    /// </summary>
    public static FixedPoint128 operator +(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot add FixedPoint128 values with different decimal places.");
        }

        var result = left._rawValue + right._rawValue;
        return new FixedPoint128(result, left._decimalPlaces);
    }

    /// <summary>
    /// Subtracts two FixedPoint128 values.
    /// </summary>
    public static FixedPoint128 operator -(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot subtract FixedPoint128 values with different decimal places.");
        }

        var result = left._rawValue - right._rawValue;
        return new FixedPoint128(result, left._decimalPlaces);
    }

    /// <summary>
    /// Multiplies two FixedPoint128 values.
    /// </summary>
    public static FixedPoint128 operator *(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot multiply FixedPoint128 values with different decimal places.");
        }

        var scale = PowerOfTen(left._decimalPlaces);
        var result = (left._rawValue * right._rawValue) / scale;

        return new FixedPoint128(result, left._decimalPlaces);
    }

    /// <summary>
    /// Divides two FixedPoint128 values.
    /// </summary>
    public static FixedPoint128 operator /(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot divide FixedPoint128 values with different decimal places.");
        }

        if (right._rawValue == 0)
        {
            throw new DivideByZeroException();
        }

        var scale = PowerOfTen(left._decimalPlaces);
        var result = (left._rawValue * scale) / right._rawValue;

        return new FixedPoint128(result, left._decimalPlaces);
    }

    /// <summary>
    /// Negates a FixedPoint128 value.
    /// </summary>
    public static FixedPoint128 operator -(FixedPoint128 value)
    {
        return new FixedPoint128(-value._rawValue, value._decimalPlaces);
    }

    /// <summary>
    /// Returns the absolute value.
    /// </summary>
    public static FixedPoint128 Abs(FixedPoint128 value)
    {
        return new FixedPoint128(BigInteger.Abs(value._rawValue), value._decimalPlaces);
    }

    /// <summary>
    /// Returns the square root using Newton's method.
    /// </summary>
    public static FixedPoint128 Sqrt(FixedPoint128 value)
    {
        if (value._rawValue < 0)
        {
            throw new ArgumentException("Cannot take square root of negative number.");
        }

        if (value._rawValue == 0)
        {
            return Zero(value._decimalPlaces);
        }

        // Use BigInteger square root with Newton's method
        var scale = PowerOfTen(value._decimalPlaces);
        var scaledValue = value._rawValue * scale;

        // Initial guess
        var guess = scaledValue >> 1;
        if (guess == 0)
        {
            guess = 1;
        }

        // Newton's method iterations
        BigInteger previous;
        do
        {
            previous = guess;
            guess = (guess + scaledValue / guess) >> 1;
        } while (BigInteger.Abs(guess - previous) > 1);

        return new FixedPoint128(guess, value._decimalPlaces);
    }

    #endregion

    #region Comparison Operations

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than <paramref name="right"/>; both operands must use the same number of decimal places.
    /// </summary>
    public static bool operator <(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint128 values with different decimal places.");
        }

        return left._rawValue < right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than or equal to <paramref name="right"/>.
    /// </summary>
    public static bool operator <=(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint128 values with different decimal places.");
        }

        return left._rawValue <= right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than <paramref name="right"/>.
    /// </summary>
    public static bool operator >(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint128 values with different decimal places.");
        }

        return left._rawValue > right._rawValue;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than or equal to <paramref name="right"/>.
    /// </summary>
    public static bool operator >=(FixedPoint128 left, FixedPoint128 right)
    {
        if (left._decimalPlaces != right._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint128 values with different decimal places.");
        }

        return left._rawValue >= right._rawValue;
    }

    /// <summary>
    /// Compares this value with <paramref name="other"/> and returns a negative number, zero or a positive number.
    /// </summary>
    public int CompareTo(FixedPoint128 other)
    {
        if (_decimalPlaces != other._decimalPlaces)
        {
            throw new InvalidOperationException("Cannot compare FixedPoint128 values with different decimal places.");
        }

        return _rawValue.CompareTo(other._rawValue);
    }

    #endregion

    #region Constants

    /// <summary>
    /// Zero value with specified decimal places.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FixedPoint128 Zero(byte decimalPlaces) => new(BigInteger.Zero, decimalPlaces);

    /// <summary>
    /// One value with specified decimal places.
    /// </summary>
    public static FixedPoint128 One(byte decimalPlaces) => new(PowerOfTen(decimalPlaces), decimalPlaces);

    /// <summary>
    /// Maximum value with specified decimal places.
    /// </summary>
    public static FixedPoint128 MaxValue(byte decimalPlaces)
    {
        // Use maximum value that can be represented
        var maxBigInt = BigInteger.Pow(2, 127) - 1; // Max positive 128-bit value
        return new FixedPoint128(maxBigInt, decimalPlaces);
    }

    /// <summary>
    /// Minimum value with specified decimal places.
    /// </summary>
    public static FixedPoint128 MinValue(byte decimalPlaces)
    {
        // Use minimum value that can be represented
        var minBigInt = -BigInteger.Pow(2, 127); // Min negative 128-bit value
        return new FixedPoint128(minBigInt, decimalPlaces);
    }

    /// <summary>
    /// Pi constant with specified decimal places.
    /// </summary>
    public static FixedPoint128 Pi(byte decimalPlaces)
    {
        // Computed with RationalMath: correct (rounded) to every requested decimal place.
        return new FixedPoint128(Rational.Round(RationalMath.Pi(decimalPlaces + 5) * PowerOfTen(decimalPlaces)).Numerator, decimalPlaces);
    }

    /// <summary>
    /// E constant with specified decimal places.
    /// </summary>
    public static FixedPoint128 E(byte decimalPlaces)
    {
        return new FixedPoint128(Rational.Round(RationalMath.E(decimalPlaces + 5) * PowerOfTen(decimalPlaces)).Numerator, decimalPlaces);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Fast power of 10 calculation using BigInteger.
    /// </summary>
    private static BigInteger PowerOfTen(byte exponent)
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
            _ => BigInteger.Pow(10, exponent)
        };
    }

    /// <summary>
    /// Rounds to specified decimal places.
    /// </summary>
    public FixedPoint128 Round(byte decimalPlaces)
    {
        if (decimalPlaces >= _decimalPlaces)
        {
            return this;
        }

        var oldScale = PowerOfTen(_decimalPlaces);
        var newScale = PowerOfTen(decimalPlaces);
        var factor = oldScale / newScale;
        var halfFactor = factor / 2;

        var rounded = (_rawValue + (_rawValue.Sign >= 0 ? halfFactor : -halfFactor)) / factor;
        return new FixedPoint128(rounded, decimalPlaces);
    }

    /// <summary>
    /// Truncates to specified decimal places.
    /// </summary>
    public FixedPoint128 Truncate(byte decimalPlaces)
    {
        if (decimalPlaces >= _decimalPlaces)
        {
            return this;
        }

        var oldScale = PowerOfTen(_decimalPlaces);
        var newScale = PowerOfTen(decimalPlaces);
        var factor = oldScale / newScale;

        var truncated = _rawValue / factor;
        return new FixedPoint128(truncated, decimalPlaces);
    }

    /// <summary>
    /// Converts between different decimal place precisions.
    /// </summary>
    public FixedPoint128 ConvertPrecision(byte newDecimalPlaces)
    {
        if (newDecimalPlaces == _decimalPlaces)
        {
            return this;
        }

        if (newDecimalPlaces > _decimalPlaces)
        {
            // Increasing precision
            var factor = PowerOfTen((byte)(newDecimalPlaces - _decimalPlaces));
            return new FixedPoint128(_rawValue * factor, newDecimalPlaces);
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
        if (format is not null)
        {
            try { return ToDecimal().ToString(format, formatProvider); }
            catch (OverflowException) { /* does not fit into decimal: exact fallback below */ }
        }

        // Exact digits straight from the BigInteger (no decimal/double round trip, any magnitude).
        var nfi = NumberFormatInfo.GetInstance(formatProvider);
        var digits = BigInteger.Abs(_rawValue).ToString(CultureInfo.InvariantCulture).PadLeft(_decimalPlaces + 1, '0');
        var integer = digits[..^_decimalPlaces];
        var sign = _rawValue.Sign < 0 ? nfi.NegativeSign : "";
        return _decimalPlaces == 0 ? sign + integer : sign + integer + nfi.NumberDecimalSeparator + digits[^_decimalPlaces..];
    }

    #endregion
}
