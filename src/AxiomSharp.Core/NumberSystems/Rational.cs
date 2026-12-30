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
    private readonly BigInteger _numerator;
    // Why a stored denominator of 0 means 1:
    // A struct can always come into existence without a constructor call: default(Rational), new Rational(),
    // array elements (new Rational[n]), uninitialised fields and out parameters are zero-filled memory. Without this
    // rule such a value would be 0/0, which is no number at all and failed in arithmetic. Reading the zero
    // denominator as 1 makes zero-filled memory the number 0/1 = 0, the additive identity, which is what every
    // other numeric type (int, double, decimal) gives for default.
    // The constructors still reject a denominator of 0 (DivideByZeroException), and every constructor stores the
    // real, positive denominator (1 for integers), so _den == 0 can only come from zero-filled memory.
    // Read the denominator through Den, never through _den directly.
    // (The generic Rational<T> stores denominator - 1 instead; for BigInteger that would cost an addition, and
    // possibly an allocation, on every access, while the zero test here is a cheap and well-predicted branch.)
    private readonly BigInteger _den;

    /// <summary>
    /// Gets the numerator of the rational number.
    /// </summary>
    public BigInteger Numerator => _numerator;

    /// <summary>
    /// Gets the denominator of the rational number.
    /// </summary>
    public BigInteger Denominator => Den;

    /// <summary>The denominator, with the zero of zero-initialised memory read as 1: <c>default(Rational)</c> is 0/1
    /// (see the comment on <c>_den</c>).</summary>
    private BigInteger Den
    {
        get => _den.IsZero ? BigInteger.One : _den;
    }

    /// <summary>
    /// Creates a new Rational number.
    /// Automatically reduces to lowest terms.
    /// </summary>
    public Rational(BigInteger numerator, BigInteger denominator)
    {
        if (denominator == 0)
        {
            throw new DivideByZeroException("Denominator cannot be zero.");
        }

        // Ensure denominator is positive
        if (denominator < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }

        // Fast paths: integers need no reduction; word-sized values reduce with a 64-bit binary GCD.
        if (denominator.IsOne)
        {
            _numerator = numerator;
            _den = denominator;
            return;
        }

        if (TryGetSmall(numerator, out long n) && TryGetSmall(denominator, out long d))
        {
            ulong g = Gcd((ulong)Math.Abs(n), (ulong)d);
            if (g == 1)
            {
                _numerator = numerator;
                _den = denominator;
            }
            else
            {
                _numerator = n / (long)g;
                _den = d / (long)g;
            }
            return;
        }

        // Reduce to lowest terms
        var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);
        if (gcd.IsOne)
        {
            _numerator = numerator;
            _den = denominator;
        }
        else
        {
            _numerator = numerator / gcd;
            _den = denominator / gcd;
        }
    }

    /// <summary>
    /// Trusted constructor: caller guarantees <paramref name="denominator"/> &gt; 0 and gcd(|n|, d) = 1.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Rational(BigInteger numerator, BigInteger denominator, bool _)
    {
        _numerator = numerator;
        _den = denominator;
    }

    /// <summary>Trusted factory for the generic rational family: caller guarantees d &gt; 0 and gcd(|n|, d) = 1.</summary>
    internal static Rational FromReducedParts(BigInteger numerator, BigInteger denominator)
        => new(numerator, denominator, true);

    /// <summary>Creates $n/d$ in lowest terms (same as the constructor; the named factory of <see cref="IRational{TSelf, TNum, TDen}"/>).</summary>
    public static Rational Create(BigInteger numerator, BigInteger denominator) => new(numerator, denominator);

    /// <summary>Trusted constructor from 128-bit parts (already reduced, denominator &gt; 0).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Rational FromReduced(Int128 numerator, Int128 denominator)
        => new((BigInteger)numerator, (BigInteger)denominator, true);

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

    #region Small-value fast path helpers

    // Values with at most 62 significant bits: products of two fit into Int128 with headroom
    // for the sum of two products (a*d + c*b < 2^125).
    private const long SmallBitLimit = 62;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryGetSmall(in BigInteger value, out long result)
    {
        if (value.GetBitLength() <= SmallBitLimit)
        {
            result = (long)value;
            return true;
        }
        result = 0;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetSmall(out long numerator, out long denominator)
    {
        if (TryGetSmall(_numerator, out numerator) && TryGetSmall(Den, out denominator))
        {
            return true;
        }

        denominator = 0;
        return false;
    }

    /// <summary>Binary (Stein) GCD on 64-bit unsigned integers.</summary>
    private static ulong Gcd(ulong a, ulong b)
    {
        if (a == 0)
        {
            return b;
        }

        if (b == 0)
        {
            return a;
        }

        int shift = BitOperations.TrailingZeroCount(a | b);
        a >>= BitOperations.TrailingZeroCount(a);
        do
        {
            b >>= BitOperations.TrailingZeroCount(b);
            if (a > b)
            {
                (a, b) = (b, a);
            }

            b -= a;
        }
        while (b != 0);

        return a << shift;
    }

    /// <summary>gcd(|x|, g) for a 128-bit x and a 64-bit g (via x mod g).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Gcd(Int128 x, ulong g)
        => Gcd((ulong)(UInt128.CreateTruncating(Int128.Abs(x)) % g), g);

    #endregion

    /// <summary>
    /// Creates a Rational from an integer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rational(long value) : this(value, 1) { }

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
    public static Rational operator +(Rational left, Rational right) => AddCore(left, right, right._numerator);

    /// <summary>
    /// Subtracts two rational numbers.
    /// </summary>
    public static Rational operator -(Rational left, Rational right) => AddCore(left, right, -right._numerator);

    /// <summary>
    /// a/b + c/d with c = <paramref name="rightNumerator"/> (already negated for subtraction).
    /// Reduces via the gcd of the denominators: with g = gcd(b, d) the intermediate values stay small
    /// and, when g = 1 (the common case), the result is already in lowest terms.
    /// </summary>
    private static Rational AddCore(in Rational left, in Rational right, BigInteger rightNumerator)
    {
        BigInteger b = left.Den, d = right.Den;
        // Integer + integer: no reduction needed at all.
        if (b.IsOne && d.IsOne)
        {
            return new Rational(left._numerator + rightNumerator, BigInteger.One, true);
        }

        if (TryGetSmall(left._numerator, out long a) && TryGetSmall(b, out long bs) &&
            TryGetSmall(rightNumerator, out long c) && TryGetSmall(d, out long ds))
        {
            return AddSmall(a, bs, c, ds);
        }

        // Equal denominators: (a + c) / b, reduce by gcd(a + c, b).
        if (b == d)
        {
            return new Rational(left._numerator + rightNumerator, b);
        }

        BigInteger g = BigInteger.GreatestCommonDivisor(b, d);
        if (g.IsOne)
        {
            return new Rational(left._numerator * d + rightNumerator * b, b * d, true);
        }

        BigInteger dg = d / g;
        BigInteger t = left._numerator * dg + rightNumerator * (b / g);
        BigInteger g2 = BigInteger.GreatestCommonDivisor(t, g);
        return g2.IsOne
            ? new Rational(t, b * dg, true)
            : new Rational(t / g2, (b / g) * (d / g2), true);
    }

    private static Rational AddSmall(long a, long b, long c, long d)
    {
        if (b == d)
        {
            // |a + c| <= 2^63 may hit long.MinValue, so sum in 128 bits.
            Int128 s = (Int128)a + c;
            ulong gs = Gcd(s, (ulong)b);
            return FromReduced(s / (long)gs, b / (long)gs);
        }

        ulong g = Gcd((ulong)b, (ulong)d);
        if (g == 1)
        {
            return FromReduced((Int128)a * d + (Int128)c * b, (Int128)b * d);
        }

        long bg = b / (long)g, dg = d / (long)g;
        Int128 t = (Int128)a * dg + (Int128)c * bg;
        ulong g2 = Gcd(t, g);
        return g2 == 1
            ? FromReduced(t, (Int128)b * dg)
            : FromReduced(t / (long)g2, (Int128)bg * (d / (long)g2));
    }

    /// <summary>
    /// Multiplies two rational numbers.
    /// </summary>
    public static Rational operator *(Rational left, Rational right)
        => MultiplyCore(left._numerator, left.Den, right._numerator, right.Den);

    /// <summary>
    /// Divides two rational numbers.
    /// </summary>
    public static Rational operator /(Rational left, Rational right)
    {
        if (right._numerator.IsZero)
        {
            throw new DivideByZeroException();
        }

        // a/b / c/d = a/b * d/c, keep the denominator positive.
        return right._numerator.Sign < 0
            ? MultiplyCore(left._numerator, left.Den, -right.Den, -right._numerator)
            : MultiplyCore(left._numerator, left.Den, right.Den, right._numerator);
    }

    /// <summary>
    /// (a/b) * (c/d) with cross-cancellation: gcd(a, d) and gcd(c, b) are removed before multiplying,
    /// so the product is already reduced (both inputs are reduced, d &gt; 0, b &gt; 0).
    /// </summary>
    private static Rational MultiplyCore(BigInteger a, BigInteger b, BigInteger c, BigInteger d)
    {
        if (a.IsZero || c.IsZero)
        {
            return Zero;
        }

        if (b.IsOne && d.IsOne)
        {
            return new Rational(a * c, BigInteger.One, true);
        }

        if (TryGetSmall(a, out long al) && TryGetSmall(b, out long bl) &&
            TryGetSmall(c, out long cl) && TryGetSmall(d, out long dl))
        {
            long g1 = (long)Gcd((ulong)Math.Abs(al), (ulong)dl);
            long g2 = (long)Gcd((ulong)Math.Abs(cl), (ulong)bl);
            return FromReduced((Int128)(al / g1) * (cl / g2), (Int128)(bl / g2) * (dl / g1));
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
        => new(-value._numerator, value.Den, true);

    /// <summary>
    /// Returns the absolute value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rational Abs(Rational value)
        => value._numerator.Sign < 0 ? new(-value._numerator, value.Den, true) : value;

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
            if (value._numerator == 0)
            {
                throw new DivideByZeroException("Cannot raise zero to negative power.");
            }

            value = new Rational(value.Den, value._numerator);
            exponent = -exponent;
        }

        return new Rational(
            BigInteger.Pow(value._numerator, exponent),
            BigInteger.Pow(value.Den, exponent)
        );
    }

    /// <summary>
    /// Returns the reciprocal (1/x).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rational Reciprocal()
    {
        if (_numerator == 0)
        {
            throw new DivideByZeroException("Cannot take reciprocal of zero.");
        }

        return new Rational(Den, _numerator);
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
    /// Compares without allocating in the common cases: sign test first, then equal denominators,
    /// then 128-bit cross multiplication; BigInteger cross multiplication only for huge values.
    /// </summary>
    public int CompareTo(Rational other)
    {
        int sa = _numerator.Sign, sb = other._numerator.Sign;
        if (sa != sb)
        {
            return sa.CompareTo(sb);
        }

        if (sa == 0)
        {
            return 0;
        }

        if (Den == other.Den)
        {
            return _numerator.CompareTo(other._numerator);
        }

        if (TryGetSmall(out long a, out long b) && other.TryGetSmall(out long c, out long d))
        {
            return ((Int128)a * d).CompareTo((Int128)c * b);
        }

        return (_numerator * other.Den).CompareTo(other._numerator * Den);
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
        if (Den <= maxDecimal && BigInteger.Abs(_numerator) <= maxDecimal)
        {
            return (decimal)_numerator / (decimal)Den;
        }

        // large parts: scale to the most decimal places that fit into the 96-bit mantissa and round half to even
        var magnitude = BigInteger.Abs(_numerator);
        for (int scale = 28; scale >= 0; scale--)
        {
            var q = BigInteger.DivRem(magnitude * BigInteger.Pow(10, scale), Den, out var rest);
            int half = (rest * 2).CompareTo(Den);
            if (half > 0 || (half == 0 && !q.IsEven))
            {
                q++;
            }

            if (q <= maxDecimal)
            {
                return new decimal(unchecked((int)(uint)(q & uint.MaxValue)), unchecked((int)(uint)((q >> 32) & uint.MaxValue)),
                    unchecked((int)(uint)(q >> 64)), _numerator.Sign < 0, (byte)scale);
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
        var n = _numerator;
        var d = Den;
        long bn = n.GetBitLength(), bd = d.GetBitLength();

        // both parts are exact doubles, so one IEEE division is correctly rounded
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
        => (float)RoundToBinary(_numerator.Sign < 0, BigInteger.Abs(_numerator), Den, 24, 149);

    private Half ToHalfNearest()
        => (Half)RoundToBinary(_numerator.Sign < 0, BigInteger.Abs(_numerator), Den, 11, 24);

    // Half of bits, or of a value just above bits if sticky, rounded to the nearest integer, ties to even (tools/prove).
    private static long HalfToEven(long bits, bool sticky)
    {
        long half = bits >> 1;
        return (bits & 1) != 0 && (sticky || (half & 1) != 0) ? half + 1 : half;
    }

    /// <summary>
    /// Gets the whole number part.
    /// </summary>
    public BigInteger WholePart => _numerator / Den;

    /// <summary>
    /// Gets the fractional part as a Rational.
    /// </summary>
    public Rational FractionalPart => new(_numerator % Den, Den);

    /// <summary>
    /// Checks if this is a whole number.
    /// </summary>
    public bool IsInteger => Den == 1;

    /// <summary>
    /// Checks if this is zero.
    /// </summary>
    public bool IsZero => _numerator == 0;

    /// <summary>
    /// Checks if this is positive.
    /// </summary>
    public bool IsPositive => _numerator > 0;

    /// <summary>
    /// Checks if this is negative.
    /// </summary>
    public bool IsNegative => _numerator < 0;

    /// <summary>
    /// Checks if this is one.
    /// </summary>
    public bool IsOne => _numerator == 1 && Den == 1;

    // Own Equals/GetHashCode instead of the record-generated ones: those compare the raw fields, so default(Rational)
    // (stored 0/0) would differ from Zero (stored 0/1). Comparing through Den makes both the same value.

    /// <summary>Value equality of the normal forms (<c>default(Rational)</c> equals <see cref="Zero"/>).</summary>
    public bool Equals(Rational other) => _numerator == other._numerator && Den == other.Den;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_numerator, Den);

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
        => value.IsInteger ? value : new Rational(FloorDiv(value._numerator, value.Den), BigInteger.One, true);

    /// <summary>Smallest integer ≥ value (⌈x⌉).</summary>
    public static Rational Ceiling(Rational value)
        => value.IsInteger ? value : new Rational(FloorDiv(value._numerator, value.Den) + BigInteger.One, BigInteger.One, true);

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

        var (q, r) = FloorDivRem(value._numerator, value.Den); // 0 < r < d
        int cmp = (r << 1).CompareTo(value.Den); // compare fraction with 1/2
        bool up = mode switch
        {
            // Same semantics as Math.Round(double, MidpointRounding): two "nearest" modes, three directed modes.
            MidpointRounding.ToEven => cmp > 0 || (cmp == 0 && !q.IsEven),
            MidpointRounding.AwayFromZero => cmp > 0 || (cmp == 0 && value._numerator.Sign > 0),
            MidpointRounding.ToZero => value._numerator.Sign < 0,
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
    static bool INumberBase<Rational>.IsPositive(Rational value) => value._numerator.Sign >= 0; // +0 counts as positive (INumberBase contract)
    static bool INumberBase<Rational>.IsNegative(Rational value) => value._numerator.Sign < 0;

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
        if (right._numerator.IsZero)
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

        return TryCreate(value._numerator, out result);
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

        if (!_numerator.TryFormat(destination, out charsWritten, default, CultureInfo.InvariantCulture))
        {
            return false;
        }

        if (Den.IsOne)
        {
            return true;
        }

        if ((uint)charsWritten >= (uint)destination.Length) { charsWritten = 0; return false; }
        destination[charsWritten++] = '/';
        if (!Den.TryFormat(destination[charsWritten..], out int d, default, CultureInfo.InvariantCulture))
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
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        format ??= "F";
        // standard formats with a precision ("F2", "N0", "E3") and custom patterns ("0.00") format the decimal value
        if (format.Length > 1)
        {
            return BigInteger.Abs(_numerator) < (BigInteger)decimal.MaxValue && Den < (BigInteger)decimal.MaxValue
                ? ToDecimal().ToString(format, formatProvider)
                : ToDouble().ToString(format, formatProvider);
        }

        return format.ToUpperInvariant() switch
        {
            "F" => Den == 1 ? _numerator.ToString() : $"{_numerator}/{Den}",
            "D" => ToDecimal().ToString(formatProvider),
            "E" => ToDouble().ToString("E", formatProvider),
            "M" => $"{WholePart} {FractionalPart._numerator}/{FractionalPart.Den}",
            _ => Den == 1 ? _numerator.ToString() : $"{_numerator}/{Den}"
        };
    }

    #endregion
}
