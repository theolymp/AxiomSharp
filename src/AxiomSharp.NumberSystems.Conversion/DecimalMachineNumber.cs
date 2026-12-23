using System.Globalization;

namespace AxiomSharp.NumberSystems.Conversion;

/// <summary>
/// An IEEE 754 decimal interchange format of $k$ bits ($k$ a multiple of 32): a finite number is $(-1)^s \cdot c \cdot 10^{q}$ with an
/// integer coefficient $0 \le c &lt; 10^p$ and a quantum exponent $q_{\min} \le q \le q_{\max}$. The precision is $p = 9k/32 - 2$, the
/// exponent continuation field has $w = k/16 + 4$ bits, $e_{\max} = 3 \cdot 2^{w-1}$, $e_{\min} = 1 - e_{\max}$,
/// $q_{\min} = e_{\min} - p + 1$, $q_{\max} = e_{\max} - p + 1$ and the stored (biased) exponent is $E = q + b$ with the bias
/// $b = e_{\max} + p - 2$.
/// </summary>
/// <remarks>
/// <see cref="decimal"/> (<c>System.Decimal</c>) is not one of these formats: it has a 96-bit binary coefficient and a scale
/// $0 \dots 28$ (a fixed decimal exponent range $10^{-28} \dots 10^0$), no infinities, NaN or subnormal numbers.
/// </remarks>
public sealed record DecimalFloatFormat
{
    /// <summary>IEEE 754 decimal32 ($p = 7$, $e_{\max} = 96$).</summary>
    public static DecimalFloatFormat Decimal32 { get; } = new(32);
    /// <summary>IEEE 754 decimal64 ($p = 16$, $e_{\max} = 384$).</summary>
    public static DecimalFloatFormat Decimal64 { get; } = new(64);
    /// <summary>IEEE 754 decimal128 ($p = 34$, $e_{\max} = 6144$).</summary>
    public static DecimalFloatFormat Decimal128 { get; } = new(128);

    /// <summary>Creates the interchange format of the given width; throws unless it is a multiple of 32 from 32 to 256.</summary>
    public DecimalFloatFormat(int totalBits)
    {
        if (totalBits < 32 || totalBits > 256 || totalBits % 32 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalBits));
        }

        TotalBits = totalBits;
        Precision = 9 * totalBits / 32 - 2;
        ExponentContinuationBits = totalBits / 16 + 4;
        TrailingSignificandBits = 15 * totalBits / 16 - 10;
        Emax = 3 << (ExponentContinuationBits - 1);
        CoefficientLimit = BigInteger.Pow(10, Precision);
    }

    /// <summary>Total number of bits $k$.</summary>
    public int TotalBits { get; }
    /// <summary>Precision $p$ in decimal digits.</summary>
    public int Precision { get; }
    /// <summary>Width $w$ of the exponent continuation field (the biased exponent has $w + 2$ bits).</summary>
    public int ExponentContinuationBits { get; }
    /// <summary>Width $t$ of the trailing significand field, $t = 15k/16 - 10$.</summary>
    public int TrailingSignificandBits { get; }
    /// <summary>Largest exponent $e_{\max}$ of a number written as $d_0.d_1\dots d_{p-1} \cdot 10^{e}$.</summary>
    public int Emax { get; }
    /// <summary>$10^p$: every coefficient is smaller.</summary>
    public BigInteger CoefficientLimit { get; }

    /// <summary>Smallest exponent of a normal number, $e_{\min} = 1 - e_{\max}$.</summary>
    public int Emin => 1 - Emax;
    /// <summary>Exponent bias $b = e_{\max} + p - 2$.</summary>
    public int Bias => Emax + Precision - 2;
    /// <summary>Smallest quantum exponent $q_{\min} = e_{\min} - p + 1 = -b$.</summary>
    public int MinQuantum => Emin - Precision + 1;
    /// <summary>Largest quantum exponent $q_{\max} = e_{\max} - p + 1$.</summary>
    public int MaxQuantum => Emax - Precision + 1;
    /// <summary>Largest biased exponent $3 \cdot 2^w - 1 = q_{\max} + b$.</summary>
    public int MaxBiasedExponent => 3 * (1 << ExponentContinuationBits) - 1;
    /// <summary>Machine epsilon $10^{1-p}$: the distance from 1 to the next larger number.</summary>
    public Rational Epsilon => Rational.Pow(new Rational(10), 1 - Precision);
    /// <summary>Unit roundoff $\tfrac12 10^{1-p}$: the largest relative error of round-to-nearest.</summary>
    public Rational UnitRoundoff => Epsilon / 2;
}

/// <summary>
/// A number of a <see cref="DecimalFloatFormat"/>: sign, integer coefficient $c$ and quantum exponent $q$ (value $(-1)^s c\,10^q$),
/// or $\pm\infty$, a quiet or a signalling NaN with a payload. Unlike binary formats a value has several representations (its
/// <em>cohort</em>, e.g. $1.0 = 10 \cdot 10^{-1}$ and $1.00 = 100 \cdot 10^{-2}$); equality of the struct compares the
/// representation, <see cref="ToRational"/> the value. Arithmetic computes the exact result and rounds it once; an exact result
/// takes the member of its cohort whose exponent is closest to the IEEE 754 preferred exponent.
/// </summary>
public readonly record struct DecimalMachineNumber
{
    private enum NumberKind : byte { Finite, Infinity, QuietNaN, SignalingNaN }

    private readonly NumberKind kind;

    /// <summary>The format.</summary>
    public DecimalFloatFormat Format { get; }
    /// <summary>The sign bit (also set for $-0$).</summary>
    public bool IsNegative { get; }
    /// <summary>The coefficient $c$ ($0 \le c &lt; 10^p$); for NaN the payload ($&lt; 10^{p-1}$); 0 for infinities.</summary>
    public BigInteger Coefficient { get; }
    /// <summary>The quantum exponent $q$ (0 for infinities and NaN).</summary>
    public int Exponent { get; }

    /// <summary>Creates the finite number $(-1)^s c\,10^q$; throws if $c$ or $q$ is out of range.</summary>
    public DecimalMachineNumber(DecimalFloatFormat format, bool isNegative, BigInteger coefficient, int exponent)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (coefficient.Sign < 0 || coefficient >= format.CoefficientLimit)
        {
            throw new ArgumentOutOfRangeException(nameof(coefficient));
        }

        if (exponent < format.MinQuantum || exponent > format.MaxQuantum)
        {
            throw new ArgumentOutOfRangeException(nameof(exponent));
        }

        Format = format;
        IsNegative = isNegative;
        Coefficient = coefficient;
        Exponent = exponent;
        kind = NumberKind.Finite;
    }

    private DecimalMachineNumber(DecimalFloatFormat format, bool isNegative, BigInteger coefficient, NumberKind kind)
    {
        Format = format;
        IsNegative = isNegative;
        Coefficient = coefficient;
        Exponent = 0;
        this.kind = kind;
    }

    /// <summary>True for zeros, subnormal and normal numbers.</summary>
    public bool IsFinite => kind == NumberKind.Finite;
    /// <summary>True for $\pm\infty$.</summary>
    public bool IsInfinity => kind == NumberKind.Infinity;
    /// <summary>True for quiet and signalling NaN.</summary>
    public bool IsNaN => kind is NumberKind.QuietNaN or NumberKind.SignalingNaN;
    /// <summary>True for a signalling NaN.</summary>
    public bool IsSignalingNaN => kind == NumberKind.SignalingNaN;
    /// <summary>True for $\pm 0$ (with any exponent).</summary>
    public bool IsZero => IsFinite && Coefficient.IsZero;
    /// <summary>True for non-zero numbers below $10^{e_{\min}}$ in magnitude.</summary>
    public bool IsSubnormal => IsFinite && !Coefficient.IsZero && AdjustedExponent < Format.Emin;
    /// <summary>The exponent of the leading digit, $q + (\text{number of digits of } c) - 1$ ($q$ for zero).</summary>
    public int AdjustedExponent => Coefficient.IsZero ? Exponent : Exponent + DigitCount(Coefficient) - 1;

    /// <summary>The exact value; throws for infinity and NaN.</summary>
    public Rational ToRational()
    {
        if (!IsFinite)
        {
            throw new InvalidOperationException("Infinity and NaN have no rational value.");
        }

        var value = new Rational(Coefficient) * Pow10(Exponent);
        return IsNegative ? -value : value;
    }

    /// <summary>The nearest <see cref="double"/> (infinities, NaN and signed zeros map to the double values).</summary>
    public double ToDouble() => ToMachineNumber(FloatFormat.Double).ToDouble();

    /// <summary>
    /// The decimal string of the representation (IEEE 754 / general decimal arithmetic "to-scientific-string"): plain notation
    /// with $-q$ fraction digits when $q \le 0$ and the adjusted exponent is at least $-6$ (so the trailing zeros of the cohort
    /// show: <c>1.20</c>), otherwise <c>d.dddE±n</c>; <c>Infinity</c>, <c>NaN</c>, <c>sNaN</c> (followed by a non-zero payload).
    /// </summary>
    public override string ToString()
    {
        string sign = IsNegative ? "-" : "";
        if (IsNaN)
        {
            return sign + (IsSignalingNaN ? "sNaN" : "NaN") + (Coefficient.IsZero ? "" : Coefficient.ToString(CultureInfo.InvariantCulture));
        }

        if (IsInfinity)
        {
            return sign + "Infinity";
        }

        string digits = Coefficient.ToString(CultureInfo.InvariantCulture);
        int adjusted = Exponent + digits.Length - 1;
        if (Exponent <= 0 && adjusted >= -6)
        {
            if (Exponent == 0)
            {
                return sign + digits;
            }

            int n = -Exponent;
            return digits.Length > n
                ? sign + digits[..^n] + "." + digits[^n..]
                : sign + "0." + new string('0', n - digits.Length) + digits;
        }
        string mantissa = digits.Length > 1 ? digits[..1] + "." + digits[1..] : digits;
        return sign + mantissa + "E" + (adjusted >= 0 ? "+" : "-") + Math.Abs(adjusted).ToString(CultureInfo.InvariantCulture);
    }

    // ---------------------------------------------------------------- special values

    /// <summary>The infinity with the given sign.</summary>
    public static DecimalMachineNumber Infinity(DecimalFloatFormat format, bool negative = false) =>
        new(format ?? throw new ArgumentNullException(nameof(format)), negative, BigInteger.Zero, NumberKind.Infinity);

    /// <summary>A quiet or signalling NaN with a payload $0 \le \text{payload} &lt; 10^{p-1}$.</summary>
    public static DecimalMachineNumber NaN(DecimalFloatFormat format, bool signaling = false, BigInteger payload = default, bool negative = false)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (payload.Sign < 0 || payload >= format.CoefficientLimit / 10)
        {
            throw new ArgumentOutOfRangeException(nameof(payload));
        }

        return new(format, negative, payload, signaling ? NumberKind.SignalingNaN : NumberKind.QuietNaN);
    }

    /// <summary>The zero with the given sign and exponent (clamped to the exponent range).</summary>
    public static DecimalMachineNumber Zero(DecimalFloatFormat format, bool negative = false, int exponent = 0)
    {
        ArgumentNullException.ThrowIfNull(format);
        return new(format, negative, BigInteger.Zero, Math.Clamp(exponent, format.MinQuantum, format.MaxQuantum));
    }

    /// <summary>The largest finite number $(10^p - 1) \cdot 10^{q_{\max}}$.</summary>
    public static DecimalMachineNumber MaxValue(DecimalFloatFormat format) => new(format, false, format.CoefficientLimit - 1, format.MaxQuantum);

    /// <summary>The smallest positive normal number $10^{e_{\min}}$ (as $10^{p-1} \cdot 10^{q_{\min}}$).</summary>
    public static DecimalMachineNumber MinNormal(DecimalFloatFormat format) => new(format, false, format.CoefficientLimit / 10, format.MinQuantum);

    /// <summary>The smallest positive subnormal number $10^{q_{\min}}$.</summary>
    public static DecimalMachineNumber MinSubnormal(DecimalFloatFormat format) => new(format, false, BigInteger.One, format.MinQuantum);

    /// <summary>The number with the sign bit flipped (exact, also for zeros, infinities and NaN).</summary>
    public static DecimalMachineNumber operator -(DecimalMachineNumber a) => a.WithSign(!a.IsNegative);

    /// <summary>The absolute value (sign bit cleared).</summary>
    public static DecimalMachineNumber Abs(DecimalMachineNumber a) => a.WithSign(false);

    private DecimalMachineNumber WithSign(bool negative) =>
        IsFinite ? new(Format, negative, Coefficient, Exponent) : new(Format, negative, Coefficient, kind);

    private DecimalMachineNumber Quiet() => new(Format, IsNegative, Coefficient, NumberKind.QuietNaN);

    // ---------------------------------------------------------------- rounding and conversions

    /// <summary>
    /// Rounds an exact value to the format. An inexact result has $p$ digits (or is subnormal); an exact result is the member of its
    /// cohort with the exponent closest to <paramref name="preferredExponent"/>. Values beyond the largest finite number overflow to
    /// $\pm\infty$ or $\pm$<see cref="MaxValue"/> (depending on the mode), tiny values pass through the subnormal numbers, and a
    /// non-zero value that rounds to zero keeps its sign (exponent $q_{\min}$). The exact value $0$ gives $+0$.
    /// </summary>
    public static DecimalMachineNumber Round(Rational value, DecimalFloatFormat format, RoundingMode mode = RoundingMode.NearestEven, int preferredExponent = 0)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (value.IsZero)
        {
            return Zero(format, false, preferredExponent);
        }

        bool negative = value.IsNegative;
        var a = negative ? -value : value;
        int p = format.Precision;

        // q: the smallest exponent with at most p digits (at least q_min: subnormal range)
        int q = Math.Max(FloorLog10(a) - p + 1, format.MinQuantum);
        var scaled = a / Pow10(q);
        var c = BigInteger.DivRem(scaled.Numerator, scaled.Denominator, out var rem);
        bool exact = rem.IsZero;
        if (!exact)
        {
            var twice = rem * 2;
            bool up = mode switch
            {
                RoundingMode.NearestEven => twice > scaled.Denominator || (twice == scaled.Denominator && !c.IsEven),
                RoundingMode.NearestAway => twice >= scaled.Denominator,
                RoundingMode.TowardZero => false,
                RoundingMode.TowardPositive => !negative,
                RoundingMode.TowardNegative => negative,
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
            if (up)
            {
                c += 1;
            }
        }
        if (c == format.CoefficientLimit) { c /= 10; q++; }       // rounding carried into the next decade

        if (q > format.MaxQuantum)
        {
            bool toMax = mode == RoundingMode.TowardZero
                || (mode == RoundingMode.TowardPositive && negative)
                || (mode == RoundingMode.TowardNegative && !negative);
            return toMax ? MaxValue(format).WithSign(negative) : Infinity(format, negative);
        }

        if (exact)
        {
            // move within the cohort toward the preferred exponent
            while (q < preferredExponent && q < format.MaxQuantum && (c % 10).IsZero) { c /= 10; q++; }
            while (q > preferredExponent && q > format.MinQuantum && c * 10 < format.CoefficientLimit) { c *= 10; q--; }
        }
        return new DecimalMachineNumber(format, negative, c, q);
    }

    /// <summary>
    /// Parses a decimal string (<c>[±]digits[.digits][E[±]n]</c>, <c>Infinity</c>/<c>Inf</c>, <c>NaN</c>, <c>sNaN</c> with an optional
    /// payload, case-insensitive). The exponent of the text is kept if the value is representable with it (<c>"1.20"</c> is
    /// $120 \cdot 10^{-2}$), otherwise the value is rounded with the given mode.
    /// </summary>
    public static DecimalMachineNumber Parse(string text, DecimalFloatFormat format, RoundingMode mode = RoundingMode.NearestEven)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(format);
        var m = Regex.Match(text.Trim(), @"^(?<sign>[+-]?)(?:(?<inf>inf(?:inity)?)|(?<nan>s?nan)(?<payload>\d*)|(?<int>\d*)(?:\.(?<frac>\d*))?(?:e(?<exp>[+-]?\d+))?)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!m.Success)
        {
            throw new FormatException($"'{text}' is not a decimal number.");
        }

        bool negative = m.Groups["sign"].Value == "-";
        if (m.Groups["inf"].Success)
        {
            return Infinity(format, negative);
        }

        if (m.Groups["nan"].Success)
        {
            var payload = m.Groups["payload"].Value.Length == 0 ? BigInteger.Zero : BigInteger.Parse(m.Groups["payload"].Value, CultureInfo.InvariantCulture);
            if (payload >= format.CoefficientLimit / 10)
            {
                payload = BigInteger.Zero;
            }

            return NaN(format, m.Groups["nan"].Value.Length == 4, payload, negative);
        }
        string intPart = m.Groups["int"].Value, frac = m.Groups["frac"].Value;
        if (intPart.Length + frac.Length == 0)
        {
            throw new FormatException($"'{text}' has no digits.");
        }

        var coefficient = BigInteger.Parse("0" + intPart + frac, CultureInfo.InvariantCulture);
        long exponent = (m.Groups["exp"].Success ? long.Parse(m.Groups["exp"].Value, CultureInfo.InvariantCulture) : 0) - frac.Length;
        if (coefficient.IsZero)
        {
            return Zero(format, negative, (int)Math.Clamp(exponent, format.MinQuantum, format.MaxQuantum));
        }

        long adjusted = exponent + DigitCount(coefficient) - 1;
        // far outside the range: an equivalent representative avoids huge powers of ten (beyond 10^(emax+1) every mode overflows
        // the same way, below 10^(qmin-1) every mode rounds the same way)
        if (adjusted > format.Emax + 1) { coefficient = BigInteger.One; exponent = format.Emax + 1; }
        else if (adjusted < format.MinQuantum - 2) { coefficient = BigInteger.One; exponent = format.MinQuantum - 2; }
        int q = (int)exponent;
        var value = new Rational(coefficient) * Pow10(q);
        return Round(negative ? -value : value, format, mode, q);
    }

    /// <summary>Converts a binary machine number to the decimal format, correctly rounded (exact values take exponent 0 if possible).</summary>
    public static DecimalMachineNumber FromMachineNumber(MachineNumber value, DecimalFloatFormat format, RoundingMode mode = RoundingMode.NearestEven)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (value.IsNaN)
        {
            return NaN(format);
        }

        if (value.IsInfinity)
        {
            return Infinity(format, value.IsNegative);
        }

        if (value.IsZero)
        {
            return Zero(format, value.IsNegative);
        }

        return Round(value.ToRational(), format, mode);
    }

    /// <summary>Converts a <see cref="double"/> (its exact binary value) to the decimal format, correctly rounded.</summary>
    public static DecimalMachineNumber FromDouble(double value, DecimalFloatFormat format, RoundingMode mode = RoundingMode.NearestEven) =>
        FromMachineNumber(MachineNumber.FromDouble(value, FloatFormat.Double), format, mode);

    /// <summary>Converts to a binary format, correctly rounded; signed zeros and infinities are kept, NaN becomes the quiet NaN.</summary>
    public MachineNumber ToMachineNumber(FloatFormat format, RoundingMode mode = RoundingMode.NearestEven)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (IsNaN)
        {
            return MachineNumber.NaN(format);
        }

        if (IsInfinity)
        {
            return MachineNumber.Infinity(format, IsNegative);
        }

        if (IsZero)
        {
            return MachineNumber.Zero(format, IsNegative);
        }

        return MachineNumber.Round(ToRational(), format, mode);
    }

    /// <summary>
    /// Converts to another decimal format, correctly rounded, keeping the exponent where the value is representable with it.
    /// A NaN becomes quiet and keeps its payload if it fits.
    /// </summary>
    public DecimalMachineNumber ToFormat(DecimalFloatFormat format, RoundingMode mode = RoundingMode.NearestEven)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (IsNaN)
        {
            return NaN(format, false, Coefficient < format.CoefficientLimit / 10 ? Coefficient : BigInteger.Zero, IsNegative);
        }

        if (IsInfinity)
        {
            return Infinity(format, IsNegative);
        }

        if (IsZero)
        {
            return Zero(format, IsNegative, Exponent);
        }

        return Round(ToRational(), format, mode, Exponent);
    }

    // ---------------------------------------------------------------- encodings

    /// <summary>
    /// The binary integer decimal (BID) encoding as a $k$-bit unsigned integer: sign bit, then either the biased exponent $E$
    /// ($w+2$ bits) and the coefficient in $t+3$ bits (if $c &lt; 2^{t+3}$), or <c>11</c>, $E$ and the low $t+1$ bits of
    /// $c = 100_2 \cdot 2^{t+1} + \text{low bits}$. $\infty$ is <c>11110</c>, NaN <c>11111</c> (the next bit set for a signalling NaN)
    /// followed by the payload in the trailing significand.
    /// </summary>
    public BigInteger ToBid()
    {
        var f = Format;
        int k = f.TotalBits, t = f.TrailingSignificandBits;
        BigInteger bits;
        if (IsInfinity)
        {
            bits = new BigInteger(0b11110) << (k - 6);
        }
        else if (IsNaN)
        {
            bits = (new BigInteger(0b11111) << (k - 6)) | (IsSignalingNaN ? BigInteger.One << (k - 7) : BigInteger.Zero) | Coefficient;
        }
        else
        {
            var e = new BigInteger(Exponent + f.Bias);
            bits = Coefficient < BigInteger.One << (t + 3)
                ? (e << (t + 3)) | Coefficient
                : (new BigInteger(3) << (k - 3)) | (e << (t + 1)) | (Coefficient & Mask(t + 1));
        }
        return IsNegative ? bits | (BigInteger.One << (k - 1)) : bits;
    }

    /// <summary>
    /// Decodes a BID bit pattern ($0 \le$ <paramref name="bits"/> $&lt; 2^k$). A coefficient $\ge 10^p$ (non-canonical) decodes as 0,
    /// a NaN payload $\ge 10^{p-1}$ as payload 0.
    /// </summary>
    public static DecimalMachineNumber FromBid(BigInteger bits, DecimalFloatFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        int k = format.TotalBits, t = format.TrailingSignificandBits, ew = format.ExponentContinuationBits + 2;
        if (bits.Sign < 0 || bits >> k != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bits));
        }

        bool negative = !((bits >> (k - 1)) & 1).IsZero;
        if (((bits >> (k - 5)) & 0xF) == 0xF)
        {
            return DecodeSpecial(bits, format, negative, bits & Mask(t));
        }

        BigInteger e, c;
        if (((bits >> (k - 3)) & 3) == 3)
        {
            e = (bits >> (t + 1)) & Mask(ew);
            c = (new BigInteger(4) << (t + 1)) | (bits & Mask(t + 1));
        }
        else
        {
            e = (bits >> (t + 3)) & Mask(ew);
            c = bits & Mask(t + 3);
        }
        if (c >= format.CoefficientLimit)
        {
            c = BigInteger.Zero;
        }

        return new DecimalMachineNumber(format, negative, c, (int)e - format.Bias);
    }

    /// <summary>
    /// The densely packed decimal (DPD) encoding as a $k$-bit unsigned integer: sign bit, a 5-bit combination field holding the two
    /// leading bits of $E$ and the leading digit $d_0$ (<c>EEddd</c> for $d_0 \le 7$, <c>11EEd</c> for $d_0 \in \{8, 9\}$), the
    /// remaining $w$ exponent bits, and the other $p-1$ digits in groups of three, each packed into a 10-bit declet.
    /// </summary>
    public BigInteger ToDpd()
    {
        var f = Format;
        int k = f.TotalBits, t = f.TrailingSignificandBits, w = f.ExponentContinuationBits;
        BigInteger bits;
        if (IsInfinity)
        {
            bits = new BigInteger(0b11110) << (k - 6);
        }
        else if (IsNaN)
        {
            bits = (new BigInteger(0b11111) << (k - 6)) | (IsSignalingNaN ? BigInteger.One << (k - 7) : BigInteger.Zero) | EncodeDeclets(Coefficient, t / 10);
        }
        else
        {
            var lead = BigInteger.DivRem(Coefficient, f.CoefficientLimit / 10, out var rest);
            int d0 = (int)lead, e = Exponent + f.Bias, top = e >> w;
            int combination = d0 < 8 ? (top << 3) | d0 : 0b11000 | (top << 1) | (d0 & 1);
            bits = (new BigInteger(combination) << (k - 6)) | (new BigInteger(e & ((1 << w) - 1)) << t) | EncodeDeclets(rest, t / 10);
        }
        return IsNegative ? bits | (BigInteger.One << (k - 1)) : bits;
    }

    /// <summary>Decodes a DPD bit pattern ($0 \le$ <paramref name="bits"/> $&lt; 2^k$); every declet decodes to three digits.</summary>
    public static DecimalMachineNumber FromDpd(BigInteger bits, DecimalFloatFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        int k = format.TotalBits, t = format.TrailingSignificandBits, w = format.ExponentContinuationBits;
        if (bits.Sign < 0 || bits >> k != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bits));
        }

        bool negative = !((bits >> (k - 1)) & 1).IsZero;
        int combination = (int)((bits >> (k - 6)) & 0x1F);
        var rest = DecodeDeclets(bits & Mask(t), t / 10);
        if (combination >> 1 == 0xF)
        {
            return DecodeSpecial(bits, format, negative, rest);
        }

        int top, d0;
        if (combination >> 3 == 3) { top = (combination >> 1) & 3; d0 = 8 + (combination & 1); }
        else { top = combination >> 3; d0 = combination & 7; }
        int e = (top << w) | (int)((bits >> t) & Mask(w));
        return new DecimalMachineNumber(format, negative, d0 * (format.CoefficientLimit / 10) + rest, e - format.Bias);
    }

    private static DecimalMachineNumber DecodeSpecial(BigInteger bits, DecimalFloatFormat format, bool negative, BigInteger payload)
    {
        int k = format.TotalBits;
        if (((bits >> (k - 6)) & 1).IsZero)
        {
            return Infinity(format, negative);
        }

        if (payload >= format.CoefficientLimit / 10)
        {
            payload = BigInteger.Zero;
        }

        return NaN(format, !((bits >> (k - 7)) & 1).IsZero, payload, negative);
    }

    /// <summary>Packs three decimal digits $0 \le d \le 999$ into a 10-bit DPD declet <c>pqr stu v wxy</c>.</summary>
    public static int EncodeDeclet(int value)
    {
        if (value is < 0 or > 999)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        int d2 = value / 100, d1 = value / 10 % 10, d0 = value % 10;
        int b = d2 & 7, f = d1 & 7, j = d0 & 7, d = d2 & 1, h = d1 & 1, m = d0 & 1;
        int aei = ((d2 >> 3) << 2) | ((d1 >> 3) << 1) | (d0 >> 3);
        (int pqr, int stu, int wxy) = aei switch
        {
            0b000 => (b, f, j),
            0b001 => (b, f, 0b000 | m),
            0b010 => (b, (j & 6) | h, 0b010 | m),
            0b011 => (b, 0b100 | h, 0b110 | m),
            0b100 => ((j & 6) | d, f, 0b100 | m),
            0b101 => ((f & 6) | d, 0b010 | h, 0b110 | m),
            0b110 => ((j & 6) | d, 0b000 | h, 0b110 | m),
            _ => (d, 0b110 | h, 0b110 | m),
        };
        int v = aei == 0 ? 0 : 1;
        return (pqr << 7) | (stu << 4) | (v << 3) | wxy;
    }

    /// <summary>Unpacks a 10-bit DPD declet into its value $0 \dots 999$ (the 24 non-canonical declets decode to 888 to 999).</summary>
    public static int DecodeDeclet(int declet)
    {
        if (declet is < 0 or > 1023)
        {
            throw new ArgumentOutOfRangeException(nameof(declet));
        }

        int pqr = declet >> 7, stu = (declet >> 4) & 7, v = (declet >> 3) & 1, wxy = declet & 7;
        int r = pqr & 1, u = stu & 1, y = wxy & 1, pq = pqr & 6, st = stu & 6;
        (int d2, int d1, int d0) = v == 0 ? (pqr, stu, wxy) : (wxy >> 1) switch
        {
            0b00 => (pqr, stu, 8 + y),
            0b01 => (pqr, 8 + u, st | y),
            0b10 => (8 + r, stu, pq | y),
            _ => (st >> 1) switch
            {
                0b00 => (8 + r, 8 + u, pq | y),
                0b01 => (8 + r, pq | u, 8 + y),
                0b10 => (pqr, 8 + u, 8 + y),
                _ => (8 + r, 8 + u, 8 + y),
            },
        };
        return 100 * d2 + 10 * d1 + d0;
    }

    private static BigInteger EncodeDeclets(BigInteger digits, int count)
    {
        var bits = BigInteger.Zero;
        for (int i = 0; i < count; i++)
        {
            digits = BigInteger.DivRem(digits, 1000, out var group);
            bits |= new BigInteger(EncodeDeclet((int)group)) << (10 * i);
        }
        return bits;
    }

    private static BigInteger DecodeDeclets(BigInteger bits, int count)
    {
        var value = BigInteger.Zero;
        for (int i = count - 1; i >= 0; i--)
        {
            value = value * 1000 + DecodeDeclet((int)((bits >> (10 * i)) & 0x3FF));
        }

        return value;
    }

    // ---------------------------------------------------------------- arithmetic

    private static DecimalFloatFormat SameFormat(DecimalMachineNumber a, DecimalMachineNumber b)
    {
        if (!a.Format.Equals(b.Format))
        {
            throw new InvalidOperationException("Operands must have the same format.");
        }

        return a.Format;
    }

    // NaN operands: a signalling NaN wins (and is quietened), then a quiet NaN; the payload is kept.
    private static DecimalMachineNumber? PropagateNaN(DecimalMachineNumber a, DecimalMachineNumber b, DecimalMachineNumber? c = null)
    {
        if (a.IsSignalingNaN)
        {
            return a.Quiet();
        }

        if (b.IsSignalingNaN)
        {
            return b.Quiet();
        }

        if (c is { IsSignalingNaN: true } sc)
        {
            return sc.Quiet();
        }

        if (a.IsNaN)
        {
            return a;
        }

        if (b.IsNaN)
        {
            return b;
        }

        if (c is { IsNaN: true } qc)
        {
            return qc;
        }

        return null;
    }

    private static DecimalMachineNumber Invalid(DecimalFloatFormat format) => NaN(format);

    /// <summary>
    /// Correctly rounded sum (preferred exponent $\min(q_a, q_b)$): NaN for NaN operands and $\infty + (-\infty)$, $\pm\infty$ if an
    /// operand is infinite; the sum of two zeros of the same sign keeps that sign, every other exact zero sum is $+0$ ($-0$ when
    /// rounding toward $-\infty$).
    /// </summary>
    public static DecimalMachineNumber Add(DecimalMachineNumber a, DecimalMachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (PropagateNaN(a, b) is { } nan)
        {
            return nan;
        }

        if (a.IsInfinity || b.IsInfinity)
        {
            if (a.IsInfinity && b.IsInfinity && a.IsNegative != b.IsNegative)
            {
                return Invalid(format);
            }

            return a.IsInfinity ? a : b;
        }
        int preferred = Math.Min(a.Exponent, b.Exponent);
        var exact = a.ToRational() + b.ToRational();
        if (exact.IsZero)
        {
            return Zero(format, MachineNumber.ZeroSumIsNegative(a.IsZero && b.IsZero && a.IsNegative == b.IsNegative, a.IsNegative, mode), preferred);
        }

        return Round(exact, format, mode, preferred);
    }

    /// <summary>Correctly rounded difference $a - b = a + (-b)$.</summary>
    public static DecimalMachineNumber Subtract(DecimalMachineNumber a, DecimalMachineNumber b, RoundingMode mode = RoundingMode.NearestEven) =>
        Add(a, b.IsNaN ? b : -b, mode);

    /// <summary>
    /// Correctly rounded product (preferred exponent $q_a + q_b$): NaN for NaN operands and $0 \cdot \infty$; the sign is the exclusive or
    /// of the operand signs.
    /// </summary>
    public static DecimalMachineNumber Multiply(DecimalMachineNumber a, DecimalMachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (PropagateNaN(a, b) is { } nan)
        {
            return nan;
        }

        bool sign = a.IsNegative != b.IsNegative;
        if (a.IsInfinity || b.IsInfinity)
        {
            return a.IsZero || b.IsZero ? Invalid(format) : Infinity(format, sign);
        }

        int preferred = a.Exponent + b.Exponent;
        if (a.IsZero || b.IsZero)
        {
            return Zero(format, sign, preferred);
        }

        return Round(a.ToRational() * b.ToRational(), format, mode, preferred);
    }

    /// <summary>
    /// Correctly rounded quotient (preferred exponent $q_a - q_b$): NaN for NaN operands, $0/0$ and $\infty/\infty$; $x/0 = \pm\infty$
    /// for $x \ne 0$, $x/\infty = \pm 0$ (exponent $q_{\min}$), with the exclusive or of the operand signs.
    /// </summary>
    public static DecimalMachineNumber Divide(DecimalMachineNumber a, DecimalMachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (PropagateNaN(a, b) is { } nan)
        {
            return nan;
        }

        bool sign = a.IsNegative != b.IsNegative;
        if (a.IsInfinity)
        {
            return b.IsInfinity ? Invalid(format) : Infinity(format, sign);
        }

        if (b.IsInfinity)
        {
            return Zero(format, sign, format.MinQuantum);
        }

        if (b.IsZero)
        {
            return a.IsZero ? Invalid(format) : Infinity(format, sign);
        }

        int preferred = a.Exponent - b.Exponent;
        if (a.IsZero)
        {
            return Zero(format, sign, preferred);
        }

        return Round(a.ToRational() / b.ToRational(), format, mode, preferred);
    }

    /// <summary>
    /// Fused multiply-add $a b + c$ with one rounding (preferred exponent $\min(q_a + q_b, q_c)$); special cases as for the product
    /// followed by the sum.
    /// </summary>
    public static DecimalMachineNumber FusedMultiplyAdd(DecimalMachineNumber a, DecimalMachineNumber b, DecimalMachineNumber c, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        SameFormat(a, c);
        if (PropagateNaN(a, b, c) is { } nan)
        {
            return nan;
        }

        bool productSign = a.IsNegative != b.IsNegative;
        if (a.IsInfinity || b.IsInfinity)
        {
            if (a.IsZero || b.IsZero)
            {
                return Invalid(format);
            }

            if (c.IsInfinity && c.IsNegative != productSign)
            {
                return Invalid(format);
            }

            return Infinity(format, productSign);
        }
        if (c.IsInfinity)
        {
            return c;
        }

        int preferred = Math.Min(a.Exponent + b.Exponent, c.Exponent);
        var product = a.ToRational() * b.ToRational();
        var exact = product + c.ToRational();
        if (exact.IsZero)
        {
            return Zero(format, MachineNumber.ZeroSumIsNegative(product.IsZero && c.IsZero && productSign == c.IsNegative, productSign, mode), preferred);
        }

        return Round(exact, format, mode, preferred);
    }

    /// <summary>
    /// Correctly rounded square root (preferred exponent $\lfloor q/2 \rfloor$): $\sqrt{\pm 0} = \pm 0$, $\sqrt{+\infty} = +\infty$,
    /// NaN for negative operands.
    /// </summary>
    /// <remarks>
    /// With $a = N/100^{k}$, $N$ an integer and $S = \lfloor\sqrt N\rfloor$, $\sqrt a$ is either the decimal fraction $S/10^k$ ($S^2 = N$)
    /// or irrational and lies strictly between $S/10^k$ and $(S+1)/10^k$. $k$ is chosen so that $10^{-k}$ divides the spacing
    /// $\tfrac12 10^{q}$ of the representable numbers and their midpoints at every possible result exponent $q$; then
    /// $(2S+1)/(2 \cdot 10^k)$ rounds like $\sqrt a$.
    /// </remarks>
    public static DecimalMachineNumber Sqrt(DecimalMachineNumber a, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = a.Format;
        if (a.IsNaN)
        {
            return a.IsSignalingNaN ? a.Quiet() : a;
        }

        int preferred = FloorDiv(a.Exponent, 2);
        if (a.IsZero)
        {
            return Zero(format, a.IsNegative, preferred);
        }

        if (a.IsNegative)
        {
            return Invalid(format);
        }

        if (a.IsInfinity)
        {
            return a;
        }

        int resultExponent = Math.Max(FloorDiv(FloorLog10(a.ToRational()), 2) - format.Precision + 1, format.MinQuantum);
        int k = Math.Max(1 - resultExponent, FloorDiv(1 - a.Exponent, 2));     // grid 10^-k fine enough, a * 100^k an integer
        var n = a.Coefficient * BigInteger.Pow(10, a.Exponent + 2 * k);
        var s = RationalMath.IntegerSqrt(n);
        var value = s * s == n ? new Rational(s) * Pow10(-k) : new Rational(2 * s + 1) * Pow10(-k) / 2;
        return Round(value, format, mode, preferred);
    }

    /// <summary>
    /// IEEE 754 <c>quantize</c>: the value of $a$ rounded to the exponent of $b$ (only $b$'s exponent is used). NaN if the result needs
    /// more than $p$ digits or exactly one operand is infinite; $\pm\infty$ for two infinities.
    /// </summary>
    public static DecimalMachineNumber Quantize(DecimalMachineNumber a, DecimalMachineNumber b, RoundingMode mode = RoundingMode.NearestEven)
    {
        var format = SameFormat(a, b);
        if (PropagateNaN(a, b) is { } nan)
        {
            return nan;
        }

        if (a.IsInfinity || b.IsInfinity)
        {
            return a.IsInfinity && b.IsInfinity ? a : Invalid(format);
        }

        var n = BigInteger.Abs(MachineNumber.RoundToInteger(a.ToRational() / Pow10(b.Exponent), mode));
        return n >= format.CoefficientLimit ? Invalid(format) : new DecimalMachineNumber(format, a.IsNegative, n, b.Exponent);
    }

    /// <summary>
    /// IEEE 754 remainder $a - b\,n$, $n$ the integer nearest to $a/b$ (ties to even); always exact (preferred exponent
    /// $\min(q_a, q_b)$), a zero remainder has the sign of $a$. NaN for infinite $a$ or $b = 0$; $a$ for infinite $b$.
    /// </summary>
    public static DecimalMachineNumber Remainder(DecimalMachineNumber a, DecimalMachineNumber b)
    {
        var format = SameFormat(a, b);
        if (PropagateNaN(a, b) is { } nan)
        {
            return nan;
        }

        if (a.IsInfinity || b.IsZero)
        {
            return Invalid(format);
        }

        if (b.IsInfinity)
        {
            return a;
        }

        var x = a.ToRational();
        var y = b.ToRational();
        var r = x - y * new Rational(MachineNumber.RoundToInteger(x / y, RoundingMode.NearestEven));
        int preferred = Math.Min(a.Exponent, b.Exponent);
        return r.IsZero ? Zero(format, a.IsNegative, preferred) : Round(r, format, RoundingMode.NearestEven, preferred);
    }

    /// <summary>
    /// IEEE 754 <c>roundToIntegral</c>: the integer nearest to $a$ in the given direction, exponent $\max(q, 0)$; a zero result keeps
    /// the sign of $a$.
    /// </summary>
    public static DecimalMachineNumber RoundToIntegral(DecimalMachineNumber a, RoundingMode mode = RoundingMode.NearestEven)
    {
        if (a.IsNaN)
        {
            return a.IsSignalingNaN ? a.Quiet() : a;
        }

        if (a.IsInfinity || a.Exponent >= 0)
        {
            return a;
        }

        var n = BigInteger.Abs(MachineNumber.RoundToInteger(a.ToRational(), mode));
        return new DecimalMachineNumber(a.Format, a.IsNegative, n, 0);
    }

    /// <summary>IEEE 754 <c>convertToInteger</c>: the integer nearest to $a$ in the given direction, <c>null</c> for NaN and infinities.</summary>
    public static BigInteger? ConvertToInteger(DecimalMachineNumber a, RoundingMode mode = RoundingMode.NearestEven) =>
        a.IsFinite ? MachineNumber.RoundToInteger(a.ToRational(), mode) : null;

    /// <summary>Correctly rounded sum (nearest, ties to even).</summary>
    public static DecimalMachineNumber operator +(DecimalMachineNumber a, DecimalMachineNumber b) => Add(a, b);
    /// <summary>Correctly rounded difference (nearest, ties to even).</summary>
    public static DecimalMachineNumber operator -(DecimalMachineNumber a, DecimalMachineNumber b) => Subtract(a, b);
    /// <summary>Correctly rounded product (nearest, ties to even).</summary>
    public static DecimalMachineNumber operator *(DecimalMachineNumber a, DecimalMachineNumber b) => Multiply(a, b);
    /// <summary>Correctly rounded quotient (nearest, ties to even).</summary>
    public static DecimalMachineNumber operator /(DecimalMachineNumber a, DecimalMachineNumber b) => Divide(a, b);

    // ---------------------------------------------------------------- helpers

    private static Rational Pow10(int exponent) =>
        exponent >= 0 ? new Rational(BigInteger.Pow(10, exponent)) : new Rational(BigInteger.One, BigInteger.Pow(10, -exponent));

    private static BigInteger Mask(int bits) => (BigInteger.One << bits) - 1;

    private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);

    private static int DigitCount(BigInteger n)
    {
        int digits = (int)Math.Floor((n.GetBitLength() - 1) * 0.30102999566398120) + 1;
        if (n >= BigInteger.Pow(10, digits))
        {
            digits++;
        }
        else if (digits > 1 && n < BigInteger.Pow(10, digits - 1))
        {
            digits--;
        }

        return digits;
    }

    /// <summary>$\lfloor \log_{10} a \rfloor$ for $a > 0$.</summary>
    private static int FloorLog10(Rational a)
    {
        int e = (int)Math.Floor((a.Numerator.GetBitLength() - a.Denominator.GetBitLength()) * 0.30102999566398120);
        while (a < Pow10(e))
        {
            e--;
        }

        while (a >= Pow10(e + 1))
        {
            e++;
        }

        return e;
    }
}
