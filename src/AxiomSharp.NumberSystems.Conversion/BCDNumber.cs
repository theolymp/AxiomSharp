using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberSystems.Conversion;

/// <summary>
/// Binary coded decimal number: every decimal digit is stored as a 4-bit group, with a sign and a fixed number of
/// fractional digits. The value is $(-1)^s \cdot \sum_i d_i\, 10^{\,n - 1 - i - f}$ for the digits $d_0 \dots d_{n-1}$ (most significant
/// first) and $f$ = <see cref="FractionDigits"/>.
/// </summary>
public class BCDNumber
{
    /// <summary>
    /// BCD digits (each 0-9), most significant first; the last <see cref="FractionDigits"/> of them are the fraction.
    /// </summary>
    public ImmutableArray<byte> BCDDigits { get; }

    /// <summary>True for a negative number (never for zero).</summary>
    public bool IsNegative { get; }

    /// <summary>Number of digits after the decimal point.</summary>
    public int FractionDigits { get; }

    /// <summary>
    /// Creates a non-negative integer BCD number from BCD digits (most significant first).
    /// </summary>
    public BCDNumber(IEnumerable<byte> digits) : this(digits, false, 0)
    {
    }

    /// <summary>
    /// Creates a BCD number from its digits (most significant first), its sign and the number of fractional digits.
    /// </summary>
    public BCDNumber(IEnumerable<byte> digits, bool isNegative, int fractionDigits)
    {
        var digitArray = digits.ToArray();

        // Validate BCD digits (must be 0-9)
        foreach (var digit in digitArray)
        {
            if (digit > 9)
            {
                throw new ArgumentException($"Invalid BCD digit: {digit}. Must be 0-9.");
            }
        }
        if (fractionDigits < 0 || fractionDigits > digitArray.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(fractionDigits), "The fraction cannot have more digits than the number.");
        }

        BCDDigits = digitArray.ToImmutableArray();
        FractionDigits = fractionDigits;
        IsNegative = isNegative && digitArray.Any(d => d != 0);
    }

    /// <summary>
    /// Creates a BCD number from an integer (negative values get the sign).
    /// </summary>
    public static BCDNumber FromDecimal(long decimalValue)
    {
        var magnitude = BigInteger.Abs(decimalValue);
        var digits = magnitude.ToString(System.Globalization.CultureInfo.InvariantCulture).Select(c => (byte)(c - '0'));
        return new BCDNumber(digits, decimalValue < 0, 0);
    }

    /// <summary>
    /// Creates a BCD number with the exact digits of a <see cref="decimal"/>, keeping its scale (e.g. $-12.50$ has two
    /// fractional digits).
    /// </summary>
    public static BCDNumber FromDecimal(decimal value)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        int scale = (bits[3] >> 16) & 0xFF;
        var magnitude = new BigInteger((uint)bits[0]) | new BigInteger((uint)bits[1]) << 32 | new BigInteger((uint)bits[2]) << 64;
        var text = magnitude.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(scale + 1, '0');
        return new BCDNumber(text.Select(c => (byte)(c - '0')), value < 0, scale);
    }

    /// <summary>
    /// Creates a BCD number with <paramref name="fractionDigits"/> fractional digits from an exact rational; throws if the
    /// value needs more digits (its denominator must divide $10^f$).
    /// </summary>
    public static BCDNumber FromRational(Rational value, int fractionDigits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fractionDigits);
        var scaled = value * new Rational(BigInteger.Pow(10, fractionDigits));
        if (!scaled.Denominator.IsOne)
        {
            throw new ArgumentException($"{value} has no exact representation with {fractionDigits} fractional digits.", nameof(value));
        }

        var text = BigInteger.Abs(scaled.Numerator).ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(fractionDigits + 1, '0');
        return new BCDNumber(text.Select(c => (byte)(c - '0')), scaled.Numerator.Sign < 0, fractionDigits);
    }

    /// <summary>
    /// The integer value; throws <see cref="InvalidOperationException"/> for a number with a non-zero fraction (use
    /// <see cref="ToRational"/>) and <see cref="OverflowException"/> beyond <see cref="long"/>.
    /// </summary>
    public long ToDecimal()
    {
        var value = ToRational();
        if (!value.Denominator.IsOne)
        {
            throw new InvalidOperationException("The BCD number has a fraction; use ToRational().");
        }

        return checked((long)value.Numerator);
    }

    /// <summary>The exact value.</summary>
    public Rational ToRational()
    {
        var magnitude = BigInteger.Zero;
        foreach (var d in BCDDigits)
        {
            magnitude = magnitude * 10 + d;
        }

        var value = new Rational(magnitude, BigInteger.Pow(10, FractionDigits));
        return IsNegative ? -value : value;
    }

    /// <summary>
    /// Packed decimal encoding: the 4-bit groups of the digits followed by a sign nibble, $1100$ (C) for $+$ and $1101$ (D)
    /// for $-$, padded with a leading $0000$ to whole bytes. E.g. $-125$ is <c>0001 0010 0101 1101</c>.
    /// </summary>
    public string ToPackedString()
    {
        var nibbles = BCDDigits.Select(d => (int)d).Append(IsNegative ? 0xD : 0xC).ToList();
        if (nibbles.Count % 2 == 1)
        {
            nibbles.Insert(0, 0);
        }

        return string.Join(" ", nibbles.Select(n => Convert.ToString(n, 2).PadLeft(4, '0')));
    }

    /// <summary>
    /// Parses the packed decimal encoding of <see cref="ToPackedString"/> (sign nibble C/F positive, D negative); leading zero
    /// digits are dropped.
    /// </summary>
    public static BCDNumber FromPacked(string packed, int fractionDigits = 0)
    {
        var groups = packed.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(g => Convert.ToInt32(g, 2)).ToList();
        if (groups.Count < 1)
        {
            throw new FormatException("No sign nibble.");
        }

        int sign = groups[^1];
        if (sign is not (0xC or 0xD or 0xF))
        {
            throw new FormatException($"Invalid sign nibble {Convert.ToString(sign, 2)}.");
        }

        var digits = groups.Take(groups.Count - 1).ToList();
        if (digits.Any(d => d > 9))
        {
            throw new FormatException("Invalid BCD digit.");
        }
        // drop the padding nibble (and other leading zeros) down to one digit before the point
        while (digits.Count > fractionDigits + 1 && digits[0] == 0)
        {
            digits.RemoveAt(0);
        }

        return new BCDNumber(digits.Select(d => (byte)d), sign == 0xD, fractionDigits);
    }

    /// <summary>
    /// Converts BCD to the binary number made of its 4-bit groups: $125 \to 0001\,0010\,0101$, i.e. the
    /// <see cref="PolyadicNumber"/> with value $293 = (100100101)_2$. Like every <see cref="PolyadicNumber"/>, the digits are
    /// stored least significant first, and <c>ToString()</c> prints the bit pattern from the most significant bit.
    /// </summary>
    public PolyadicNumber ToBinary()
    {
        if (IsNegative || FractionDigits > 0)
        {
            throw new InvalidOperationException("ToBinary is defined for non-negative integers; use ToPackedString().");
        }

        var bits = new List<int>(); // least significant bit first
        for (int i = BCDDigits.Length - 1; i >= 0; i--)
        {
            var digit = BCDDigits[i];
            for (int bit = 0; bit < 4; bit++)
            {
                bits.Add((digit >> bit) & 1);
            }
        }
        return new PolyadicNumber(2, bits);
    }

    /// <summary>
    /// Creates BCD from a binary <see cref="PolyadicNumber"/> by reading its bits (from the least significant bit,
    /// zero-padded to a multiple of four) as 4-bit groups: $110_2 = 0110 \to$ BCD digit 6.
    /// </summary>
    public static BCDNumber FromBinary(PolyadicNumber binary)
    {
        if (binary.Base != 2)
        {
            throw new ArgumentException("Input must be binary (base 2)");
        }

        if (binary.HasFractionalPart || binary.IsNegative)
        {
            throw new ArgumentException("Input must be a non-negative binary integer");
        }

        var bits = binary.Digits.ToList(); // least significant bit first
        while (bits.Count % 4 != 0)
        {
            bits.Add(0);
        }

        var bcdDigits = new List<byte>();
        for (int i = bits.Count - 4; i >= 0; i -= 4)
        {
            int digit = bits[i] | bits[i + 1] << 1 | bits[i + 2] << 2 | bits[i + 3] << 3;
            if (digit > 9)
            {
                throw new ArgumentException($"Invalid BCD encoding: {digit}");
            }

            bcdDigits.Add((byte)digit);
        }

        return new BCDNumber(bcdDigits);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var digits = string.Join("", BCDDigits);
        if (FractionDigits > 0)
        {
            digits = digits[..^FractionDigits] + "." + digits[^FractionDigits..];
        }

        return IsNegative ? "-" + digits : digits;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (obj is BCDNumber other)
        {
            return IsNegative == other.IsNegative && FractionDigits == other.FractionDigits && BCDDigits.SequenceEqual(other.BCDDigits);
        }
        return false;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var digit in BCDDigits)
        {
            hash.Add(digit);
        }

        hash.Add(IsNegative);
        hash.Add(FractionDigits);
        return hash.ToHashCode();
    }
}
