#nullable enable

using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Core.NumberSystems;

// INumberBase: the complex numbers as a number type of .NET. The members are explicit, because most of them are only of interest to generic code.
public readonly partial record struct ComplexOf<T> : INumberBase<ComplexOf<T>>
{
    private static bool IsFloating => typeof(T) == typeof(double) || typeof(T) == typeof(float) || typeof(T) == typeof(Half) || typeof(T) == typeof(decimal);

    /// <summary>Converts both components: <c>z.Convert&lt;Real&gt;()</c>, <c>z.Convert&lt;double&gt;()</c>.</summary>
    /// <exception cref="OverflowException">A component has no counterpart in the target type.</exception>
    public ComplexOf<TOther> Convert<TOther>() where TOther : INumberBase<TOther>, IDivisionOperators<TOther, TOther, TOther>, ISubtractionOperators<TOther, TOther, TOther>
        => new(TOther.CreateChecked(Re), TOther.CreateChecked(Im));

    static bool IFieldElement<ComplexOf<T>>.IsExact => !IsFloating;

    static double IFieldElement<ComplexOf<T>>.Magnitude(ComplexOf<T> a)
        => IsFloating ? double.Hypot(double.CreateTruncating(a.Re), double.CreateTruncating(a.Im)) : a.IsZero ? 0 : 1;

    static double IFieldElement<ComplexOf<T>>.Epsilon
        => typeof(T) == typeof(decimal) ? 1e-28 : typeof(T) == typeof(float) ? float.BitIncrement(1) - 1
            : typeof(T) == typeof(Half) ? (double)(Half.BitIncrement(Half.One) - Half.One) : typeof(T) == typeof(double) ? double.BitIncrement(1) - 1 : 0;

    static int INumberBase<ComplexOf<T>>.Radix => T.Radix;

    // sqrt(a^2 + b^2) has to be a number of the component type: always for floating point and Real, for Rational if it is a square
    static ComplexOf<T> INumberBase<ComplexOf<T>>.Abs(ComplexOf<T> z) => Modulus(z);

    private static T Modulus(ComplexOf<T> z)
    {
        if (T.IsZero(z.Im))
        {
            return T.Abs(z.Re);
        }

        if (T.IsZero(z.Re))
        {
            return T.Abs(z.Im);
        }

        object? r = z switch
        {
            ComplexOf<double> d => double.Hypot(d.Re, d.Im),
            ComplexOf<float> d => float.Hypot(d.Re, d.Im),
            ComplexOf<Half> d => Half.Hypot(d.Re, d.Im),
            ComplexOf<Real> d => Real.Hypot(d.Re, d.Im),
            ComplexOf<Rational> d when Real.Sqrt(Real.Of(d.NormSquared)).TryGetRational(out var q) => q,
            _ => null,
        };
        return r is T t ? t : throw new NotSupportedException($"|{z}| is not a number of the type {typeof(T).Name}; use Convert<Real>().");
    }

    static bool INumberBase<ComplexOf<T>>.IsCanonical(ComplexOf<T> z) => T.IsCanonical(z.Re) && T.IsCanonical(z.Im);
    static bool INumberBase<ComplexOf<T>>.IsComplexNumber(ComplexOf<T> z) => !T.IsZero(z.Re) && !T.IsZero(z.Im);
    static bool INumberBase<ComplexOf<T>>.IsEvenInteger(ComplexOf<T> z) => z.IsReal && T.IsEvenInteger(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsFinite(ComplexOf<T> z) => T.IsFinite(z.Re) && T.IsFinite(z.Im);
    static bool INumberBase<ComplexOf<T>>.IsImaginaryNumber(ComplexOf<T> z) => T.IsZero(z.Re) && !T.IsZero(z.Im);
    static bool INumberBase<ComplexOf<T>>.IsInfinity(ComplexOf<T> z) => T.IsInfinity(z.Re) || T.IsInfinity(z.Im);
    static bool INumberBase<ComplexOf<T>>.IsInteger(ComplexOf<T> z) => z.IsReal && T.IsInteger(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsNaN(ComplexOf<T> z) => !T.IsInfinity(z.Re) && !T.IsInfinity(z.Im) && (T.IsNaN(z.Re) || T.IsNaN(z.Im));
    static bool INumberBase<ComplexOf<T>>.IsNegative(ComplexOf<T> z) => z.IsReal && T.IsNegative(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsNegativeInfinity(ComplexOf<T> z) => z.IsReal && T.IsNegativeInfinity(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsNormal(ComplexOf<T> z) => T.IsNormal(z.Re) && (z.IsReal || T.IsNormal(z.Im));
    static bool INumberBase<ComplexOf<T>>.IsOddInteger(ComplexOf<T> z) => z.IsReal && T.IsOddInteger(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsPositive(ComplexOf<T> z) => z.IsReal && T.IsPositive(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsPositiveInfinity(ComplexOf<T> z) => z.IsReal && T.IsPositiveInfinity(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsRealNumber(ComplexOf<T> z) => z.IsReal && T.IsRealNumber(z.Re);
    static bool INumberBase<ComplexOf<T>>.IsSubnormal(ComplexOf<T> z) => T.IsSubnormal(z.Re) || T.IsSubnormal(z.Im);
    static bool INumberBase<ComplexOf<T>>.IsZero(ComplexOf<T> z) => z.IsZero;

    // |z| from the squares, which needs no root; floating point takes the modulus, because the squares may overflow
    private static int CompareMagnitude(ComplexOf<T> x, ComplexOf<T> y)
    {
        var (a, b) = IsFloating && typeof(T) != typeof(decimal) ? (Modulus(x), Modulus(y)) : (x.NormSquared, y.NormSquared);
        return a == b ? 0 : T.MaxMagnitude(a, b) == a ? 1 : -1;
    }

    private static bool Nan(ComplexOf<T> z) => T.IsNaN(z.Re) || T.IsNaN(z.Im);
    static ComplexOf<T> INumberBase<ComplexOf<T>>.MaxMagnitude(ComplexOf<T> x, ComplexOf<T> y) => Nan(x) ? x : Nan(y) ? y : CompareMagnitude(x, y) >= 0 ? x : y;
    static ComplexOf<T> INumberBase<ComplexOf<T>>.MaxMagnitudeNumber(ComplexOf<T> x, ComplexOf<T> y) => Nan(x) ? y : Nan(y) ? x : CompareMagnitude(x, y) >= 0 ? x : y;
    static ComplexOf<T> INumberBase<ComplexOf<T>>.MinMagnitude(ComplexOf<T> x, ComplexOf<T> y) => Nan(x) ? x : Nan(y) ? y : CompareMagnitude(x, y) <= 0 ? x : y;
    static ComplexOf<T> INumberBase<ComplexOf<T>>.MinMagnitudeNumber(ComplexOf<T> x, ComplexOf<T> y) => Nan(x) ? y : Nan(y) ? x : CompareMagnitude(x, y) <= 0 ? x : y;

    static ComplexOf<T> IIncrementOperators<ComplexOf<T>>.operator ++(ComplexOf<T> z) => z + One;
    static ComplexOf<T> IDecrementOperators<ComplexOf<T>>.operator --(ComplexOf<T> z) => z - One;
    static ComplexOf<T> IUnaryPlusOperators<ComplexOf<T>, ComplexOf<T>>.operator +(ComplexOf<T> z) => z;

    /// <inheritdoc/>
    public static ComplexOf<T> Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => Parse(s.ToString(), provider);
    /// <inheritdoc/>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out ComplexOf<T> result) => TryParse(s.ToString(), provider, out result);
    static ComplexOf<T> INumberBase<ComplexOf<T>>.Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => Parse(s.ToString(), provider);
    static ComplexOf<T> INumberBase<ComplexOf<T>>.Parse(string s, NumberStyles style, IFormatProvider? provider) => Parse(s, provider);
    static bool INumberBase<ComplexOf<T>>.TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out ComplexOf<T> result) => TryParse(s.ToString(), provider, out result);
    static bool INumberBase<ComplexOf<T>>.TryParse(string? s, NumberStyles style, IFormatProvider? provider, out ComplexOf<T> result) => TryParse(s, provider, out result);

    /// <inheritdoc/>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        string s = ToString(format.Length == 0 ? null : format.ToString(), provider);
        bool fits = s.TryCopyTo(destination);
        charsWritten = fits ? s.Length : 0;
        return fits;
    }

    static bool INumberBase<ComplexOf<T>>.TryConvertFromChecked<TOther>(TOther value, out ComplexOf<T> result) => From(value, T.CreateChecked, T.CreateChecked, out result);
    static bool INumberBase<ComplexOf<T>>.TryConvertFromSaturating<TOther>(TOther value, out ComplexOf<T> result) => From(value, T.CreateSaturating, T.CreateSaturating, out result);
    static bool INumberBase<ComplexOf<T>>.TryConvertFromTruncating<TOther>(TOther value, out ComplexOf<T> result) => From(value, T.CreateTruncating, T.CreateTruncating, out result);
    static bool INumberBase<ComplexOf<T>>.TryConvertToChecked<TOther>(ComplexOf<T> value, out TOther result) => To(value, TOther.CreateChecked, TOther.CreateChecked, out result);
    static bool INumberBase<ComplexOf<T>>.TryConvertToSaturating<TOther>(ComplexOf<T> value, out TOther result) => To(value, TOther.CreateSaturating, TOther.CreateSaturating, out result);
    static bool INumberBase<ComplexOf<T>>.TryConvertToTruncating<TOther>(ComplexOf<T> value, out TOther result) => To(value, TOther.CreateTruncating, TOther.CreateTruncating, out result);

    private static bool From<TOther>(TOther value, Func<TOther, T> create, Func<double, T> part, out ComplexOf<T> result)
    {
        if (value is ComplexOf<T> z) { result = z; return true; }
        if (value is Complex c) { result = new(part(c.Real), part(c.Imaginary)); return true; }
#if NET11_0_OR_GREATER
        if (value is Complex<double> d) { result = new(part(d.Real), part(d.Imaginary)); return true; }
#endif
        result = default;
        try { result = create(value); return true; }
        catch (NotSupportedException) { return false; }
    }

    private static bool To<TOther>(ComplexOf<T> value, Func<T, TOther> create, Func<Complex, TOther> whole, out TOther result)
    {
        result = default!;
        if (value is TOther same) { result = same; return true; }
        try
        {
            if (value.IsReal)
            {
                result = create(value.Re);
            }
#if NET11_0_OR_GREATER
            // System.Numerics.Complex converts through this type
            else if (typeof(TOther) == typeof(Complex<double>))
            {
                result = (TOther)(object)new Complex<double>(double.CreateChecked(value.Re), double.CreateChecked(value.Im));
            }
#endif
            else if (typeof(TOther) == typeof(Complex))
            {
                result = whole(new(double.CreateChecked(value.Re), double.CreateChecked(value.Im)));
            }
            // false, not an exception: .NET 11 first asks for a double before it asks for System.Numerics.Complex
            else
            {
                return false;
            }

            return true;
        }
        catch (NotSupportedException) { return false; }
    }
}
