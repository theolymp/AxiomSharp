#nullable enable

namespace AxiomSharp.Logic;

/// <summary>
/// Parser for propositional formulas written the way they are written on paper.
/// </summary>
/// <remarks>
/// Grammar, loosest binding first: $\Leftrightarrow$ (<c>&lt;-&gt;</c>, <c>&lt;=&gt;</c>, <c>↔</c>, <c>⇔</c>), $\Rightarrow$
/// (<c>-&gt;</c>, <c>=&gt;</c>, <c>→</c>, <c>⇒</c>; right-associative), $\vee$ (<c>|</c>, <c>||</c>, <c>∨</c>), $\oplus$
/// (<c>^</c>, <c>⊕</c>), $\wedge$ (<c>&amp;</c>, <c>&amp;&amp;</c>, <c>∧</c>), $\neg$ (<c>!</c>, <c>~</c>, <c>¬</c>), then
/// parentheses, the constants <c>true</c>/<c>false</c> (<c>⊤</c>/<c>⊥</c>) and identifiers
/// (<c>[A-Za-z_][A-Za-z0-9_']*</c>) as variables. Note that the precedence differs from the C# operators
/// (<c>&gt;&gt;</c> binds tighter than <c>&amp;</c> in C#, but $\Rightarrow$ binds looser than $\wedge$ here).
/// </remarks>
public static class BooleanParser
{
    /// <summary>Parses <paramref name="text"/>; throws <see cref="FormatException"/> with the position on a syntax error.</summary>
    public static BooleanExpression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var p = new State(text);
        var result = p.Iff();
        p.SkipWs();
        if (p.Pos < text.Length)
        {
            throw p.Error($"unexpected '{text[p.Pos]}'");
        }

        return result;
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

    private sealed class State(string s)
    {
        public int Pos;
        public void SkipWs()
        {
            while (Pos < s.Length && char.IsWhiteSpace(s[Pos]))
            {
                Pos++;
            }
        }
        public FormatException Error(string msg) => new($"{msg} at position {Pos} in \"{s}\"");

        private bool Eat(params string[] tokens)
        {
            SkipWs();
            foreach (var t in tokens)
            {
                if (string.CompareOrdinal(s, Pos, t, 0, t.Length) == 0) { Pos += t.Length; return true; }
            }

            return false;
        }

        public BooleanExpression Iff()
        {
            var left = Implies();
            while (Eat("<->", "<=>", "↔", "⇔"))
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
            while (Eat("||", "|", "∨"))
            {
                left = left | Xor();
            }

            return left;
        }

        private BooleanExpression Xor()
        {
            var left = And();
            while (Eat("^", "⊕"))
            {
                left = left ^ And();
            }

            return left;
        }

        private BooleanExpression And()
        {
            var left = Not();
            while (Eat("&&", "&", "∧"))
            {
                left = left & Not();
            }

            return left;
        }

        private BooleanExpression Not()
            => Eat("!", "~", "¬") ? !Not() : Atom();

        private BooleanExpression Atom()
        {
            if (Eat("(")) { var e = Iff(); if (!Eat(")")) { throw Error("expected ')'"); } return e; }
            if (Eat("⊤"))
            {
                return BooleanExpression.True;
            }

            if (Eat("⊥"))
            {
                return BooleanExpression.False;
            }

            SkipWs();
            int start = Pos;
            if (Pos < s.Length && (char.IsLetter(s[Pos]) || s[Pos] == '_'))
            {
                while (Pos < s.Length && (char.IsLetterOrDigit(s[Pos]) || s[Pos] == '_' || s[Pos] == '\''))
                {
                    Pos++;
                }

                var name = s[start..Pos];
                if (name.Equals("true", StringComparison.OrdinalIgnoreCase))
                {
                    return BooleanExpression.True;
                }

                if (name.Equals("false", StringComparison.OrdinalIgnoreCase))
                {
                    return BooleanExpression.False;
                }

                return BooleanExpression.Variable(name);
            }
            throw Error(Pos < s.Length ? $"unexpected '{s[Pos]}'" : "unexpected end of input");
        }
    }
}
