using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberSystems.Conversion;

/// <summary>
/// A binary floating-point format: 1 sign bit, <see cref="ExponentBits"/> exponent bits and <see cref="MantissaBits"/> fraction bits.
/// A normal number has the value $(-1)^s \cdot (1 + f/2^{m}) \cdot 2^{e - b}$ with bias $b = 2^{k-1} - 1$; the biased exponent $0$ encodes
/// zero and the subnormal numbers $(-1)^s \cdot (f/2^m) \cdot 2^{1-b}$, the largest exponent encodes infinity and NaN.
/// </summary>
/// <param name="ExponentBits">Number of exponent bits $k$.</param>
/// <param name="MantissaBits">Number of fraction bits $m$ (the significand has $m + 1$ bits).</param>
public sealed record FloatFormat(int ExponentBits, int MantissaBits)
{
    /// <summary>IEEE 754 binary16 (half precision).</summary>
    public static FloatFormat Half { get; } = new(5, 10);
    /// <summary>IEEE 754 binary32 (<see cref="float"/>).</summary>
    public static FloatFormat Single { get; } = new(8, 23);
    /// <summary>IEEE 754 binary64 (<see cref="double"/>).</summary>
    public static FloatFormat Double { get; } = new(11, 52);
    /// <summary>Brain floating point (8 exponent bits, 7 fraction bits).</summary>
    public static FloatFormat BFloat16 { get; } = new(8, 7);

    /// <summary>Exponent bias $2^{k-1} - 1$.</summary>
    public int Bias => (1 << (ExponentBits - 1)) - 1;

    /// <summary>Largest unbiased exponent of a finite number.</summary>
    public int MaxExponent => Bias;

    /// <summary>Smallest unbiased exponent of a normal number, $1 - b$.</summary>
    public int MinExponent => 1 - Bias;

    /// <summary>Total number of bits, $1 + k + m$.</summary>
    public int TotalBits => 1 + ExponentBits + MantissaBits;

    /// <summary>Machine epsilon $2^{-m}$: the distance from 1 to the next larger number.</summary>
    public Rational Epsilon => Rational.Pow(new Rational(2), -MantissaBits);

    /// <summary>Unit roundoff $2^{-m-1}$: the largest relative error of round-to-nearest.</summary>
    public Rational UnitRoundoff => Rational.Pow(new Rational(2), -MantissaBits - 1);
}

/// <summary>
/// A number of a <see cref="FloatFormat"/>: sign, biased exponent and fraction bits, i.e. what is stored in a machine word.
/// The value is an exact <see cref="Rational"/> (<see cref="ToRational"/>); arithmetic computes the exact result and rounds it once to the
/// nearest representable number, ties to even, as IEEE 754 requires of $+ - \cdot /$.
/// </summary>
public readonly record struct MachineNumber
{
    /// <summary>The format.</summary>
    public FloatFormat Format { get; }
    /// <summary>The sign bit (also set for $-0$).</summary>
    public bool IsNegative { get; }
    /// <summary>The stored (biased) exponent.</summary>
    public int BiasedExponent { get; }
    /// <summary>The stored fraction (without the implicit leading 1).</summary>
    public BigInteger Fraction { get; }

    /// <summary>Creates a number from its three bit fields; throws if the exponent or fraction does not fit.</summary>
    public MachineNumber(FloatFormat format, bool isNegative, int biasedExponent, BigInteger fraction)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (biasedExponent < 0 || biasedExponent >= (1 << format.ExponentBits))
        {
            throw new ArgumentOutOfRangeException(nameof(biasedExponent));
        }

        if (fraction.Sign < 0 || fraction >= BigInteger.One << format.MantissaBits)
        {
            throw new ArgumentOutOfRangeException(nameof(fraction));
        }

        Format = format;
        IsNegative = isNegative;
        BiasedExponent = biasedExponent;
        Fraction = fraction;
    }

    private int MaxBiased => (1 << Format.ExponentBits) - 1;

    /// <summary>True for $\pm 0$.</summary>
    public bool IsZero => BiasedExponent == 0 && Fraction.IsZero;
    /// <summary>True for subnormal numbers (exponent field 0, fraction not 0).</summary>
    public bool IsSubnormal => BiasedExponent == 0 && !Fraction.IsZero;
    /// <summary>True for $\pm\infty$.</summary>
    public bool IsInfinity => BiasedExponent == MaxBiased && Fraction.IsZero;
    /// <summary>True for NaN.</summary>
    public bool IsNaN => BiasedExponent == MaxBiased && !Fraction.IsZero;
    /// <summary>True for zero, subnormal and normal numbers.</summary>
    public bool IsFinite => BiasedExponent != MaxBiased;

    /// <summary>The exact value; throws for infinity and NaN.</summary>
    public Rational ToRational()
    {
        if (!IsFinite)
        {
            throw new InvalidOperationException("Infinity and NaN have no rational value.");
        }

        BigInteger significand;
        int exponent;
        if (BiasedExponent == 0) { significand = Fraction; exponent = Format.MinExponent; }
        else { significand = (BigInteger.One << Format.MantissaBits) + Fraction; exponent = BiasedExponent - Format.Bias; }
        var value = new Rational(significand) * Rational.Pow(new Rational(2), exponent - Format.MantissaBits);
        return IsNegative ? -value : value;
    }

    /// <summary>The nearest <see cref="double"/> (infinities, NaN and signed zeros map to the double values).</summary>
    public double ToDouble() => IsNaN ? double.NaN
        : IsInfinity ? (IsNegative ? double.NegativeInfinity : double.PositiveInfinity)
        : IsZero ? (IsNegative ? -0.0 : 0.0)
        : ToRational().ToDouble();

    /// <summary>The bit pattern as <c>s eeee... ffff...</c> (sign, exponent, fraction).</summary>
    public string ToBitString()
    {
        string e = Convert.ToString(BiasedExponent, 2).PadLeft(Format.ExponentBits, '0');
        var f = new System.Text.StringBuilder();
        for (int i = Format.MantissaBits - 1; i >= 0; i--)
        {
            f.Append(((Fraction >> i) & 1).IsZero ? '0' : '1');
        }

        return $"{(IsNegative ? 1 : 0)} {e} {f}";
    }

    /// <inheritdoc/>
    public override string ToString() => IsNaN ? "NaN" : IsInfinity ? (IsNegative ? "-Infinity" : "Infinity") : ToRational().ToString("D", null);

    /// <summary>The infinity with the given sign.</summary>
    public static MachineNumber Infinity(FloatFormat format, bool negative = false) => new(format, negative, (1 << format.ExponentBits) - 1, BigInteger.Zero);

    /// <summary>The largest finite number of the format.</summary>
    public static MachineNumber MaxValue(FloatFormat format) => new(format, false, (1 << format.ExponentBits) - 2, (BigInteger.One << format.MantissaBits) - 1);

    /// <summary>The smallest positive normal number $2^{1-b}$.</summary>
    public static MachineNumber MinNormal(FloatFormat format) => new(format, false, 1, BigInteger.Zero);

    /// <summary>The smallest positive subnormal number $2^{1-b-m}$.</summary>
    public static MachineNumber MinSubnormal(FloatFormat format) => new(format, false, 0, BigInteger.One);

    /// <summary>The canonical quiet NaN of the format (fraction with only the highest bit set).</summary>
    public static MachineNumber NaN(FloatFormat format) => new(format, false, (1 << format.ExponentBits) - 1, BigInteger.One << (format.MantissaBits - 1));

    /// <summary>The zero with the given sign.</summary>
    public static MachineNumber Zero(FloatFormat format, bool negative = false) => new(format, negative, 0, BigInteger.Zero);

    /// <summary>Rounds an exact value to the nearest number of the format (ties to even); overflows to infinity, underflows through the subnormal numbers to zero.</summary>
    public static MachineNumber Round(Rational value, FloatFormat format) => Round(value, format, RoundingMode.NearestEven);

    /// <summary>
    /// Rounds an exact value to the format with the given rounding mode. Values beyond the largest finite number overflow to
    /// $\pm\infty$ or to $\pm$<see cref="MaxValue"/> (depending on the mode), tiny values pass through the subnormal numbers;
    /// a non-zero value that rounds to zero keeps its sign ($-0$ for negative values). The exact value $0$ gives $+0$.
    /// </summary>
    public static MachineNumber Round(Rational value, FloatFormat format, RoundingMode mode)
    {
        ArgumentNullException.ThrowIfNull(format);
        int m = format.MantissaBits;
        if (value.IsZero)
        {
            return Zero(format);
        }

        bool negative = value.IsNegative;
        var a = negative ? -value : value;

        // e = floor(log2 a)
        int e = (int)(a.Numerator.GetBitLength() - a.Denominator.GetBitLength());
        if (a < Pow2(e))
        {
            e--;
        }

        if (e < format.MinExponent)
        {
            e = format.MinExponent;      // subnormal range uses the smallest exponent
        }

        // significand in units of 2^(e-m), rounded according to the mode
        var scaled = a / Pow2(e - m);
        var floor = BigInteger.DivRem(scaled.Numerator, scaled.Denominator, out var rem);
        if (!rem.IsZero)
        {
            var twice = rem * 2;
            bool up = mode switch
            {
                RoundingMode.NearestEven => twice > scaled.Denominator || (twice == scaled.Denominator && !floor.IsEven),
                RoundingMode.NearestAway => twice >= scaled.Denominator,
                RoundingMode.TowardZero => false,
                RoundingMode.TowardPositive => !negative,
                RoundingMode.TowardNegative => negative,
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
            if (up)
            {
                floor += 1;
            }
        }

        if (floor >> (m + 1) != 0) { floor >>= 1; e++; }          // rounding carried into the next binade
        if (e > format.MaxExponent)
        {
            // overflow: infinity, unless the mode rounds toward zero for this sign
            bool toMax = mode == RoundingMode.TowardZero
                || (mode == RoundingMode.TowardPositive && negative)
                || (mode == RoundingMode.TowardNegative && !negative);
            var max = MaxValue(format);
            return toMax ? (negative ? -max : max) : Infinity(format, negative);
        }

        if (floor >> m == 0)
        {
            return new MachineNumber(format, negative, 0, floor);       // subnormal or zero
        }

        return new MachineNumber(format, negative, e + format.Bias, floor - (BigInteger.One << m));
    }

    /// <summary>The number with the sign bit flipped (exact, also for zeros, infinities and NaN).</summary>
    public static MachineNumber operator -(MachineNumber a) => new(a.Format, !a.IsNegative, a.BiasedExponent, a.Fraction);

    /// <summary>The absolute value (sign bit cleared).</summary>
    public static MachineNumber Abs(MachineNumber a) => new(a.Format, false, a.BiasedExponent, a.Fraction);

    /// <summary>Rounds a <see cref="double"/> to the format (exact for <see cref="FloatFormat.Double"/>).</summary>
    public static MachineNumber FromDouble(double value, FloatFormat format)
    {
        if (double.IsNaN(value))
        {
            return new MachineNumber(format, false, (1 << format.ExponentBits) - 1, BigInteger.One << (format.MantissaBits - 1));
        }

        if (double.IsInfinity(value))
        {
            return Infinity(format, value < 0);
        }

        var result = Round(ExactRational(value), format);
        return value == 0 && double.IsNegative(value) ? new MachineNumber(format, true, 0, BigInteger.Zero) : result;
    }

    private static Rational Pow2(int exponent) => Rational.Pow(new Rational(2), exponent);

    private static Rational ExactRational(double value)
    {
        long bits = BitConverter.DoubleToInt64Bits(value);
        bool negative = bits < 0;
        int exponent = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exponent == 0)
        {
            exponent++;
        }
        else
        {
            mantissa |= 1L << 52;
        }

        exponent -= 1075;
        BigInteger num = mantissa;
        BigInteger den = BigInteger.One;
        if (exponent > 0)
        {
            num <<= exponent;
        }
        else
        {
            den <<= -exponent;
        }

        return new Rational(negative ? -num : num, den);
    }

    private static FloatFormat SameFormat(MachineNumber a, MachineNumber b)
    {
        if (!a.Format.Equals(b.Format))
        {
            throw new InvalidOperationException("Operands must have the same format.");
        }

        return a.Format;
    }

    // An exact zero result of a sum: the sum of two zeros of the same sign keeps that sign (x + x = x); every other exact zero
    // sum is +0, or -0 when rounding toward -infinity.
    internal static bool ZeroSumIsNegative(bool sameSignZeros, bool zerosNegative, RoundingMode mode) =>
        sameSignZeros ? zerosNegative : mode == RoundingMode.TowardNegative;

    private static MachineNumber ZeroSum(FloatFormat format, bool sameSignZeros, bool zerosNegative, RoundingMode mode) =>
        Zero(format, ZeroSumIsNegative(sameSignZeros, zerosNegative, mode));

    // Rounds a non-zero exact result, or returns the given signed zero for an exact zero.
    private static MachineNumber RoundResult(Rational exact, FloatFormat format, RoundingMode mode, MachineNumber zero) =>
        exact.IsZero ? zero : Round(exact, format, mode);

    /// <summary>
    /// Correctly rounded sum $a + b$ (IEEE 754 addition): NaN if an operand is NaN or for $\infty + (-\infty)$, otherwise
    /// $\pm\infty$ if an operand is infinite; the sum of two zeros of the same sign keeps that sign, every other exact zero sum is
    /// $+0$ ($-0$ when rounding toward $-\infty$).
    /// </summary>
    public static MachineNumber Add(MachineNumber a, MachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (a.IsNaN || b.IsNaN)
        {
            return NaN(format);
        }

        if (a.IsInfinity || b.IsInfinity)
        {
            if (a.IsInfinity && b.IsInfinity && a.IsNegative != b.IsNegative)
            {
                return NaN(format);
            }

            return a.IsInfinity ? a : b;
        }
        var exact = a.ToRational() + b.ToRational();
        return RoundResult(exact, format, mode, ZeroSum(format, a.IsZero && b.IsZero && a.IsNegative == b.IsNegative, a.IsNegative, mode));
    }

    /// <summary>Correctly rounded difference $a - b = a + (-b)$.</summary>
    public static MachineNumber Subtract(MachineNumber a, MachineNumber b, RoundingMode mode = RoundingMode.NearestEven) =>
        Add(a, b.IsNaN ? b : -b, mode);

    /// <summary>
    /// Correctly rounded product: NaN for a NaN operand and for $0 \cdot \infty$; the sign of infinite and zero results is the
    /// exclusive or of the operand signs.
    /// </summary>
    public static MachineNumber Multiply(MachineNumber a, MachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (a.IsNaN || b.IsNaN)
        {
            return NaN(format);
        }

        bool sign = a.IsNegative != b.IsNegative;
        if (a.IsInfinity || b.IsInfinity)
        {
            return a.IsZero || b.IsZero ? NaN(format) : Infinity(format, sign);
        }

        return RoundResult(a.ToRational() * b.ToRational(), format, mode, Zero(format, sign));
    }

    /// <summary>
    /// Correctly rounded quotient: NaN for a NaN operand, $0/0$ and $\infty/\infty$; $x / 0 = \pm\infty$ for $x \ne 0$ (division by
    /// zero) and $x / \infty = \pm 0$, with the exclusive or of the operand signs.
    /// </summary>
    public static MachineNumber Divide(MachineNumber a, MachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (a.IsNaN || b.IsNaN)
        {
            return NaN(format);
        }

        bool sign = a.IsNegative != b.IsNegative;
        if (a.IsInfinity)
        {
            return b.IsInfinity ? NaN(format) : Infinity(format, sign);
        }

        if (b.IsInfinity)
        {
            return Zero(format, sign);
        }

        if (b.IsZero)
        {
            return a.IsZero ? NaN(format) : Infinity(format, sign);
        }

        return RoundResult(a.ToRational() / b.ToRational(), format, mode, Zero(format, sign));
    }

    /// <summary>
    /// Fused multiply-add $a \cdot b + c$ with a single rounding of the exact result. NaN for NaN operands, for $0 \cdot \infty$ and for
    /// $\infty - \infty$; an exact zero result follows the rule of the sum $(a b) + c$, the sign of a zero product being the exclusive or.
    /// </summary>
    public static MachineNumber FusedMultiplyAdd(MachineNumber a, MachineNumber b, MachineNumber c, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        SameFormat(a, c);
        if (a.IsNaN || b.IsNaN || c.IsNaN)
        {
            return NaN(format);
        }

        bool productSign = a.IsNegative != b.IsNegative;
        if (a.IsInfinity || b.IsInfinity)
        {
            if (a.IsZero || b.IsZero)
            {
                return NaN(format);
            }

            if (c.IsInfinity && c.IsNegative != productSign)
            {
                return NaN(format);
            }

            return Infinity(format, productSign);
        }
        if (c.IsInfinity)
        {
            return c;
        }

        var product = a.ToRational() * b.ToRational();
        var exact = product + c.ToRational();
        bool sameSignZeros = product.IsZero && c.IsZero && productSign == c.IsNegative;
        return RoundResult(exact, format, mode, ZeroSum(format, sameSignZeros, productSign, mode));
    }

    /// <summary>
    /// Correctly rounded square root: $\sqrt{\pm 0} = \pm 0$, $\sqrt{+\infty} = +\infty$, NaN for negative operands and NaN.
    /// </summary>
    /// <remarks>
    /// With $a = N / 4^{k}$ for an integer $N$ and $S = \lfloor \sqrt{N} \rfloor$, $\sqrt a$ lies in $[S/2^k, (S+1)/2^k)$. The square
    /// root of a binary fraction is either a binary fraction ($S^2 = N$: exact) or irrational. $k$ is chosen so that the grid
    /// $2^{-k}$ is finer than the grid of the representable numbers and their midpoints at the exponent of the result; then no
    /// rounding boundary lies strictly between $S/2^k$ and $(S+1)/2^k$, and $(2S + 1)/2^{k+1}$ rounds like $\sqrt a$.
    /// </remarks>
    public static MachineNumber Sqrt(MachineNumber a, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = a.Format;
        if (a.IsNaN)
        {
            return NaN(format);
        }

        if (a.IsZero)
        {
            return a;
        }

        if (a.IsNegative)
        {
            return NaN(format);
        }

        if (a.IsInfinity)
        {
            return a;
        }

        var x = a.ToRational();
        // e: a lower bound of the exponent of the result; the boundaries lie on the grid 2^(max(e, MinExponent) - m - 1)
        int log2 = (int)(x.Numerator.GetBitLength() - x.Denominator.GetBitLength()) - 1;
        int e = Math.Max((int)Math.Floor((log2 - 1) / 2.0) - 1, format.MinExponent);
        int k = Math.Max(0, format.MantissaBits + 2 - e);
        var n = x * Pow2(2 * k);
        if (!n.Denominator.IsOne)
        {
            // x has more fraction bits than 2k: refine the grid until N = x 4^k is an integer
            k += (int)n.Denominator.GetBitLength();
            n = x * Pow2(2 * k);
        }
        var s = RationalMath.IntegerSqrt(n.Numerator);
        var value = s * s == n.Numerator
            ? new Rational(s) / Pow2(k)
            : new Rational(2 * s + 1) / Pow2(k + 1);
        return Round(value, format, mode);
    }

    /// <summary>
    /// IEEE 754 remainder $r = a - b\,n$ with $n$ the integer nearest to $a/b$ (ties to the even $n$); always exact, so no rounding
    /// mode is involved. $|r| \le |b|/2$; a zero remainder has the sign of $a$. NaN for a NaN operand, infinite $a$ or $b = 0$;
    /// $r = a$ for finite $a$ and infinite $b$.
    /// </summary>
    public static MachineNumber Remainder(MachineNumber a, MachineNumber b)
    {
        var format = SameFormat(a, b);
        if (a.IsNaN || b.IsNaN || a.IsInfinity || b.IsZero)
        {
            return NaN(format);
        }

        if (b.IsInfinity)
        {
            return a;
        }

        var x = a.ToRational();
        var y = b.ToRational();
        var n = RoundToInteger(x / y, RoundingMode.NearestEven);
        var r = x - y * n;
        // r is a multiple of the spacing of the smaller operand and |r| <= |b|/2, hence representable: the rounding is exact
        return r.IsZero ? Zero(format, a.IsNegative) : Round(r, format);
    }

    /// <summary>
    /// IEEE 754 <c>roundToIntegral</c>: the integer nearest to $a$ in the given rounding direction, in the same format. Zeros,
    /// infinities and integers are returned unchanged, NaN stays NaN, and a result zero keeps the sign of $a$ ($-0.3 \to -0$).
    /// </summary>
    public static MachineNumber RoundToIntegral(MachineNumber a, RoundingMode mode = RoundingMode.NearestEven)
    {
        if (a.IsNaN)
        {
            return NaN(a.Format);
        }

        if (a.IsInfinity || a.IsZero)
        {
            return a;
        }

        var n = RoundToInteger(a.ToRational(), mode);
        // |n| <= |a| + 1 and an integer below 2^(m+1) or a multiple of the spacing is representable: the rounding is exact
        return n.IsZero ? Zero(a.Format, a.IsNegative) : Round(new Rational(n), a.Format);
    }

    /// <summary>
    /// IEEE 754 <c>convertToInteger</c>: the integer nearest to $a$ in the given rounding direction, or <c>null</c> for NaN and
    /// infinities (the invalid-operation case). The result is an arbitrary-size integer; narrowing to a fixed width is the
    /// caller's range check.
    /// </summary>
    public static BigInteger? ConvertToInteger(MachineNumber a, RoundingMode mode = RoundingMode.NearestEven) =>
        a.IsNaN || a.IsInfinity ? null : RoundToInteger(a.ToRational(), mode);

    /// <summary>Rounds an exact rational to an integer in one of the IEEE 754 rounding directions.</summary>
    internal static BigInteger RoundToInteger(Rational x, RoundingMode mode)
    {
        var floor = Rational.Floor(x).Numerator;
        var frac = x - new Rational(floor);
        if (frac.IsZero)
        {
            return floor;
        }

        var half = new Rational(1, 2);
        return mode switch
        {
            RoundingMode.TowardNegative => floor,
            RoundingMode.TowardPositive => floor + 1,
            RoundingMode.TowardZero => x.IsNegative ? floor + 1 : floor,
            RoundingMode.NearestAway => frac < half ? floor : frac > half ? floor + 1 : x.IsNegative ? floor : floor + 1,
            _ => frac < half ? floor : frac > half ? floor + 1 : floor.IsEven ? floor : floor + 1,
        };
    }

    /// <summary>Correctly rounded sum (nearest, ties to even).</summary>
    public static MachineNumber operator +(MachineNumber a, MachineNumber b) => Add(a, b);
    /// <summary>Correctly rounded difference (nearest, ties to even).</summary>
    public static MachineNumber operator -(MachineNumber a, MachineNumber b) => Subtract(a, b);
    /// <summary>Correctly rounded product (nearest, ties to even).</summary>
    public static MachineNumber operator *(MachineNumber a, MachineNumber b) => Multiply(a, b);
    /// <summary>Correctly rounded quotient (nearest, ties to even); $x/0 = \pm\infty$ for $x \ne 0$, $0/0$ is NaN.</summary>
    public static MachineNumber operator /(MachineNumber a, MachineNumber b) => Divide(a, b);
}

/// <summary>The rounding-direction attributes of IEEE 754.</summary>
public enum RoundingMode
{
    /// <summary>To the nearest representable number, ties to the one with an even last bit (the default).</summary>
    NearestEven,
    /// <summary>To the nearest representable number, ties away from zero.</summary>
    NearestAway,
    /// <summary>Toward zero (truncation).</summary>
    TowardZero,
    /// <summary>Toward $+\infty$ (rounding up).</summary>
    TowardPositive,
    /// <summary>Toward $-\infty$ (rounding down).</summary>
    TowardNegative,
}
