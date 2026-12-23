#nullable enable

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// An integer of unbounded size that stores values in 64 bits while they fit and switches to a
/// <see cref="BigInteger"/> only when needed (and back again when a result fits).
/// </summary>
/// <remarks>
/// <para>
/// This is the "variable length integer": the <i>type</i> stays <c>Integer</c>, the <i>representation</i> adapts, so
/// $2^{62} \cdot 4$ is simply a bigger <c>Integer</c> and never an overflow. Arithmetic on values that fit
/// <see cref="long"/> never allocates and never touches <see cref="BigInteger"/> (which is noticeably slower for small
/// values on .NET 11). The representation is canonical (a value that fits 64 bits is always stored inline), so equality
/// is a field comparison and <c>default(Integer)</c> is a valid zero.
/// </para>
/// <para>
/// <c>Integer</c> implements <see cref="IBinaryInteger{TSelf}"/> and <see cref="ISignedNumber{TSelf}"/>: it works with
/// every BCL generic-math algorithm, and converts implicitly from <see cref="int"/>, <see cref="long"/> and
/// <see cref="BigInteger"/> and explicitly back. Bit operations use two's complement with infinite sign extension (like
/// <see cref="BigInteger"/>); shifts never overflow.
/// </para>
/// </remarks>
public readonly struct Integer :
    IBinaryInteger<Integer>,
    ISignedNumber<Integer>,
    IComparable<Integer>,
    IComparable,
    IEquatable<Integer>,
    IFormattable
{
    // Canonical form: values within long range live in _small and _big is default (zero);
    // values outside long range live in _big (never zero) and _small is 0.
    private readonly long _small;
    // The big value is boxed: Integer is 16 bytes (long + reference) instead of 24, which makes copies cheap on the
    // small path; the box is only allocated on the (already allocating) BigInteger path.
    private readonly object? _bigBox;

    private BigInteger _big
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (BigInteger)_bigBox!;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Integer(long value) { _small = value; _bigBox = null; }

    private Integer(BigInteger big) { _small = 0; _bigBox = big; }

    /// <summary>Normalising factory: stores inline whenever the value fits 64 bits.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Integer From(in BigInteger value)
        => value.GetBitLength() <= 63 ? new Integer((long)value) : new Integer(value);

    /// <summary>Creates an <see cref="Integer"/> from a big integer (stored inline when it fits 64 bits).</summary>
    public static Integer Create(BigInteger value) => From(value);

    /// <summary>Inline value without normalisation (the value is known to be a <see cref="long"/>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Integer FromInt64(long value) => new(value);

    /// <summary>Normalising factory from a 128-bit value (inline when it fits 64 bits, no <see cref="BigInteger"/> detour).</summary>
    internal static Integer FromInt128(Int128 value)
        => value >= long.MinValue && value <= long.MaxValue ? new Integer((long)value) : new Integer((BigInteger)value);

    /// <summary>True (and the value) when the number is held inline.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGetInt64(out long value)
    {
        value = _small;
        return _bigBox is null;
    }

    private bool IsBig
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _bigBox is not null;
    }

    /// <summary>The value as <see cref="BigInteger"/>.</summary>
    public BigInteger ToBigInteger() => IsBig ? _big : _small;

    /// <summary>True when the value is currently held in the inline 64-bit representation.</summary>
    public bool IsSmall => !IsBig;

    /// <summary>The sign: -1, 0 or 1.</summary>
    public int Sign => IsBig ? _big.Sign : Math.Sign(_small);

    /// <summary>True for 0.</summary>
    public bool IsZero => _small == 0 && !IsBig;

    /// <summary>True for 1.</summary>
    public bool IsOne => _small == 1;

    /// <summary>True for even values.</summary>
    public bool IsEven => IsBig ? _big.IsEven : (_small & 1) == 0;

    // ---- constants ----------------------------------------------------------------------------

    /// <summary>The integer 0.</summary>
    public static Integer Zero => default;
    /// <summary>The integer 1.</summary>
    public static Integer One => new(1L);
    /// <summary>The integer -1.</summary>
    public static Integer MinusOne => new(-1L);

    static Integer INumberBase<Integer>.Zero => Zero;
    static Integer INumberBase<Integer>.One => One;
    static Integer ISignedNumber<Integer>.NegativeOne => MinusOne;
    static Integer IAdditiveIdentity<Integer, Integer>.AdditiveIdentity => Zero;
    static Integer IMultiplicativeIdentity<Integer, Integer>.MultiplicativeIdentity => One;
    static int INumberBase<Integer>.Radix => 2;
    static Integer IBinaryNumber<Integer>.AllBitsSet => MinusOne;

    // ---- conversions --------------------------------------------------------------------------

    /// <summary>Lossless.</summary>
    public static implicit operator Integer(int value) => new((long)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(long value) => new(value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(short value) => new((long)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(sbyte value) => new((long)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(byte value) => new((long)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(ushort value) => new((long)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(uint value) => new((long)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(ulong value) => value <= long.MaxValue ? new((long)value) : new Integer((BigInteger)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(Int128 value) => From((BigInteger)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(UInt128 value) => From((BigInteger)value);
    /// <summary>Lossless.</summary>
    public static implicit operator Integer(BigInteger value) => From(value);
    /// <summary>Lossless: every integer is a rational (tower <c>Integer</c> to <c>Rational</c> to <c>Real</c>).</summary>
    public static implicit operator Rational(Integer value) => new(value.ToBigInteger());

    /// <summary>Checked: throws <see cref="OverflowException"/> when the value does not fit.</summary>
    public static explicit operator int(Integer value) => value.IsBig ? throw new OverflowException() : checked((int)value._small);
    /// <summary>Checked: throws <see cref="OverflowException"/> when the value does not fit.</summary>
    public static explicit operator long(Integer value) => value.IsBig ? throw new OverflowException() : value._small;
    /// <summary>Lossless.</summary>
    public static explicit operator BigInteger(Integer value) => value.ToBigInteger();
    /// <summary>Checked.</summary>
    public static explicit operator Int128(Integer value) => (Int128)value.ToBigInteger();
    /// <summary>Checked.</summary>
    public static explicit operator UInt128(Integer value) => (UInt128)value.ToBigInteger();
    /// <summary>Checked.</summary>
    public static explicit operator ulong(Integer value) => value.IsBig ? (ulong)value._big : checked((ulong)value._small);
    /// <summary>Rounds to the nearest double (may overflow to infinity).</summary>
    public static explicit operator double(Integer value) => value.IsBig ? (double)value._big : value._small;
    /// <summary>Checked.</summary>
    public static explicit operator decimal(Integer value) => value.IsBig ? (decimal)value._big : value._small;

    // ---- arithmetic ---------------------------------------------------------------------------

    /// <summary>Sum; never overflows.</summary>
    public static Integer operator +(Integer left, Integer right)
    {
        if (!left.IsBig && !right.IsBig)
        {
            long a = left._small, b = right._small, r = unchecked(a + b);
            if (((a ^ r) & (b ^ r)) >= 0)
            {
                return new Integer(r);
            }

            return new Integer((BigInteger)a + b);
        }
        return From(left.ToBigInteger() + right.ToBigInteger());
    }

    /// <summary>Difference; never overflows.</summary>
    public static Integer operator -(Integer left, Integer right)
    {
        if (!left.IsBig && !right.IsBig)
        {
            long a = left._small, b = right._small, r = unchecked(a - b);
            if (((a ^ b) & (a ^ r)) >= 0)
            {
                return new Integer(r);
            }

            return new Integer((BigInteger)a - b);
        }
        return From(left.ToBigInteger() - right.ToBigInteger());
    }

    /// <summary>Product; never overflows.</summary>
    public static Integer operator *(Integer left, Integer right)
    {
        if (!left.IsBig && !right.IsBig)
        {
            long high = Math.BigMul(left._small, right._small, out long low);
            if (high == (low >> 63))
            {
                return new Integer(low);
            }

            return new Integer((BigInteger)left._small * right._small);
        }
        return From(left.ToBigInteger() * right.ToBigInteger());
    }

    /// <summary>Truncated quotient (toward zero).</summary>
    public static Integer operator /(Integer left, Integer right)
    {
        if (right.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (!left.IsBig && !right.IsBig)
        {
            if (right._small == -1)
            {
                return -left;
            }

            return new Integer(left._small / right._small);
        }
        return From(left.ToBigInteger() / right.ToBigInteger());
    }

    /// <summary>Remainder with the sign of the dividend.</summary>
    public static Integer operator %(Integer left, Integer right)
    {
        if (right.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (!left.IsBig && !right.IsBig)
        {
            return right._small == -1 ? Zero : new Integer(left._small % right._small);
        }

        return From(left.ToBigInteger() % right.ToBigInteger());
    }

    /// <summary>Negation; never overflows.</summary>
    public static Integer operator -(Integer value)
    {
        if (!value.IsBig)
        {
            return value._small == long.MinValue ? new Integer(-(BigInteger)long.MinValue) : new Integer(-value._small);
        }

        return From(-value._big);
    }

    /// <summary>Unary plus.</summary>
    public static Integer operator +(Integer value) => value;
    /// <summary>Increment.</summary>
    public static Integer operator ++(Integer value) => value + One;
    /// <summary>Decrement.</summary>
    public static Integer operator --(Integer value) => value - One;

    static Integer IUnaryNegationOperators<Integer, Integer>.operator checked -(Integer value) => -value;
    static Integer IAdditionOperators<Integer, Integer, Integer>.operator checked +(Integer left, Integer right) => left + right;
    static Integer ISubtractionOperators<Integer, Integer, Integer>.operator checked -(Integer left, Integer right) => left - right;
    static Integer IMultiplyOperators<Integer, Integer, Integer>.operator checked *(Integer left, Integer right) => left * right;
    static Integer IDecrementOperators<Integer>.operator checked --(Integer value) => value - One;
    static Integer IIncrementOperators<Integer>.operator checked ++(Integer value) => value + One;

    /// <summary>Absolute value; never overflows.</summary>
    public static Integer Abs(Integer value) => value.Sign < 0 ? -value : value;

    /// <summary>Quotient and remainder (truncating) in one step.</summary>
    public static (Integer Quotient, Integer Remainder) DivRem(Integer left, Integer right)
    {
        if (right.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (!right.IsBig && right._small == -1)
        {
            return (-left, Zero);
        }

        if (!left.IsBig && !right.IsBig)
        {
            long q = Math.DivRem(left._small, right._small, out long r);
            return (new Integer(q), new Integer(r));
        }
        var qb = BigInteger.DivRem(left.ToBigInteger(), right.ToBigInteger(), out var rb);
        return (From(qb), From(rb));
    }

    /// <summary>Greatest common divisor (non-negative; <c>Gcd(0, 0) = 0</c>).</summary>
    public static Integer Gcd(Integer a, Integer b)
    {
        if (!a.IsBig && !b.IsBig && a._small != long.MinValue && b._small != long.MinValue)
        {
            ulong x = (ulong)Math.Abs(a._small), y = (ulong)Math.Abs(b._small);
            if (x == 0)
            {
                return new Integer((long)y);
            }

            if (y == 0)
            {
                return new Integer((long)x);
            }

            int shift = BitOperations.TrailingZeroCount(x | y);
            x >>= BitOperations.TrailingZeroCount(x);
            while (y != 0)
            {
                y >>= BitOperations.TrailingZeroCount(y);
                if (x > y)
                {
                    (x, y) = (y, x);
                }

                y -= x;
            }
            return new Integer((long)(x << shift));
        }
        return From(BigInteger.GreatestCommonDivisor(a.ToBigInteger(), b.ToBigInteger()));
    }

    /// <summary>Raises to a non-negative power by repeated squaring.</summary>
    public static Integer Pow(Integer value, int exponent)
    {
        if (exponent < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exponent));
        }

        return From(BigInteger.Pow(value.ToBigInteger(), exponent));
    }

    // ---- comparison ---------------------------------------------------------------------------

    /// <inheritdoc/>
    public int CompareTo(Integer other)
    {
        if (!IsBig && !other.IsBig)
        {
            return _small.CompareTo(other._small);
        }

        if (IsBig && other.IsBig)
        {
            return _big.CompareTo(other._big);
        }
        // exactly one is big: its sign decides
        return IsBig ? _big.Sign : -other._big.Sign;
    }

    /// <inheritdoc/>
    public int CompareTo(object? obj) => obj is null ? 1 : obj is Integer i ? CompareTo(i) : throw new ArgumentException("Object must be Integer.");

    /// <inheritdoc/>
    public bool Equals(Integer other) => _small == other._small && (_bigBox is null ? other._bigBox is null : other._bigBox is not null && _big.Equals(other._big));
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Integer i && Equals(i);
    /// <inheritdoc/>
    public override int GetHashCode() => IsBig ? _big.GetHashCode() : _small.GetHashCode();

    /// <summary>Equality.</summary>
    public static bool operator ==(Integer left, Integer right) => left.Equals(right);
    /// <summary>Inequality.</summary>
    public static bool operator !=(Integer left, Integer right) => !left.Equals(right);
    /// <summary>Less than.</summary>
    public static bool operator <(Integer left, Integer right) => left.CompareTo(right) < 0;
    /// <summary>Less than or equal.</summary>
    public static bool operator <=(Integer left, Integer right) => left.CompareTo(right) <= 0;
    /// <summary>Greater than.</summary>
    public static bool operator >(Integer left, Integer right) => left.CompareTo(right) > 0;
    /// <summary>Greater than or equal.</summary>
    public static bool operator >=(Integer left, Integer right) => left.CompareTo(right) >= 0;

    // ---- bit operations (two's complement, infinite sign extension) ---------------------------

    /// <summary>Bitwise and.</summary>
    public static Integer operator &(Integer left, Integer right)
        => !left.IsBig && !right.IsBig ? new Integer(left._small & right._small) : From(left.ToBigInteger() & right.ToBigInteger());
    /// <summary>Bitwise or.</summary>
    public static Integer operator |(Integer left, Integer right)
        => !left.IsBig && !right.IsBig ? new Integer(left._small | right._small) : From(left.ToBigInteger() | right.ToBigInteger());
    /// <summary>Bitwise exclusive or.</summary>
    public static Integer operator ^(Integer left, Integer right)
        => !left.IsBig && !right.IsBig ? new Integer(left._small ^ right._small) : From(left.ToBigInteger() ^ right.ToBigInteger());
    /// <summary>Bitwise complement ($-x-1$).</summary>
    public static Integer operator ~(Integer value) => !value.IsBig ? new Integer(~value._small) : From(~value._big);
    /// <summary>Left shift; never overflows.</summary>
    public static Integer operator <<(Integer value, int shift)
    {
        if (shift < 0)
        {
            return value >> -shift;
        }

        if (!value.IsBig && shift < 62 && Math.Abs(value._small) < (1L << (62 - shift)))
        {
            return new Integer(value._small << shift);
        }

        return From(value.ToBigInteger() << shift);
    }
    /// <summary>Arithmetic right shift (rounds toward negative infinity).</summary>
    public static Integer operator >>(Integer value, int shift)
    {
        if (shift < 0)
        {
            return value << -shift;
        }

        if (!value.IsBig)
        {
            return new Integer(shift >= 64 ? (value._small < 0 ? -1 : 0) : value._small >> shift);
        }

        return From(value._big >> shift);
    }
    /// <summary>Same as <c>&gt;&gt;</c> (the value has no fixed width).</summary>
    public static Integer operator >>>(Integer value, int shift) => value >> shift;

    /// <inheritdoc/>
    public static bool IsPow2(Integer value) => value.Sign > 0 && BigInteger.IsPow2(value.ToBigInteger());
    /// <inheritdoc/>
    public static Integer Log2(Integer value) => value.Sign <= 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : new Integer((long)(value.ToBigInteger().GetBitLength() - 1));
    /// <inheritdoc/>
    public static Integer PopCount(Integer value) => From(BigInteger.PopCount(value.ToBigInteger()));
    /// <inheritdoc/>
    public static Integer LeadingZeroCount(Integer value) => From(BigInteger.LeadingZeroCount(value.ToBigInteger()));
    /// <inheritdoc/>
    public static Integer TrailingZeroCount(Integer value)
        => value.IsZero ? Zero : value.IsBig ? From(BigInteger.TrailingZeroCount(value._big)) : new Integer(long.TrailingZeroCount(value._small));
    /// <inheritdoc/>
    public static Integer RotateLeft(Integer value, int rotateAmount) => From(BigInteger.RotateLeft(value.ToBigInteger(), rotateAmount));
    /// <inheritdoc/>
    public static Integer RotateRight(Integer value, int rotateAmount) => From(BigInteger.RotateRight(value.ToBigInteger(), rotateAmount));

    int IBinaryInteger<Integer>.GetByteCount() => ((IBinaryInteger<BigInteger>)ToBigInteger()).GetByteCount();
    int IBinaryInteger<Integer>.GetShortestBitLength() => ((IBinaryInteger<BigInteger>)ToBigInteger()).GetShortestBitLength();
    bool IBinaryInteger<Integer>.TryWriteBigEndian(Span<byte> destination, out int bytesWritten) => ((IBinaryInteger<BigInteger>)ToBigInteger()).TryWriteBigEndian(destination, out bytesWritten);
    bool IBinaryInteger<Integer>.TryWriteLittleEndian(Span<byte> destination, out int bytesWritten) => ((IBinaryInteger<BigInteger>)ToBigInteger()).TryWriteLittleEndian(destination, out bytesWritten);

    static bool IBinaryInteger<Integer>.TryReadBigEndian(ReadOnlySpan<byte> source, bool isUnsigned, out Integer value)
    {
        bool ok = ReadBig<BigInteger>(source, isUnsigned, true, out var b);
        value = From(b);
        return ok;
    }

    static bool IBinaryInteger<Integer>.TryReadLittleEndian(ReadOnlySpan<byte> source, bool isUnsigned, out Integer value)
    {
        bool ok = ReadBig<BigInteger>(source, isUnsigned, false, out var b);
        value = From(b);
        return ok;
    }

    private static bool ReadBig<T>(ReadOnlySpan<byte> source, bool isUnsigned, bool bigEndian, out T value) where T : IBinaryInteger<T>
        => bigEndian ? T.TryReadBigEndian(source, isUnsigned, out value) : T.TryReadLittleEndian(source, isUnsigned, out value);

    // ---- INumberBase predicates ---------------------------------------------------------------

    static bool INumberBase<Integer>.IsCanonical(Integer value) => true;
    static bool INumberBase<Integer>.IsComplexNumber(Integer value) => false;
    static bool INumberBase<Integer>.IsEvenInteger(Integer value) => value.IsEven;
    static bool INumberBase<Integer>.IsFinite(Integer value) => true;
    static bool INumberBase<Integer>.IsImaginaryNumber(Integer value) => false;
    static bool INumberBase<Integer>.IsInfinity(Integer value) => false;
    static bool INumberBase<Integer>.IsInteger(Integer value) => true;
    static bool INumberBase<Integer>.IsNaN(Integer value) => false;
    static bool INumberBase<Integer>.IsNegative(Integer value) => value.Sign < 0;
    static bool INumberBase<Integer>.IsNegativeInfinity(Integer value) => false;
    static bool INumberBase<Integer>.IsNormal(Integer value) => !value.IsZero;
    static bool INumberBase<Integer>.IsOddInteger(Integer value) => !value.IsEven;
    static bool INumberBase<Integer>.IsPositive(Integer value) => value.Sign >= 0;
    static bool INumberBase<Integer>.IsPositiveInfinity(Integer value) => false;
    static bool INumberBase<Integer>.IsRealNumber(Integer value) => true;
    static bool INumberBase<Integer>.IsSubnormal(Integer value) => false;
    static bool INumberBase<Integer>.IsZero(Integer value) => value.IsZero;

    /// <inheritdoc/>
    public static Integer MaxMagnitude(Integer x, Integer y) => Abs(x).CompareTo(Abs(y)) >= 0 ? x : y;
    /// <inheritdoc/>
    public static Integer MaxMagnitudeNumber(Integer x, Integer y) => MaxMagnitude(x, y);
    /// <inheritdoc/>
    public static Integer MinMagnitude(Integer x, Integer y) => Abs(x).CompareTo(Abs(y)) <= 0 ? x : y;
    /// <inheritdoc/>
    public static Integer MinMagnitudeNumber(Integer x, Integer y) => MinMagnitude(x, y);

    // ---- generic conversions ------------------------------------------------------------------

    /// <summary>Converts any <see cref="INumberBase{TSelf}"/> value (floating-point values are truncated toward zero).</summary>
    public static Integer CreateChecked<TOther>(TOther value) where TOther : INumberBase<TOther>
        => TryConvertFrom(value, out var r) ? r : throw new NotSupportedException($"Conversion from {typeof(TOther)} is not supported.");

    static bool INumberBase<Integer>.TryConvertFromChecked<TOther>(TOther value, out Integer result) => TryConvertFrom(value, out result);
    static bool INumberBase<Integer>.TryConvertFromSaturating<TOther>(TOther value, out Integer result) => TryConvertFrom(value, out result);
    static bool INumberBase<Integer>.TryConvertFromTruncating<TOther>(TOther value, out Integer result) => TryConvertFrom(value, out result);

    private static bool TryConvertFrom<TOther>(TOther value, out Integer result) where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(Integer)) { result = (Integer)(object)value!; return true; }
        if (typeof(TOther) == typeof(long)) { result = new Integer((long)(object)value!); return true; }
        if (typeof(TOther) == typeof(int)) { result = new Integer((long)(int)(object)value!); return true; }
        if (typeof(TOther) == typeof(double)) { result = From(new BigInteger((double)(object)value!)); return true; }
        if (typeof(TOther) == typeof(float)) { result = From(new BigInteger((float)(object)value!)); return true; }
        if (typeof(TOther) == typeof(decimal)) { result = From(new BigInteger((decimal)(object)value!)); return true; }
        try
        {
            result = From(BigInteger.CreateTruncating(value));
            return true;
        }
        catch (NotSupportedException)
        {
            result = default;
            return false;
        }
    }

    static bool INumberBase<Integer>.TryConvertToChecked<TOther>(Integer value, out TOther result)
        => TryConvertTo(value, out result, 0);
    static bool INumberBase<Integer>.TryConvertToSaturating<TOther>(Integer value, out TOther result)
        => TryConvertTo(value, out result, 1);
    static bool INumberBase<Integer>.TryConvertToTruncating<TOther>(Integer value, out TOther result)
        => TryConvertTo(value, out result, 2);

    private static bool TryConvertTo<TOther>(Integer value, out TOther result, int mode) where TOther : INumberBase<TOther>
    {
        try
        {
            if (value.IsBig)
            {
                result = mode == 0 ? TOther.CreateChecked(value._big) : mode == 1 ? TOther.CreateSaturating(value._big) : TOther.CreateTruncating(value._big);
            }
            else
            {
                result = mode == 0 ? TOther.CreateChecked(value._small) : mode == 1 ? TOther.CreateSaturating(value._small) : TOther.CreateTruncating(value._small);
            }

            return true;
        }
        catch (NotSupportedException)
        {
            result = default!;
            return false;
        }
    }

    // ---- formatting and parsing ---------------------------------------------------------------

    /// <inheritdoc/>
    public override string ToString() => IsBig ? _big.ToString(CultureInfo.InvariantCulture) : _small.ToString(CultureInfo.InvariantCulture);
    /// <inheritdoc/>
    public string ToString(string? format, IFormatProvider? formatProvider)
        => IsBig ? _big.ToString(format, formatProvider) : _small.ToString(format, formatProvider);
    /// <inheritdoc/>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
        => IsBig ? _big.TryFormat(destination, out charsWritten, format, provider) : _small.TryFormat(destination, out charsWritten, format, provider);

    /// <summary>Parses a decimal integer of any size.</summary>
    public static Integer Parse(string s) => Parse(s, NumberStyles.Integer, null);
    /// <inheritdoc/>
    public static Integer Parse(string s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);
    /// <inheritdoc/>
    public static Integer Parse(string s, NumberStyles style, IFormatProvider? provider) => From(BigInteger.Parse(s, style, provider));
    /// <inheritdoc/>
    public static Integer Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => Parse(s, NumberStyles.Integer, provider);
    /// <inheritdoc/>
    public static Integer Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider) => From(BigInteger.Parse(s, style, provider));
    /// <inheritdoc/>
    public static bool TryParse([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? s, IFormatProvider? provider, out Integer result)
        => TryParse(s, NumberStyles.Integer, provider, out result);
    /// <inheritdoc/>
    public static bool TryParse([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? s, NumberStyles style, IFormatProvider? provider, out Integer result)
    {
        bool ok = BigInteger.TryParse(s, style, provider, out var b);
        result = From(b);
        return ok;
    }
    /// <inheritdoc/>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Integer result) => TryParse(s, NumberStyles.Integer, provider, out result);
    /// <inheritdoc/>
    public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Integer result)
    {
        bool ok = BigInteger.TryParse(s, style, provider, out var b);
        result = From(b);
        return ok;
    }
}
