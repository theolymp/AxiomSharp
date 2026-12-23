#nullable enable

using System.Text;

namespace AxiomSharp.Core.Notation;

/// <summary>
/// Expands user macros of a LaTeX formula before it is read: <c>\newcommand</c>, <c>\renewcommand</c>,
/// <c>\providecommand</c> (with up to nine parameters and an optional first parameter with a default),
/// <c>\def\name#1#2{...}</c>, <c>\let\name\target</c> (also with <c>=</c>) and <c>\DeclareMathOperator</c> (also the starred form).
/// </summary>
/// <remarks>
/// The definitions are removed from the text and every use is replaced by the body with <c>#1</c> ... <c>#9</c>
/// substituted by the arguments (a brace group or a single token). Bodies may use other macros; the expansion stops after
/// <see cref="MaxExpansions"/> replacements or <see cref="MaxExpandedLength"/> inserted characters, so a recursive definition cannot loop or
/// exhaust the memory. <c>\let</c> copies a macro defined
/// before it; any other target (a built-in command or a character) is inserted as written and not expanded again, so
/// <c>\let\oldphi\phi</c> survives a later redefinition of <c>\phi</c>. Not supported:
/// <c>\newenvironment</c>, delimited parameters and category codes.
/// </remarks>
internal static class LatexMacros
{
    /// <summary>Upper bound for the number of replacements, which stops recursive definitions.</summary>
    internal const int MaxExpansions = 1000;

    /// <summary>Upper bound for the total length of all inserted bodies, which stops definitions that grow with every step.</summary>
    internal const int MaxExpandedLength = 100_000;

    private sealed record Macro(int Parameters, string? Default, string Body, bool Literal = false);

    /// <summary>Returns <paramref name="latex"/> without macro definitions and with every use expanded.</summary>
    internal static string Expand(string latex)
    {
        if (latex.IndexOf("\\newcommand", StringComparison.Ordinal) < 0 && latex.IndexOf("\\renewcommand", StringComparison.Ordinal) < 0
            && latex.IndexOf("\\providecommand", StringComparison.Ordinal) < 0 && latex.IndexOf("\\def", StringComparison.Ordinal) < 0
            && latex.IndexOf("\\DeclareMathOperator", StringComparison.Ordinal) < 0 && latex.IndexOf("\\let", StringComparison.Ordinal) < 0)
        {
            return latex;
        }

        var macros = new Dictionary<string, Macro>();
        string rest = ExtractDefinitions(latex, macros);
        if (macros.Count == 0)
        {
            return rest;
        }

        int budget = MaxExpansions, length = MaxExpandedLength;
        return Substitute(rest, macros, ref budget, ref length);
    }

    private static string ExtractDefinitions(string s, Dictionary<string, Macro> macros)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (i < s.Length)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                if (!char.IsLetter(s[i + 1])) { sb.Append(s, i, 2); i += 2; continue; }
                int j = i + 1;
                while (j < s.Length && char.IsLetter(s[j]))
                {
                    j++;
                }

                string name = s[(i + 1)..j];
                int end = -1;
                switch (name)
                {
                    case "newcommand" or "renewcommand" or "providecommand": end = ReadNewCommand(s, j, macros, name == "providecommand"); break;
                    case "def": end = ReadDef(s, j, macros); break;
                    case "let": end = ReadLet(s, j, macros); break;
                    case "DeclareMathOperator": end = ReadOperator(s, j, macros); break;
                }
                if (end >= 0) { i = end; continue; }
                sb.Append(s, i, j - i);
                i = j;
            }
            else
            {
                sb.Append(s[i++]);
            }
        }
        return sb.ToString();
    }

    private static int SkipSpaces(string s, int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
        {
            i++;
        }

        return i;
    }

    /// <summary>Reads a macro name <c>\name</c> or <c>{\name}</c> at <paramref name="i"/>; returns the name and the position after it.</summary>
    private static (string? Name, int End) ReadName(string s, int i)
    {
        i = SkipSpaces(s, i);
        bool braced = i < s.Length && s[i] == '{';
        if (braced)
        {
            i = SkipSpaces(s, i + 1);
        }

        if (i >= s.Length || s[i] != '\\')
        {
            return (null, i);
        }

        int j = i + 1;
        if (j < s.Length && char.IsLetter(s[j]))
        {
            while (j < s.Length && char.IsLetter(s[j]))
            {
                j++;
            }
        }
        else
        {
            j = Math.Min(j + 1, s.Length);
        }

        string name = s[(i + 1)..j];
        if (braced)
        {
            j = SkipSpaces(s, j);
            if (j >= s.Length || s[j] != '}')
            {
                return (null, i);
            }

            j++;
        }
        return (name, j);
    }

    /// <summary>Reads a balanced <c>{...}</c> group at <paramref name="i"/> (after spaces); returns its content and the position after it.</summary>
    private static (string? Content, int End) ReadGroup(string s, int i, char open = '{', char close = '}')
    {
        i = SkipSpaces(s, i);
        if (i >= s.Length || s[i] != open)
        {
            return (null, i);
        }

        int depth = 0;
        for (int j = i; j < s.Length; j++)
        {
            if (s[j] == '\\') { j++; continue; }
            if (s[j] == open)
            {
                depth++;
            }
            else if (s[j] == close && --depth == 0)
            {
                return (s[(i + 1)..j], j + 1);
            }
        }
        return (null, i);
    }

    private static int ReadNewCommand(string s, int i, Dictionary<string, Macro> macros, bool provide)
    {
        if (i < s.Length && s[i] == '*')
        {
            i++;
        }

        var (name, p) = ReadName(s, i);
        if (name == null)
        {
            return -1;
        }

        int parameters = 0;
        string? def = null;
        var (count, q) = ReadGroup(s, p, '[', ']');
        if (count != null)
        {
            if (!int.TryParse(count.Trim(), out parameters) || parameters is < 0 or > 9)
            {
                return -1;
            }

            p = q;
            var (d, q2) = ReadGroup(s, p, '[', ']');
            if (d != null) { def = d; p = q2; }
        }
        var (body, end) = ReadGroup(s, p);
        if (body == null)
        {
            return -1;
        }

        if (!(provide && macros.ContainsKey(name)))
        {
            macros[name] = new Macro(parameters, def, body);
        }

        return end;
    }

    private static int ReadDef(string s, int i, Dictionary<string, Macro> macros)
    {
        var (name, p) = ReadName(s, i);
        if (name == null)
        {
            return -1;
        }

        int parameters = 0;
        while (p + 1 < s.Length && s[p] == '#' && s[p + 1] == (char)('1' + parameters)) { parameters++; p += 2; }
        var (body, end) = ReadGroup(s, p);
        if (body == null)
        {
            return -1;
        }

        macros[name] = new Macro(parameters, null, body);
        return end;
    }

    private static int ReadLet(string s, int i, Dictionary<string, Macro> macros)
    {
        var (name, p) = ReadName(s, i);
        if (name == null)
        {
            return -1;
        }

        p = SkipSpaces(s, p);
        if (p < s.Length && s[p] == '=')
        {
            p = SkipSpaces(s, p + 1);
        }

        if (p >= s.Length || s[p] is '{' or '}')
        {
            return -1;
        }

        var (target, end) = ReadArgument(s, p);
        if (target == null)
        {
            return -1;
        }

        macros[name] = target.Length > 1 && macros.TryGetValue(target[1..], out var known) ? known : new Macro(0, null, target, true);
        return end;
    }

    private static int ReadOperator(string s, int i, Dictionary<string, Macro> macros)
    {
        if (i < s.Length && s[i] == '*')
        {
            i++;
        }

        var (name, p) = ReadName(s, i);
        if (name == null)
        {
            return -1;
        }

        var (text, end) = ReadGroup(s, p);
        if (text == null)
        {
            return -1;
        }

        macros[name] = new Macro(0, null, "\\operatorname{" + text + "}");
        return end;
    }

    private static string Substitute(string s, Dictionary<string, Macro> macros, ref int budget, ref int length)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (i < s.Length)
        {
            if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i++]); continue; }
            if (!char.IsLetter(s[i + 1])) { sb.Append(s, i, 2); i += 2; continue; }
            int j = i + 1;
            while (j < s.Length && char.IsLetter(s[j]))
            {
                j++;
            }

            string name = s[(i + 1)..j];
            if (!macros.TryGetValue(name, out var m) || budget <= 0) { sb.Append(s, i, j - i); i = j; continue; }
            var args = new List<string>();
            int p = j;
            bool ok = true;
            if (m.Default != null && m.Parameters > 0)
            {
                var (opt, q) = ReadGroup(s, p, '[', ']');
                args.Add(opt ?? m.Default);
                if (opt != null)
                {
                    p = q;
                }
            }
            while (args.Count < m.Parameters)
            {
                var (arg, q) = ReadArgument(s, p);
                if (arg == null) { ok = false; break; }
                args.Add(arg);
                p = q;
            }
            if (!ok) { sb.Append(s, i, j - i); i = j; continue; }
            budget--;
            // the length is known before the body is built: every parameter adds at most its argument
            long size = m.Body.Length + args.Select((a, k) => (long)a.Length * Occurrences(m.Body, k)).Sum();
            if (size > length) { budget = 0; sb.Append(s, i, j - i); i = j; continue; }
            length -= (int)size;
            string body = ReplaceParameters(m.Body, args);
            string expanded = m.Literal ? body : Substitute(body, macros, ref budget, ref length);
            sb.Append(expanded);
            // a macro without parameters keeps a following letter apart, as TeX does
            i = m.Parameters == 0 ? SkipSpacesAfterWord(s, j) : p;
            if (i < s.Length && char.IsLetter(s[i]) && EndsWithCommand(expanded))
            {
                sb.Append(' ');
            }
        }
        return sb.ToString();
    }

    private static int Occurrences(string body, int parameter)
    {
        int count = 0;
        for (int i = body.IndexOf('#'); i >= 0 && i + 1 < body.Length; i = body.IndexOf('#', i + 1))
        {
            if (body[i + 1] == (char)('1' + parameter))
            {
                count++;
            }
        }
        return count;
    }

    private static int SkipSpacesAfterWord(string s, int j) => j < s.Length && s[j] == ' ' ? j + 1 : j;

    private static bool EndsWithCommand(string s)
    {
        int i = s.Length;
        while (i > 0 && char.IsLetter(s[i - 1]))
        {
            i--;
        }

        return i > 0 && i < s.Length && s[i - 1] == '\\';
    }

    private static (string? Arg, int End) ReadArgument(string s, int i)
    {
        i = SkipSpaces(s, i);
        if (i >= s.Length)
        {
            return (null, i);
        }

        if (s[i] == '{')
        {
            return ReadGroup(s, i);
        }

        if (s[i] == '\\')
        {
            int j = i + 1;
            if (j < s.Length && char.IsLetter(s[j]))
            {
                while (j < s.Length && char.IsLetter(s[j]))
                {
                    j++;
                }
            }
            else
            {
                j = Math.Min(j + 1, s.Length);
            }

            return (s[i..j], j);
        }
        return (s[i].ToString(), i + 1);
    }

    private static string ReplaceParameters(string body, List<string> args)
    {
        if (args.Count == 0)
        {
            return body;
        }

        var sb = new StringBuilder();
        for (int i = 0; i < body.Length; i++)
        {
            if (body[i] == '\\' && i + 1 < body.Length) { sb.Append(body, i, 2); i++; }
            else if (body[i] == '#' && i + 1 < body.Length && body[i + 1] is >= '1' and <= '9' && body[i + 1] - '1' < args.Count)
            {
                sb.Append(args[body[i + 1] - '1']);
                i++;
            }
            else
            {
                sb.Append(body[i]);
            }
        }
        return sb.ToString();
    }
}
