#nullable enable

namespace AxiomSharp.Logic;

/// <summary>Notations for <see cref="BooleanExpression.ToString(BooleanStyle)"/>; all are read by <see cref="BooleanParser"/>.</summary>
public enum BooleanStyle
{
    /// <summary>Logic symbols: <c>¬a ∧ b ∨ c → d</c>.</summary>
    Symbols,

    /// <summary>C# operators: <c>!a &amp; b | c -> d</c>. C# has no operator of the right precedence for $\Rightarrow$ and $\Leftrightarrow$.</summary>
    CSharp,

    /// <summary>Switching algebra: <c>a'b + c</c>. Names of letters only must have a single letter.</summary>
    Engineering,
}

// Writes the minimal parentheses for the grammar of BooleanParser, so that the text reads back to the same tree.
internal static class BooleanPrinter
{
    private const int IffLevel = 1, ImpliesLevel = 2, OrLevel = 3, XorLevel = 4, AndLevel = 5, NotLevel = 6, AtomLevel = 7;

    public static string Print(BooleanExpression expression, BooleanStyle style)
    {
        if (!Enum.IsDefined(style))
        {
            throw new ArgumentOutOfRangeException(nameof(style));
        }

        var text = Write(expression, style, IffLevel, juxtapose: true);

        // without an engineering mark "ab" would be read as one name
        return style == BooleanStyle.Engineering && text.AsSpan().IndexOfAny(BooleanParser.EngineeringMarks) < 0
            ? Write(expression, style, IffLevel, juxtapose: false)
            : text;
    }

    private static string Write(BooleanExpression e, BooleanStyle style, int minimum, bool juxtapose)
    {
        string Child(BooleanExpression child, int level) => Write(child, style, level, juxtapose);
        string Binary(BooleanExpression l, string symbols, string csharp, BooleanExpression r, int left, int right, string? engineering = null)
        {
            var op = style switch { BooleanStyle.Symbols => symbols, BooleanStyle.CSharp => csharp, _ => engineering ?? csharp };
            return $"{Child(l, left)} {op} {Child(r, right)}";
        }

        var (text, own) = e switch
        {
            BooleanConstant c => (style switch
            {
                BooleanStyle.Symbols => c.Value ? "⊤" : "⊥",
                BooleanStyle.CSharp => c.Value ? "true" : "false",
                _ => c.Value ? "1" : "0",
            }, AtomLevel),
            BooleanVariable v => (Name(v.Name, style), AtomLevel),
            NotExpression n => style switch
            {
                BooleanStyle.Symbols => ("¬" + Child(n.Operand, NotLevel), NotLevel),
                BooleanStyle.CSharp => ("!" + Child(n.Operand, NotLevel), NotLevel),
                _ => (Child(n.Operand, AtomLevel) + "'", AtomLevel),
            },
            AndExpression a => (style == BooleanStyle.Engineering
                ? Product(Child(a.Left, AndLevel), Child(a.Right, NotLevel), juxtapose)
                : Binary(a.Left, "∧", "&", a.Right, AndLevel, NotLevel), AndLevel),
            XorExpression x => (Binary(x.Left, "⊕", "^", x.Right, XorLevel, AndLevel, "⊕"), XorLevel),
            OrExpression o => (Binary(o.Left, "∨", "|", o.Right, OrLevel, XorLevel, "+"), OrLevel),
            ImpliesExpression i => (Binary(i.Antecedent, "→", "->", i.Consequent, OrLevel, ImpliesLevel), ImpliesLevel),
            IffExpression i => (Binary(i.Left, "↔", "<->", i.Right, IffLevel, ImpliesLevel), IffLevel),

            // predicate formulas are outside the propositional grammar
            UniversalQuantifierExpression q => ($"∀{q.BoundVariable} ({Child(q.Predicate, IffLevel)})", AtomLevel),
            ExistentialQuantifierExpression q => ($"∃{q.BoundVariable} ({Child(q.Predicate, IffLevel)})", AtomLevel),
            BoundedUniversalQuantifierExpression q => ($"∀{q.BoundVariable}∈{q.Domain} ({Child(q.Predicate, IffLevel)})", AtomLevel),
            BoundedExistentialQuantifierExpression q => ($"∃{q.BoundVariable}∈{q.Domain} ({Child(q.Predicate, IffLevel)})", AtomLevel),
            NaryPredicateExpression { PredicateName: "=", Arguments.Count: 2 } => ($"({e})", AtomLevel),
            _ => (e.ToString(), AtomLevel),
        };
        return own < minimum ? $"({text})" : text;
    }

    private static string Name(string name, BooleanStyle style)
        => style == BooleanStyle.Engineering && name.Length > 1 && name.All(char.IsLetter)
            ? throw new InvalidOperationException(
                $"Engineering notation reads \"{name}\" as a product of letters; use one-letter names, names with digits (x1) or another style.")
            : name;

    // juxtaposition where the two sides cannot merge into another name or a reserved word, else "·"
    private static string Product(string left, string right, bool juxtapose)
    {
        bool closed = left[^1] is ')' or '\'';
        bool opens = right[0] == '(';
        bool letterEnd = EndsWithSingleLetters(left);
        bool letterStart = char.IsLetter(right[0]) && (right.Length == 1 || !(char.IsLetterOrDigit(right[1]) || right[1] == '_'));
        bool safe = juxtapose && (closed ? opens || char.IsLetter(right[0]) : letterEnd && (opens || letterStart));
        if (safe && letterEnd && letterStart && BooleanParser.IsKeyword(TrailingLetters(left) + right[0]))
        {
            safe = false;
        }

        return safe ? left + right : $"{left} · {right}";
    }

    private static string TrailingLetters(string text)
    {
        int start = text.Length;
        while (start > 0 && char.IsLetter(text[start - 1]))
        {
            start--;
        }

        return text[start..];
    }

    // true if the text ends in letters that are not the tail of a name such as x1a or _a
    private static bool EndsWithSingleLetters(string text)
    {
        int start = text.Length - TrailingLetters(text).Length;
        return start < text.Length && (start == 0 || !(char.IsDigit(text[start - 1]) || text[start - 1] == '_'));
    }
}
