#nullable enable

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AxiomSharp.Core.Notation;

public sealed partial class TypstReader
{
    // Upper bounds of the expansion: loop iterations per formula, nesting of #for/#if, and length of the expanded text.
    private const int MaxIterations = 1000, MaxNesting = 8, MaxLength = 100_000;

    private sealed class Budget { public int Iterations; }

    // `#for i in range(1, 4) [x_i #if i < 3 [+]]` and `#if a < b [then] else [otherwise]` over integer constants (numbers and numeric
    // `#let` constants): expanded to text before reading, like the #let definitions. A loop variable is replaced where it stands as a
    // name (`i`, `#i`). Bodies are `[...]`, `{...}` or `$...$`. What cannot be evaluated, or exceeds the caps, is dropped and reported.
    private static string ExpandControl(string s, Dictionary<string, Definition> defs, List<string> unknown, int nesting = 0, Budget? budget = null)
    {
        budget ??= new Budget();
        int at = FindControl(s, 0);
        if (at < 0)
        {
            return s;
        }

        var sb = new StringBuilder();
        int pos = 0;
        while (at >= 0)
        {
            sb.Append(s, pos, at - pos);
            pos = at + (s.AsSpan(at).StartsWith("#for") ? ForStatement(s, at, defs, unknown, nesting, budget, sb) : IfStatement(s, at, defs, unknown, nesting, budget, sb));
            if (sb.Length > MaxLength) { unknown.Add("#for (expansion too long)"); return sb.ToString(0, MaxLength); }
            at = FindControl(s, pos);
        }
        sb.Append(s, pos, s.Length - pos);
        return sb.ToString();
    }

    private static int FindControl(string s, int from)
    {
        for (int i = s.IndexOf('#', from); i >= 0; i = s.IndexOf('#', i + 1))
        {
            foreach (var word in new[] { "#for", "#if" })
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) == 0 && (i + word.Length >= s.Length || !char.IsLetterOrDigit(s[i + word.Length]) && s[i + word.Length] != '_'))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    // The index after the closing bracket (or $) of the group that starts at i, or -1.
    private static int GroupEnd(string s, int i)
    {
        if (i >= s.Length)
        {
            return -1;
        }

        if (s[i] == '$') { int e = s.IndexOf('$', i + 1); return e < 0 ? -1 : e + 1; }
        char open = s[i], close = open == '[' ? ']' : open == '{' ? '}' : '\0';
        if (close == '\0')
        {
            return -1;
        }

        int depth = 0;
        bool inString = false;
        for (int k = i; k < s.Length; k++)
        {
            if (s[k] == '\\') { k++; continue; }
            if (s[k] == '"')
            {
                inString = !inString;
            }

            if (inString)
            {
                continue;
            }

            if (s[k] == open)
            {
                depth++;
            }
            else if (s[k] == close && --depth == 0)
            {
                return k + 1;
            }
        }
        return -1;
    }

    private static string GroupBody(string s, int start, int end) => s[(start + 1)..(end - 1)];

    private static int SkipWhite(string s, int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
        {
            i++;
        }

        return i;
    }

    // The end of the #if statement at `at` (after its last body), or -1.
    private static int IfEnd(string s, int at, out int condEnd, out int thenEnd, out int elseStart)
    {
        condEnd = at + 3;
        while (condEnd < s.Length && s[condEnd] is not ('[' or '{' or '$'))
        {
            condEnd++;
        }

        thenEnd = GroupEnd(s, condEnd);
        elseStart = -1;
        if (thenEnd < 0)
        {
            return -1;
        }

        int w = SkipWhite(s, thenEnd);
        if (string.CompareOrdinal(s, w, "else", 0, 4) != 0)
        {
            return thenEnd;
        }

        int g = SkipWhite(s, w + 4);
        elseStart = g;
        return g < s.Length && string.CompareOrdinal(s, g, "#if", 0, 3) == 0 ? IfEnd(s, g, out _, out _, out _) : GroupEnd(s, g);
    }

    // Returns the number of characters consumed from `at`.
    private static int IfStatement(string s, int at, Dictionary<string, Definition> defs, List<string> unknown, int nesting, Budget budget, StringBuilder sb)
    {
        int end = IfEnd(s, at, out int condEnd, out int thenEnd, out int elseStart);
        if (end < 0 || elseStart >= 0 && GroupEnd(s, elseStart) < 0 && string.CompareOrdinal(s, elseStart, "#if", 0, 3) != 0)
        {
            unknown.Add("#if");
            return s.Length - at;
        }
        if (nesting > MaxNesting) { unknown.Add("#if (nested too deeply)"); return end - at; }
        bool? value = EvaluateCondition(s[(at + 3)..condEnd], defs);
        if (value is null) { unknown.Add("#if"); return end - at; }
        string chosen = value.Value ? GroupBody(s, condEnd, thenEnd)
            : elseStart < 0 ? ""
            : s[elseStart] == '#' ? s[elseStart..end]
            : GroupBody(s, elseStart, end);
        sb.Append(ExpandControl(chosen, defs, unknown, nesting + 1, budget));
        return end - at;
    }

    private static int ForStatement(string s, int at, Dictionary<string, Definition> defs, List<string> unknown, int nesting, Budget budget, StringBuilder sb)
    {
        var m = ForHeader().Match(s, at);
        if (!m.Success || m.Index != at) { unknown.Add("#for"); return 4; }
        int bodyStart = m.Index + m.Length, bodyEnd = GroupEnd(s, bodyStart);
        if (bodyEnd < 0) { unknown.Add("#for"); return m.Length; }
        int consumed = bodyEnd - at;
        var args = m.Groups[2].Value.Split(',', StringSplitOptions.TrimEntries);
        var numbers = args.Select(a => ToInteger(a, defs)).ToArray();
        if (nesting > MaxNesting || args.Length is < 1 or > 3 || numbers.Any(n => n is null))
        {
            unknown.Add("#for");
            return consumed;
        }
        long first = numbers.Length == 1 ? 0 : numbers[0]!.Value, last = numbers.Length == 1 ? numbers[0]!.Value : numbers[1]!.Value;
        long step = numbers.Length == 3 ? numbers[2]!.Value : 1;
        if (step == 0) { unknown.Add("#for"); return consumed; }
        string body = GroupBody(s, bodyStart, bodyEnd), name = m.Groups[1].Value;
        var pattern = new Regex(@"(?<![\p{L}\p{N}])#?" + Regex.Escape(name) + @"(?![\p{L}\p{N}_])");
        for (long k = first; step > 0 ? k < last : k > last; k += step)
        {
            if (++budget.Iterations > MaxIterations) { unknown.Add("#for (too many iterations)"); break; }
            var text = pattern.Replace(body, k.ToString(CultureInfo.InvariantCulture));
            sb.Append(ExpandControl(text, defs, unknown, nesting + 1, budget));
            if (sb.Length > MaxLength)
            {
                break;
            }
        }
        return consumed;
    }

    [GeneratedRegex(@"#for\s+([\p{L}][\p{L}\p{N}_]*)\s+in\s+range\(([^)]*)\)\s*")]
    private static partial Regex ForHeader();

    private static long? ToInteger(string text, Dictionary<string, Definition> defs)
        => CodeExpression.Evaluate(text, defs) is long n ? n : null;

    // Comparisons of integer expressions, combined with `and`, `or`, `not` and parentheses (null = cannot evaluate).
    private static bool? EvaluateCondition(string cond, Dictionary<string, Definition> defs)
        => CodeExpression.Evaluate(cond, defs) is bool b ? b : null;

    // The part of Typst's code expressions the reader evaluates: integer `+ - *`, comparisons and `and`, `or`, `not`.
    // A value is a long or a bool; null means the text is something else. As in Typst, `n-1` is a name and `n - 1` a difference.
    private sealed class CodeExpression
    {
        private const int MaxTokens = 200;

        private readonly string[] _tokens;
        private readonly Dictionary<string, Definition> _defs;
        private int _next;

        private CodeExpression(string[] tokens, Dictionary<string, Definition> defs)
        {
            _tokens = tokens;
            _defs = defs;
        }

        public static object? Evaluate(string text, Dictionary<string, Definition> defs)
        {
            var matches = Token().Matches(text);
            if (matches.Count is 0 or > MaxTokens || Token().Replace(text, "").AsSpan().Trim().Length > 0)
            {
                return null;
            }

            var reader = new CodeExpression([.. matches.Select(m => m.Value)], defs);
            try
            {
                var value = reader.Or();
                return reader._next == reader._tokens.Length ? value : null;
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        private bool Take(string token)
        {
            if (_next < _tokens.Length && _tokens[_next] == token)
            {
                _next++;
                return true;
            }

            return false;
        }

        private object? Or()
        {
            var value = And();
            while (Take("or"))
            {
                var right = And();
                value = value is bool a && right is bool b ? a || b : null;
            }

            return value;
        }

        private object? And()
        {
            var value = Not();
            while (Take("and"))
            {
                var right = Not();
                value = value is bool a && right is bool b ? a && b : null;
            }

            return value;
        }

        private object? Not()
        {
            if (Take("not"))
            {
                return Not() is bool b ? !b : null;
            }

            return Compare();
        }

        private object? Compare()
        {
            var value = Sum();
            if (_next >= _tokens.Length || _tokens[_next] is not ("==" or "!=" or "<" or "<=" or ">" or ">="))
            {
                return value;
            }

            string op = _tokens[_next++];
            var right = Sum();
            if (value is not long a || right is not long b)
            {
                return null;
            }

            return op switch
            {
                "==" => a == b,
                "!=" => a != b,
                "<" => a < b,
                "<=" => a <= b,
                ">" => a > b,
                _ => a >= b,
            };
        }

        private object? Sum()
        {
            var value = Product();
            while (_next < _tokens.Length && _tokens[_next] is "+" or "-")
            {
                bool plus = _tokens[_next++] == "+";
                var right = Product();
                value = value is long a && right is long b ? checked(plus ? a + b : a - b) : null;
            }

            return value;
        }

        private object? Product()
        {
            var value = Factor();
            while (Take("*"))
            {
                var right = Factor();
                value = value is long a && right is long b ? checked(a * b) : null;
            }

            return value;
        }

        private object? Factor()
        {
            if (Take("-"))
            {
                return Factor() is long n ? checked(-n) : null;
            }

            if (Take("+"))
            {
                return Factor() is long n ? n : null;
            }

            if (Take("("))
            {
                var inner = Or();
                return Take(")") ? inner : null;
            }

            if (_next >= _tokens.Length)
            {
                return null;
            }

            var token = _tokens[_next++].TrimStart('#');
            if (long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out long number))
            {
                return number;
            }

            return _defs.TryGetValue(token, out var d) && d.Parameters is null
                   && long.TryParse(d.Body, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number) ? number : null;
        }
    }

    [GeneratedRegex(@"#?[\p{L}_][\p{L}\p{N}_-]*|[0-9]+|==|!=|<=|>=|[<>+*()-]")]
    private static partial Regex Token();
}
