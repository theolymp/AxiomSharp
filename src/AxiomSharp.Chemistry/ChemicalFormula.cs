using System.Globalization;
using System.Text;

namespace AxiomSharp.Chemistry;

/// <summary>The state symbol of a species.</summary>
public enum Phase
{
    /// <summary>Not stated.</summary>
    Unstated,

    /// <summary>Gas, (g).</summary>
    Gas,

    /// <summary>Liquid, (l).</summary>
    Liquid,

    /// <summary>Solid, (s).</summary>
    Solid,

    /// <summary>Dissolved in water, (aq).</summary>
    Aqueous,
}

/// <summary>
/// A formula: how many atoms of each element and which charge. Written like <c>Ca(OH)2</c>, <c>CuSO4*5H2O</c>,
/// <c>[Fe(CN)6]^4-</c>, <c>SO4^2-</c>, <c>NH4+</c>, <c>e-</c>, with an optional state such as <c>(aq)</c>.
/// Two formulas are equal if composition, charge and state agree; isomers are therefore equal.
/// </summary>
public sealed class ChemicalFormula : IEquatable<ChemicalFormula>
{
    private const int MaxCount = 1_000_000;

    private readonly string _body;

    private ChemicalFormula(string body, ImmutableSortedDictionary<int, int> counts, int charge, Phase phase) =>
        (_body, Counts, Charge, Phase) = (body, counts, charge, phase);

    // atomic number to number of atoms
    internal ImmutableSortedDictionary<int, int> Counts { get; }

    /// <summary>The charge in elementary charges.</summary>
    public int Charge { get; }

    /// <summary>The state symbol.</summary>
    public Phase Phase { get; }

    /// <summary>The free electron, <c>e-</c>.</summary>
    public static ChemicalFormula Electron { get; } = new("e", ImmutableSortedDictionary<int, int>.Empty, -1, Phase.Unstated);

    /// <summary>Whether this is the free electron.</summary>
    public bool IsElectron => Counts.Count == 0;

    /// <summary>The elements contained, by atomic number.</summary>
    public IEnumerable<Element> Elements => Counts.Keys.Select(Element.Of);

    /// <summary>The number of atoms of an element in one formula unit.</summary>
    public int Count(Element element) => Counts.GetValueOrDefault((element ?? throw new ArgumentNullException(nameof(element))).AtomicNumber);

    /// <summary>The number of atoms of an element.</summary>
    public int Count(string element) => Counts.GetValueOrDefault(Element.Of(element).AtomicNumber);

    /// <summary>The number of atoms in the formula.</summary>
    public int Atoms => Counts.Values.Sum();

    /// <summary>Parses a formula.</summary>
    public static implicit operator ChemicalFormula(string text) => Parse(text);

    /// <summary>Parses a formula.</summary>
    /// <exception cref="FormatException">The text is not a formula.</exception>
    public static ChemicalFormula Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var body = text.Trim();
        var phase = Phase.Unstated;
        foreach (var (suffix, p) in new[] { ("(g)", Phase.Gas), ("(l)", Phase.Liquid), ("(s)", Phase.Solid), ("(aq)", Phase.Aqueous) })
        {
            if (body.EndsWith(suffix, StringComparison.Ordinal))
            {
                (body, phase) = (body[..^suffix.Length].TrimEnd(), p);
                break;
            }
        }

        if (body is "e-" or "e^-")
        {
            return phase == Phase.Unstated ? Electron : new("e", Electron.Counts, -1, phase);
        }

        var charge = 0;
        var caret = body.IndexOf('^');
        if (caret >= 0)
        {
            var tail = body[(caret + 1)..];
            var sign = tail.EndsWith('+') ? 1 : tail.EndsWith('-') ? -1 : 0;
            var digits = sign == 0 ? "" : tail[..^1];
            var size = digits.Length == 0 ? 1 : Number(digits, text);
            charge = sign == 0 ? throw Bad(text, "a charge ends in + or -") : sign * size;
            body = body[..caret];
        }
        else if (body.EndsWith('+') || body.EndsWith('-'))
        {
            charge = body[^1] == '+' ? 1 : -1;
            body = body[..^1];
            var digitsAt = body.AsSpan().IndexOfAnyInRange('0', '9');
            if (digitsAt > 0 && Element.TryOf(body[..digitsAt], out _) && body.AsSpan(digitsAt).IndexOfAnyExceptInRange('0', '9') < 0)
            {
                throw Bad(text, $"write {body[..digitsAt]}^{body[digitsAt..]}{text.Trim()[body.Length]} for the charge of one atom, or {body}^{text.Trim()[body.Length]} for {body}");
            }
        }

        var total = new Dictionary<int, long>();
        foreach (var part in body.Split('*', '·'))
        {
            var at = 0;
            var factor = ReadNumber(part, ref at, text) ?? 1;
            var counts = Group(part, ref at, text, '\0');
            foreach (var (z, n) in counts)
            {
                total[z] = total.GetValueOrDefault(z) + checked(n * factor);
                if (total[z] > MaxCount)
                {
                    throw Bad(text, "too many atoms");
                }
            }
        }

        return total.Count == 0
            ? throw Bad(text, "no element")
            : new(body, total.ToImmutableSortedDictionary(p => p.Key, p => (int)p.Value), charge, phase);
    }

    private static FormatException Bad(string text, string why) => new($"'{text}' is not a formula: {why}.");

    private static int Number(string digits, string text) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is > 0 and <= MaxCount
            ? n
            : throw Bad(text, $"'{digits}' is not a positive whole number");

    private static int? ReadNumber(string s, ref int at, string text)
    {
        var start = at;
        while (at < s.Length && char.IsAsciiDigit(s[at]))
        {
            at++;
        }

        return at == start ? null : Number(s[start..at], text);
    }

    private static Dictionary<int, long> Group(string s, ref int at, string text, char close, int depth = 0)
    {
        if (depth > 20)
        {
            throw Bad(text, "brackets nested too deeply");
        }

        var counts = new Dictionary<int, long>();
        while (at < s.Length)
        {
            var c = s[at];
            Dictionary<int, long> item;
            if (c is '(' or '[')
            {
                at++;
                item = Group(s, ref at, text, c == '(' ? ')' : ']', depth + 1);
            }
            else if (c == close)
            {
                at++;
                return counts.Count == 0 ? throw Bad(text, "empty brackets") : counts;
            }
            else if (char.IsAsciiLetterUpper(c))
            {
                var two = at + 1 < s.Length && char.IsAsciiLetterLower(s[at + 1]) ? s.Substring(at, 2) : null;
                Element? element;
                if (two is not null)
                {
                    at += 2;
                    Element.TryOf(two, out element);
                }
                else
                {
                    at++;
                    Element.TryOf(c.ToString(), out element);
                }

                item = element is null
                    ? throw Bad(text, $"'{two ?? c.ToString()}' is not an element symbol")
                    : new() { [element.AtomicNumber] = 1 };
            }
            else
            {
                throw Bad(text, $"'{c}' was not expected");
            }

            var times = ReadNumber(s, ref at, text) ?? 1;
            foreach (var (z, n) in item)
            {
                counts[z] = counts.GetValueOrDefault(z) + checked(n * times);
                if (counts[z] > MaxCount)
                {
                    throw Bad(text, "too many atoms");
                }
            }
        }

        return close != '\0' ? throw Bad(text, $"'{close}' is missing") : counts;
    }

    // ---- masses -------------------------------------------------------------------------------------

    /// <summary>
    /// The molar mass $M = \sum_i n_i A_i$, exact in the atomic weights used and reported in kg/mol. The mass of the
    /// electrons gained or lost by an ion is neglected.
    /// </summary>
    /// <param name="weights">
    /// Atomic weights of the caller (for isotopes, other data, or elements without a standard one):
    /// <c>(Element.Of("Tc"), 97.GramsPerMole())</c>; a plain number means kg/mol.
    /// </param>
    /// <exception cref="InvalidOperationException">An element has no standard atomic weight and none is given.</exception>
    public SiResult<MolarMass> MolarMass(params (Element Element, Si<MolarMass> Weight)[] weights)
    {
        var sum = Parts(weights).Aggregate(Rational.Zero, (s, p) => s + p.Mass) / 1000;
        Steps.AddValue($"Molar mass of {ToString()}", "M", sum);
        return new(Expression.Constant(sum));
    }

    /// <summary>The molar mass with the elements of the atomic weights named by symbol.</summary>
    public SiResult<MolarMass> MolarMass((string Element, Si<MolarMass> Weight) first, params (string Element, Si<MolarMass> Weight)[] others) =>
        MolarMass(Named(first, others));

    /// <summary>The share of each element in the mass.</summary>
    public IReadOnlyDictionary<Element, Rational> MassFractions(params (Element Element, Si<MolarMass> Weight)[] weights)
    {
        var parts = Parts(weights);
        var sum = parts.Aggregate(Rational.Zero, (s, p) => s + p.Mass);
        return sum.IsZero
            ? throw new InvalidOperationException("The free electron has no mass fractions.")
            : parts.ToDictionary(p => p.Element, p => p.Mass / sum);
    }

    /// <summary>The mass fractions with the elements of the atomic weights named by symbol.</summary>
    public IReadOnlyDictionary<Element, Rational> MassFractions((string Element, Si<MolarMass> Weight) first, params (string Element, Si<MolarMass> Weight)[] others) =>
        MassFractions(Named(first, others));

    internal static (Element Element, Si<MolarMass> Weight)[] Named(
        (string Element, Si<MolarMass> Weight) first, (string Element, Si<MolarMass> Weight)[] others) =>
        [.. (others ?? []).Prepend(first).Select(w => (Element.Of(w.Element), w.Weight))];

    // the mass of every element in g per mol of the substance
    private List<(Element Element, Rational Mass)> Parts((Element Element, Si<MolarMass> Weight)[] weights)
    {
        var own = (weights ?? []).ToDictionary(
            w => (w.Element ?? throw new ArgumentNullException(nameof(weights))).AtomicNumber,
            w => ChemistryMath.Number(w.Weight.Value, nameof(weights)) * 1000);
        if (own.Values.Any(w => w <= Rational.Zero))
        {
            throw new ArgumentOutOfRangeException(nameof(weights), "Atomic weights are positive.");
        }

        return [.. Counts.Select(p =>
        {
            var element = Element.Of(p.Key);
            var weight = own.TryGetValue(p.Key, out var w) ? w
                : element.AtomicWeight ?? throw new InvalidOperationException(
                    $"{element.Name} has no standard atomic weight; pass the weight of the isotope meant.");
            return (element, weight * p.Value);
        })];
    }

    /// <summary>The empirical formula: all numbers of atoms divided by their greatest common divisor (charge dropped).</summary>
    public ChemicalFormula Empirical()
    {
        var divisor = Counts.Values.Aggregate(0, Gcd);
        return divisor <= 1 && Charge == 0 ? this : FromCounts(Counts.ToImmutableSortedDictionary(p => p.Key, p => p.Value / Math.Max(1, divisor)));
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    // Hill order: carbon, hydrogen, then the other symbols alphabetically
    internal static ChemicalFormula FromCounts(ImmutableSortedDictionary<int, int> counts)
    {
        var carbon = counts.ContainsKey(6);
        var body = string.Concat(counts.Keys.Select(Element.Of)
            .OrderBy(e => carbon && e.Symbol == "C" ? 0 : carbon && e.Symbol == "H" ? 1 : 2)
            .ThenBy(e => e.Symbol, StringComparer.Ordinal)
            .Select(e => counts[e.AtomicNumber] == 1 ? e.Symbol : e.Symbol + counts[e.AtomicNumber].ToString(CultureInfo.InvariantCulture)));
        return new(body, counts, 0, Phase.Unstated);
    }

    // ---- output -------------------------------------------------------------------------------------

    private string ChargeText => Charge == 0 ? ""
        : (Math.Abs(Charge) == 1 ? "" : Math.Abs(Charge).ToString(CultureInfo.InvariantCulture)) + (Charge > 0 ? "+" : "-");

    private string PhaseText => Phase switch { Phase.Gas => "(g)", Phase.Liquid => "(l)", Phase.Solid => "(s)", Phase.Aqueous => "(aq)", _ => "" };

    /// <inheritdoc/>
    public override string ToString() =>
        _body + (Charge == 0 ? "" : IsElectron || (Math.Abs(Charge) == 1 && !CountedAtom) ? ChargeText : "^" + ChargeText) + PhaseText;

    // one element written with a number, where a bare sign would read as a charge
    private bool CountedAtom => Counts.Count == 1 && char.IsAsciiDigit(_body[^1]);

    // the body with digits that count atoms turned into subscripts; leading factors of parts stay on the line
    private string Markup(Func<string, string> symbol, Func<string, string> subscript, string dot)
    {
        var parts = _body.Split('*', '·').Select(part =>
        {
            var text = new StringBuilder();
            var at = 0;
            while (at < part.Length && char.IsAsciiDigit(part[at]))
            {
                text.Append(part[at++]);
            }

            while (at < part.Length)
            {
                var start = at;
                if (char.IsAsciiDigit(part[at]))
                {
                    while (at < part.Length && char.IsAsciiDigit(part[at]))
                    {
                        at++;
                    }

                    text.Append(subscript(part[start..at]));
                }
                else
                {
                    at++;
                    while (at < part.Length && char.IsAsciiLetterLower(part[at]))
                    {
                        at++;
                    }

                    var piece = part[start..at];
                    text.Append(char.IsAsciiLetter(piece[0]) ? symbol(piece) : piece);
                }
            }

            return text.ToString();
        });
        return string.Join(dot, parts);
    }

    /// <summary>For example $\mathrm{SO}_{4}^{2-}$.</summary>
    public string ToLatex() =>
        Markup(s => $@"\mathrm{{{s}}}", n => $"_{{{n}}}", @" \cdot ")
        + (Charge == 0 ? "" : $"^{{{ChargeText}}}")
        + (Phase == Phase.Unstated ? "" : $@"\,\mathrm{{{PhaseText}}}");

    /// <summary>Typst math.</summary>
    public string ToTypst() =>
        Markup(s => $"upright(\"{s}\")", n => $"_({n}) ", " dot.op ").TrimEnd()
        + (Charge == 0 ? "" : $"^(\"{ChargeText}\")")
        + (Phase == Phase.Unstated ? "" : $" upright(\"{PhaseText}\")");

    /// <summary>Presentation MathML.</summary>
    public string ToMathML()
    {
        var body = Markup(s => $"<mi mathvariant=\"normal\">{s}</mi>", n => $"\u0001{n}\u0002", "<mo>·</mo>");
        body = System.Text.RegularExpressions.Regex.Replace(body,
            "(<mi mathvariant=\"normal\">[A-Za-z]+</mi>|<mo>[\\)\\]]</mo>|[\\)\\]])\u0001(\\d+)\u0002", "<msub>$1<mn>$2</mn></msub>");
        body = body.Replace("(", "<mo>(</mo>").Replace(")", "<mo>)</mo>").Replace("[", "<mo>[</mo>").Replace("]", "<mo>]</mo>");
        if (Charge != 0)
        {
            body = $"<msup><mrow>{body}</mrow><mrow><mn>{(Math.Abs(Charge) == 1 ? "" : Math.Abs(Charge))}</mn><mo>{(Charge > 0 ? "+" : "−")}</mo></mrow></msup>";
        }

        return $"<math xmlns=\"http://www.w3.org/1998/Math/MathML\"><mrow>{body}<mtext>{PhaseText}</mtext></mrow></math>";
    }

    // ---- equality and reaction syntax ---------------------------------------------------------------

    /// <inheritdoc/>
    public bool Equals(ChemicalFormula? other) =>
        other is not null && Charge == other.Charge && Phase == other.Phase && Counts.SequenceEqual(other.Counts);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ChemicalFormula f && Equals(f);

    /// <inheritdoc/>
    public override int GetHashCode() => Counts.Aggregate(HashCode.Combine(Charge, Phase), (h, p) => HashCode.Combine(h, p.Key, p.Value));

    /// <summary>A stoichiometric coefficient: <c>2 * water</c>.</summary>
    public static ReactionSide operator *(int coefficient, ChemicalFormula formula) => new ReactionTerm(coefficient, formula);

    /// <summary>Two species on one side of a reaction.</summary>
    public static ReactionSide operator +(ChemicalFormula left, ChemicalFormula right) => (ReactionSide)left + right;

    /// <summary>Text joined with a formula is text, although a string also converts to a formula.</summary>
    public static string operator +(string left, ChemicalFormula right) => string.Concat(left, right?.ToString());

    /// <summary>Text joined with a formula is text.</summary>
    public static string operator +(ChemicalFormula left, string right) => string.Concat(left?.ToString(), right);

    /// <summary>A reaction: <c>(H2 + O2) &gt;&gt; water</c>.</summary>
    public static Reaction operator >>(ChemicalFormula left, ChemicalFormula right) => new(left, right);
}
