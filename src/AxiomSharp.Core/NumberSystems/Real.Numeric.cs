#nullable enable

using System.Globalization;
using System.Numerics;
using System.Text;

namespace AxiomSharp.Core.NumberSystems;

// .NET generic-math plumbing: INumberBase / INumber / ISignedNumber members, parsing, formatting, conversions.
public abstract partial class Real
{
    static Real ISignedNumber<Real>.NegativeOne => NegativeOne;
    static Real IAdditiveIdentity<Real, Real>.AdditiveIdentity => Zero;
    static Real IMultiplicativeIdentity<Real, Real>.MultiplicativeIdentity => One;
    static Real INumberBase<Real>.One => One;
    static Real INumberBase<Real>.Zero => Zero;

    /// <summary>Radix required by <c>INumberBase</c>; has no meaning for a real number and is fixed to 2 (as for <see cref="Rational"/>).</summary>
    public static int Radix => 2;

    static int INumber<Real>.Sign(Real value) => value.Sign;
    static bool INumberBase<Real>.IsZero(Real value) => value.IsZero;
    static bool INumberBase<Real>.IsNegative(Real value) => value.IsNegative;
    static bool INumberBase<Real>.IsPositive(Real value) => value.IsPositive;
    static bool INumberBase<Real>.IsInteger(Real value) => value.IsInteger;

    static Real INumberBase<Real>.Abs(Real value) => Abs(value);

    /// <summary>Always true: a real number has a single representation.</summary>
    public static bool IsCanonical(Real value) => true;

    /// <summary>Always false.</summary>
    public static bool IsComplexNumber(Real value) => false;

    /// <summary>Always false.</summary>
    public static bool IsImaginaryNumber(Real value) => false;

    /// <summary>Always true.</summary>
    public static bool IsRealNumber(Real value) => true;

    /// <summary>Always true: there is no NaN or infinity.</summary>
    public static bool IsFinite(Real value) => true;

    /// <summary>Always false.</summary>
    public static bool IsInfinity(Real value) => false;

    /// <summary>Always false.</summary>
    public static bool IsNaN(Real value) => false;

    /// <summary>Always false.</summary>
    public static bool IsNegativeInfinity(Real value) => false;

    /// <summary>Always false.</summary>
    public static bool IsPositiveInfinity(Real value) => false;

    /// <summary>True for every non-zero value (there are no subnormal numbers).</summary>
    public static bool IsNormal(Real value) => !value.IsZero;

    /// <summary>Always false.</summary>
    public static bool IsSubnormal(Real value) => false;

    /// <summary>True for an even integer.</summary>
    public static bool IsEvenInteger(Real value) => value.IsInteger && (Floor(value / Of(new Rational(2))) * Of(new Rational(2)) == value);

    /// <summary>True for an odd integer.</summary>
    public static bool IsOddInteger(Real value) => value.IsInteger && !IsEvenInteger(value);

    /// <summary>The value with the larger absolute value.</summary>
    public static Real MaxMagnitude(Real x, Real y) => Abs(x) >= Abs(y) ? x : y;

    /// <summary>Same as <see cref="MaxMagnitude"/> (there is no NaN).</summary>
    public static Real MaxMagnitudeNumber(Real x, Real y) => MaxMagnitude(x, y);

    /// <summary>The value with the smaller absolute value.</summary>
    public static Real MinMagnitude(Real x, Real y) => Abs(x) <= Abs(y) ? x : y;

    /// <summary>Same as <see cref="MinMagnitude"/> (there is no NaN).</summary>
    public static Real MinMagnitudeNumber(Real x, Real y) => MinMagnitude(x, y);

    /// <summary>The larger value.</summary>
    public static Real Max(Real x, Real y) => x >= y ? x : y;

    /// <summary>Same as <see cref="Max(Real, Real)"/> (there is no NaN).</summary>
    public static Real MaxNumber(Real x, Real y) => Max(x, y);

    /// <summary>The smaller value.</summary>
    public static Real Min(Real x, Real y) => x <= y ? x : y;

    /// <summary>Same as <see cref="Min(Real, Real)"/> (there is no NaN).</summary>
    public static Real MinNumber(Real x, Real y) => Min(x, y);

    /// <summary>Restricts <paramref name="value"/> to $[\mathrm{min}, \mathrm{max}]$.</summary>
    public static Real Clamp(Real value, Real min, Real max)
    {
        if (min > max)
        {
            throw new ArgumentException("min must not exceed max.");
        }

        return value < min ? min : value > max ? max : value;
    }

    /// <summary>$|x|$ with the sign of <paramref name="sign"/>.</summary>
    public static Real CopySign(Real value, Real sign) => sign.Sign < 0 ? Negate(Abs(value)) : Abs(value);

    #region Parsing

    private static bool TryParseDecimal(ReadOnlySpan<char> s, IFormatProvider? provider, out Real result)
    {
        result = Zero;
        s = s.Trim();
        if (s.IsEmpty)
        {
            return false;
        }

        if (s.IndexOf('/') >= 0)
        {
            if (!Rational.TryParse(s, NumberStyles.Integer, provider, out var q))
            {
                return false;
            }

            result = Of(q);
            return true;
        }
        var nf = NumberFormatInfo.GetInstance(provider);
        bool neg = false;
        if (s.StartsWith(nf.NegativeSign)) { neg = true; s = s[nf.NegativeSign.Length..]; }
        else if (s.StartsWith(nf.PositiveSign))
        {
            s = s[nf.PositiveSign.Length..];
        }

        int exp = 0;
        int e = s.IndexOfAny('e', 'E');
        if (e >= 0)
        {
            if (!int.TryParse(s[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exp))
            {
                return false;
            }

            s = s[..e];
        }
        int dot = s.IndexOf(nf.NumberDecimalSeparator);
        var digits = dot < 0 ? s : s[..dot];
        var frac = dot < 0 ? default : s[(dot + nf.NumberDecimalSeparator.Length)..];
        if (digits.IsEmpty && frac.IsEmpty)
        {
            return false;
        }

        foreach (var ch in digits)
        {
            if (!char.IsAsciiDigit(ch))
            {
                return false;
            }
        }

        foreach (var ch in frac)
        {
            if (!char.IsAsciiDigit(ch))
            {
                return false;
            }
        }

        var all = string.Concat(digits, frac);
        if (!BigInteger.TryParse(all, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
        {
            return false;
        }

        int scale = exp - frac.Length;
        var r = scale >= 0 ? new Rational(n * BigInteger.Pow(10, scale)) : new Rational(n, BigInteger.Pow(10, -scale));
        result = Of(neg ? -r : r);
        return true;
    }

    /// <summary>Parses a decimal number (<c>"-1.25"</c>, <c>"1e-3"</c>) or a fraction (<c>"3/4"</c>) into an exact value.</summary>
    public static Real Parse(string s, IFormatProvider? provider)
        => TryParseDecimal(s, provider, out var r) ? r : throw new FormatException($"Invalid real number format: {s}");

    /// <summary>Parses a decimal number or fraction (the number style is ignored; the exact decimal value is taken).</summary>
    public static Real Parse(string s, NumberStyles style, IFormatProvider? provider) => Parse(s, provider);

    /// <summary>Parses a decimal number or fraction.</summary>
    public static Real Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        => TryParseDecimal(s, provider, out var r) ? r : throw new FormatException($"Invalid real number format: {s}");

    /// <summary>Parses a decimal number or fraction.</summary>
    public static Real Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => Parse(s, provider);

    /// <summary>Parses UTF-8 text as a decimal number or fraction.</summary>
    public static Real Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider) => Parse(Encoding.UTF8.GetString(utf8Text), provider);

    /// <summary>Parses UTF-8 text as a decimal number or fraction.</summary>
    public static Real Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider) => Parse(Encoding.UTF8.GetString(utf8Text), provider);

    /// <summary>Tries to parse a decimal number or fraction.</summary>
    public static bool TryParse(string? s, IFormatProvider? provider, out Real result)
    {
        result = Zero;
        return s is not null && TryParseDecimal(s, provider, out result);
    }

    /// <summary>Tries to parse a decimal number or fraction.</summary>
    public static bool TryParse(string? s, NumberStyles style, IFormatProvider? provider, out Real result) => TryParse(s, provider, out result);

    /// <summary>Tries to parse a decimal number or fraction.</summary>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Real result) => TryParseDecimal(s, provider, out result);

    /// <summary>Tries to parse a decimal number or fraction.</summary>
    public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Real result) => TryParseDecimal(s, provider, out result);

    /// <summary>Tries to parse UTF-8 text.</summary>
    public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out Real result)
        => TryParseDecimal(Encoding.UTF8.GetString(utf8Text), provider, out result);

    /// <summary>Tries to parse UTF-8 text.</summary>
    public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider? provider, out Real result)
        => TryParseDecimal(Encoding.UTF8.GetString(utf8Text), provider, out result);

    #endregion

    #region Span formatting

    /// <inheritdoc/>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        var s = ToString(format.IsEmpty ? null : format.ToString(), provider);
        charsWritten = s.Length;
        return s.TryCopyTo(destination);
    }

    /// <inheritdoc/>
    public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        var bytes = Encoding.UTF8.GetBytes(ToString(format.IsEmpty ? null : format.ToString(), provider));
        bytesWritten = bytes.Length;
        return bytes.AsSpan().TryCopyTo(utf8Destination);
    }

    #endregion

    #region Generic conversions

    private static bool TryConvertFrom<TOther>(TOther value, out Real result) where TOther : INumberBase<TOther>
    {
        result = Zero;
        switch (value)
        {
            case Real r: result = r; return true;
            case int i: result = i; return true;
            case long l: result = l; return true;
            case short s: result = s; return true;
            case sbyte sb: result = sb; return true;
            case byte b: result = b; return true;
            case ushort us: result = us; return true;
            case uint ui: result = ui; return true;
            case ulong ul: result = ul; return true;
            case BigInteger bi: result = bi; return true;
            case Int128 i128: result = i128; return true;
            case UInt128 u128: result = Of(new Rational((BigInteger)u128)); return true;
            case Integer n: result = n; return true;
            case Rational q: result = q; return true;
            case decimal m: result = m; return true;
            case double d when double.IsFinite(d): result = FromDoubleExact(d); return true;
            case float f when float.IsFinite(f): result = FromDoubleExact(f); return true;
            case Half h when Half.IsFinite(h): result = FromDoubleExact((double)h); return true;
            default: return false;
        }
    }

    // all 28 decimal places come from the enclosure, not from a double
    private static decimal DecimalOf(Real value)
    {
        if (value is RationalReal r)
        {
            return r.Q.ToDecimal();
        }

        var iv = value.Enclose(110);
        return ((iv.Lo + iv.Hi) / 2).ToDecimal();
    }

    private static bool TryConvertTo<TOther>(Real value, out TOther result) where TOther : INumberBase<TOther>
    {
        result = TOther.Zero;
        var t = typeof(TOther);
        if (t == typeof(Real)) { result = (TOther)(object)value; return true; }
        if (t == typeof(double)) { result = (TOther)(object)value.ToDouble(); return true; }
        if (t == typeof(float)) { result = (TOther)(object)float.CreateChecked(value.Midpoint()); return true; }
        if (t == typeof(Half)) { result = (TOther)(object)Half.CreateChecked(value.Midpoint()); return true; }
        if (t == typeof(decimal)) { result = (TOther)(object)DecimalOf(value); return true; }
        if (t == typeof(Rational))
        {
            if (value is not RationalReal r)
            {
                return false;
            }

            result = (TOther)(object)r.Q;
            return true;
        }
        if (t == typeof(Integer) || t == typeof(BigInteger) || t == typeof(int) || t == typeof(long) || t == typeof(short)
            || t == typeof(sbyte) || t == typeof(byte) || t == typeof(ushort) || t == typeof(uint) || t == typeof(ulong)
            || t == typeof(Int128) || t == typeof(UInt128))
        {
            // integers: the value truncated toward zero, range-checked by the target type
            var n = ((RationalReal)Truncate(value)).Q.Numerator;
            result = TOther.CreateChecked(n);
            return true;
        }
        return false;
    }

    static bool INumberBase<Real>.TryConvertFromChecked<TOther>(TOther value, out Real result) => TryConvertFrom(value, out result);
    static bool INumberBase<Real>.TryConvertFromSaturating<TOther>(TOther value, out Real result) => TryConvertFrom(value, out result);
    static bool INumberBase<Real>.TryConvertFromTruncating<TOther>(TOther value, out Real result) => TryConvertFrom(value, out result);
    static bool INumberBase<Real>.TryConvertToChecked<TOther>(Real value, out TOther result) => TryConvertTo(value, out result);
    static bool INumberBase<Real>.TryConvertToSaturating<TOther>(Real value, out TOther result) => TryConvertTo(value, out result);
    static bool INumberBase<Real>.TryConvertToTruncating<TOther>(Real value, out TOther result) => TryConvertTo(value, out result);

    #endregion
}
