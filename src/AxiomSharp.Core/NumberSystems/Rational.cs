#nullable enable

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Represents a rational number as a fraction with arbitrary precision.
/// Always maintained in lowest terms (reduced form).
/// </summary>
/// <remarks>
/// The value is $\tfrac{p}{q}$ with $q &gt; 0$ and $\gcd(|p|, q) = 1$.
/// Because the normal form is unique, equality of values is equality of representations.
/// <para>
/// <c>default(Rational)</c> (and every element of <c>new Rational[n]</c>) is zero, equal to <see cref="Zero"/>.
/// </para>
/// </remarks>
public readonly record struct Rational :
    IComparable<Rational>,
    IComparable,
    IEquatable<Rational>,
    IFormattable,
    INumber<Rational>,
    ISignedNumber<Rational>,
    IRational<Rational, BigInteger, BigInteger>,
    global::AxiomSharp.Core.Algebra.IFieldElement<Rational>
{
    // Representation. A value whose numerator and denominator both lie in [-long.MaxValue, long.MaxValue] is held in two
    // machine words (_big is null); every other value holds both parts in _big. The choice depends only on the value
    // (every constructor and operation moves a result that fits back into the words), so equal values have equal
    // representations.
    //   _big is null:  _num is the numerator, _denm1 the denominator minus one.
    //   otherwise:     _num is the sign (-1 or 1), _denm1 is 0.
    // Zero-filled memory (default(Rational), new Rational[n]) is therefore 0/1. long.MinValue is kept in the big form,
    // so negating and swapping the words never overflows.
    private readonly long _num;
    private readonly long _denm1;
    private readonly BigParts? _big;

    private sealed class BigParts(BigInteger numerator, BigInteger denominator)
    {
        public readonly BigInteger Numerator = numerator;
        public readonly BigInteger Denominator = denominator;
    }

    /// <summary>
    /// Gets the numerator of the rational number.
    /// </summary>
    public BigInteger Numerator => _big is null ? _num : _big.Numerator;

    /// <summary>
    /// Gets the denominator of the rational number.
    /// </summary>
    public BigInteger Denominator => _big is null ? _denm1 + 1 : _big.Denominator;

    /// <summary>Numerator and denominator as machine words, without creating a <see cref="BigInteger"/>; false when a
    /// part is outside $[-(2^{63}-1), 2^{63}-1]$.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGetWords(out long numerator, out long denominator)
    {
        numerator = _num;
        denominator = _denm1 + 1;
        return _big is null;
    }

    /// <summary>
    /// Creates a new Rational number.
    /// Automatically reduces to lowest terms.
    /// </summary>
    public Rational(BigInteger numerator, BigInteger denominator)
    {
        if (TryGetWord(numerator, out long n) && TryGetWord(denominator, out long d))
        {
            if (d == 0)
            {
                throw new DivideByZeroException("Denominator cannot be zero.");
            }

            if (d < 0)
            {
                (n, d) = (-n, -d);
            }

            if (d != 1)
            {
                long g = (long)IntegerRationalKernel.Gcd((ulong)Math.Abs(n), (ulong)d);
                if (g != 1)
                {
                    n /= g;
                    d /= g;
                }
            }

            _num = n;
            _denm1 = d - 1;
            _big = null;
            return;
        }

        if (denominator.IsZero)
        {
            throw new DivideByZeroException("Denominator cannot be zero.");
        }

        // Ensure denominator is positive
        if (denominator.Sign < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }

        if (!denominator.IsOne)
        {
            var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);
            if (!gcd.IsOne)
            {
                numerator /= gcd;
                denominator /= gcd;
            }
        }

        this = new Rational(numerator, denominator, true);
    }

    /// <summary>
    /// Trusted constructor: caller guarantees <paramref name="denominator"/> &gt; 0 and gcd(|n|, d) = 1.
    /// </summary>
    private Rational(BigInteger numerator, BigInteger denominator, bool _)
    {
        if (TryGetWord(numerator, out long n) && TryGetWord(denominator, out long d))
        {
            _num = n;
            _denm1 = d - 1;
            _big = null;
        }
        else
        {
            _num = numerator.Sign;
            _denm1 = 0;
            _big = new BigParts(numerator, denominator);
        }
    }

    /// <summary>Trusted constructor from the stored fields (see the comment on <c>_num</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Rational(long num, long denm1, BigParts? big)
    {
        _num = num;
        _denm1 = denm1;
        _big = big;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryGetWord(in BigInteger value, out long word)
    {
        if (value.GetBitLength() <= 63)
        {
            word = (long)value;
            return word != long.MinValue;
        }

        word = 0;
        return false;
    }

    /// <summary>Trusted factory for the generic rational family: caller guarantees d &gt; 0 and gcd(|n|, d) = 1.</summary>
    internal static Rational FromReducedParts(BigInteger numerator, BigInteger denominator)
        => new(numerator, denominator, true);

    /// <summary>Creates $n/d$ in lowest terms (same as the constructor; the named factory of <see cref="IRational{TSelf, TNum, TDen}"/>).</summary>
    public static Rational Create(BigInteger numerator, BigInteger denominator) => new(numerator, denominator);

    /// <summary>Trusted factory from 128-bit parts (already reduced, denominator &gt; 0).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Rational FromReduced(Int128 numerator, Int128 denominator)
        => IntegerRationalKernel.IsWordValue(numerator) && IntegerRationalKernel.IsWordValue(denominator)
            ? new Rational((long)numerator, (long)denominator - 1, (BigParts?)null)
            : BeyondWords(numerator, denominator);

    /// <summary>Trusted factory for reduced parts of which at least one does not fit into a word.</summary>
    private static Rational BeyondWords(Int128 numerator, Int128 denominator)
        => new(Int128.Sign(numerator), 0, new BigParts((BigInteger)numerator, (BigInteger)denominator));

    /// <summary>
    /// The dyadic rational $m / 2^k$ in lowest terms ($k \ge 0$). The reduction only strips common factors of two,
    /// so no general GCD is needed.
    /// </summary>
    internal static Rational FromDyadic(BigInteger mantissa, int exponent)
    {
        if (mantissa.IsZero)
        {
            return Zero;
        }

        int shift = (int)Math.Min((long)BigInteger.TrailingZeroCount(mantissa), exponent);
        return new Rational(mantissa >> shift, BigInteger.One << (exponent - shift), true);
    }

    /// <summary>
    /// Creates a Rational from an integer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rational(long value)
    {
        if (value == long.MinValue)
        {
            this = new Rational((BigInteger)value, BigInteger.One, true);
            return;
        }

        _num = value;
        _denm1 = 0;
        _big = null;
    }

    /// <summary>
    /// Creates a Rational from a BigInteger.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rational(BigInteger value) : this(value, BigInteger.One) { }

    #region Factory Methods

    /// <summary>
    /// Creates a Rational from a decimal value.
    /// </summary>
    public static Rational FromDecimal(decimal value)
    {
        // Extract the decimal parts
        var bits = decimal.GetBits(value);
        var sign = (bits[3] & 0x80000000) != 0 ? -1 : 1;
        var scale = (byte)((bits[3] >> 16) & 0x7F);

        // Combine the mantissa
        var mantissa = new BigInteger((uint)bits[0]) |
                      (new BigInteger((uint)bits[1]) << 32) |
                      (new BigInteger((uint)bits[2]) << 64);

        mantissa *= sign;

        // Create rational with appropriate denominator
        var denominator = BigInteger.Pow(10, scale);
        return new Rational(mantissa, denominator);
    }

    /// <summary>
    /// The decimal number that the shortest round-trip representation of <paramref name="value"/> shows, as an exact
    /// fraction: $0.1\mapsto\frac1{10}$, $10^{-9}\mapsto\frac1{10^9}$, $1.602176634\times10^{-19}\mapsto\frac{1602176634}{10^{28}}$
    /// (unlike <see cref="FromDouble(double, double)"/>, whose tolerance is absolute).
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="value"/> is NaN or infinite.</exception>
    public static Rational FromShortestDecimal(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentException("Cannot convert NaN or infinity to Rational.", nameof(value));
        }

        var text = value.ToString("R", CultureInfo.InvariantCulture);
        int e = text.IndexOfAny(['E', 'e']);
        int exponent = e < 0 ? 0 : int.Parse(text.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var mantissa = e < 0 ? text : text[..e];
        int dot = mantissa.IndexOf('.');
        if (dot >= 0)
        {
            exponent -= mantissa.Length - dot - 1;
            mantissa = mantissa.Remove(dot, 1);
        }
        var digits = BigInteger.Parse(mantissa, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        return exponent >= 0
            ? new Rational(digits * BigInteger.Pow(10, exponent))
            : new Rational(digits, BigInteger.Pow(10, -exponent));
    }

    /// <summary>
    /// The rational a <c>double</c> most plausibly stands for. If its shortest round-trip decimal has at most 14
    /// significant digits, that decimal is returned exactly ($0.142857142857\mapsto\frac{142857142857}{10^{12}}$).
    /// Otherwise the first continued-fraction convergent that rounds back to $v$ or lies within
    /// $10^{-15}\min(1,10|v|)$ of it is returned, so <c>1.0 / 3</c> gives $\frac13$ and <c>0.1 + 0.2</c> gives
    /// $\frac3{10}$.
    /// </summary>
    /// <remarks>
    /// For doubles with 15 or more digits the result therefore need not convert back to the same <c>double</c>.
    /// <see cref="FromShortestDecimal"/> always round-trips, and <c>FromDouble(value, 0)</c> is the exact binary value.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="value"/> is NaN or infinite.</exception>
    public static Rational FromDouble(double value)
    {
        if (!double.IsFinite(value))
        {
            return FromDouble(value, 0); // throws
        }

        return SignificantDigits(value) <= 14
            ? FromShortestDecimal(value)
            : FromDouble(value, 1e-15 * Math.Min(1, 10 * Math.Abs(value)));
    }

    // digits of the shortest round-trip representation without leading and trailing zeros
    private static int SignificantDigits(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        int e = text.IndexOf('E');
        var mantissa = (e < 0 ? text : text[..e]).Replace("-", "").Replace(".", "");
        return mantissa.Trim('0').Length;
    }

    /// <summary>
    /// The first continued-fraction convergent of a <c>double</c> that rounds back to <paramref name="value"/> or lies
    /// closer than the absolute <paramref name="tolerance"/> to it. A tolerance of $0$ gives the exact binary value.
    /// The expansion is computed in exact arithmetic.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="value"/> is NaN or infinite.</exception>
    public static Rational FromDouble(double value, double tolerance)
    {
        if (double.IsNaN(value))
        {
            throw new ArgumentException("Cannot convert NaN to Rational.");
        }

        if (double.IsInfinity(value))
        {
            throw new ArgumentException("Cannot convert infinity to Rational.");
        }

        var exact = ExactBinary(value);
        if (!(tolerance > 0) || exact.IsInteger)
        {
            return exact;
        }

        var target = Abs(exact);
        var limit = double.IsFinite(tolerance) ? ExactBinary(tolerance) : One;
        var magnitude = Math.Abs(value);
        var whole = BigInteger.DivRem(target.Numerator, target.Denominator, out var rest);
        var (previousNumerator, currentNumerator) = (BigInteger.One, whole);
        var (previousDenominator, currentDenominator) = (BigInteger.Zero, BigInteger.One);
        var divisor = target.Denominator;
        var convergent = new Rational(whole);
        while (!rest.IsZero && !(Abs(target - convergent) < limit)
            && convergent.ToDouble() != magnitude)
        {
            var term = BigInteger.DivRem(divisor, rest, out var next);
            (divisor, rest) = (rest, next);
            (previousNumerator, currentNumerator) = (currentNumerator, term * currentNumerator + previousNumerator);
            (previousDenominator, currentDenominator) = (currentDenominator, term * currentDenominator + previousDenominator);
            convergent = new Rational(currentNumerator, currentDenominator);
        }

        return value < 0 ? -convergent : convergent;
    }

    // the exact value m * 2^e of a finite double
    private static Rational ExactBinary(double value)
    {
        long bits = BitConverter.DoubleToInt64Bits(value);
        int exponent = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exponent == 0)
        {
            exponent = 1;
        }
        else
        {
            mantissa |= 1L << 52;
        }

        exponent -= 1075;
        BigInteger m = bits < 0 ? -mantissa : mantissa;
        return exponent >= 0 ? new Rational(m << exponent) : new Rational(m, BigInteger.One << -exponent);
    }

    /// <summary>
    /// Parses a string representation of a rational number.
    /// Accepts formats: "123", "123/456", "-123/456"
    /// </summary>
    public static Rational Parse(string s)
    {
        ArgumentException.ThrowIfNullOrEmpty(s);
        return Parse(s.AsSpan(), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Tries to parse a string representation of a rational number.
    /// </summary>
    public static bool TryParse(string? s, out Rational result)
        => TryParse(s.AsSpan(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);

    #endregion

    #region Arithmetic Operations

    /// <summary>
    /// Adds two rational numbers.
    /// </summary>
    public static Rational operator +(Rational left, Rational right)
        => left._big is null && right._big is null
            ? AddWords(left._num, left._denm1 + 1, right._num, right._denm1 + 1)
            : AddBig(left.Numerator, left.Denominator, right.Numerator, right.Denominator);

    /// <summary>
    /// Subtracts two rational numbers.
    /// </summary>
    public static Rational operator -(Rational left, Rational right)
        => left._big is null && right._big is null
            ? AddWords(left._num, left._denm1 + 1, -right._num, right._denm1 + 1)
            : AddBig(left.Numerator, left.Denominator, -right.Numerator, right.Denominator);

    // a/b + c/d in machine words. Reduces via the gcd of the denominators: with g = gcd(b, d) the intermediate values
    // stay small and, when g = 1 (the common case), the result is already in lowest terms. Overflow is detected on the
    // results; only then the 128-bit path runs.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Rational AddWords(long a, long b, long c, long d)
    {
        if (b == d)
        {
            if (IntegerRationalKernel.TryAddWords(a, c, out long sum))
            {
                if (b != 1)
                {
                    long g = (long)IntegerRationalKernel.Gcd((ulong)Math.Abs(sum), (ulong)b);
                    if (g != 1)
                    {
                        sum /= g;
                        b /= g;
                    }
                }

                return new Rational(sum, b - 1, (BigParts?)null);
            }
        }
        else if (IntegerRationalKernel.Fits31(a) && IntegerRationalKernel.Fits31(c) && (b | d) <= int.MaxValue)
        {
            IntegerRationalKernel.AddSmall(a, b, c, d, out long n, out long den);
            return new Rational(n, den - 1, (BigParts?)null);
        }

        IntegerRationalKernel.AddWide(a, b, c, d, out Int128 wn, out Int128 wd);
        return FromReduced(wn, wd);
    }

    // a/b + c/d for parts beyond the machine words
    private static Rational AddBig(BigInteger a, BigInteger b, BigInteger c, BigInteger d)
    {
        // Integer + integer: no reduction needed at all.
        if (b.IsOne && d.IsOne)
        {
            return new Rational(a + c, BigInteger.One, true);
        }

        // Equal denominators: (a + c) / b, reduce by gcd(a + c, b).
        if (b == d)
        {
            return new Rational(a + c, b);
        }

        BigInteger g = BigInteger.GreatestCommonDivisor(b, d);
        if (g.IsOne)
        {
            return new Rational(a * d + c * b, b * d, true);
        }

        BigInteger dg = d / g;
        BigInteger t = a * dg + c * (b / g);
        BigInteger g2 = BigInteger.GreatestCommonDivisor(t, g);
        return g2.IsOne
            ? new Rational(t, b * dg, true)
            : new Rational(t / g2, (b / g) * (d / g2), true);
    }

    /// <summary>
    /// Multiplies two rational numbers.
    /// </summary>
    public static Rational operator *(Rational left, Rational right)
        => left._big is null && right._big is null
            ? MultiplyWords(left._num, left._denm1 + 1, right._num, right._denm1 + 1)
            : MultiplyBig(left.Numerator, left.Denominator, right.Numerator, right.Denominator);

    /// <summary>
    /// Divides two rational numbers.
    /// </summary>
    public static Rational operator /(Rational left, Rational right)
    {
        if (right._num == 0)
        {
            throw new DivideByZeroException();
        }

        // a/b / c/d = a/b * d/c, keep the denominator positive.
        if (left._big is null && right._big is null)
        {
            long c = right._num, d = right._denm1 + 1;
            return c < 0
                ? MultiplyWords(left._num, left._denm1 + 1, -d, -c)
                : MultiplyWords(left._num, left._denm1 + 1, d, c);
        }

        return right._num < 0
            ? MultiplyBig(left.Numerator, left.Denominator, -right.Denominator, -right.Numerator)
            : MultiplyBig(left.Numerator, left.Denominator, right.Denominator, right.Numerator);
    }

    // (a/b)(c/d) in machine words with cross-cancellation: gcd(a, d) and gcd(c, b) are removed before multiplying, so
    // the product is already reduced (both inputs are reduced, b > 0, d > 0). The products are formed in 128 bits and
    // stored as words when both fit.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Rational MultiplyWords(long a, long b, long c, long d)
    {
        if (a == 0 || c == 0)
        {
            return default;
        }

        if (d != 1)
        {
            long g = (long)IntegerRationalKernel.Gcd((ulong)Math.Abs(a), (ulong)d);
            if (g != 1)
            {
                a /= g;
                d /= g;
            }
        }

        if (b != 1)
        {
            long g = (long)IntegerRationalKernel.Gcd((ulong)Math.Abs(c), (ulong)b);
            if (g != 1)
            {
                c /= g;
                b /= g;
            }
        }

        long high = Math.BigMul(a, c, out long low);
        long denominatorHigh = Math.BigMul(b, d, out long denominatorLow);
        return IntegerRationalKernel.IsWord(high, low) && IntegerRationalKernel.IsWord(denominatorHigh, denominatorLow)
            ? new Rational(low, denominatorLow - 1, (BigParts?)null)
            : BeyondWords(new Int128((ulong)high, (ulong)low), new Int128((ulong)denominatorHigh, (ulong)denominatorLow));
    }

    private static Rational MultiplyBig(BigInteger a, BigInteger b, BigInteger c, BigInteger d)
    {
        if (a.IsZero || c.IsZero)
        {
            return Zero;
        }

        if (b.IsOne && d.IsOne)
        {
            return new Rational(a * c, BigInteger.One, true);
        }

        BigInteger h1 = BigInteger.GreatestCommonDivisor(a, d);
        BigInteger h2 = BigInteger.GreatestCommonDivisor(c, b);
        if (!h1.IsOne) { a /= h1; d /= h1; }
        if (!h2.IsOne) { c /= h2; b /= h2; }
        return new Rational(a * c, b * d, true);
    }

    /// <summary>
    /// Negates a rational number.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rational operator -(Rational value)
        => value._big is null
            ? new Rational(-value._num, value._denm1, (BigParts?)null)
            : new Rational(-value._num, 0, new BigParts(-value._big.Numerator, value._big.Denominator));

    /// <summary>
    /// Returns the absolute value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rational Abs(Rational value)
        => value._num < 0 ? -value : value;

    #region Implicit Conversions from Integer Types

    /// <summary>
    /// Implicitly converts a byte to a Rational.
    /// </summary>
    public static implicit operator Rational(byte value) => new Rational(value);

    /// <summary>
    /// Implicitly converts an sbyte to a Rational.
    /// </summary>
    public static implicit operator Rational(sbyte value) => new Rational(value);

    /// <summary>
    /// Implicitly converts a short to a Rational.
    /// </summary>
    public static implicit operator Rational(short value) => new Rational(value);

    /// <summary>
    /// Implicitly converts a ushort to a Rational.
    /// </summary>
    public static implicit operator Rational(ushort value) => new Rational(value);

    /// <summary>
    /// Implicitly converts an int to a Rational.
    /// </summary>
    public static implicit operator Rational(int value) => new Rational(value);

    /// <summary>
    /// Implicitly converts a uint to a Rational.
    /// </summary>
    public static implicit operator Rational(uint value) => new Rational(value);

    /// <summary>
    /// Implicitly converts a long to a Rational.
    /// </summary>
    public static implicit operator Rational(long value) => new Rational(value);

    /// <summary>
    /// Implicitly converts a ulong to a Rational.
    /// </summary>
    public static implicit operator Rational(ulong value) => new Rational((BigInteger)value, BigInteger.One, true);

    /// <summary>
    /// Implicitly converts a BigInteger to a Rational.
    /// </summary>
    public static implicit operator Rational(BigInteger value) => new Rational(value);

    #endregion

    #region Implicit Conversions from Floating-Point Types

    /// <summary>
    /// Implicitly converts a float to a Rational (approximation).
    /// </summary>
    public static implicit operator Rational(float value) => FromDouble(value);

    /// <summary>
    /// Implicitly converts a double to a Rational (approximation).
    /// </summary>
    public static implicit operator Rational(double value) => FromDouble(value);

    /// <summary>
    /// Implicitly converts a decimal to a Rational (exact).
    /// </summary>
    public static implicit operator Rational(decimal value) => FromDecimal(value);

    #endregion

    /// <summary>
    /// Raises a rational to an integer power.
    /// </summary>
    public static Rational Pow(Rational value, int exponent)
    {
        if (exponent == 0)
        {
            return One;
        }

        if (exponent < 0)
        {
            if (value._num == 0)
            {
                throw new DivideByZeroException("Cannot raise zero to negative power.");
            }

            value = value.Reciprocal();
            exponent = -exponent;
        }

        // powers of coprime numbers stay coprime
        return new Rational(
            BigInteger.Pow(value.Numerator, exponent),
            BigInteger.Pow(value.Denominator, exponent),
            true
        );
    }

    /// <summary>
    /// Returns the reciprocal (1/x).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rational Reciprocal()
    {
        if (_num == 0)
        {
            throw new DivideByZeroException("Cannot take reciprocal of zero.");
        }

        if (_big is null)
        {
            return _num < 0
                ? new Rational(-(_denm1 + 1), -_num - 1, (BigParts?)null)
                : new Rational(_denm1 + 1, _num - 1, (BigParts?)null);
        }

        return _num < 0
            ? new Rational(-_big.Denominator, -_big.Numerator, true)
            : new Rational(_big.Denominator, _big.Numerator, true);
    }

    #endregion

    #region Comparison Operations

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is exactly smaller than <paramref name="right"/>.
    /// </summary>
    public static bool operator <(Rational left, Rational right) => left.CompareTo(right) < 0;

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is smaller than or equal to <paramref name="right"/>.
    /// </summary>
    public static bool operator <=(Rational left, Rational right) => left.CompareTo(right) <= 0;

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than <paramref name="right"/>.
    /// </summary>
    public static bool operator >(Rational left, Rational right) => left.CompareTo(right) > 0;

    /// <summary>
    /// Returns <c>true</c> if <paramref name="left"/> is greater than or equal to <paramref name="right"/>.
    /// </summary>
    public static bool operator >=(Rational left, Rational right) => left.CompareTo(right) >= 0;

    /// <summary>
    /// Compares without allocating for values in machine words: equal denominators directly, otherwise 128-bit cross
    /// multiplication; BigInteger cross multiplication only for larger values.
    /// </summary>
    public int CompareTo(Rational other)
    {
        if (_big is null && other._big is null)
        {
            if (_denm1 == other._denm1)
            {
                return _num.CompareTo(other._num);
            }

            long leftHigh = Math.BigMul(_num, other._denm1 + 1, out long leftLow);
            long rightHigh = Math.BigMul(other._num, _denm1 + 1, out long rightLow);
            return leftHigh != rightHigh ? leftHigh.CompareTo(rightHigh) : ((ulong)leftLow).CompareTo((ulong)rightLow);
        }

        int sa = Math.Sign(_num), sb = Math.Sign(other._num);
        if (sa != sb)
        {
            return sa.CompareTo(sb);
        }

        BigInteger denominator = Denominator, otherDenominator = other.Denominator;
        return denominator == otherDenominator
            ? Numerator.CompareTo(other.Numerator)
            : (Numerator * otherDenominator).CompareTo(other.Numerator * denominator);
    }

    /// <summary>
    /// Compares this rational with another object, which must be a <see cref="Rational"/> (or <c>null</c>, which sorts first).
    /// </summary>
    public int CompareTo(object? obj)
    {
        if (obj == null)
        {
            return 1;
        }

        if (obj is Rational rational)
        {
            return CompareTo(rational);
        }

        throw new ArgumentException($"Object must be of type {nameof(Rational)}");
    }

    #endregion

    #region Conversion Operations

    /// <summary>
    /// Converts to decimal with potential precision loss.
    /// </summary>
    public decimal ToDecimal()
    {
        var maxDecimal = new BigInteger(decimal.MaxValue);
        if (Denominator <= maxDecimal && BigInteger.Abs(Numerator) <= maxDecimal)
        {
            return (decimal)Numerator / (decimal)Denominator;
        }

        // large parts: scale to the most decimal places that fit into the 96-bit mantissa and round half to even
        var magnitude = BigInteger.Abs(Numerator);
        for (int scale = 28; scale >= 0; scale--)
        {
            var q = BigInteger.DivRem(magnitude * BigInteger.Pow(10, scale), Denominator, out var rest);
            int half = (rest * 2).CompareTo(Denominator);
            if (half > 0 || (half == 0 && !q.IsEven))
            {
                q++;
            }

            if (q <= maxDecimal)
            {
                return new decimal(unchecked((int)(uint)(q & uint.MaxValue)), unchecked((int)(uint)((q >> 32) & uint.MaxValue)),
                    unchecked((int)(uint)(q >> 64)), Math.Sign(_num) < 0, (byte)scale);
            }
        }

        throw new OverflowException("Value is too large for decimal.");
    }

    /// <summary>
    /// The nearest <c>double</c>, ties to even, as IEEE 754 rounds: subnormal results are rounded once at their reduced
    /// precision, values from $2^{1024}-2^{970}$ on give $\pm\infty$ and values up to $2^{-1075}$ give $\pm0$.
    /// </summary>
    public double ToDouble()
    {
        // both parts are exact doubles, so one IEEE division is correctly rounded
        if (_big is null && Math.Abs(_num) <= 1L << 53 && _denm1 < 1L << 53)
        {
            return (double)_num / (double)(_denm1 + 1);
        }

        var n = Numerator;
        var d = Denominator;
        long bn = n.GetBitLength(), bd = d.GetBitLength();

        if (bn <= 53 && bd <= 53)
        {
            return (double)n / (double)d;
        }

        return RoundToBinary(n.Sign < 0, BigInteger.Abs(n), d, 53, 1074);
    }

    // The nearest value of a binary format with the given significand bits and smallest subnormal 2^-minExponent, ties to
    // even, returned as a double (exact for float and Half, whose overflow the cast of the caller turns into infinity).
    private static double RoundToBinary(bool negative, BigInteger n, BigInteger d, int precision, int minExponent)
    {
        long size = n.GetBitLength() - d.GetBitLength(); // floor(log2(n/d)) is size or size - 1
        double result;
        if (size > 1025)
        {
            result = double.PositiveInfinity;
        }
        else if (size < -(minExponent + 2))
        {
            result = 0;
        }
        else
        {
            // q = floor(n/d * 2^shift) keeps the mantissa bits and one rounding bit; minExponent + 1 caps it for subnormals
            int shift = Math.Min(precision + 1 - (int)size, minExponent + 1);
            var scaled = shift >= 0 ? n << shift : n;
            var divisor = shift >= 0 ? d : d << -shift;
            var q = BigInteger.DivRem(scaled, divisor, out var rest);
            bool sticky = !rest.IsZero;
            if (q >= (BigInteger.One << (precision + 1)))
            {
                sticky |= !q.IsEven;
                q >>= 1;
                shift--;
            }

            result = Math.ScaleB(HalfToEven((long)q, sticky), 1 - shift);
        }

        return negative ? -result : result;
    }

    // float and Half are rounded from the fraction itself: rounding the nearest double again could miss by one unit.
    private float ToSingleNearest()
        => (float)RoundToBinary(Math.Sign(_num) < 0, BigInteger.Abs(Numerator), Denominator, 24, 149);

    private Half ToHalfNearest()
        => (Half)RoundToBinary(Math.Sign(_num) < 0, BigInteger.Abs(Numerator), Denominator, 11, 24);

    // Half of bits, or of a value just above bits if sticky, rounded to the nearest integer, ties to even (tools/prove).
    private static long HalfToEven(long bits, bool sticky)
    {
        long half = bits >> 1;
        return (bits & 1) != 0 && (sticky || (half & 1) != 0) ? half + 1 : half;
    }

    /// <summary>
    /// Gets the whole number part.
    /// </summary>
    public BigInteger WholePart => _big is null ? _num / (_denm1 + 1) : _big.Numerator / _big.Denominator;

    /// <summary>
    /// Gets the fractional part as a Rational.
    /// </summary>
    public Rational FractionalPart => _big is null
        ? new(_num % (_denm1 + 1), _denm1, (BigParts?)null)
        : new(_big.Numerator % _big.Denominator, _big.Denominator, true);

    /// <summary>
    /// Checks if this is a whole number.
    /// </summary>
    public bool IsInteger => _big is null ? _denm1 == 0 : _big.Denominator.IsOne;

    /// <summary>
    /// Checks if this is zero.
    /// </summary>
    public bool IsZero => _num == 0;

    /// <summary>
    /// Checks if this is positive.
    /// </summary>
    public bool IsPositive => _num > 0;

    /// <summary>
    /// Checks if this is negative.
    /// </summary>
    public bool IsNegative => _num < 0;

    /// <summary>
    /// Checks if this is one.
    /// </summary>
    public bool IsOne => _big is null && _num == 1 && _denm1 == 0;

    // Own Equals/GetHashCode instead of the record-generated ones: those would compare the big parts by reference.

    /// <summary>Value equality of the normal forms (<c>default(Rational)</c> equals <see cref="Zero"/>).</summary>
    public bool Equals(Rational other)
    {
        if (_num != other._num || _denm1 != other._denm1)
        {
            return false;
        }

        return _big is null
            ? other._big is null
            : other._big is not null && _big.Numerator == other._big.Numerator && _big.Denominator == other._big.Denominator;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
        => _big is null ? HashCode.Combine(_num, _denm1) : HashCode.Combine(_big.Numerator, _big.Denominator);

    #endregion

    #region Constants

    /// <summary>
    /// Zero (0/1).
    /// </summary>
    public static readonly Rational Zero = new(0);

    /// <summary>
    /// One (1/1).
    /// </summary>
    public static readonly Rational One = new(1);

    /// <summary>
    /// Negative one (-1/1).
    /// </summary>
    public static readonly Rational NegativeOne = new(-1);

    /// <summary>
    /// One half (1/2).
    /// </summary>
    public static readonly Rational Half = new(1, 2);

    /// <summary>
    /// One third (1/3).
    /// </summary>
    public static readonly Rational Third = new(1, 3);

    /// <summary>
    /// One quarter (1/4).
    /// </summary>
    public static readonly Rational Quarter = new(1, 4);

    #endregion

    #region Mathematical Functions

    /// <summary>
    /// Raises this rational to the specified integer power.
    /// </summary>
    public static Rational Power(Rational value, int exponent) => Pow(value, exponent);

    /// <summary>
    /// Natural logarithm $\ln x$ for $x \gt 0$: exact for $x = 1$, otherwise with absolute error $\lt 10^{-30}$
    /// (<see cref="RationalMath.DefaultDigits"/>). <see cref="RationalMath.Ln"/> takes the accuracy as an argument.
    /// </summary>
    /// <exception cref="ArgumentException">The argument is zero or negative.</exception>
    public static Rational Log(Rational value)
    {
        if (value.IsZero || value.IsNegative)
        {
            throw new ArgumentException("Logarithm undefined for zero or negative values.");
        }

        return RationalMath.Ln(value);
    }

    /// <summary>
    /// Exponential function $e^x$: exact for $x = 0$, otherwise with absolute error $\lt 10^{-30}$
    /// (<see cref="RationalMath.DefaultDigits"/>). <see cref="RationalMath.Exp"/> takes the accuracy as an argument.
    /// </summary>
    /// <exception cref="OverflowException">The argument exceeds $10^6$.</exception>
    public static Rational Exp(Rational value) => RationalMath.Exp(value);

    /// <summary>
    /// Sine $\sin x$ (radians): exact for $x = 0$, otherwise with absolute error $\lt 10^{-30}$
    /// (<see cref="RationalMath.DefaultDigits"/>). <see cref="RationalMath.Sin"/> takes the accuracy as an argument.
    /// </summary>
    public static Rational Sin(Rational value) => RationalMath.Sin(value);

    /// <summary>
    /// Cosine $\cos x$ (radians): exact for $x = 0$, otherwise with absolute error $\lt 10^{-30}$
    /// (<see cref="RationalMath.DefaultDigits"/>). <see cref="RationalMath.Cos"/> takes the accuracy as an argument.
    /// </summary>
    public static Rational Cos(Rational value) => RationalMath.Cos(value);

    /// <summary>
    /// Tangent $\tan x$ (radians): exact for $x = 0$, otherwise computed to $30$ decimal digits
    /// (<see cref="RationalMath.DefaultDigits"/>). <see cref="RationalMath.Tan"/> takes the accuracy as an argument.
    /// </summary>
    public static Rational Tan(Rational value) => RationalMath.Tan(value);

    #endregion

    // Identity properties
    /// <summary>
    /// The additive identity $0$ (same as <see cref="Zero"/>).
    /// </summary>
    public static Rational AdditiveIdentity => Zero;
    /// <summary>
    /// The multiplicative identity $1$ (same as <see cref="One"/>).
    /// </summary>
    public static Rational MultiplicativeIdentity => One;

    // Radix (base) - not meaningful for rationals, return 2 by convention
    /// <summary>
    /// Radix required by <c>INumberBase</c>; has no mathematical meaning for rationals and is fixed to 2.
    /// </summary>
    public static int Radix => 2;

    // Type queries
    /// <summary>
    /// Always <c>true</c>: every <see cref="Rational"/> is kept in lowest terms.
    /// </summary>
    public static bool IsCanonical(Rational value) => true; // Always in reduced form
    /// <summary>
    /// Always <c>false</c>: a rational is a real number.
    /// </summary>
    public static bool IsComplexNumber(Rational value) => false;
    /// <summary>
    /// Returns <c>true</c> if the value is an integer divisible by 2.
    /// </summary>
    public static bool IsEvenInteger(Rational value) => value.IsInteger && (value.WholePart % 2 == 0);
    /// <summary>
    /// Always <c>true</c>: rationals have no infinities.
    /// </summary>
    public static bool IsFinite(Rational value) => true; // Always finite
    /// <summary>
    /// Always <c>false</c>: a rational has no imaginary part.
    /// </summary>
    public static bool IsImaginaryNumber(Rational value) => false;
    /// <summary>
    /// Always <c>false</c>: rationals cannot be infinite.
    /// </summary>
    public static bool IsInfinity(Rational value) => false;
    /// <summary>
    /// Always <c>false</c>: rationals cannot be NaN.
    /// </summary>
    public static bool IsNaN(Rational value) => false;
    /// <summary>
    /// Always <c>false</c>: rationals cannot be infinite.
    /// </summary>
    public static bool IsNegativeInfinity(Rational value) => false;
    /// <summary>
    /// Returns <c>true</c> for every non-zero value (rationals have no subnormals).
    /// </summary>
    public static bool IsNormal(Rational value) => !value.IsZero; // Non-zero rationals are "normal"
    /// <summary>
    /// Returns <c>true</c> if the value is an integer that is not divisible by 2.
    /// </summary>
    public static bool IsOddInteger(Rational value) => value.IsInteger && (value.WholePart % 2 != 0);
    /// <summary>
    /// Always <c>false</c>: rationals cannot be infinite.
    /// </summary>
    public static bool IsPositiveInfinity(Rational value) => false;
    /// <summary>
    /// Always <c>true</c>: every rational is a real number.
    /// </summary>
    public static bool IsRealNumber(Rational value) => true; // All rationals are real
    /// <summary>
    /// Always <c>false</c>: rationals have no subnormal range.
    /// </summary>
    public static bool IsSubnormal(Rational value) => false; // No subnormal rationals


    // Parse methods (span-based, no intermediate strings / exceptions)
    /// <summary>
    /// Parses <c>a</c> or <c>a/b</c> from a character span; throws <see cref="FormatException"/> if the text is invalid or <c>b</c> is zero.
    /// </summary>
    public static Rational Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider)
        => TryParse(s, style, provider, out var r) ? r : throw new FormatException($"Invalid rational number format: {s}");

    /// <summary>
    /// Parses <c>a</c> or <c>a/b</c> from a string; throws <see cref="FormatException"/> if the text is invalid or <c>b</c> is zero.
    /// </summary>
    public static Rational Parse(string s, NumberStyles style, IFormatProvider? provider)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Parse(s.AsSpan(), style, provider);
    }

    /// <summary>
    /// Parses <c>a</c> or <c>a/b</c> (integers only, <see cref="NumberStyles.Integer"/>) from a character span.
    /// </summary>
    public static Rational Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        => Parse(s, NumberStyles.Integer, provider);

    /// <summary>
    /// Parses <c>a</c> or <c>a/b</c> (integers only, <see cref="NumberStyles.Integer"/>) from a string.
    /// </summary>
    public static Rational Parse(string s, IFormatProvider? provider)
        => Parse(s, NumberStyles.Integer, provider);

    /// <summary>
    /// Tries to parse <c>a</c> or <c>a/b</c>; returns <c>false</c> instead of throwing. A zero denominator is rejected.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider? provider, out Rational result)
    {
        result = Zero;
        s = s.Trim();
        if (s.IsEmpty)
        {
            return false;
        }

        int slash = s.IndexOf('/');
        if (slash < 0)
        {
            if (!BigInteger.TryParse(s, style, provider ?? CultureInfo.InvariantCulture, out var whole))
            {
                return false;
            }

            result = new Rational(whole, BigInteger.One, true);
            return true;
        }

        if (!BigInteger.TryParse(s[..slash].Trim(), style, provider ?? CultureInfo.InvariantCulture, out var num) ||
            !BigInteger.TryParse(s[(slash + 1)..].Trim(), style, provider ?? CultureInfo.InvariantCulture, out var den) ||
            den.IsZero)
        {
            return false;
        }

        result = new Rational(num, den);
        return true;
    }

    /// <summary>
    /// Tries to parse <c>a</c> or <c>a/b</c> from a string; returns <c>false</c> instead of throwing.
    /// </summary>
    public static bool TryParse([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? s, NumberStyles style, IFormatProvider? provider, out Rational result)
        => TryParse(s.AsSpan(), style, provider, out result);

    /// <summary>
    /// Tries to parse <c>a</c> or <c>a/b</c> (integers only) from a character span.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Rational result)
        => TryParse(s, NumberStyles.Integer, provider, out result);

    /// <summary>
    /// Tries to parse <c>a</c> or <c>a/b</c> (integers only) from a string.
    /// </summary>
    public static bool TryParse([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? s, IFormatProvider? provider, out Rational result)
        => TryParse(s.AsSpan(), NumberStyles.Integer, provider, out result);

    #region Rounding

    /// <summary>Largest integer ≤ value (⌊x⌋).</summary>
    public static Rational Floor(Rational value)
        => value.IsInteger ? value
            : value._big is null ? new Rational((value._num / (value._denm1 + 1)) - (value._num < 0 ? 1 : 0), 0, (BigParts?)null)
            : new Rational(FloorDiv(value.Numerator, value.Denominator), BigInteger.One, true);

    /// <summary>Smallest integer ≥ value (⌈x⌉).</summary>
    public static Rational Ceiling(Rational value)
        => value.IsInteger ? value
            : value._big is null ? new Rational((value._num / (value._denm1 + 1)) + (value._num > 0 ? 1 : 0), 0, (BigParts?)null)
            : new Rational(FloorDiv(value.Numerator, value.Denominator) + BigInteger.One, BigInteger.One, true);

    /// <summary>Integer part, rounding toward zero.</summary>
    public static Rational Truncate(Rational value)
        => value.IsInteger ? value : new Rational(value.WholePart, BigInteger.One, true);

    /// <summary>Rounds to the nearest integer; ties are resolved by <paramref name="mode"/> (default: to even, like <see cref="Math.Round(double)"/>).</summary>
    public static Rational Round(Rational value, MidpointRounding mode = MidpointRounding.ToEven)
    {
        if (value.IsInteger)
        {
            return value;
        }

        var (q, r) = FloorDivRem(value.Numerator, value.Denominator); // 0 < r < d
        int cmp = (r << 1).CompareTo(value.Denominator); // compare fraction with 1/2
        bool up = mode switch
        {
            // Same semantics as Math.Round(double, MidpointRounding): two "nearest" modes, three directed modes.
            MidpointRounding.ToEven => cmp > 0 || (cmp == 0 && !q.IsEven),
            MidpointRounding.AwayFromZero => cmp > 0 || (cmp == 0 && Math.Sign(value._num) > 0),
            MidpointRounding.ToZero => Math.Sign(value._num) < 0,
            MidpointRounding.ToNegativeInfinity => false,
            MidpointRounding.ToPositiveInfinity => true,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        return new Rational(up ? q + BigInteger.One : q, BigInteger.One, true);
    }

    /// <summary>⌊n / d⌋ for d &gt; 0.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static BigInteger FloorDiv(BigInteger n, BigInteger d) => FloorDivRem(n, d).Quotient;

    /// <summary>Floor division with non-negative remainder for d &gt; 0.</summary>
    private static (BigInteger Quotient, BigInteger Remainder) FloorDivRem(BigInteger n, BigInteger d)
    {
        // Not IBinaryInteger<T>.DivRem(n, d, DivisionRounding.Floor) on .NET 11: for BigInteger that generic
        // path measured about 20 % slower than truncating DivRem plus the sign correction.
        var q = BigInteger.DivRem(n, d, out var r);
        return r.Sign < 0 ? (q - BigInteger.One, r + d) : (q, r);
    }

    #endregion

    #region Generic math (INumber<Rational>)

    // The public API already exposes Zero/One/NegativeOne as fields and IsZero/IsInteger/... as
    // instance properties; the static interface members are implemented explicitly to keep both.
    static Rational INumberBase<Rational>.Zero => Zero;
    static Rational INumberBase<Rational>.One => One;
    static Rational ISignedNumber<Rational>.NegativeOne => NegativeOne;
    static bool INumberBase<Rational>.IsZero(Rational value) => value.IsZero;
    static bool INumberBase<Rational>.IsInteger(Rational value) => value.IsInteger;
    static bool INumberBase<Rational>.IsPositive(Rational value) => value._num >= 0; // +0 counts as positive (INumberBase contract)
    static bool INumberBase<Rational>.IsNegative(Rational value) => value._num < 0;

    /// <summary>
    /// Unary plus: returns the value unchanged.
    /// </summary>
    public static Rational operator +(Rational value) => value;
    /// <summary>
    /// Increments by one: $x \mapsto x + 1$.
    /// </summary>
    public static Rational operator ++(Rational value) => value + One;
    /// <summary>
    /// Decrements by one: $x \mapsto x - 1$.
    /// </summary>
    public static Rational operator --(Rational value) => value - One;

    /// <summary>Truncated remainder: a - b * trunc(a / b) (same sign as the dividend, like decimal/double).</summary>
    public static Rational operator %(Rational left, Rational right)
    {
        if (right._num == 0)
        {
            throw new DivideByZeroException();
        }

        var quotient = left / right;
        return left - right * new Rational(quotient.WholePart, BigInteger.One, true);
    }

    /// <summary>
    /// Converts another numeric type to a <see cref="Rational"/> exactly (floating-point values via <see cref="FromDouble(double, double)"/>); throws <see cref="NotSupportedException"/> for unsupported types.
    /// </summary>
    public static Rational CreateChecked<TOther>(TOther value) where TOther : INumberBase<TOther>
        => TryConvertFrom(value, out var result) ? result : throw new NotSupportedException($"Conversion from {typeof(TOther)} is not supported.");

    /// <summary>
    /// Same as <c>CreateChecked</c>: <see cref="Rational"/> is unbounded, so nothing saturates.
    /// </summary>
    public static Rational CreateSaturating<TOther>(TOther value) where TOther : INumberBase<TOther>
        => CreateChecked(value); // Rational is unbounded: saturating == checked

    /// <summary>
    /// Same as <c>CreateChecked</c>: <see cref="Rational"/> is unbounded, so nothing is truncated.
    /// </summary>
    public static Rational CreateTruncating<TOther>(TOther value) where TOther : INumberBase<TOther>
        => CreateChecked(value);

    /// <summary>
    /// Converts another numeric type to a <see cref="Rational"/> exactly (floating-point values via <see cref="FromDouble(double, double)"/>); throws <see cref="NotSupportedException"/> for unsupported types.
    /// </summary>
    public static bool TryCreateChecked<TOther>(TOther value, out Rational result) where TOther : INumberBase<TOther>
        => TryConvertFrom(value, out result);

    /// <summary>
    /// Same as <c>CreateChecked</c>: <see cref="Rational"/> is unbounded, so nothing saturates.
    /// </summary>
    public static bool TryCreateSaturating<TOther>(TOther value, out Rational result) where TOther : INumberBase<TOther>
        => TryConvertFrom(value, out result);

    /// <summary>
    /// Same as <c>CreateChecked</c>: <see cref="Rational"/> is unbounded, so nothing is truncated.
    /// </summary>
    public static bool TryCreateTruncating<TOther>(TOther value, out Rational result) where TOther : INumberBase<TOther>
        => TryConvertFrom(value, out result);

    static bool INumberBase<Rational>.TryConvertFromChecked<TOther>(TOther value, out Rational result) => TryConvertFrom(value, out result);
    static bool INumberBase<Rational>.TryConvertFromSaturating<TOther>(TOther value, out Rational result) => TryConvertFrom(value, out result);
    static bool INumberBase<Rational>.TryConvertFromTruncating<TOther>(TOther value, out Rational result) => TryConvertFrom(value, out result);

    /// <summary>
    /// typeof checks are JIT-time constants for value-type instantiations, so each instantiation
    /// compiles down to a single branch without boxing.
    /// </summary>
    private static bool TryConvertFrom<TOther>(TOther value, out Rational result) where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(Rational)) { result = (Rational)(object)value!; return true; }
        if (typeof(TOther) == typeof(double)) { result = FromDouble((double)(object)value!); return true; }
        if (typeof(TOther) == typeof(float)) { result = FromDouble((float)(object)value!); return true; }
        if (typeof(TOther) == typeof(Half)) { result = FromDouble((double)(Half)(object)value!); return true; }
        if (typeof(TOther) == typeof(decimal)) { result = FromDecimal((decimal)(object)value!); return true; }

        // Every built-in integer type converts losslessly to BigInteger.
        if (TOther.IsInteger(value) && TryCreate<BigInteger, TOther>(value, out var big))
        {
            result = new Rational(big, BigInteger.One, true);
            return true;
        }

        result = Zero;
        return false;
    }

    static bool INumberBase<Rational>.TryConvertToChecked<TOther>(Rational value, out TOther result)
    {
        if (TryConvertToFloating(value, out result))
        {
            return true;
        }

        if (!value.IsInteger)
        {
            throw new OverflowException("Rational value is not an integer.");
        }

        return TryCreate(value.Numerator, out result);
    }

    static bool INumberBase<Rational>.TryConvertToSaturating<TOther>(Rational value, out TOther result)
        => TryConvertToFloating(value, out result) || TryCreate(value.WholePart, out result, saturating: true);

    static bool INumberBase<Rational>.TryConvertToTruncating<TOther>(Rational value, out TOther result)
        => TryConvertToFloating(value, out result) || TryCreate(value.WholePart, out result, truncating: true);

    /// <summary>Generic conversion between two INumberBase types; false if the target does not support the source.</summary>
    private static bool TryCreate<TTo, TFrom>(TFrom value, out TTo result, bool saturating = false, bool truncating = false)
        where TTo : INumberBase<TTo>
        where TFrom : INumberBase<TFrom>
    {
        try
        {
            result = saturating ? TTo.CreateSaturating(value)
                   : truncating ? TTo.CreateTruncating(value)
                   : TTo.CreateChecked(value);
            return true;
        }
        catch (NotSupportedException)
        {
            result = default!;
            return false;
        }
    }

    private static bool TryConvertToFloating<TOther>(Rational value, out TOther result) where TOther : INumberBase<TOther>
    {
        if (typeof(TOther) == typeof(decimal)) { result = (TOther)(object)value.ToDecimal(); return true; }
        if (typeof(TOther) == typeof(double)) { result = (TOther)(object)value.ToDouble(); return true; }
        if (typeof(TOther) == typeof(float)) { result = (TOther)(object)value.ToSingleNearest(); return true; }
        if (typeof(TOther) == typeof(Half)) { result = (TOther)(object)value.ToHalfNearest(); return true; }
        result = default!;
        return false;
    }

    /// <summary>Allocation-free formatting in the default "a/b" form.</summary>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        if (!format.IsEmpty && !format.Equals("F", StringComparison.OrdinalIgnoreCase))
        {
            // Other formats are rare; fall back to the string implementation.
            var s = ToString(format.ToString(), provider);
            charsWritten = s.Length;
            return s.TryCopyTo(destination) || (charsWritten = 0) != 0;
        }

        if (!Numerator.TryFormat(destination, out charsWritten, default, CultureInfo.InvariantCulture))
        {
            return false;
        }

        if (IsInteger)
        {
            return true;
        }

        if ((uint)charsWritten >= (uint)destination.Length) { charsWritten = 0; return false; }
        destination[charsWritten++] = '/';
        if (!Denominator.TryFormat(destination[charsWritten..], out int d, default, CultureInfo.InvariantCulture))
        {
            charsWritten = 0;
            return false;
        }
        charsWritten += d;
        return true;
    }

    #endregion

    // Max/Min operations
    /// <summary>
    /// Returns the argument with the larger absolute value $\max_{|\cdot|}(x, y)$ (<paramref name="x"/> on ties).
    /// </summary>
    public static Rational MaxMagnitude(Rational x, Rational y)
        => Abs(x).CompareTo(Abs(y)) >= 0 ? x : y;

    /// <summary>
    /// Same as <see cref="MaxMagnitude(Rational, Rational)"/> (rationals have no NaN).
    /// </summary>
    public static Rational MaxMagnitudeNumber(Rational x, Rational y)
        => MaxMagnitude(x, y); // No NaN for rationals

    /// <summary>
    /// Returns the argument with the smaller absolute value (<paramref name="x"/> on ties).
    /// </summary>
    public static Rational MinMagnitude(Rational x, Rational y)
        => Abs(x).CompareTo(Abs(y)) <= 0 ? x : y;

    /// <summary>
    /// Same as <see cref="MinMagnitude(Rational, Rational)"/> (rationals have no NaN).
    /// </summary>
    public static Rational MinMagnitudeNumber(Rational x, Rational y)
        => MinMagnitude(x, y); // No NaN for rationals

    #region Formatting

    /// <inheritdoc/>
    public override string ToString() => ToString("F", CultureInfo.CurrentCulture);

    /// <summary>
    /// Formats the value with the given format string and the current culture.
    /// </summary>
    public string ToString(string? format) => ToString(format, CultureInfo.CurrentCulture);

    /// <summary>
    /// Formats the value: <c>"F"</c> (default) gives <c>a/b</c> or <c>a</c>, <c>"D"</c> the decimal expansion, <c>"E"</c> scientific notation and <c>"M"</c> the mixed number <c>w a/b</c>.
    /// </summary>
    /// <remarks>
    /// The standard formats with a precision (<c>"F30"</c>, <c>"N2"</c>, <c>"E20"</c>, <c>"P1"</c>, <c>"C2"</c>) round the fraction
    /// itself, half away from zero, so every digit is a digit of the value however large the parts or the precision are.
    /// Other formats (<c>"G6"</c>, custom patterns such as <c>"0.00"</c>) format the value as a <see cref="decimal"/> or, outside its
    /// range, as a <see cref="double"/>.
    /// </remarks>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        format ??= "F";
        if (format.Length > 1)
        {
            if (format[0] is 'F' or 'f' or 'N' or 'n' or 'C' or 'c' or 'P' or 'p' or 'E' or 'e'
                && int.TryParse(format.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var places))
            {
                var info = NumberFormatInfo.GetInstance(formatProvider);
                return format[0] is 'E' or 'e' ? ScientificText(places, format[0], info) : FixedText(places, char.ToUpperInvariant(format[0]), info);
            }

            // other formats with a precision ("G6") and custom patterns ("0.00") format the decimal value
            var limit = (BigInteger)decimal.MaxValue;
            var magnitude = BigInteger.Abs(Numerator);
            return (magnitude < limit && Denominator < limit) || (magnitude >= Denominator && magnitude < limit * Denominator)
                ? ToDecimal().ToString(format, formatProvider)
                : ToDouble().ToString(format, formatProvider);
        }

        return format.ToUpperInvariant() switch
        {
            "F" => IsInteger ? Numerator.ToString() : $"{Numerator}/{Denominator}",
            "D" => ToDecimal().ToString(formatProvider),
            "E" => ScientificText(6, format[0], NumberFormatInfo.GetInstance(formatProvider)),
            "M" => $"{WholePart} {FractionalPart.Numerator}/{FractionalPart.Denominator}",
            _ => IsInteger ? Numerator.ToString() : $"{Numerator}/{Denominator}"
        };
    }

    /// <summary>$\lfloor a/b + 1/2 \rfloor$ for $a \ge 0$, $b > 0$: the quotient rounded half away from zero.</summary>
    private static BigInteger RoundedQuotient(BigInteger a, BigInteger b) => ((a << 1) + b) / (b << 1);

    /// <summary>The formats F, N, C and P: the digits of $|x| \cdot 10^{places}$ inside the sign and symbol pattern of the culture.</summary>
    private string FixedText(int places, char kind, NumberFormatInfo info)
    {
        var percent = kind == 'P';
        var scaled = RoundedQuotient(BigInteger.Abs(Numerator) * BigInteger.Pow(10, percent ? places + 2 : places), Denominator);
        var digits = scaled.ToString(CultureInfo.InvariantCulture).PadLeft(places + 1, '0');
        var whole = digits[..^places];
        var (separator, groups, sizes) = kind switch
        {
            'C' => (info.CurrencyDecimalSeparator, info.CurrencyGroupSeparator, info.CurrencyGroupSizes),
            'P' => (info.PercentDecimalSeparator, info.PercentGroupSeparator, info.PercentGroupSizes),
            _ => (info.NumberDecimalSeparator, info.NumberGroupSeparator, info.NumberGroupSizes),
        };
        if (kind != 'F')
        {
            var grouping = new NumberFormatInfo { NumberGroupSeparator = groups, NumberGroupSizes = sizes };
            whole = BigInteger.Parse(whole, CultureInfo.InvariantCulture).ToString("N0", grouping);
        }

        var body = places == 0 ? whole : whole + separator + digits[^places..];

        // the unit in the same format carries the sign and the symbol; its only digit makes room for the digits above
        var unit = percent ? 0.01m : 1m;
        return (Numerator.Sign < 0 && !scaled.IsZero ? -unit : unit).ToString(kind + "0", info).Replace("1", body, StringComparison.Ordinal);
    }

    /// <summary>The format E: one digit before the point, <paramref name="places"/> after it, and an exponent of at least three digits.</summary>
    private string ScientificText(int places, char symbol, NumberFormatInfo info)
    {
        var magnitude = BigInteger.Abs(Numerator);
        var denominator = Denominator;
        var exponent = 0;
        var digits = new string('0', places + 1);
        if (!magnitude.IsZero)
        {
            // the logarithms are estimates; the two comparisons settle 10^exponent <= |x| < 10^(exponent + 1)
            exponent = (int)Math.Floor(BigInteger.Log10(magnitude) - BigInteger.Log10(Denominator));
            while (ComparePowerOfTen(exponent) < 0) { exponent--; }
            while (ComparePowerOfTen(exponent + 1) >= 0) { exponent++; }

            var shift = places - exponent;
            var scaled = shift >= 0
                ? RoundedQuotient(magnitude * BigInteger.Pow(10, shift), Denominator)
                : RoundedQuotient(magnitude, Denominator * BigInteger.Pow(10, -shift));
            digits = scaled.ToString(CultureInfo.InvariantCulture);
            if (digits.Length > places + 1)
            {
                // 9.99... rounded up to 10.0...
                digits = digits[..^1];
                exponent++;
            }
        }

        var sign = Numerator.Sign < 0 ? info.NegativeSign : "";
        var fraction = places == 0 ? "" : info.NumberDecimalSeparator + digits[1..];
        var power = Math.Abs(exponent).ToString("D3", CultureInfo.InvariantCulture);
        return $"{sign}{digits[0]}{fraction}{symbol}{(exponent < 0 ? info.NegativeSign : info.PositiveSign)}{power}";

        int ComparePowerOfTen(int power) => power >= 0
            ? magnitude.CompareTo(denominator * BigInteger.Pow(10, power))
            : (magnitude * BigInteger.Pow(10, -power)).CompareTo(denominator);
    }

    #endregion
}
