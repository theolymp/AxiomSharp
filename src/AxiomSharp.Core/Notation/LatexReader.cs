#nullable enable

using System.Collections.Immutable;

namespace AxiomSharp.Core.Notation;

/// <summary>
/// Reads LaTeX math into a <see cref="MathNode"/> tree, so formulas that exist only as LaTeX (hand-written step
/// formulas, <c>ToLatex()</c> of module types) can also be written as Typst or MathML.
/// </summary>
/// <remarks>
/// Supported: the commands AxiomSharp itself writes and the common ones of formula collections: fractions
/// (<c>\frac</c>, <c>\tfrac</c>, <c>\dfrac</c>), roots, scripts, <c>\left</c>/<c>\right</c> and the
/// <c>\big</c> family, accents, font commands (<c>\mathbf</c>, <c>\mathbb</c>, …), <c>\text</c>,
/// <c>\operatorname</c>, Greek letters, operators and relations, large operators, named functions, spacing,
/// <c>\binom</c>, <c>\pmod</c>/<c>\bmod</c>, <c>\not</c> and the environments <c>pmatrix</c>, <c>bmatrix</c>,
/// <c>vmatrix</c>, <c>matrix</c>, <c>array</c>, <c>cases</c> and <c>aligned</c>. An unknown command is kept as
/// upright text (<see cref="Unknown"/> lists them), so reading never fails. User macros (<c>\newcommand</c>, <c>\renewcommand</c>,
/// <c>\providecommand</c>, <c>\def</c>, <c>\DeclareMathOperator</c>) are expanded first, see <c>LatexMacros</c>.
/// </remarks>
public sealed class LatexReader
{
    private readonly string _s;
    private int _i;
    private readonly List<string> _unknown = [];

    private LatexReader(string s) => _s = s;

    /// <summary>Control words met that the reader does not know (kept as text).</summary>
    public IReadOnlyList<string> Unknown => _unknown;

    /// <summary>Reads <paramref name="latex"/> (math mode, without <c>$</c>) into a tree.</summary>
    public static MathNode Parse(string latex) => Read(latex).Node;

    /// <summary>Reads <paramref name="latex"/> and also reports unknown control words.</summary>
    public static (MathNode Node, IReadOnlyList<string> Unknown) Read(string latex)
    {
        var r = new LatexReader(LatexMacros.Expand(latex ?? ""));
        var parts = new List<MathNode>();
        while (true)
        {
            parts.Add(r.ParseRow(static _ => false, out var stop));
            if (stop is Stop.Cell or Stop.RowEnd)
            {
                // & or \\ outside an environment: lines of an implicit aligned block
                r._i = 0;
                r._unknown.Clear();
                return (r.ParseEnvironment("aligned"), r._unknown);
            }
            if (stop == Stop.Right)
            {
                r._i += "\\right".Length;       // unmatched \right: skip it
            }
            else if (stop == Stop.End) { r._i += "\\end".Length; r.ReadBraced(); }
            else if (stop != Stop.Brace)
            {
                break;                      // stray } is skipped as well
            }
        }
        return (parts.Count == 1 ? parts[0] : MathNode.Row(parts), r._unknown);
    }

    private enum Stop { None, Brace, Bracket, Right, End, Cell, RowEnd }

    private bool AtEnd => _i >= _s.Length;
    private char Peek => _s[_i];

    private void SkipSpaces()
    {
        while (!AtEnd && char.IsWhiteSpace(Peek))
        {
            _i++;
        }
    }

    private MathNode ParseRow(Func<LatexReader, bool> stopAt, out Stop stop)
    {
        var items = new List<MathNode>();
        stop = Stop.None;
        while (true)
        {
            SkipSpaces();
            if (AtEnd)
            {
                break;
            }

            if (stopAt(this)) { stop = Stop.Bracket; break; }
            char c = Peek;
            if (c == '}') { _i++; stop = Stop.Brace; break; }
            if (c == '&') { _i++; stop = Stop.Cell; break; }
            if (c == '\\' && _i + 1 < _s.Length && _s[_i + 1] == '\\') { _i += 2; SkipOptional(); stop = Stop.RowEnd; break; }
            if (StartsWithCommand("right")) { stop = Stop.Right; break; }
            if (StartsWithCommand("end")) { stop = Stop.End; break; }
            if (c is '^' or '_')
            {
                _i++;
                var arg = ParseArgument();
                var last = items.Count > 0 ? items[^1] : MathNode.Empty;
                if (items.Count > 0)
                {
                    items.RemoveAt(items.Count - 1);
                }

                items.Add(last is MathScripts s && (c == '^' ? s.Superscript is null : s.Subscript is null)
                    ? (c == '^' ? s with { Superscript = arg } : s with { Subscript = arg })
                    : c == '^' ? new MathScripts(last, null, arg) : new MathScripts(last, arg, null));
                continue;
            }
            bool prefix = items.Count == 0 || items[^1] is MathOperator { Form: not OperatorForm.Postfix } or MathSpace;
            if (TryParseGroup(prefix) is { } group) { items.Add(group); continue; }
            var atom = ParseAtom(prefix);
            if (atom is not null)
            {
                items.Add(atom);
            }
        }
        return items.Count == 1 ? items[0] : new MathRow([.. items]);
    }

    // Plain delimiter pairs ( … ), [ … ], \{ … \}, | … |, \| … \|, \langle … \rangle become one fixed-size group;
    // an unmatched delimiter (half-open interval [a, b)) stays a single operator.
    private static readonly (string Open, string Close, string Text, string CloseText)[] Pairs =
    [
        ("(", ")", "(", ")"), ("[", "]", "[", "]"), ("\\{", "\\}", "{", "}"), ("\\|", "\\|", "‖", "‖"),
        ("\\langle", "\\rangle", "⟨", "⟩"), ("\\lfloor", "\\rfloor", "⌊", "⌋"), ("\\lceil", "\\rceil", "⌈", "⌉"),
        ("\\lvert", "\\rvert", "|", "|"), ("\\lVert", "\\rVert", "‖", "‖"), ("|", "|", "|", "|"),
    ];

    private bool At(string token) => _s.AsSpan(_i).StartsWith(token, StringComparison.Ordinal)
        && (!char.IsAsciiLetter(token[^1]) || _i + token.Length >= _s.Length || !char.IsAsciiLetter(_s[_i + token.Length]));

    private MathNode? TryParseGroup(bool prefixPosition)
    {
        foreach (var (open, close, text, closeText) in Pairs)
        {
            if (!At(open))
            {
                continue;
            }

            if (open == close && !prefixPosition)
            {
                return null;        // a closing | of an outer group
            }

            int save = _i, mark = _unknown.Count;
            _i += open.Length;
            var body = ParseRow(r => r.At(close), out var stop);
            if (stop == Stop.Bracket)
            {
                _i += close.Length;
                return new MathFenced(text, body, closeText, Stretchy: false);
            }
            _i = save;
            _unknown.RemoveRange(mark, _unknown.Count - mark);
            return null;
        }
        return null;
    }

    private bool StartsWithCommand(string name)
    {
        if (!_s.AsSpan(_i).StartsWith("\\" + name, StringComparison.Ordinal))
        {
            return false;
        }

        int j = _i + 1 + name.Length;
        return j >= _s.Length || !char.IsAsciiLetter(_s[j]);
    }

    private void SkipOptional()
    {
        SkipSpaces();
        if (!AtEnd && Peek == '[')
        {
            int close = _s.IndexOf(']', _i);
            if (close > 0)
            {
                _i = close + 1;
            }
        }
    }

    // One argument: {group}, a command, or a single character.
    private MathNode ParseArgument()
    {
        SkipSpaces();
        if (AtEnd)
        {
            return MathNode.Empty;
        }

        if (Peek == '{') { _i++; return ParseRow(static _ => false, out _); }
        if (Peek == '\\')
        {
            return ParseAtom(true) ?? MathNode.Empty;
        }

        char c = Peek;
        _i++;
        return char.IsAsciiDigit(c) ? new MathNumber(c.ToString()) : Simple(c, true);
    }

    private string ReadBraced()
    {
        SkipSpaces();
        if (AtEnd || Peek != '{')
        {
            return ReadControlOrChar();
        }

        int depth = 0, start = _i + 1;
        for (; _i < _s.Length; _i++)
        {
            if (_s[_i] == '\\') { _i++; continue; }
            if (_s[_i] == '{')
            {
                depth++;
            }
            else if (_s[_i] == '}' && --depth == 0)
            {
                break;
            }
        }
        string inner = _s[start..Math.Min(_i, _s.Length)];
        _i++;
        return inner;
    }

    private string ReadControlOrChar()
    {
        if (AtEnd)
        {
            return "";
        }

        int start = _i++;
        if (_s[start] == '\\')
        {
            while (!AtEnd && char.IsAsciiLetter(Peek))
            {
                _i++;
            }
        }

        return _s[start.._i];
    }

    private static MathNode Simple(char c, bool prefixPosition) => c switch
    {
        _ when char.IsLetter(c) => new MathIdentifier(c.ToString()),
        '+' => new MathOperator("+", "+", prefixPosition ? OperatorForm.Prefix : OperatorForm.Infix),
        '-' => new MathOperator("-", "-", prefixPosition ? OperatorForm.Prefix : OperatorForm.Infix),
        '=' or '<' or '>' => new MathOperator(c.ToString(), c.ToString()),
        ',' or ';' => new MathOperator(c.ToString(), c.ToString(), OperatorForm.Separator),
        ':' => new MathOperator(":", ":"),
        '\'' => new MathOperator("′", "'", OperatorForm.Postfix),
        '!' => new MathOperator("!", "!", OperatorForm.Postfix),
        '*' => new MathOperator("∗", "*"),
        '~' => new MathSpace(1.0 / 3),
        _ => new MathOperator(c.ToString(), c.ToString(), OperatorForm.Postfix),
    };

    private MathNode? ParseAtom(bool prefixPosition)
    {
        char c = Peek;
        if (c == '{') { _i++; return ParseRow(static _ => false, out _); }
        if (char.IsAsciiDigit(c) || (c == '.' && _i + 1 < _s.Length && char.IsAsciiDigit(_s[_i + 1])))
        {
            int start = _i;
            while (!AtEnd && (char.IsAsciiDigit(Peek) || (Peek == '.' && _i + 1 < _s.Length && char.IsAsciiDigit(_s[_i + 1]))))
            {
                _i++;
            }

            return new MathNumber(_s[start.._i]);
        }
        if (c != '\\')
        {
            _i++;
            if (char.IsSurrogate(c) && !AtEnd) { _i++; return new MathIdentifier(_s[(_i - 2).._i]); }
            return Simple(c, prefixPosition);
        }

        // control symbol: \, \; \{ ...
        if (_i + 1 < _s.Length && !char.IsAsciiLetter(_s[_i + 1]))
        {
            char k = _s[_i + 1];
            _i += 2;
            return k switch
            {
                ',' => new MathSpace(1.0 / 6),
                ':' or '>' => new MathSpace(2.0 / 9),
                ';' => new MathSpace(5.0 / 18),
                '!' => new MathSpace(-1.0 / 6),
                ' ' => new MathSpace(1.0 / 3),
                '{' => new MathOperator("{", "\\{", OperatorForm.Postfix),
                '}' => new MathOperator("}", "\\}", OperatorForm.Postfix),
                '|' => new MathOperator("‖", "\\|", OperatorForm.Postfix),
                _ => new MathIdentifier(k.ToString(), MathVariant.Upright),
            };
        }

        string name = ReadControlOrChar()[1..];
        switch (name)
        {
            case "frac" or "dfrac" or "cfrac": return new MathFraction(ParseArgument(), ParseArgument());
            case "tfrac": return new MathFraction(ParseArgument(), ParseArgument(), Small: true);
            case "binom" or "dbinom" or "tbinom": return new MathBinomial(ParseArgument(), ParseArgument());
            case "sqrt":
                {
                    SkipSpaces();
                    MathNode? index = null;
                    if (!AtEnd && Peek == '[') { _i++; index = ParseRow(static r => r.Peek == ']', out _); _i++; }
                    return new MathRadical(ParseArgument(), index);
                }
            case "left":
                {
                    SkipSpaces();
                    string open = MathSymbols.DelimiterFromLatex(ReadControlOrChar()) ?? "(";
                    var body = ParseRow(static _ => false, out var stop);
                    string close = "";
                    if (stop == Stop.Right)
                    {
                        _i += "\\right".Length;
                        SkipSpaces();
                        close = MathSymbols.DelimiterFromLatex(ReadControlOrChar()) ?? ")";
                    }
                    return new MathFenced(open, body, close);
                }
            case "big" or "Big" or "bigg" or "Bigg" or "bigl" or "Bigl" or "biggl" or "Biggl"
                or "bigr" or "Bigr" or "biggr" or "Biggr" or "bigm" or "Bigm":
                {
                    SkipSpaces();
                    string d = MathSymbols.DelimiterFromLatex(ReadControlOrChar()) ?? "";
                    return d.Length == 0 ? null : new MathOperator(d, d, OperatorForm.Postfix);
                }
            case "langle" or "rangle" or "lfloor" or "rfloor" or "lceil" or "rceil" or "lvert" or "rvert" or "lVert" or "rVert"
                or "lbrace" or "rbrace":
                {
                    string d = MathSymbols.DelimiterFromLatex("\\" + name)!;
                    return new MathOperator(d, "\\" + name, OperatorForm.Postfix);
                }
            case "text" or "textrm" or "textit" or "textbf" or "mbox" or "textnormal":
                return new MathText(UnescapeText(ReadBraced()));
            case "operatorname" or "operatorname*":
                {
                    if (!AtEnd && Peek == '*')
                    {
                        _i++;
                    }

                    return new MathFunctionName(UnescapeText(ReadBraced()));
                }
            case "mathrm": return Styled(MathVariant.Upright);
            case "mathbf" or "boldsymbol" or "bm": return Styled(MathVariant.Bold);
            case "mathbb": return Styled(MathVariant.DoubleStruck);
            case "mathcal" or "mathscr": return Styled(MathVariant.Script);
            case "mathsf": return Styled(MathVariant.SansSerif);
            case "mathit": return Styled(MathVariant.Italic);
            case "hat" or "widehat": return new MathAccent(ParseArgument(), '^');
            case "bar": return new MathAccent(ParseArgument(), '¯');
            case "overline": return new MathAccent(ParseArgument(), '‾');
            case "tilde" or "widetilde": return new MathAccent(ParseArgument(), '~');
            case "dot": return new MathAccent(ParseArgument(), '˙');
            case "ddot": return new MathAccent(ParseArgument(), '¨');
            case "vec" or "overrightarrow": return new MathAccent(ParseArgument(), '→');
            case "hspace" or "hspace*" or "kern" or "mkern" or "hskip":
                {
                    string len = ReadBraced().Trim();
                    double unit = len.EndsWith("mu") ? 1.0 / 18 : 1;
                    var num = new string(len.TakeWhile(ch => char.IsAsciiDigit(ch) || ch is '.' or '-').ToArray());
                    return double.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)
                        ? new MathSpace(v * unit) : null;
                }
            case "quad": return new MathSpace(1);
            case "qquad": return new MathSpace(2);
            case "enspace": return new MathSpace(0.5);
            case "displaystyle" or "textstyle" or "scriptstyle" or "scriptscriptstyle" or "limits" or "nolimits" or "hline"
                or "middle" or "notag" or "nonumber":
                return null;
            case "bmod": return new MathFunctionName("mod");
            case "pmod" or "mod":
                {
                    var arg = ParseArgument();
                    return name == "mod" ? MathNode.Row(new MathSpace(1), new MathFunctionName("mod"), new MathSpace(1.0 / 6), arg)
                        : MathNode.Row(new MathSpace(1), new MathFenced("(", MathNode.Row(new MathFunctionName("mod"), new MathSpace(1.0 / 3), arg), ")", false));
                }
            case "not":
                {
                    SkipSpaces();
                    var next = ParseAtom(false);
                    return next switch
                    {
                        MathOperator { Text: "∈" } => new MathOperator("∉", "\\notin"),
                        MathOperator { Text: "=" } => new MathOperator("≠", "\\ne"),
                        MathOperator { Text: "⊂" } => new MathOperator("⊄", "\\not\\subset"),
                        MathOperator { Text: "⊆" } => new MathOperator("⊈", "\\not\\subseteq"),
                        MathOperator { Text: "∣" } => new MathOperator("∤", "\\nmid"),
                        MathOperator o => o with { Text = o.Text + "̸", Latex = "\\not" + o.Latex },
                        null => null,
                        _ => MathNode.Row(new MathOperator("¬", "\\lnot", OperatorForm.Prefix), next),
                    };
                }
            case "begin": return ParseEnvironment(ReadBraced());
        }

        if (MathSymbols.ByLatex.TryGetValue(name, out var sym))
        {
            return sym.Kind switch
            {
                SymbolKind.Identifier => new MathIdentifier(sym.Text),
                SymbolKind.Infix => new MathOperator(sym.Text, "\\" + name),
                SymbolKind.Prefix => new MathOperator(sym.Text, "\\" + name, OperatorForm.Prefix),
                SymbolKind.Postfix => new MathOperator(sym.Text, "\\" + name, OperatorForm.Postfix),
                SymbolKind.Large => new MathOperator(sym.Text, "\\" + name, OperatorForm.Large),
                SymbolKind.LimitFunction => new MathFunctionName(sym.Text, HasLimits: true),
                _ => new MathFunctionName(sym.Text),
            };
        }

        _unknown.Add(name);
        return new MathText("\\" + name);
    }

    private MathNode Styled(MathVariant variant)
    {
        SkipSpaces();
        int save = _i;
        string raw = ReadBraced();
        if (raw.Length > 0 && raw.All(char.IsLetter))
        {
            return new MathIdentifier(raw, variant);
        }

        _i = save;
        var body = ParseArgument();
        return body is MathIdentifier { Variant: MathVariant.Default } id ? id with { Variant = variant } : new MathStyled(body, variant);
    }

    private MathNode ParseEnvironment(string env)
    {
        if (env == "array" || env == "tabular")
        {
            ReadBraced();           // column spec
        }

        var rows = new List<ImmutableArray<MathNode>>();
        var cells = new List<MathNode>();
        while (true)
        {
            var cell = ParseRow(static _ => false, out var stop);
            cells.Add(cell);
            if (stop == Stop.Cell)
            {
                continue;
            }

            if (stop == Stop.RowEnd || stop == Stop.End || stop == Stop.None)
            {
                if (!(stop != Stop.RowEnd && cells.Count == 1 && cells[0] is MathRow { Children.Length: 0 }))
                {
                    rows.Add([.. cells]);
                }

                cells.Clear();
                if (stop == Stop.RowEnd)
                {
                    continue;
                }

                if (stop == Stop.End) { _i += "\\end".Length; ReadBraced(); }
                break;
            }
            // stray } or \right inside a cell: end the environment
            if (cells.Count > 0)
            {
                rows.Add([.. cells]);
            }

            break;
        }
        var grid = rows.ToImmutableArray();
        return env.TrimEnd('*') switch
        {
            "pmatrix" => new MathTable(grid),
            "bmatrix" => new MathTable(grid, Open: "[", Close: "]"),
            "vmatrix" => new MathTable(grid, Open: "|", Close: "|"),
            "Vmatrix" => new MathTable(grid, Open: "‖", Close: "‖"),
            "Bmatrix" => new MathTable(grid, Open: "{", Close: "}"),
            "cases" or "dcases" => new MathTable(grid, MathTableKind.Cases),
            "aligned" or "align" or "alignat" or "split" or "gathered" or "gather" or "eqnarray" => new MathTable(grid, MathTableKind.Aligned),
            _ => new MathTable(grid, Open: "", Close: ""),
        };
    }

    private static string UnescapeText(string s) => s.Replace("\\backslash ", "\\").Replace("\\textbackslash ", "\\")
        .Replace("\\textbackslash", "\\").Replace("\\{", "{").Replace("\\}", "}").Replace("\\_", "_").Replace("\\%", "%")
        .Replace("\\#", "#").Replace("\\&", "&").Replace("\\$", "$").Replace("~", " ");
}
