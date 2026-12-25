#nullable enable

namespace AxiomSharp.Logic;

/// <summary>
/// Parser for propositional formulas written the way they are written on paper, in logic, programming, word and
/// engineering notation. All spellings may be mixed; words are accepted in any case.
/// </summary>
/// <remarks>
/// <list type="table">
/// <listheader><term>Binding (loosest first)</term><description>Spellings</description></listheader>
/// <item><term>1. $\Leftrightarrow$, left-associative</term><description><c>&lt;-&gt;</c>, <c>&lt;=&gt;</c>, <c>↔</c>, <c>⇔</c>, <c>iff</c></description></item>
/// <item><term>2. $\Rightarrow$, right-associative</term><description><c>-&gt;</c>, <c>=&gt;</c>, <c>→</c>, <c>⇒</c></description></item>
/// <item><term>3. $\vee$ and NOR</term><description><c>|</c>, <c>||</c>, <c>+</c>, <c>∨</c>, <c>or</c>; <c>nor</c></description></item>
/// <item><term>4. $\oplus$</term><description><c>^</c>, <c>⊕</c>, <c>xor</c></description></item>
/// <item><term>5. $\wedge$ and NAND</term><description><c>&amp;</c>, <c>&amp;&amp;</c>, <c>*</c>, <c>·</c>, <c>∧</c>, <c>and</c>, juxtaposition (engineering notation); <c>nand</c></description></item>
/// <item><term>6. prefix $\neg$</term><description><c>~</c>, <c>!</c>, <c>-</c>, <c>¬</c>, <c>not</c></description></item>
/// <item><term>7. postfix $\neg$</term><description><c>a'</c> (also <c>’</c>, <c>′</c>)</description></item>
/// <item><term>8. atoms</term><description>parentheses, <c>0</c>/<c>1</c>, <c>false</c>/<c>true</c>, <c>⊥</c>/<c>⊤</c>, variables</description></item>
/// </list>
/// A variable starts with a letter or <c>_</c> and continues with letters, digits and <c>_</c>; the words above are
/// reserved. A formula that contains <c>+</c>, <c>*</c>, <c>·</c> or a prime is in <em>engineering notation</em>: there
/// factors written next to each other are a product and a name of letters only is split into its letters (<c>ab'</c> is
/// $a \wedge \neg b$), while names with digits or <c>_</c> stay whole. The minus is only a negation: <c>a - b</c> is an
/// error. The precedence differs from the C# operators (<c>&gt;&gt;</c> binds tighter than <c>&amp;</c> in C#, but
/// $\Rightarrow$ binds looser than $\wedge$ here). <see cref="BooleanExpression.ToString(BooleanStyle)"/> writes formulas
/// that this parser reads back, and so is <c>ToString()</c>: <c>(NOT(a) IFF b)</c>.
/// </remarks>
public static class BooleanParser
{
    internal const string EngineeringMarks = "+*·'’′";

    private static readonly string[] Symbols = ["<->", "<=>", "->", "=>", "||", "&&"];
    private static readonly string[] Keywords = ["and", "or", "not", "xor", "nand", "nor", "iff", "true", "false"];

    internal static bool IsKeyword(string text) => Keywords.Contains(text, StringComparer.OrdinalIgnoreCase);

    /// <summary>Parses <paramref name="text"/>; throws <see cref="FormatException"/> with the position on a syntax error.</summary>
    public static BooleanExpression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        bool engineering = text.AsSpan().IndexOfAny(EngineeringMarks) >= 0;
        var reader = new Reader(Tokenize(text, engineering), engineering, text);
        var result = reader.Iff();
        return reader.AtEnd ? result : throw reader.Error();
    }

    /// <summary>Tries to parse <paramref name="text"/>; <c>false</c> on a syntax error.</summary>
    public static bool TryParse(string? text, out BooleanExpression? result)
    {
        result = null;
        if (text is null)
        {
            return false;
        }

        try { result = Parse(text); return true; }
        catch (FormatException) { return false; }
    }

    private static bool IsNameStart(char c) => char.IsLetter(c) || c == '_';

    private static List<(string Text, int Position)> Tokenize(string s, bool engineering)
    {
        var tokens = new List<(string, int)>();
        int pos = 0;
        while (pos < s.Length)
        {
            char c = s[pos];
            if (char.IsWhiteSpace(c))
            {
                pos++;
                continue;
            }

            int start = pos;
            if (IsNameStart(c))
            {
                while (pos < s.Length && (char.IsLetterOrDigit(s[pos]) || s[pos] == '_'))
                {
                    pos++;
                }

                var name = s[start..pos];
                if (engineering && name.Length > 1 && name.All(char.IsLetter) && !IsKeyword(name))
                {
                    tokens.AddRange(name.Select((letter, i) => (letter.ToString(), start + i)));
                    continue;
                }
            }
            else if (char.IsDigit(c))
            {
                while (pos < s.Length && char.IsDigit(s[pos]))
                {
                    pos++;
                }
            }
            else
            {
                var symbol = Array.Find(Symbols, t => s.AsSpan(start).StartsWith(t, StringComparison.Ordinal));
                pos += symbol?.Length ?? 1;
            }

            tokens.Add((s[start..pos], start));
        }

        return tokens;
    }

    private sealed class Reader(List<(string Text, int Position)> tokens, bool engineering, string text)
    {
        private int _pos;

        public bool AtEnd => _pos == tokens.Count;

        private string Next => AtEnd ? "" : tokens[_pos].Text;

        public FormatException Error(string? expected = null)
        {
            var message = Next is "-" or "−"
                ? "'-' is a negation, not a difference (for \"a and not b\" write a & -b)"
                : expected ?? (AtEnd ? "unexpected end of input" : $"unexpected '{Next}'");
            return new($"{message} at position {(AtEnd ? text.Length : tokens[_pos].Position)} in \"{text}\"");
        }

        private bool Eat(params ReadOnlySpan<string> any)
        {
            foreach (var t in any)
            {
                if (Next.Equals(t, StringComparison.OrdinalIgnoreCase))
                {
                    _pos++;
                    return true;
                }
            }

            return false;
        }

        public BooleanExpression Iff()
        {
            var left = Implies();
            while (Eat("<->", "<=>", "↔", "⇔", "iff"))
            {
                left = left.Iff(Implies());
            }

            return left;
        }

        private BooleanExpression Implies()
        {
            var left = Or();
            return Eat("->", "=>", "→", "⇒") ? left.Implies(Implies()) : left;
        }

        private BooleanExpression Or()
        {
            var left = Xor();
            while (true)
            {
                if (Eat("+", "||", "|", "∨", "or")) { left |= Xor(); }
                else if (Eat("nor")) { left = left.Nor(Xor()); }
                else { return left; }
            }
        }

        private BooleanExpression Xor()
        {
            var left = And();
            while (Eat("^", "⊕", "xor"))
            {
                left ^= And();
            }

            return left;
        }

        private BooleanExpression And()
        {
            var left = Not();
            while (true)
            {
                if (Eat("*", "·", "&&", "&", "∧", "and")) { left &= Not(); }
                else if (Eat("nand")) { left = left.Nand(Not()); }
                else if (engineering && StartsFactor()) { left &= Not(); }
                else { return left; }
            }
        }

        // a minus is never a factor start: "a -b" must not silently mean "a and not b"
        private bool StartsFactor()
            => Next is "(" or "!" or "~" or "¬" or "⊤" or "⊥" or "0" or "1"
               || (Next.Length > 0 && IsNameStart(Next[0])
                   && (!IsKeyword(Next) || Next.ToLowerInvariant() is "not" or "true" or "false"));

        private BooleanExpression Not()
        {
            if (Eat("!", "~", "¬", "-", "−", "not"))
            {
                return !Not();
            }

            var atom = Atom();
            while (Eat("'", "’", "′"))
            {
                atom = !atom;
            }

            return atom;
        }

        private BooleanExpression Atom()
        {
            if (Eat("("))
            {
                var inner = Iff();
                return Eat(")") ? inner : throw Error("expected ')'");
            }

            if (Eat("⊤", "true", "1"))
            {
                return BooleanExpression.True;
            }

            if (Eat("⊥", "false", "0"))
            {
                return BooleanExpression.False;
            }

            var name = Next;
            if (name.Length == 0 || !IsNameStart(name[0]) || IsKeyword(name))
            {
                throw Error();
            }

            _pos++;
            return BooleanExpression.Variable(name);
        }
    }
}
