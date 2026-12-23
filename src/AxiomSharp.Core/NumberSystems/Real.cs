#nullable enable

using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// An exact real number: exact where possible, refinable to any precision on demand.
/// </summary>
/// <remarks>
/// <para>
/// <b>Model.</b> A <see cref="Real"/> is a <i>computable real</i>. It is stored in the cheapest exact form that fits:
/// </para>
/// <list type="number">
/// <item><description>a <see cref="Rational"/> (all of $\mathbb{Q}$, including every integer),</description></item>
/// <item><description>a <i>surd sum</i> $\sum_i q_i\sqrt{d_i}$ with rational $q_i$ and distinct square-free integers $d_i$
/// (so $\sqrt 8 = 2\sqrt2$, $\sqrt2\cdot\sqrt2 = 2$, $\frac{1}{1+\sqrt2} = \sqrt2 - 1$, $\sqrt{3+2\sqrt2} = 1+\sqrt2$),
/// closed under $+$, $-$, $\times$ and (almost always) $/$; the $\sqrt{d_i}$ are linearly independent over
/// $\mathbb{Q}$, so equality of two surd sums is decided exactly,</description></item>
/// <item><description>a lazy expression tree for everything else ($\pi$, $e$, $\sqrt[3]{2}$, $\sin 1$, $\ln 3$, $\sqrt{1+\sqrt2}$, …) that
/// evaluates to a rigorous rational enclosure at any requested precision through <see cref="RationalMath"/>.</description></item>
/// </list>
/// <para>
/// Operators fold back into the cheapest form: <c>Real.Sqrt(2) * Real.Sqrt(2) == 2</c> holds exactly, and special
/// values are recognised exactly: $\sin\frac{\pi}{6} = \frac12$, $\cos\frac\pi4 = \frac{\sqrt2}{2}$, $e^{\ln 5} = 5$,
/// $\arctan 1 = \frac\pi4$, $\log_2 8 = 3$, $8^{2/3} = 4$, $\pi - \pi = 0$.
/// </para>
/// <para>
/// <b>Comparison.</b> Two exact forms (rational or surd sum) are compared exactly. Otherwise the enclosures are refined
/// with doubling precision until they are disjoint. For <i>algebraic</i> numbers, that is, all expressions of rationals, $+, -, \times, /$, roots of any index,
/// and sines and cosines of rational multiples of $\pi$, a separation bound proves equality: a value other than 0 cannot be arbitrarily close to 0. So
/// $\sqrt[3]2\cdot\sqrt[3]4 = 2$ and $\cos\frac{\pi}{7}-\cos\frac{2\pi}{7}+\cos\frac{3\pi}{7}=\frac12$ are decided exactly. Other real numbers cannot be compared
/// exactly in general (equality of computable reals is undecidable), so there the loop stops at <see cref="ComparisonDigits"/> decimal digits
/// (default 1000): if the enclosures still overlap, the two numbers are <b>treated as equal</b>
/// (<c>==</c>, <see cref="CompareTo(Real)"/>, <see cref="Sign"/> then report equality / zero). This happens for
/// provably equal values that are not detected structurally (for example $\sin^2 1 + \cos^2 1$ against $1$) and, in
/// principle, for distinct values closer than about $10^{-1000}$. Use <see cref="TryCompare"/> when the difference
/// between "equal" and "undecided" matters; it reports undecided instead. <see cref="GetHashCode"/> is
/// consistent with <c>==</c>.
/// </para>
/// <para>
/// <b>Conversions.</b> Implicit from all integer types, <see cref="Integer"/>, <see cref="BigInteger"/>,
/// <see cref="Rational"/> and <see cref="decimal"/> (the tower $\mathbb{Z}\to\mathbb{Q}\to\mathbb{R}$ is lossless);
/// explicit from <see cref="double"/> (exactly the binary value, not the shortest decimal) and explicit back to
/// <see cref="double"/>, <see cref="Rational"/> (only exact values) and <see cref="Integer"/>.
/// </para>
/// <para>
/// The type implements <see cref="INumber{TSelf}"/>, <see cref="ISignedNumber{TSelf}"/> and the generic-math function
/// interfaces for roots, powers, exponentials, logarithms, trigonometric and hyperbolic functions, but not
/// <c>IFloatingPoint</c>/IEEE members (there is no NaN, no infinity, no bit layout). <c>%</c> is the truncating
/// remainder $a - b\,\mathrm{trunc}(a/b)$ with the comparison semantics above.
/// </para>
/// </remarks>
public abstract partial class Real :
    Expressions.IMathFormattable,
    INumber<Real>,
    ISignedNumber<Real>,
    IRootFunctions<Real>,
    IExponentialFunctions<Real>,
    ILogarithmicFunctions<Real>,
    IPowerFunctions<Real>,
    ITrigonometricFunctions<Real>,
    IHyperbolicFunctions<Real>
{
    private protected Real() { }

    #region Precision cut-off

    private static int s_comparisonDigits = 1000;

    /// <summary>
    /// Decimal digits after which comparison of two non-exact reals gives up and treats them as equal
    /// (process-wide, default 1000, range 10 to <see cref="RationalMath.MaxDigits"/>). See the type remarks.
    /// </summary>
    public static int ComparisonDigits
    {
        get => s_comparisonDigits;
        set
        {
            if (value < 10 || value > RationalMath.MaxDigits)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"Digits must be between 10 and {RationalMath.MaxDigits}.");
            }

            s_comparisonDigits = value;
        }
    }

    internal static int CutoffBits => (int)(s_comparisonDigits * 3.3219280948873622) + 32;

    #endregion

    #region Constants and factories

    /// <summary>$0$.</summary>
    public static Real Zero { get; } = new RationalReal(Rational.Zero);

    /// <summary>$1$.</summary>
    public static Real One { get; } = new RationalReal(Rational.One);

    /// <summary>$-1$.</summary>
    public static Real NegativeOne { get; } = new RationalReal(Rational.NegativeOne);

    /// <summary>$\pi$.</summary>
    public static Real Pi => PiNode.Instance;

    /// <summary>$e$, Euler's number.</summary>
    public static Real E => ENode.Instance;

    /// <summary>$\tau = 2\pi$.</summary>
    public static Real Tau { get; } = 2 * PiNode.Instance;

    /// <summary>The exact real number for a rational.</summary>
    public static Real Of(Rational value)
        => value.IsZero ? Zero : value.IsOne ? One : value.Numerator == -1 && value.IsInteger ? NegativeOne : new RationalReal(value);

    /// <summary>The exact real number $\sqrt{d}$ for rational $d \ge 0$ (shortcut for <c>Real.Sqrt(d)</c>).</summary>
    public static Real Surd(Rational d) => Sqrt(Of(d));

    #endregion

    #region Classification

    /// <summary>True if the value is stored exactly (a rational or a surd sum), so comparisons involving it are decided exactly.</summary>
    public bool IsExact => this is not LazyReal;

    /// <summary>True if the value is a rational number in exact form.</summary>
    public bool IsRational => this is RationalReal;

    /// <summary>Returns the value as a <see cref="Rational"/> if it is stored as one or is an algebraic expression that is proven to be rational ($\sqrt[3]{7+5\sqrt2} - \sqrt2 = 1$).</summary>
    public bool TryGetRational(out Rational value)
    {
        if (this is RationalReal r) { value = r.Q; return true; }
        if (this is LazyReal)
        {
            return TryProveRational(out value);
        }

        value = Rational.Zero;
        return false;
    }

    /// <summary>Sign $-1$, $0$ or $+1$. Exact for exact forms; for lazy values undecidable within <see cref="ComparisonDigits"/> counts as $0$.</summary>
    public int Sign => TrySignCore(this) ?? 0;

    /// <summary>The sign, or <c>false</c> if it could not be decided within <paramref name="digits"/> digits.</summary>
    public bool TrySign(int digits, out int sign)
    {
        var s = SignWithin(this, BitsFor(digits));
        sign = s ?? 0;
        return s is not null;
    }

    /// <summary>True if the value equals $0$ (comparison semantics, see the type remarks).</summary>
    public bool IsZero => Sign == 0;

    /// <summary>True if the value is $\lt 0$.</summary>
    public bool IsNegative => Sign < 0;

    /// <summary>True if the value is $\gt 0$.</summary>
    public bool IsPositive => Sign > 0;

    /// <summary>True if the value is an integer (comparison semantics: equal to its <see cref="Floor()"/>).</summary>
    public bool IsInteger => this is RationalReal r ? r.Q.IsInteger : this is not SurdReal && CompareCore(this, Floor(this)) == 0;

    #endregion

    #region Comparison

    private static int BitsFor(int digits) => (int)(digits * 3.3219280948873622) + 32;

    private static int? TrySignCore(Real x)
    {
        if (x is RationalReal r)
        {
            return r.Q.Numerator.Sign;
        }

        return SignWithin(x, x is SurdReal ? 1 << 24 : CutoffBits);
    }

    // an enclosure that still contains 0 at this precision is a reason to look for a proof
    private const int ProofStart = 256;

    private static int? SignWithin(Real x, int maxBits)
    {
        if (x is RationalReal r)
        {
            return r.Q.Numerator.Sign;
        }

        return Separate(x, null, maxBits);
    }

    private static int? TryCompareWithin(Real a, Real b, int maxBits)
    {
        if (ReferenceEquals(a, b))
        {
            return 0;
        }

        if (a is RationalReal x && b is RationalReal y)
        {
            return x.Q.CompareTo(y.Q);
        }

        if (a is not LazyReal && b is not LazyReal)
        {
            return (a - b).Sign;
        }

        return Separate(a, b, maxBits);
    }

    // the sign of a - b (or a): more and more digits, until they decide or prove that the value is 0
    private static int? Separate(Real a, Real? b, int maxBits)
    {
        int? zero = null;
        bool asked = false;
        for (int bits = Math.Min(32, maxBits); ; bits = Math.Min(bits * 2, maxBits))
        {
            var x = a.Enclose(bits);
            var y = b?.Enclose(bits) ?? new Iv(Rational.Zero, Rational.Zero);
            if (x.Lo > y.Hi)
            {
                return 1;
            }

            if (x.Hi < y.Lo)
            {
                return -1;
            }

            if (x.Width.IsZero && y.Width.IsZero)
            {
                return 0;
            }

            if (!asked && bits >= Math.Min(ProofStart, maxBits))
            {
                asked = true;
                zero = ZeroBound(a, b);
                if (zero is { } z)
                {
                    maxBits = z + 16;
                }
            }
            // both values lie in overlapping intervals, so they differ by at most both widths
            if (zero is { } limit && x.Width + y.Width < Rational.Pow(Rational.Half, limit))
            {
                return 0;
            }

            if (bits >= maxBits)
            {
                return null;
            }
        }
    }

    private static int CompareCore(Real a, Real b) => TryCompareWithin(a, b, CutoffBits) ?? 0;

    /// <summary>
    /// Compares two numbers, giving up after <paramref name="digits"/> digits. Returns <c>false</c> (and <c>sign = 0</c>) if the
    /// enclosures still overlap, i.e. the numbers are equal or closer than about $10^{-\mathrm{digits}}$.
    /// </summary>
    public static bool TryCompare(Real a, Real b, int digits, out int sign)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var s = TryCompareWithin(a, b, BitsFor(digits));
        sign = s ?? 0;
        return s is not null;
    }

    /// <inheritdoc/>
    public int CompareTo(Real? other) => other is null ? 1 : CompareCore(this, other);

    /// <inheritdoc/>
    public int CompareTo(object? obj) => obj switch
    {
        null => 1,
        Real r => CompareTo(r),
        _ => throw new ArgumentException("Object must be of type Real.", nameof(obj)),
    };

    /// <inheritdoc/>
    public bool Equals(Real? other) => other is not null && CompareCore(this, other) == 0;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Real r && Equals(r);

    /// <inheritdoc/>
    /// <remarks>Derived from the value, not from its form: $\lfloor 2^{24}x\rfloor$ is the same for equal numbers, however they were computed.</remarks>
    public override int GetHashCode() => ((Rational)Floor(Multiply(Of(new Rational(1 << 24)), this))).Numerator.GetHashCode();

    /// <summary>Equality (see the type remarks for the cut-off semantics).</summary>
    public static bool operator ==(Real? left, Real? right) => left is null ? right is null : right is not null && CompareCore(left, right) == 0;

    /// <summary>Inequality.</summary>
    public static bool operator !=(Real? left, Real? right) => !(left == right);

    /// <summary>Less than.</summary>
    public static bool operator <(Real left, Real right) => CompareCore(left, right) < 0;

    /// <summary>Greater than.</summary>
    public static bool operator >(Real left, Real right) => CompareCore(left, right) > 0;

    /// <summary>Less than or equal.</summary>
    public static bool operator <=(Real left, Real right) => CompareCore(left, right) <= 0;

    /// <summary>Greater than or equal.</summary>
    public static bool operator >=(Real left, Real right) => CompareCore(left, right) >= 0;

    #endregion

    #region Arithmetic operators

    /// <summary>Unary plus.</summary>
    public static Real operator +(Real value) => value;

    /// <summary>Negation (exact).</summary>
    public static Real operator -(Real value) => Negate(value);

    /// <summary>Sum (exact for rationals and surd sums).</summary>
    public static Real operator +(Real left, Real right) => Add(left, right);

    /// <summary>Difference.</summary>
    public static Real operator -(Real left, Real right) => Add(left, Negate(right));

    /// <summary>Product (exact for rationals and surd sums).</summary>
    public static Real operator *(Real left, Real right) => Multiply(left, right);

    /// <summary>Quotient. Dividing by an exact zero throws <see cref="DivideByZeroException"/>.</summary>
    public static Real operator /(Real left, Real right) => Multiply(left, Invert(right));

    /// <summary>Increment by one.</summary>
    public static Real operator ++(Real value) => value + One;

    /// <summary>Decrement by one.</summary>
    public static Real operator --(Real value) => value - One;

    /// <summary>Truncating remainder $a - b\,\mathrm{trunc}(a/b)$ (same sign as <paramref name="left"/>).</summary>
    public static Real operator %(Real left, Real right)
    {
        var q = left / right;
        return left - right * Truncate(q);
    }

    #endregion

    #region Implicit and explicit conversions

    /// <summary>Exact conversion from a rational.</summary>
    public static implicit operator Real(Rational value) => Of(value);

    /// <summary>Exact conversion from an <see cref="Integer"/>.</summary>
    public static implicit operator Real(Integer value) => Of(new Rational(value.ToBigInteger()));

    /// <summary>Exact conversion from a <see cref="BigInteger"/>.</summary>
    public static implicit operator Real(BigInteger value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="int"/>.</summary>
    public static implicit operator Real(int value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="long"/>.</summary>
    public static implicit operator Real(long value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="short"/>.</summary>
    public static implicit operator Real(short value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="sbyte"/>.</summary>
    public static implicit operator Real(sbyte value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="byte"/>.</summary>
    public static implicit operator Real(byte value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="ushort"/>.</summary>
    public static implicit operator Real(ushort value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="uint"/>.</summary>
    public static implicit operator Real(uint value) => Of(new Rational(value));

    /// <summary>Exact conversion from <see cref="ulong"/>.</summary>
    public static implicit operator Real(ulong value) => Of(new Rational(new BigInteger(value)));

    /// <summary>Exact conversion from <see cref="Int128"/>.</summary>
    public static implicit operator Real(Int128 value) => Of(new Rational((BigInteger)value));

    /// <summary>Exact conversion from <see cref="decimal"/> (the decimal value, e.g. <c>0.1m</c> is $1/10$).</summary>
    public static implicit operator Real(decimal value) => Of(Rational.FromDecimal(value));

    /// <summary>
    /// Exact conversion from <see cref="double"/>: the binary value of the double, so <c>(Real)0.1</c> is
    /// $3602879701896397/2^{55}$, not $1/10$. NaN and infinities throw <see cref="ArgumentException"/>.
    /// </summary>
    public static explicit operator Real(double value) => FromDoubleExact(value);

    /// <summary>The nearest <see cref="double"/> (rounded from a 64-bit enclosure).</summary>
    public static explicit operator double(Real value) => value.ToDouble();

    /// <summary>The exact rational value; throws <see cref="InvalidCastException"/> if the value is not stored as a rational.</summary>
    public static explicit operator Rational(Real value)
        => value is RationalReal r ? r.Q : throw new InvalidCastException("The real number is not an exact rational.");

    /// <summary>The integer value; throws <see cref="InvalidCastException"/> unless the value is an exact integer.</summary>
    public static explicit operator Integer(Real value)
        => value is RationalReal { Q.IsInteger: true } r ? (Integer)r.Q.Numerator : throw new InvalidCastException("The real number is not an exact integer.");

    /// <summary>The nearest <see cref="double"/> value.</summary>
    public double ToDouble()
    {
        if (this is RationalReal r)
        {
            return RationalToDouble(r.Q);
        }

        var iv = Enclose(100);
        return RationalToDouble((iv.Lo + iv.Hi) / 2);
    }

    // correctly rounded (half to even) conversion; ignores subnormal double rounding
    private static double RationalToDouble(Rational r)
    {
        if (r.IsZero)
        {
            return 0.0;
        }

        bool neg = r.Numerator.Sign < 0;
        var n = BigInteger.Abs(r.Numerator);
        var d = r.Denominator;
        int shift = 66 - (int)(n.GetBitLength() - d.GetBitLength());
        BigInteger q, rem;
        if (shift >= 0)
        {
            q = BigInteger.DivRem(n << shift, d, out rem);
        }
        else
        {
            q = BigInteger.DivRem(n, d << -shift, out rem);
        }

        if (!rem.IsZero)
        {
            q |= BigInteger.One; // sticky bit
        }

        int drop = (int)q.GetBitLength() - 53;
        var mant = (ulong)(q >> drop);
        var rest = q & ((BigInteger.One << drop) - 1);
        var half = BigInteger.One << (drop - 1);
        if (rest > half || (rest == half && (mant & 1) == 1))
        {
            mant++;
        }

        double v = Math.ScaleB((double)mant, drop - shift);
        return neg ? -v : v;
    }

    private static Real FromDoubleExact(double d)
    {
        if (!double.IsFinite(d))
        {
            throw new ArgumentException("NaN and infinity have no real value.", nameof(d));
        }

        if (d == 0)
        {
            return Zero;
        }

        long bits = BitConverter.DoubleToInt64Bits(d);
        bool neg = bits < 0;
        int exp = (int)((bits >> 52) & 0x7FF);
        long mant = bits & 0xFFFFFFFFFFFFFL;
        if (exp == 0)
        {
            exp++;
        }
        else
        {
            mant |= 1L << 52;
        }

        exp -= 1075;
        var m = new BigInteger(neg ? -mant : mant);
        return Of(exp >= 0 ? new Rational(m << exp) : new Rational(m, BigInteger.One << -exp));
    }

    #endregion

    #region Rounding

    /// <summary>$\lfloor x\rfloor$ as an exact integer (decided with the comparison semantics for non-exact values).</summary>
    public static Real Floor(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x is RationalReal r)
        {
            return Of(Rational.Floor(r.Q));
        }

        for (int bits = 32; ; bits = Math.Min(bits * 2, CutoffBits))
        {
            var iv = x.Enclose(bits);
            var lo = Rational.Floor(iv.Lo);
            var hi = Rational.Floor(iv.Hi);
            if (lo == hi)
            {
                return Of(lo);
            }

            if (hi - lo == Rational.One || bits >= CutoffBits)
            {
                return Of(CompareCore(x, Of(hi)) >= 0 ? hi : lo);
            }
        }
    }

    /// <summary>$\lfloor x\rfloor$ as an exact integer.</summary>
    public Real Floor() => Floor(this);

    /// <summary>$\lceil x\rceil$ as an exact integer.</summary>
    public static Real Ceiling(Real x) => Negate(Floor(Negate(x)));

    /// <summary>Rounds toward zero, as an exact integer.</summary>
    public static Real Truncate(Real x) => x.Sign < 0 ? Ceiling(x) : Floor(x);

    /// <summary>Rounds to the nearest integer, halves away from zero.</summary>
    public static Real Round(Real x) => x.Sign < 0 ? Negate(Floor(Negate(x) + Of(Rational.Half))) : Floor(x + Of(Rational.Half));

    #endregion

    #region Formatting

    /// <summary>
    /// The decimal expansion with <paramref name="digits"/> digits after the point, rounded to nearest. Rational values are
    /// rounded exactly; other values are rounded from an enclosure that is $10^{-\mathrm{digits}-10}$ wide, so the last digit
    /// is only wrong when the value lies within that distance of a rounding boundary.
    /// </summary>
    public string ToString(int digits)
    {
        if (digits < 0 || digits > RationalMath.MaxDigits - 20)
        {
            throw new ArgumentOutOfRangeException(nameof(digits));
        }

        Rational mid;
        if (this is RationalReal r)
        {
            mid = r.Q;
        }
        else
        {
            var iv = Enclose(BitsFor(digits + 12));
            mid = (iv.Lo + iv.Hi) / 2;
        }
        var scaled = mid * new Rational(BigInteger.Pow(10, digits));
        var n = Rational.Round(scaled, MidpointRounding.AwayFromZero).Numerator;
        var abs = BigInteger.Abs(n).ToString().PadLeft(digits + 1, '0');
        var s = digits == 0 ? abs : abs[..^digits] + "." + abs[^digits..];
        return n.Sign < 0 ? "-" + s : s;
    }

    /// <summary>The exact symbolic form, for example <c>2 * sqrt(2) + 1</c> or <c>pi</c>; see <see cref="ToExpression"/>.</summary>
    public override string ToString() => Symbolic(this, out _);

    /// <summary>
    /// <c>null</c>, <c>""</c> or <c>"G"</c>: symbolic (as <see cref="ToString()"/>); <c>"F20"</c>: 20 digits after the point
    /// (as <see cref="ToString(int)"/>).
    /// </summary>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        if (string.IsNullOrEmpty(format) || format is "G" or "g")
        {
            return ToString();
        }

        if ((format[0] is 'F' or 'f') && int.TryParse(format.AsSpan(1), out var d))
        {
            return ToString(d);
        }

        throw new FormatException($"Unknown format '{format}'. Use \"G\" or \"F<digits>\".");
    }

    /// <summary>LaTeX of the exact symbolic form, e.g. <c>2\sqrt{2} + 1</c>, <c>\pi</c>.</summary>
    public string ToLatex() => LatexFormatter.Format(ToExpression());

    #endregion
}
