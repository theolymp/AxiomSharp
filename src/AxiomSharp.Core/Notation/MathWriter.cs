#nullable enable

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace AxiomSharp.Core.Notation;

/// <summary>Writes a <see cref="MathNode"/> tree as LaTeX, Typst or presentation MathML.</summary>
public static class MathWriter
{
    /// <summary>Invisible times (U+2062): an implicit product such as <c>2x</c>.</summary>
    public const string InvisibleTimes = "⁢";

    /// <summary>Function application (U+2061): between a function name and its argument, <c>sin x</c>.</summary>
    public const string FunctionApplication = "⁡";

    // The nodes of a row in order, with nested rows resolved by a loop: a long sum is a deeply nested row.
    private static IEnumerable<MathNode> Flatten(MathRow row)
    {
        var pending = new Stack<MathNode>();
        pending.Push(row);
        while (pending.TryPop(out var node))
        {
            if (node is not MathRow r)
            {
                yield return node;
                continue;
            }

            for (int i = r.Children.Length - 1; i >= 0; i--)
            {
                pending.Push(r.Children[i]);
            }
        }
    }

    // Runs a writer that yields one writer per nested node, on an explicit stack: deeply nested formulas do not recurse.
    private static void Run(IEnumerator<object> writer)
    {
        var pending = new Stack<IEnumerator<object>>();
        pending.Push(writer);
        while (pending.TryPeek(out var current))
        {
            if (current.MoveNext())
            {
                pending.Push((IEnumerator<object>)current.Current);
            }
            else
            {
                pending.Pop().Dispose();
            }
        }
    }

    #region LaTeX

    /// <summary>LaTeX for <paramref name="node"/>.</summary>
    public static string Latex(MathNode node)
    {
        var sb = new StringBuilder();
        Run(WriteLatex(sb, node));
        return sb.ToString();
    }

    // A space is needed between a control word (\sin, \alpha) and a following letter.
    private static void AppendLatex(StringBuilder sb, string text)
    {
        if (text.Length > 0 && char.IsAsciiLetter(text[0]) && EndsWithControlWord(sb))
        {
            sb.Append(' ');
        }

        sb.Append(text);
    }

    private static bool EndsWithControlWord(StringBuilder sb)
    {
        int i = sb.Length - 1;
        if (i < 0 || !char.IsAsciiLetter(sb[i]))
        {
            return false;
        }

        while (i >= 0 && char.IsAsciiLetter(sb[i]))
        {
            i--;
        }

        return i >= 0 && sb[i] == '\\' && (i == 0 || sb[i - 1] != '\\');
    }

    private static IEnumerator<object> WriteLatex(StringBuilder sb, MathNode node)
    {
        switch (node)
        {
            case MathNumber n: AppendLatex(sb, n.Text); break;
            case MathIdentifier id: AppendLatex(sb, LatexIdentifier(id)); break;
            case MathOperator op:
                AppendLatex(sb, op.Form switch
                {
                    OperatorForm.Infix => " " + op.Latex + " ",
                    OperatorForm.Separator => op.Latex + " ",
                    _ => op.Latex,
                });
                break;
            case MathFunctionName f:
                AppendLatex(sb, MathSymbols.LatexFunctions.Contains(f.Name) ? "\\" + f.Name
                    : f.Name == "mod" ? "\\bmod" : $"\\operatorname{{{EscapeLatexText(f.Name)}}}");
                break;
            case MathText t: AppendLatex(sb, $"\\text{{{EscapeLatexText(t.Text)}}}"); break;
            case MathSpace s: AppendLatex(sb, LatexSpace(s.Em)); break;
            case MathRow r: foreach (var c in Flatten(r)) { yield return WriteLatex(sb, c); } break;
            case MathFraction fr:
                sb.Append(fr.Small ? "\\tfrac{" : "\\frac{");
                yield return WriteLatex(sb, fr.Numerator);
                sb.Append("}{");
                yield return WriteLatex(sb, fr.Denominator);
                sb.Append('}');
                break;
            case MathScripts sc:
                yield return WriteLatex(sb, sc.Base);
                if (sc.Subscript is { } sub) { sb.Append("_{"); yield return WriteLatex(sb, sub); sb.Append('}'); }
                if (sc.Superscript is { } sup) { sb.Append("^{"); yield return WriteLatex(sb, sup); sb.Append('}'); }
                break;
            case MathRadical rad:
                AppendLatex(sb, "\\sqrt");
                if (rad.Index is { } idx) { sb.Append('['); yield return WriteLatex(sb, idx); sb.Append(']'); }
                sb.Append('{');
                yield return WriteLatex(sb, rad.Radicand);
                sb.Append('}');
                break;
            case MathFenced fe when fe.Stretchy:
                AppendLatex(sb, "\\left" + MathSymbols.LatexDelimiter(fe.Open));
                yield return WriteLatex(sb, fe.Body);
                AppendLatex(sb, "\\right" + MathSymbols.LatexDelimiter(fe.Close));
                break;
            case MathFenced fe:
                {
                    string open = fe.Open.Length == 0 ? "" : MathSymbols.LatexDelimiter(fe.Open);
                    string close = fe.Close.Length == 0 ? "" : MathSymbols.LatexDelimiter(fe.Close);
                    AppendLatex(sb, open.StartsWith('\\') && char.IsAsciiLetter(open[^1]) ? open + " " : open);
                    yield return WriteLatex(sb, fe.Body);
                    AppendLatex(sb, close.StartsWith('\\') && char.IsAsciiLetter(close[^1]) ? " " + close : close);
                    break;
                }
            case MathAccent a:
                AppendLatex(sb, a.Mark switch
                {
                    '^' => "\\hat{",
                    '¯' => "\\bar{",
                    '~' => "\\tilde{",
                    '˙' => "\\dot{",
                    '¨' => "\\ddot{",
                    '→' => "\\vec{",
                    _ => "\\overline{",
                });
                yield return WriteLatex(sb, a.Base);
                sb.Append('}');
                break;
            case MathStyled st:
                AppendLatex(sb, LatexStyle(st.Variant) + "{");
                yield return WriteLatex(sb, st.Body);
                sb.Append('}');
                break;
            case MathTable tb:
                {
                    string env = tb.Kind switch
                    {
                        MathTableKind.Cases => "cases",
                        MathTableKind.Aligned => "aligned",
                        _ => (tb.Open, tb.Close) switch
                        {
                            ("(", ")") => "pmatrix",
                            ("[", "]") => "bmatrix",
                            ("|", "|") => "vmatrix",
                            ("‖", "‖") => "Vmatrix",
                            ("{", "}") => "Bmatrix",
                            ("", "") => "matrix",
                            _ => "",
                        },
                    };
                    bool custom = env.Length == 0;
                    if (custom) { AppendLatex(sb, "\\left" + MathSymbols.LatexDelimiter(tb.Open)); env = "matrix"; }
                    sb.Append("\\begin{").Append(env).Append('}');
                    for (int i = 0; i < tb.Rows.Length; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(" \\\\ ");
                        }

                        for (int j = 0; j < tb.Rows[i].Length; j++)
                        {
                            if (j > 0)
                            {
                                sb.Append(" & ");
                            }

                            yield return WriteLatex(sb, tb.Rows[i][j]);
                        }
                    }
                    sb.Append("\\end{").Append(env).Append('}');
                    if (custom)
                    {
                        AppendLatex(sb, "\\right" + MathSymbols.LatexDelimiter(tb.Close));
                    }

                    break;
                }
            case MathBinomial b:
                AppendLatex(sb, "\\binom{");
                yield return WriteLatex(sb, b.Top);
                sb.Append("}{");
                yield return WriteLatex(sb, b.Bottom);
                sb.Append('}');
                break;
            case MathRaw raw:
                if (raw.Latex is { } l)
                {
                    AppendLatex(sb, l);
                }
                else
                {
                    yield return WriteLatex(sb, raw.Fallback);
                }

                break;
            default: throw new NotSupportedException($"Unknown math node {node.GetType().Name}.");
        }
    }

    private static string LatexIdentifier(MathIdentifier id)
    {
        string inner = MathSymbols.LatexOf.TryGetValue(id.Text, out var cmd) ? cmd : EscapeLatexMath(id.Text);
        bool single = id.Text.EnumerateRunes().Count() == 1;
        return id.Variant switch
        {
            MathVariant.Default when single => inner,
            MathVariant.Default or MathVariant.Upright when cmd is null || !single => $"\\mathrm{{{inner}}}",
            MathVariant.Upright => $"\\mathrm{{{inner}}}",
            MathVariant.Italic when single => inner,
            MathVariant.Italic => $"\\mathit{{{inner}}}",
            _ => $"{LatexStyle(id.Variant)}{{{inner}}}",
        };
    }

    private static string LatexStyle(MathVariant v) => v switch
    {
        MathVariant.Bold => "\\mathbf",
        MathVariant.DoubleStruck => "\\mathbb",
        MathVariant.Script => "\\mathcal",
        MathVariant.SansSerif => "\\mathsf",
        MathVariant.Italic => "\\mathit",
        _ => "\\mathrm",
    };

    private static string LatexSpace(double em) => em switch
    {
        _ when Near(em, 1.0 / 6) => "\\,",
        _ when Near(em, 2.0 / 9) => "\\:",
        _ when Near(em, 5.0 / 18) => "\\;",
        _ when Near(em, -1.0 / 6) => "\\!",
        _ when Near(em, 1.0 / 3) => "\\ ",
        _ when Near(em, 1) => "\\quad ",
        _ when Near(em, 2) => "\\qquad ",
        _ => $"\\hspace{{{em.ToString("0.###", CultureInfo.InvariantCulture)}em}}",
    };

    private static bool Near(double a, double b) => Math.Abs(a - b) < 1e-3;

    /// <summary>Escapes characters with a special meaning in LaTeX text (<c>\text{…}</c>, <c>\operatorname{…}</c>).</summary>
    public static string EscapeLatexText(string s) => s.Replace("\\", "\\backslash ").Replace("{", "\\{").Replace("}", "\\}")
        .Replace("_", "\\_").Replace("%", "\\%").Replace("#", "\\#").Replace("&", "\\&").Replace("$", "\\$");

    private static string EscapeLatexMath(string s) => s.Length == 1 && "#$%&_{}".Contains(s[0]) ? "\\" + s : s;

    #endregion

    #region Typst

    /// <summary>Typst math markup for <paramref name="node"/> (to be placed between <c>$ … $</c>).</summary>
    public static string Typst(MathNode node)
    {
        var parts = new List<string>();
        Run(WriteTypst(parts, node, inArgument: false));
        return Join(parts);
    }

    // Tokens are separated by spaces; separators attach to the token before them (a, b) and a sign in prefix position
    // to the token after it (-2, x = -y), as one writes Typst by hand.
    private static string Join(List<string> parts)
    {
        var tokens = new List<string>(parts.Count);
        bool glue = false;
        foreach (var p in parts)
        {
            if (p.Length == 0)
            {
                continue;
            }

            if (glue) { tokens[^1] += p; glue = false; continue; }
            if (p is "," or ";" or "\\," or "\\;" && tokens.Count > 0) { tokens[^1] += p; continue; }
            if (p is "-" or "+" && (tokens.Count == 0 || IsPrefixContext(tokens[^1])))
            {
                glue = true;
            }

            tokens.Add(p);
        }
        return string.Join(" ", tokens);
    }

    private static bool IsPrefixContext(string previous) =>
        previous[^1] is ',' or ';' or '&' or '\\' || TypstRelations.Contains(previous);

    private static readonly FrozenSet<string> TypstRelations = new[]
    {
        "+", "-", "=", "<", ">", "<=", ">=", "!=", "approx", "equiv", "plus.minus", "minus.plus", "dot.op", "times",
        "->", "=>", "<=>", "|->", "in", ":",
    }.ToFrozenSet(StringComparer.Ordinal);

    private static string TypstOf(MathNode node, bool inArgument)
    {
        var parts = new List<string>();
        Run(WriteTypst(parts, node, inArgument));
        return Join(parts);
    }

    // Separators inside function arguments (frac(a, b), mat(...)) must not split the argument.
    private static string ArgumentOf(MathNode node) => TypstOf(node, inArgument: true);

    private static IEnumerator<object> WriteTypst(List<string> o, MathNode node, bool inArgument)
    {
        switch (node)
        {
            case MathNumber n:
                o.Add(n.Text.StartsWith('-') ? "-" : "");
                o.Add(n.Text.TrimStart('-'));
                break;
            case MathIdentifier id: o.Add(TypstIdentifier(id)); break;
            case MathOperator { Form: OperatorForm.Postfix, Text: "′" or "'" or "!" } op when o.Count > 0 && o[^1].Length > 0:
                o[^1] += TypstOperator(op.Text, inArgument);     // y', n! attach to the previous token
                break;
            case MathOperator op: o.Add(TypstOperator(op.Text, inArgument)); break;
            case MathFunctionName f:
                o.Add(f.Name == "lim sup" ? "limsup" : f.Name == "lim inf" ? "liminf"
                    : MathSymbols.TypstFunctions.Contains(f.Name) ? f.Name
                    : f.HasLimits ? $"op({TypstString(f.Name)}, limits: #true)" : $"op({TypstString(f.Name)})");
                break;
            case MathText t: o.Add(TypstString(t.Text)); break;
            case MathSpace s: o.Add(TypstSpace(s.Em)); break;
            case MathRow r: foreach (var c in Flatten(r)) { yield return WriteTypst(o, c, inArgument); } break;
            case MathFraction fr:
                {
                    string f = $"frac({ArgumentOf(fr.Numerator)}, {ArgumentOf(fr.Denominator)})";
                    o.Add(fr.Small ? $"inline({f})" : f);
                    break;
                }
            case MathScripts sc:
                {
                    var baseParts = new List<string>();
                    yield return WriteTypst(baseParts, sc.Base, inArgument);
                    string b = Join(baseParts);
                    var scripts = new string?[2];
                    var nodes = new[] { sc.Subscript, sc.Superscript };
                    if (!IsTypstAtom(b, sc.Base))
                    {
                        var parts = new List<string>();
                        yield return WriteTypst(parts, sc.Base, inArgument: true);
                        var args = new List<string> { Join(parts) };
                        for (int i = 0; i < 2; i++)
                        {
                            if (nodes[i] is { } part)
                            {
                                var written = new List<string>();
                                yield return WriteTypst(written, part, inArgument: true);
                                args.Add((i == 0 ? "b: " : "t: ") + Join(written));
                            }
                        }

                        o.Add($"attach({string.Join(", ", args)})");
                        break;
                    }

                    for (int i = 0; i < 2; i++)
                    {
                        if (nodes[i] is { } part)
                        {
                            var written = new List<string>();
                            yield return WriteTypst(written, part, inArgument: false);
                            scripts[i] = TypstScript(part, Join(written));
                        }
                    }

                    var text = new StringBuilder(b);
                    if (scripts[0] is { } sub)
                    {
                        text.Append('_').Append(sub);
                    }

                    if (scripts[1] is { } sup)
                    {
                        text.Append('^').Append(sup);
                    }

                    o.Add(text.ToString());
                    break;
                }
            case MathRadical rad:
                o.Add(rad.Index is { } idx ? $"root({ArgumentOf(idx)}, {ArgumentOf(rad.Radicand)})" : $"sqrt({ArgumentOf(rad.Radicand)})");
                break;
            case MathFenced fe:
                {
                    // Each form of the body is only written when needed: writing both doubles the work at every nesting level.
                    if ((fe.Open, fe.Close) is ("(", ")") or ("[", "]"))
                    {
                        var written = new List<string>();
                        yield return WriteTypst(written, fe.Body, inArgument: false);
                        string plain = Join(written);
                        if (IsBalanced(plain))
                        {
                            o.Add($"{fe.Open}{plain}{fe.Close}");
                            break;
                        }
                    }

                    var parts = new List<string>();
                    yield return WriteTypst(parts, fe.Body, inArgument: true);
                    o.Add(TypstFenced(fe, Join(parts)));
                    break;
                }
            case MathAccent a:
                {
                    string fn = a.Mark switch
                    {
                        '^' => "hat",
                        '¯' => "macron",
                        '~' => "tilde",
                        '˙' => "dot",
                        '¨' => "dot.double",
                        '→' => "arrow",
                        _ => "overline",
                    };
                    o.Add($"{fn}({ArgumentOf(a.Base)})");
                    break;
                }
            case MathStyled st: o.Add(TypstStyle(st.Variant, ArgumentOf(st.Body))); break;
            case MathTable tb: o.Add(TypstTable(tb)); break;
            case MathBinomial b: o.Add($"binom({ArgumentOf(b.Top)}, {ArgumentOf(b.Bottom)})"); break;
            case MathRaw raw:
                if (raw.Typst is { } t2)
                {
                    o.Add(t2);
                }
                else
                {
                    yield return WriteTypst(o, raw.Fallback, inArgument);
                }

                break;
            default: throw new NotSupportedException($"Unknown math node {node.GetType().Name}.");
        }
    }

    // A script or base needs no parentheses if it is one token: a letter, a number, a string or one call.
    private static bool IsTypstAtom(string s, MathNode node)
    {
        if (s.Length == 0)
        {
            return false;
        }

        if (node is MathFenced)
        {
            return true;          // (…), […] and abs(…) attach as a whole: (1 + x)^n
        }

        if (s.EnumerateRunes().Count() == 1)
        {
            return true;
        }

        if (s.All(char.IsAsciiDigit))
        {
            return true;
        }

        if (s.Length >= 2 && s[0] == '"' && s[^1] == '"' && s.IndexOf('"', 1) == s.Length - 1)
        {
            return true;
        }

        if (!s.Contains(' ') && s.All(c => char.IsAsciiLetter(c) || c == '.'))
        {
            return true;   // sin, dot.op
        }

        return IsSingleCall(s);
    }

    private static bool IsSingleCall(string s)
    {
        int open = s.IndexOf('(');
        if (open <= 0 || !s.EndsWith(')'))
        {
            return false;
        }

        if (!s[..open].All(c => char.IsAsciiLetter(c) || c == '.'))
        {
            return false;
        }

        int depth = 0;
        bool inString = false;
        for (int i = open; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\') { i++; continue; }
            if (c == '"')
            {
                inString = !inString;
            }

            if (inString)
            {
                continue;
            }

            if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && --depth == 0 && i != s.Length - 1)
            {
                return false;
            }
        }
        return depth == 0;
    }

    // Typst removes one pair of parentheses around a script, so a fenced script keeps its own inside them.
    private static string TypstScript(MathNode n, string s)
    {
        return n is not MathFenced && IsTypstAtom(s, n) ? s : "(" + s + ")";
    }

    private static string TypstIdentifier(MathIdentifier id)
    {
        bool single = id.Text.EnumerateRunes().Count() == 1;
        string text = single ? TypstSymbol(id.Text) : TypstString(id.Text);
        return id.Variant switch
        {
            MathVariant.Default => text,
            MathVariant.Italic => single ? text : $"italic({text})",
            _ => TypstStyle(id.Variant, text),
        };
    }

    private static string TypstStyle(MathVariant v, string inner) => v switch
    {
        MathVariant.Bold => $"upright(bold({inner}))",
        MathVariant.DoubleStruck => $"bb({inner})",
        MathVariant.Script => $"cal({inner})",
        MathVariant.SansSerif => $"sans({inner})",
        MathVariant.Italic => $"italic({inner})",
        MathVariant.Upright => $"upright({inner})",
        _ => inner,
    };

    // Single characters: letters and most symbols stand for themselves; Typst syntax characters are escaped.
    private static string TypstSymbol(string c) => c switch
    {
        "\\" => "backslash",
        "|" => "bar.v",
        "~" => "tilde.op",
        "/" or "_" or "^" or "&" or "#" or "$" or "\"" or "@" or "(" or ")" or "[" or "]" or "{" or "}" or "*" or "'" or "<" or ">" or "=" or "`" => "\\" + c,
        _ when c.Length == 1 && char.IsAsciiLetterOrDigit(c[0]) => c,
        _ when MathSymbols.TypstNames.TryGetValue(c, out var name) => name,
        _ => c,
    };

    private static string TypstOperator(string text, bool inArgument) => text switch
    {
        InvisibleTimes or FunctionApplication => "",
        "-" or "−" => "-",
        "+" or "=" or "<" or ">" or "!" or "." or ":" => text,
        "′" or "'" => "'",
        "," or ";" when inArgument => "\\" + text,
        "," or ";" => text,
        "*" => "ast",
        _ when text.Length > 1 && text.All(char.IsAsciiLetter) => TypstString(text),
        _ => TypstSymbol(text),
    };

    private static string TypstFenced(MathFenced fe, string body)
    {
        return (fe.Open, fe.Close) switch
        {
            ("|", "|") => $"abs({body})",
            ("‖", "‖") => $"norm({body})",
            ("⌊", "⌋") => $"floor({body})",
            ("⌈", "⌉") => $"ceil({body})",
            _ => $"lr({TypstDelimiter(fe.Open)} {body} {TypstDelimiter(fe.Close)})".Replace("  ", " "),
        };
    }

    private static bool IsBalanced(string s)
    {
        int depth = 0;
        bool inString = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\') { i++; continue; }
            if (c == '"')
            {
                inString = !inString;
            }

            if (inString)
            {
                continue;
            }

            if (c is '(' or '[')
            {
                depth++;
            }
            else if (c is ')' or ']' && --depth < 0)
            {
                return false;
            }
        }
        return depth == 0;
    }

    private static string TypstDelimiter(string d) => d switch
    {
        "" => "",
        "(" or ")" or "[" or "]" => d,
        "{" => "\\{",
        "}" => "\\}",
        "|" => "|",
        "‖" => "‖",
        _ => d,
    };

    private static string TypstSpace(double em) => em switch
    {
        _ when Near(em, 1.0 / 6) => "thin",
        _ when Near(em, 2.0 / 9) => "med",
        _ when Near(em, 5.0 / 18) => "thick",
        _ when Near(em, 1) => "quad",
        _ when Near(em, 2) => "wide",
        _ => $"#h({em.ToString("0.###", CultureInfo.InvariantCulture)}em)",
    };

    private static string TypstTable(MathTable tb)
    {
        string Cells(ImmutableArray<MathNode> row, string sep) => string.Join(sep, row.Select(ArgumentOf));
        switch (tb.Kind)
        {
            case MathTableKind.Cases:
                return $"cases({string.Join(", ", tb.Rows.Select(r => Cells(r, " & ")))})";
            case MathTableKind.Aligned:
                return string.Join(" \\ ", tb.Rows.Select(r => string.Join(" & ", r.Select(c => TypstOf(c, false)))));
            default:
                {
                    string delim = tb.Open switch
                    {
                        "" => "#none",
                        "(" => "\"(\"",
                        "[" => "\"[\"",
                        "{" => "\"{\"",
                        "|" => "\"|\"",
                        "‖" => "\"‖\"",
                        _ => "\"(\"",
                    };
                    return $"mat(delim: {delim}, {string.Join("; ", tb.Rows.Select(r => Cells(r, ", ")))})";
                }
        }
    }

    /// <summary>A Typst string literal (upright text in math).</summary>
    private static string TypstString(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    #endregion

    #region MathML

    /// <summary>Presentation MathML for <paramref name="node"/>: a complete <c>&lt;math&gt;</c> element.</summary>
    public static string MathMl(MathNode node, bool display = false)
    {
        var sb = new StringBuilder("<math xmlns=\"http://www.w3.org/1998/Math/MathML\"");
        if (display)
        {
            sb.Append(" display=\"block\"");
        }

        sb.Append('>');
        WriteMl(sb, node, MathVariant.Default);
        sb.Append("</math>");
        return sb.ToString();
    }

    /// <summary>The MathML content of <paramref name="node"/> without the surrounding <c>&lt;math&gt;</c> element.</summary>
    public static string MathMlFragment(MathNode node)
    {
        var sb = new StringBuilder();
        WriteMl(sb, node, MathVariant.Default);
        return sb.ToString();
    }

    private static void Group(StringBuilder sb, MathNode node, MathVariant style)
    {
        if (node is MathRow { Children.Length: not 1 } || node is MathRaw { MathMl: null, Fallback: MathRow })
        {
            sb.Append("<mrow>");
            WriteMl(sb, node, style);
            sb.Append("</mrow>");
        }
        else
        {
            WriteMl(sb, node, style);
        }
    }

    private static void WriteMl(StringBuilder sb, MathNode node, MathVariant style)
    {
        switch (node)
        {
            case MathNumber n:
                if (n.Text.StartsWith('-'))
                {
                    sb.Append("<mo>−</mo>");
                }

                sb.Append("<mn>").Append(Xml(n.Text.TrimStart('-'))).Append("</mn>");
                break;
            case MathIdentifier id:
                {
                    var v = id.Variant == MathVariant.Default ? style : id.Variant;
                    bool single = id.Text.EnumerateRunes().Count() == 1;
                    string? attr = v switch
                    {
                        MathVariant.Default => single ? null : "normal",
                        MathVariant.Italic => single ? null : "italic",
                        MathVariant.Upright => single ? "normal" : null,
                        MathVariant.Bold => "bold",
                        MathVariant.DoubleStruck => "double-struck",
                        MathVariant.Script => "script",
                        MathVariant.SansSerif => "sans-serif",
                        _ => null,
                    };
                    sb.Append(attr is null ? "<mi>" : $"<mi mathvariant=\"{attr}\">").Append(Xml(id.Text)).Append("</mi>");
                    break;
                }
            case MathOperator op:
                {
                    string text = op.Text == "-" ? "−" : op.Text;
                    string attr = op.Form == OperatorForm.Large ? " largeop=\"true\"" : text is "(" or ")" or "[" or "]" or "|" ? " stretchy=\"false\"" : "";
                    sb.Append("<mo").Append(attr).Append('>').Append(Xml(text)).Append("</mo>");
                    break;
                }
            case MathFunctionName f: sb.Append("<mi>").Append(Xml(f.Name)).Append("</mi>"); break;
            case MathText t: sb.Append("<mtext>").Append(Xml(t.Text)).Append("</mtext>"); break;
            case MathSpace s: sb.Append($"<mspace width=\"{s.Em.ToString("0.###", CultureInfo.InvariantCulture)}em\"/>"); break;
            case MathRow r: foreach (var c in Flatten(r)) { WriteMl(sb, c, style); } break;
            case MathFraction fr:
                if (fr.Small)
                {
                    sb.Append("<mstyle displaystyle=\"false\">");
                }

                sb.Append("<mfrac>");
                Group(sb, fr.Numerator, style);
                Group(sb, fr.Denominator, style);
                sb.Append("</mfrac>");
                if (fr.Small)
                {
                    sb.Append("</mstyle>");
                }

                break;
            case MathScripts sc:
                {
                    bool limits = sc.Base is MathFunctionName { HasLimits: true }
                        || sc.Base is MathOperator { Form: OperatorForm.Large, Text: "∑" or "∏" or "∐" or "⋃" or "⋂" or "⨁" or "⨂" };
                    string tag = (sc.Subscript, sc.Superscript) switch
                    {
                        (not null, null) => limits ? "munder" : "msub",
                        (null, not null) => limits ? "mover" : "msup",
                        _ => limits ? "munderover" : "msubsup",
                    };
                    sb.Append('<').Append(tag).Append('>');
                    Group(sb, sc.Base, style);
                    if (sc.Subscript is { } sub)
                    {
                        Group(sb, sub, style);
                    }

                    if (sc.Superscript is { } sup)
                    {
                        Group(sb, sup, style);
                    }

                    sb.Append("</").Append(tag).Append('>');
                    break;
                }
            case MathRadical rad:
                if (rad.Index is { } idx)
                {
                    sb.Append("<mroot>");
                    Group(sb, rad.Radicand, style);
                    Group(sb, idx, style);
                    sb.Append("</mroot>");
                }
                else
                {
                    sb.Append("<msqrt>");
                    WriteMl(sb, rad.Radicand, style);
                    sb.Append("</msqrt>");
                }
                break;
            case MathFenced fe:
                {
                    string stretch = fe.Stretchy ? "" : " stretchy=\"false\"";
                    sb.Append("<mrow>");
                    if (fe.Open.Length > 0)
                    {
                        sb.Append($"<mo fence=\"true\"{stretch}>").Append(Xml(fe.Open)).Append("</mo>");
                    }

                    WriteMl(sb, fe.Body, style);
                    if (fe.Close.Length > 0)
                    {
                        sb.Append($"<mo fence=\"true\"{stretch}>").Append(Xml(fe.Close)).Append("</mo>");
                    }

                    sb.Append("</mrow>");
                    break;
                }
            case MathAccent a:
                sb.Append("<mover accent=\"true\">");
                Group(sb, a.Base, style);
                sb.Append("<mo>").Append(Xml(a.Mark == '‾' ? "‾" : a.Mark.ToString())).Append("</mo></mover>");
                break;
            case MathStyled st:
                Group(sb, st.Body, st.Variant);
                break;
            case MathTable tb:
                {
                    string align = tb.Kind switch
                    {
                        MathTableKind.Cases => " columnalign=\"left left\"",
                        MathTableKind.Aligned => " columnalign=\"right left\" columnspacing=\"0\"",
                        _ => "",
                    };
                    string open = tb.Kind == MathTableKind.Cases ? "{" : tb.Kind == MathTableKind.Aligned ? "" : tb.Open;
                    string close = tb.Kind == MathTableKind.Matrix ? tb.Close : "";
                    sb.Append("<mrow>");
                    if (open.Length > 0)
                    {
                        sb.Append("<mo fence=\"true\">").Append(Xml(open)).Append("</mo>");
                    }

                    sb.Append("<mtable").Append(align).Append('>');
                    foreach (var row in tb.Rows)
                    {
                        sb.Append("<mtr>");
                        foreach (var cell in row)
                        {
                            sb.Append("<mtd>");
                            WriteMl(sb, cell, style);
                            sb.Append("</mtd>");
                        }
                        sb.Append("</mtr>");
                    }
                    sb.Append("</mtable>");
                    if (close.Length > 0)
                    {
                        sb.Append("<mo fence=\"true\">").Append(Xml(close)).Append("</mo>");
                    }

                    sb.Append("</mrow>");
                    break;
                }
            case MathBinomial b:
                sb.Append("<mrow><mo>(</mo><mfrac linethickness=\"0\">");
                Group(sb, b.Top, style);
                Group(sb, b.Bottom, style);
                sb.Append("</mfrac><mo>)</mo></mrow>");
                break;
            case MathRaw raw:
                if (raw.MathMl is { } m)
                {
                    sb.Append(m);
                }
                else
                {
                    WriteMl(sb, raw.Fallback, style);
                }

                break;
            default: throw new NotSupportedException($"Unknown math node {node.GetType().Name}.");
        }
    }

    private static string Xml(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    #endregion
}
