using System.Text;

namespace AxiomSharp.NumberSystems.Conversion;

/// <summary>
/// A Roman numeral for the integers $0 \ldots 3\,999\,999$. The symbols are $I=1, V=5, X=10, L=50, C=100, D=500, M=1000$; a smaller
/// symbol written before a larger one is subtracted ($IV = 4$, $IX = 9$, $XL = 40$, $XC = 90$, $CD = 400$, $CM = 900$), otherwise the
/// values are added. From $4000$ on the thousands are written with a bar (vinculum, multiplication by $1000$):
/// $n = 1000\,t + r$ with $4 \le t \le 3999$ is $\overline{T}\,R$, e.g. $\overline{IV}CD = 4400$; the bar is the combining
/// overline U+0305 after every barred symbol. Zero is $N$ (nulla). Only the canonical (shortest) spelling is accepted by <see cref="Parse"/>.
/// </summary>
public readonly record struct RomanNumeral
{
    private static readonly (int Value, string Symbol)[] Table =
    [
        (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"),
        (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")
    ];

    /// <summary>The combining overline U+0305 that marks a symbol multiplied by 1000.</summary>
    public const char Bar = '\u0305';

    /// <summary>The largest value without the bar notation, 3999 (MMMCMXCIX).</summary>
    public const int MaxClassicValue = 3999;

    /// <summary>The largest representable value, $3\,999\,999$ ($\overline{MMMCMXCIX}CMXCIX$).</summary>
    public const int MaxValue = 3_999_999;

    /// <summary>The value (0 to 3 999 999).</summary>
    public int Value { get; }

    /// <summary>Creates the numeral for <paramref name="value"/>; throws <see cref="ArgumentOutOfRangeException"/> outside $0 \ldots 3\,999\,999$.</summary>
    public RomanNumeral(int value)
    {
        if (value is < 0 or > MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Roman numerals represent the integers 0 to 3 999 999.");
        }

        Value = value;
    }

    /// <summary>
    /// The canonical spelling, e.g. <c>MCMXCIV</c> for 1994 (greedy: always the largest symbol that still fits), <c>N</c> for 0 and
    /// barred thousands from 4000 on (<c>I̅V̅</c> = 4000).
    /// </summary>
    public override string ToString()
    {
        if (Value == 0)
        {
            return "N";
        }

        var sb = new StringBuilder();
        int thousands = Value / 1000, rest = Value;
        if (Value > MaxClassicValue)
        {
            foreach (char c in Classic(thousands))
            {
                sb.Append(c).Append(Bar);
            }

            rest = Value % 1000;
        }
        sb.Append(Classic(rest));
        return sb.ToString();
    }

    private static string Classic(int value)
    {
        var sb = new StringBuilder();
        foreach (var (v, symbol) in Table)
        {
            while (value >= v) { sb.Append(symbol); value -= v; }
        }

        return sb.ToString();
    }

    /// <summary>Parses a Roman numeral (case-insensitive); rejects non-canonical spellings such as <c>IIII</c> or <c>VX</c>.</summary>
    public static RomanNumeral Parse(string text)
    {
        if (!TryParse(text, out var result))
        {
            throw new FormatException($"'{text}' is not a canonical Roman numeral (N, I .. MMMCMXCIX, barred thousands).");
        }

        return result;
    }

    /// <summary>Tries to parse a canonical Roman numeral (with barred thousands and <c>N</c> for zero).</summary>
    public static bool TryParse(string? text, out RomanNumeral result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var s = text.Trim().ToUpperInvariant();
        if (s == "N") { result = new RomanNumeral(0); return true; }

        // split off the barred prefix: every symbol of it is followed by the bar
        var barred = new StringBuilder();
        int i = 0;
        while (i + 1 < s.Length && s[i + 1] == Bar) { barred.Append(s[i]); i += 2; }
        var plain = s[i..];
        if (plain.Contains(Bar))
        {
            return false;
        }

        int total = 0;
        if (barred.Length > 0)
        {
            if (!TryParseClassic(barred.ToString(), out int thousands))
            {
                return false;
            }

            total = thousands * 1000;
            if (plain.Length > 0)
            {
                if (!TryParseClassic(plain, out int r) || r > 999)
                {
                    return false;
                }

                total += r;
            }
        }
        else if (!TryParseClassic(plain, out total))
        {
            return false;
        }

        if (total is < 1 or > MaxValue)
        {
            return false;
        }

        result = new RomanNumeral(total);
        return result.ToString() == s;      // canonical check (e.g. barred thousands below 4000 are not canonical)
    }

    private static bool TryParseClassic(string s, out int total)
    {
        int position = 0;
        total = 0;
        foreach (var (v, symbol) in Table)
        {
            // each table entry may be used once (subtractive pairs, 5-, 50-, 500-symbols) or up to three times (I, X, C, M)
            int max = symbol.Length == 1 && (v is 1 or 10 or 100 or 1000) ? 3 : 1;
            int count = 0;
            while (count < max && string.CompareOrdinal(s, position, symbol, 0, symbol.Length) == 0)
            {
                position += symbol.Length;
                total += v;
                count++;
            }
        }
        return position == s.Length && total is >= 1 and <= MaxClassicValue;
    }

    /// <summary>Converts to <see cref="int"/>.</summary>
    public static implicit operator int(RomanNumeral numeral) => numeral.Value;

    /// <summary>Converts from <see cref="int"/> (0 to 3 999 999).</summary>
    public static explicit operator RomanNumeral(int value) => new(value);
}
