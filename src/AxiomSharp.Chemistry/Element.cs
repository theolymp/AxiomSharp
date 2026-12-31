using System.Globalization;
using System.Numerics;
using System.Text;

namespace AxiomSharp.Chemistry;

/// <summary>The bounds of a standard atomic weight that varies with the source of the material.</summary>
public readonly record struct WeightInterval(Rational Lower, Rational Upper)
{
    /// <inheritdoc/>
    public override string ToString() => $"[{Lower}, {Upper}]";
}

/// <summary>
/// One of the 118 elements. Atomic weights are the values printed in NIST Special Publication 966 (June 2024); they are
/// rounded values of a measured quantity, taken as exact decimals in the arithmetic. Elements without a standard atomic
/// weight have none here, only the mass number of the longest-lived isotope.
/// </summary>
public sealed class Element
{
    private static readonly ImmutableArray<Element> Table = Load();
    private static readonly Dictionary<string, Element> BySymbol = Table.ToDictionary(e => e.Symbol, StringComparer.Ordinal);

    private ElectronConfiguration? _configuration;

    private Element(int number, string symbol, string name) => (AtomicNumber, Symbol, Name) = (number, symbol, name);

    /// <summary>All elements by atomic number.</summary>
    public static ImmutableArray<Element> All => Table;

    /// <summary>The number of protons.</summary>
    public int AtomicNumber { get; }

    /// <summary>The symbol, for example <c>Fe</c>.</summary>
    public string Symbol { get; }

    /// <summary>The English name in the spelling of the source (Aluminum, Cesium).</summary>
    public string Name { get; }

    /// <summary>The standard atomic weight (relative, numerically in g/mol), <c>null</c> if the element has none.</summary>
    public Rational? AtomicWeight { get; private init; }

    /// <summary>For hydrogen, carbon, oxygen and others: the range of the weight in natural materials, otherwise <c>null</c>.</summary>
    public WeightInterval? Interval { get; private set; }

    /// <summary>The mass number of the longest-lived isotope of an element without a standard atomic weight.</summary>
    public int? MassNumber { get; private init; }

    /// <summary>The period, 1 to 7.</summary>
    public int Period => AtomicNumber switch { <= 2 => 1, <= 10 => 2, <= 18 => 3, <= 36 => 4, <= 54 => 5, <= 86 => 6, _ => 7 };

    /// <summary>
    /// The group, 1 to 18; <c>null</c> for the f block (cerium to ytterbium, thorium to nobelium) and for lanthanum and
    /// actinium, whose place in group 3 is not agreed: scandium, yttrium, lutetium and lawrencium are counted there.
    /// </summary>
    public int? Group
    {
        get
        {
            var z = AtomicNumber;
            return z is (>= 57 and <= 70) or (>= 89 and <= 102) ? null
                : z == 1 ? 1
                : z == 2 ? 18
                : z <= 4 ? z - 2
                : z <= 10 ? z + 8
                : z <= 12 ? z - 10
                : z <= 18 ? z
                : z <= 54 ? (z - 19) % 18 + 1
                : z <= 56 ? z - 54
                : z <= 88 && z >= 87 ? z - 86
                : z <= 86 ? z - 68
                : z - 100;
        }
    }

    /// <summary>s, p, d or f: the subshell the element is placed in.</summary>
    public char Block => Group switch
    {
        null => AtomicNumber is 57 or 89 ? 'd' : 'f',
        <= 2 => 's',
        18 when AtomicNumber == 2 => 's',
        <= 12 => 'd',
        _ => 'p',
    };

    /// <summary>The ground state configuration.</summary>
    public ElectronConfiguration Configuration => _configuration ??= ElectronConfiguration.Of(AtomicNumber);

    /// <summary>The element with an atomic number.</summary>
    public static Element Of(int atomicNumber) =>
        atomicNumber is < 1 or > 118
            ? throw new ArgumentOutOfRangeException(nameof(atomicNumber), $"Atomic numbers run from 1 to 118, not {atomicNumber}.")
            : Table[atomicNumber - 1];

    /// <summary>The element with a symbol or a name (also Aluminium and Caesium).</summary>
    public static Element Of(string symbolOrName)
    {
        ArgumentNullException.ThrowIfNull(symbolOrName);
        if (BySymbol.TryGetValue(symbolOrName, out var found))
        {
            return found;
        }

        var name = symbolOrName.ToUpperInvariant() switch { "ALUMINIUM" => "Aluminum", "CAESIUM" => "Cesium", _ => symbolOrName };
        return Table.FirstOrDefault(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"'{symbolOrName}' is neither a symbol nor a name of an element.", nameof(symbolOrName));
    }

    /// <summary>Whether a symbol belongs to an element.</summary>
    public static bool TryOf(string symbol, out Element? element) => BySymbol.TryGetValue(symbol, out element);

    /// <summary>
    /// The periodic table as text in 18 columns; lanthanum to ytterbium and actinium to nobelium stand in two rows below.
    /// </summary>
    public static string PeriodicTable()
    {
        var text = new StringBuilder();
        for (var period = 1; period <= 7; period++)
        {
            for (var group = 1; group <= 18; group++)
            {
                var symbol = Table.FirstOrDefault(e => e.Period == period && e.Group == group)?.Symbol ?? "";
                text.Append(symbol.PadRight(3));
            }

            text.Length = text.ToString().TrimEnd().Length;
            text.Append('\n');
        }

        foreach (var first in (int[])[57, 89])
        {
            text.Append("      ").AppendJoin(' ', Enumerable.Range(first, 14).Select(z => Table[z - 1].Symbol.PadRight(2))).Append('\n');
        }

        return text.ToString();
    }

    /// <inheritdoc/>
    public override string ToString() => Symbol;

    private static ImmutableArray<Element> Load()
    {
        static Rational Decimal(string s)
        {
            var point = s.IndexOf('.');
            var places = point < 0 ? 0 : s.Length - point - 1;
            return new(BigInteger.Parse(s.Replace(".", ""), CultureInfo.InvariantCulture), BigInteger.Pow(10, places));
        }
        var elements = ElementData.Table.Split(';').Select((row, i) =>
        {
            var parts = row.Split(' ');
            var mass = parts[2].StartsWith('(');
            return new Element(i + 1, parts[0], parts[1])
            {
                AtomicWeight = mass ? null : Decimal(parts[2]),
                MassNumber = mass ? int.Parse(parts[2].Trim('(', ')'), CultureInfo.InvariantCulture) : null,
            };
        }).ToImmutableArray();

        foreach (var row in ElementData.Intervals.Split(';'))
        {
            var parts = row.Split(' ');
            elements.First(e => e.Symbol == parts[0]).Interval = new(Decimal(parts[1]), Decimal(parts[2]));
        }

        return elements;
    }
}
