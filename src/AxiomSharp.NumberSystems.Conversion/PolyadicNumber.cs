using System.Collections.Immutable;
using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberSystems.Conversion;

/// <summary>
/// A number in a positional (polyadic) number system of base $B \ge 2$:
/// $a = \pm\sum_{k=-m}^{n} a_k B^k$ with digits $a_k \in \{0, \dots, B-1\}$.
/// The value is an exact <see cref="Rational"/>; the type is an <see cref="Expression"/> constant.
/// </summary>
/// <remarks>
/// Two numbers are equal when base, sign, digits and number of fractional digits are equal (the representation),
/// so $(1010)_2 \ne (A)_{16}$ although both have the value 10; compare <see cref="ToRational"/> for value equality.
/// </remarks>
public record PolyadicNumber : Expression
{
    /// <summary>
    /// The base of the number system ($B$).
    /// </summary>
    public int Base { get; }

    /// <summary>
    /// The digits $a_k$, least significant digit first; the lowest <see cref="FractionalDigits"/> entries are the fractional digits.
    /// </summary>
    public IReadOnlyList<int> Digits { get; }

    /// <summary>
    /// Whether this number has digits after the radix point.
    /// </summary>
    public bool HasFractionalPart { get; }

    /// <summary>
    /// Number of fractional digits (digits after the radix point).
    /// </summary>
    public int FractionalDigits { get; }

    /// <summary>
    /// True for negative numbers (the sign is kept separately from the digits).
    /// </summary>
    public bool IsNegative { get; }

    /// <summary>
    /// Creates a number from its base and digits (least significant digit first); the lowest <paramref name="fractionalDigits"/> entries are the fractional digits.
    /// Throws <see cref="ArgumentException"/> for bases below 2, digits outside $0 \ldots B-1$ or an impossible number of fractional digits.
    /// </summary>
    public PolyadicNumber(int @base, IEnumerable<int> digits, int fractionalDigits = 0, bool isNegative = false)
    {
        if (@base < 2)
        {
            throw new ArgumentException("Base must be at least 2", nameof(@base));
        }

        Base = @base;
        var digitList = digits.ToList();

        if (digitList.Any(d => d < 0 || d >= @base))
        {
            throw new ArgumentException($"All digits must be in range [0, {Base - 1}]", nameof(digits));
        }

        if (fractionalDigits < 0 || fractionalDigits > digitList.Count)
        {
            throw new ArgumentException("The number of fractional digits must be between 0 and the number of digits", nameof(fractionalDigits));
        }

        Digits = digitList.AsReadOnly();
        FractionalDigits = fractionalDigits;
        HasFractionalPart = fractionalDigits > 0;
        IsNegative = isNegative;
    }

    // ---- creation ---------------------------------------------------------------------------------

    /// <summary>
    /// Creates a polyadic number from an integer by repeated division by the base (the remainders are $a_0, a_1, \dots$). The sign is kept.
    /// </summary>
    public static PolyadicNumber FromDecimal(long value, int targetBase) => FromInteger(value, targetBase);

    /// <summary>
    /// Creates a polyadic number from an arbitrarily large integer (exact).
    /// </summary>
    public static PolyadicNumber FromInteger(BigInteger value, int targetBase)
    {
        if (targetBase < 2)
        {
            throw new ArgumentException("Base must be at least 2", nameof(targetBase));
        }

        var negative = value.Sign < 0;
        return new PolyadicNumber(targetBase, IntegerDigits(BigInteger.Abs(value), targetBase), 0, negative);
    }

    /// <summary>
    /// Creates a polyadic number from a <c>double</c>. The double is taken as the exact binary fraction it is; the fractional part
    /// is expanded by repeated multiplication by the base and rounded to at most <paramref name="maxFractionalDigits"/> digits.
    /// </summary>
    public static PolyadicNumber FromDecimal(double value, int targetBase, int maxFractionalDigits = 10)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ArgumentException("Value must be finite", nameof(value));
        }

        return FromRational(ExactRational(value), targetBase, maxFractionalDigits);
    }

    /// <summary>
    /// Creates a polyadic number from an exact rational value. The integer part is exact; the fractional part is expanded by repeated
    /// multiplication by the base until it terminates or <paramref name="maxFractionalDigits"/> digits are produced, in which case the last
    /// digit is rounded to nearest (half up) and trailing zeros are dropped.
    /// </summary>
    public static PolyadicNumber FromRational(Rational value, int targetBase, int maxFractionalDigits = 10)
    {
        if (targetBase < 2)
        {
            throw new ArgumentException("Base must be at least 2", nameof(targetBase));
        }

        if (maxFractionalDigits < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFractionalDigits));
        }

        var negative = value < Rational.Zero;
        var abs = negative ? -value : value;
        var den = abs.Denominator;
        var integerPart = BigInteger.DivRem(abs.Numerator, den, out var remainder);

        var fraction = new List<int>(); // most significant fractional digit first
        for (int i = 0; i < maxFractionalDigits && !remainder.IsZero; i++)
        {
            remainder *= targetBase;
            fraction.Add((int)BigInteger.DivRem(remainder, den, out remainder));
        }

        if (!remainder.IsZero && remainder * 2 >= den)
        {
            // Round the last digit up, carrying into the integer part if necessary.
            int j = fraction.Count - 1;
            while (j >= 0 && fraction[j] == targetBase - 1)
            {
                fraction[j--] = 0;
            }

            if (j >= 0)
            {
                fraction[j]++;
            }
            else
            {
                integerPart += 1;
            }
        }

        while (fraction.Count > 0 && fraction[^1] == 0)
        {
            fraction.RemoveAt(fraction.Count - 1);
        }

        var digits = new List<int>(fraction.Count + 1);
        for (int i = fraction.Count - 1; i >= 0; i--)
        {
            digits.Add(fraction[i]);
        }

        digits.AddRange(IntegerDigits(integerPart, targetBase));
        return new PolyadicNumber(targetBase, digits, fraction.Count, negative && (digits.Any(d => d != 0)));
    }

    private static List<int> IntegerDigits(BigInteger value, int @base)
    {
        var digits = new List<int>();
        if (value.IsZero) { digits.Add(0); return digits; }
        while (!value.IsZero)
        {
            value = BigInteger.DivRem(value, @base, out var digit);
            digits.Add((int)digit);
        }
        return digits;
    }

    private static Rational ExactRational(double value)
    {
        if (value == 0)
        {
            return Rational.Zero;
        }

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

    /// <summary>
    /// Creates a binary number (base 2) from decimal
    /// </summary>
    public static PolyadicNumber Binary(long value) => FromDecimal(value, 2);

    /// <summary>
    /// Creates an octal number (base 8) from decimal
    /// </summary>
    public static PolyadicNumber Octal(long value) => FromDecimal(value, 8);

    /// <summary>
    /// Creates a hexadecimal number (base 16) from decimal
    /// </summary>
    public static PolyadicNumber Hexadecimal(long value) => FromDecimal(value, 16);

    /// <summary>
    /// Parses a string in the specified base (2 to 36): digits <c>0-9</c>, <c>A-Z</c> (case-insensitive), an optional leading
    /// <c>-</c> or <c>+</c> and an optional radix point.
    /// </summary>
    public static PolyadicNumber Parse(string value, int @base)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be null or empty", nameof(value));
        }

        if (@base < 2 || @base > 36)
        {
            throw new ArgumentException("Base must be between 2 and 36", nameof(@base));
        }

        value = value.Trim().ToUpperInvariant();
        bool negative = false;
        if (value[0] is '-' or '+')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.Length == 0)
            {
                throw new ArgumentException("Value cannot be only a sign", nameof(value));
            }
        }

        var parts = value.Split('.');
        if (parts.Length > 2)
        {
            throw new ArgumentException("More than one radix point", nameof(value));
        }

        var integerPart = parts[0];
        var fractionalPart = parts.Length > 1 ? parts[1] : "";

        var digits = new List<int>();
        for (int i = fractionalPart.Length - 1; i >= 0; i--)
        {
            digits.Add(ParseDigit(fractionalPart[i], @base));
        }

        for (int i = integerPart.Length - 1; i >= 0; i--)
        {
            digits.Add(ParseDigit(integerPart[i], @base));
        }

        return new PolyadicNumber(@base, digits, fractionalPart.Length, negative);
    }

    private static int ParseDigit(char digit, int @base)
    {
        int value = digit switch
        {
            >= '0' and <= '9' => digit - '0',
            >= 'A' and <= 'Z' => digit - 'A' + 10,
            _ => throw new ArgumentException($"Invalid digit '{digit}' for base {@base}")
        };

        if (value >= @base)
        {
            throw new ArgumentException($"Digit '{digit}' is not valid for base {@base}");
        }

        return value;
    }

    // ---- value ------------------------------------------------------------------------------------

    /// <summary>
    /// The exact value $\pm\sum_k a_k B^{k-m}$ as a <see cref="Rational"/>.
    /// </summary>
    public Rational ToRational()
    {
        BigInteger numerator = BigInteger.Zero;
        for (int k = Digits.Count - 1; k >= 0; k--)
        {
            numerator = numerator * Base + Digits[k];
        }

        var value = new Rational(numerator, BigInteger.Pow(Base, FractionalDigits));
        return IsNegative ? -value : value;
    }

    /// <summary>
    /// The value as <c>double</c> (rounded to 53 bits; use <see cref="ToRational"/> for the exact value).
    /// </summary>
    public double ToDecimal() => ToRational().ToDouble();

    /// <summary>
    /// Converts to another base. The integer part is exact. A fractional part is converted exactly when it terminates in the target
    /// base (within 256 digits, e.g. $(0.011)_2 = (0.375)_{10}$); otherwise it is rounded to
    /// <paramref name="maxFractionalDigits"/> digits, by default as many as carry at least the precision of the source,
    /// $\lceil m \ln B / \ln B' \rceil$ for $m$ source digits.
    /// </summary>
    public PolyadicNumber ToBase(int targetBase, int? maxFractionalDigits = null)
    {
        if (targetBase == Base && maxFractionalDigits is null)
        {
            return this;
        }

        var value = ToRational();
        if (maxFractionalDigits is { } explicitDigits)
        {
            return FromRational(value, targetBase, explicitDigits);
        }

        if (FractionalDigits == 0)
        {
            return FromRational(value, targetBase, 0);
        }

        var exact = FromRational(value, targetBase, 256);
        if (exact.ToRational() == value)
        {
            return exact;
        }

        return FromRational(value, targetBase, DigitsCovering(Base, FractionalDigits, targetBase));
    }

    /// <summary>The smallest $k$ with $B'^k \ge B^m$, i.e. $\lceil m \ln B / \ln B' \rceil$, in integer arithmetic.</summary>
    private static int DigitsCovering(int sourceBase, int sourceDigits, int targetBase)
    {
        var needed = BigInteger.Pow(sourceBase, sourceDigits);
        // bit lengths give a lower bound for k, a few multiplications do the rest
        int k = (int)((needed.GetBitLength() - 1) / (BitOperations.Log2((uint)targetBase) + 1));
        for (var power = BigInteger.Pow(targetBase, k); power < needed; power *= targetBase)
        {
            k++;
        }

        return k;
    }

    /// <summary>
    /// Converts to binary (base 2)
    /// </summary>
    public PolyadicNumber ToBinary() => ToBase(2);

    /// <summary>
    /// Converts to octal (base 8)
    /// </summary>
    public PolyadicNumber ToOctal() => ToBase(8);

    /// <summary>
    /// Converts to hexadecimal (base 16)
    /// </summary>
    public PolyadicNumber ToHexadecimal() => ToBase(16);

    // ---- Expression -------------------------------------------------------------------------------

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables) => ToRational();

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet<string>.Empty;

    /// <inheritdoc/>
    public override bool IsConstant => true;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitConstant(new ConstantExpression(ToRational()));

    // ---- equality ---------------------------------------------------------------------------------

    /// <summary>Representation equality: same base, sign, digits and number of fractional digits.</summary>
    public virtual bool Equals(PolyadicNumber? other) =>
        other is not null && Base == other.Base && IsNegative == other.IsNegative
        && FractionalDigits == other.FractionalDigits && Digits.SequenceEqual(other.Digits);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Base);
        hash.Add(IsNegative);
        hash.Add(FractionalDigits);
        foreach (var d in Digits)
        {
            hash.Add(d);
        }

        return hash.ToHashCode();
    }

    // ---- formatting -------------------------------------------------------------------------------

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <summary>
    /// <c>[B]digits</c>, most significant digit first, with a leading <c>-</c> for negative numbers and a <c>.</c> before the fractional digits.
    /// Bases up to 36 use <c>0-9A-Z</c>; for larger bases every digit is written in decimal and the digits are separated by <c>:</c>.
    /// </summary>
    public sealed override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append('[').Append(Base).Append(']');
        if (IsNegative)
        {
            sb.Append('-');
        }

        bool wide = Base > 36;
        void Write(IEnumerable<int> msbFirst)
        {
            bool first = true;
            foreach (var digit in msbFirst)
            {
                if (wide && !first)
                {
                    sb.Append(':');
                }

                first = false;
                sb.Append(wide ? digit.ToString() : FormatDigit(digit));
            }
        }

        if (Digits.Count == FractionalDigits)
        {
            sb.Append('0');
        }
        else
        {
            Write(Digits.Skip(FractionalDigits).Reverse());
        }

        if (HasFractionalPart)
        {
            sb.Append('.');
            Write(Digits.Take(FractionalDigits).Reverse());
        }

        return sb.ToString();
    }

    private static string FormatDigit(int digit) =>
        digit < 10 ? digit.ToString() : ((char)('A' + digit - 10)).ToString();

    /// <summary>
    /// Gets the standard base names
    /// </summary>
    public string BaseName => Base switch
    {
        2 => "Binary",
        8 => "Octal",
        10 => "Decimal",
        16 => "Hexadecimal",
        _ => $"Base-{Base}"
    };
}

/// <summary>
/// Visitor interface for polyadic number expressions
/// </summary>
public interface IPolyadicNumberVisitor
{
    /// <summary>
    /// Visits a polyadic number and returns the (possibly transformed) expression.
    /// </summary>
    Expression VisitPolyadicNumber(PolyadicNumber polyadicNumber);
}

/// <summary>
/// Number system conversion utilities.
/// </summary>
public static class NumberSystemConverter
{
    /// <summary>
    /// Converts between any two number system bases
    /// </summary>
    public static PolyadicNumber Convert(PolyadicNumber source, int targetBase)
    {
        return source.ToBase(targetBase);
    }

    /// <summary>
    /// Batch conversion to multiple bases
    /// </summary>
    public static Dictionary<int, PolyadicNumber> ConvertToAllStandardBases(long decimalValue)
    {
        return new Dictionary<int, PolyadicNumber>
        {
            [2] = PolyadicNumber.Binary(decimalValue),
            [8] = PolyadicNumber.Octal(decimalValue),
            [10] = PolyadicNumber.FromDecimal(decimalValue, 10),
            [16] = PolyadicNumber.Hexadecimal(decimalValue)
        };
    }

    /// <summary>
    /// Validates roundtrip conversion accuracy
    /// </summary>
    public static bool ValidateRoundtrip(long originalValue, int base1, int base2)
    {
        var step1 = PolyadicNumber.FromDecimal(originalValue, base1);
        var step2 = step1.ToBase(base2);
        var step3 = step2.ToBase(10);
        return step3.ToRational() == new Rational(originalValue);
    }
}
