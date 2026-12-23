#nullable enable

using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AxiomSharp.Core.Notation;

/// <summary>
/// Reads Typst math markup (the content between <c>$ … $</c>) into a <see cref="MathNode"/> tree, so a formula written
/// in Typst can be written out as LaTeX or MathML: <c>TypstReader.Parse("frac(a, b)").ToLatex()</c> is
/// <c>\frac{a}{b}</c>. It covers the math syntax used for formulas (fractions with <c>/</c> or <c>frac</c>, scripts,
/// roots, sums and integrals, matrices, cases, alignment, accents, styles, symbol names and shorthands, quoted text),
/// not Typst's scripting language, except simple <c>#let</c> definitions of constants and functions whose body is math
/// (<c>#let norm(x) = $||x||$</c>), which are expanded where they are used, and <c>#for</c> over integer ranges and <c>#if</c> with conditions
/// over integer constants (<c>+ - *</c>, comparisons, <c>and</c>, <c>or</c>, <c>not</c>), which are expanded to terms (<c>#for k in range(1, 4) [x_k #if k &lt; 3 [+]]</c> is <c>x_1 + x_2 + x_3</c>).
/// </summary>
public sealed partial class TypstReader
{
    private readonly string _s;
    private int _i;
    private readonly List<string> _unknown;
    private readonly Dictionary<string, Definition> _defs;
    private readonly int _depth;

    // A `#let` definition: a constant (Parameters null) or a function with named parameters; the body is Typst math.
    private sealed record Definition(string[]? Parameters, string Body);

    private TypstReader(string source, List<string> unknown, Dictionary<string, Definition> defs, int depth = 0)
    {
        _s = source;
        _unknown = unknown;
        _defs = defs;
        _depth = depth;
    }

    /// <summary>Reads a Typst math formula; names the reader does not know are kept as text.</summary>
    public static MathNode Parse(string typst) => Read(typst).Node;

    /// <summary>Reads a Typst math formula and lists the names and functions it did not know.</summary>
    public static (MathNode Node, IReadOnlyList<string> Unknown) Read(string typst)
    {
        var unknown = new List<string>();
        var defs = new Dictionary<string, Definition>();
        string source = ExpandControl(ExtractDefinitions(typst ?? "", defs), defs, unknown);
        return (new TypstReader(source, unknown, defs).ParseAll(), unknown);
    }

    private MathNode Sub(string source) => new TypstReader(source, _unknown, _defs, _depth + 1).ParseAll();

    // ---- #let definitions ----

    // `#let R = $RR$`, `#let norm(x) = $||x||$`, `#let n = 5`, `#let t = "text"`: removed from the text, expanded at use.
    private static string ExtractDefinitions(string s, Dictionary<string, Definition> defs)
    {
        if (!s.Contains("#let", StringComparison.Ordinal))
        {
            return s;
        }

        var m = LetStatement().Match(s);
        if (!m.Success)
        {
            return s;
        }

        var sb = new System.Text.StringBuilder();
        int pos = 0;
        while (m.Success)
        {
            sb.Append(s, pos, m.Index - pos);
            int i = m.Index + m.Length;
            int end;
            string body;
            if (i < s.Length && s[i] == '$')
            {
                end = s.IndexOf('$', i + 1);
                if (end < 0)
                {
                    end = s.Length - 1;
                }

                body = s[(i + 1)..end].Trim();
                end++;
            }
            else
            {
                end = i;
                bool inString = false;
                while (end < s.Length && (inString || s[end] is not (';' or '\n')))
                {
                    if (s[end] == '"')
                    {
                        inString = !inString;
                    }

                    end++;
                }
                body = s[i..end].Trim();
                // A computed constant (`#let n = 2 * 3`) is stored as its value, as Typst would show it.
                if (!m.Groups[2].Success && CodeExpression.Evaluate(body, defs) is long computed)
                {
                    body = computed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            string[]? parameters = m.Groups[2].Success
                ? [.. m.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)]
                : null;
            defs[m.Groups[1].Value] = new Definition(parameters, body);
            if (end < s.Length && s[end] == ';')
            {
                end++;
            }

            pos = end;
            m = LetStatement().Match(s, pos);
        }
        sb.Append(s, pos, s.Length - pos);
        return sb.ToString();
    }

    [GeneratedRegex(@"#let\s+([\p{L}][\p{L}\p{N}_-]*)\s*(?:\(([^)]*)\))?\s*=\s*")]
    private static partial Regex LetStatement();

    // Expands a defined constant or function call at the current position (the name is already read).
    private bool TryExpand(string name, out MathNode node)
    {
        node = MathNode.Empty;
        if (_depth > 20 || !_defs.TryGetValue(name, out var def))
        {
            return false;
        }

        if (def.Parameters is null) { node = Group(Sub(def.Body)); return true; }
        if (!At('('))
        {
            return false;
        }

        var args = SplitTop(ReadBalanced('(', ')'), ',');
        string body = def.Body;
        for (int k = 0; k < def.Parameters.Length; k++)
        {
            string value = k < args.Count ? args[k].Trim() : "";
            body = Regex.Replace(body, @"(?<![\p{L}\p{N}_])" + Regex.Escape(def.Parameters[k]) + @"(?![\p{L}\p{N}_])", value.Replace("$", "$$"));
        }
        node = Group(Sub(body));
        return true;
    }

    // A composite expansion followed by a script is parenthesised: h^2 with h = 1/2 is (1/2)^2, not 1/2^2.
    private MathNode Group(MathNode node)
        => At('^') || At('_') ? node is MathIdentifier or MathNumber or MathFenced or MathText ? node : new MathFenced("(", node, ")") : node;

    // ---- sequences, alignment ----

    private MathNode ParseAll()
    {
        var rows = new List<ImmutableArray<MathNode>>();
        var cells = new List<MathNode>();
        var items = new List<MathNode>();
        bool aligned = false;
        while (true)
        {
            SkipSpace();
            if (_i >= _s.Length)
            {
                break;
            }

            char c = _s[_i];
            if (c == '&') { _i++; aligned = true; cells.Add(MathNode.Row(items)); items = []; continue; }
            if (c == '\\' && (_i + 1 >= _s.Length || char.IsWhiteSpace(_s[_i + 1])))
            {
                _i++; aligned = true;
                cells.Add(MathNode.Row(items)); items = [];
                rows.Add([.. cells]); cells = [];
                continue;
            }
            var item = ParseScripted(PrefixPosition(items));
            SkipSpace();
            if (At('/') && !At("//"))
            {
                _i++;
                SkipSpace();
                var numerator = Ungroup(item);
                var denominator = Ungroup(ParseScripted(prefixPosition: true));
                item = new MathFraction(numerator, denominator);
            }
            items.Add(item);
        }
        if (!aligned)
        {
            return items.Count == 1 ? items[0] : MathNode.Row(items);
        }

        cells.Add(MathNode.Row(items));
        rows.Add([.. cells]);
        return new MathTable([.. rows], MathTableKind.Aligned);
    }

    private static bool PrefixPosition(List<MathNode> items) =>
        items.Count == 0 || items[^1] is MathOperator { Form: not OperatorForm.Postfix } or MathSpace;

    // A primary with its scripts and primes: x_1^2, f', n!
    private MathNode ParseScripted(bool prefixPosition)
    {
        var b = ParsePrimary(prefixPosition);
        // f(x), sin(x), f_1(x): a group right after a name is its argument and binds tighter than / and scripts.
        if (At('(') && b is MathIdentifier or MathFunctionName or MathScripts { Base: MathIdentifier or MathFunctionName })
        {
            return MathNode.Row(b, ParseScripted(prefixPosition: true));
        }

        MathNode? sub = null, sup = null;
        while (_i < _s.Length)
        {
            if (At('_') && sub is null) { _i++; sub = Ungroup(ParsePrimary(prefixPosition: true)); }
            else if (At('^') && sup is null) { _i++; sup = Ungroup(ParsePrimary(prefixPosition: true)); }
            else if (At('\'') && sub is null && sup is null) { _i++; b = MathNode.Row(b, new MathOperator("′", "'", OperatorForm.Postfix)); }
            else
            {
                break;
            }
        }
        return sub is null && sup is null ? b : new MathScripts(b, sub, sup);
    }

    // Grouping parentheses vanish around fraction parts and script arguments, as in Typst.
    private static MathNode Ungroup(MathNode n) => n is MathFenced { Open: "(", Close: ")" } f ? f.Body : n;

    // ---- primaries ----

    private MathNode ParsePrimary(bool prefixPosition)
    {
        SkipSpace();
        if (_i >= _s.Length)
        {
            return MathNode.Empty;
        }

        char c = _s[_i];
        if (char.IsAsciiDigit(c))
        {
            return ParseNumber();
        }

        if (c == '"')
        {
            return new MathText(ReadString());
        }

        if (c is '(' or '[' or '{')
        {
            char close = c switch { '(' => ')', '[' => ']', _ => '}' };
            string inner = ReadBalanced(c, close);
            var body = Sub(inner);
            return new MathFenced(c.ToString(), body, close.ToString(), IsTall(body));
        }
        if (c == '#')
        {
            return ParseHash();
        }

        if (c == '\\' && _i + 1 < _s.Length)
        {
            char e = _s[_i + 1];
            _i += 2;
            return e switch
            {
                ',' or ';' => new MathOperator(e.ToString(), e.ToString(), OperatorForm.Separator),
                '{' or '}' => new MathOperator(e.ToString(), "\\" + e, OperatorForm.Postfix),
                _ => SymbolNode(e.ToString(), prefixPosition),
            };
        }
        if (char.IsLetter(c))
        {
            return ParseWord(prefixPosition);
        }

        foreach (var (shorthand, text) in Shorthands)
        {
            if (At(shorthand))
            {
                _i += shorthand.Length;
                return SymbolNode(text, prefixPosition);
            }
        }
        _i += char.IsSurrogate(c) ? 2 : 1;
        return SymbolNode(char.IsSurrogate(c) ? _s.Substring(_i - 2, 2) : c.ToString(), prefixPosition);
    }

    private MathNode ParseNumber()
    {
        int start = _i;
        while (_i < _s.Length && char.IsAsciiDigit(_s[_i]))
        {
            _i++;
        }

        if (_i + 1 < _s.Length && _s[_i] == '.' && char.IsAsciiDigit(_s[_i + 1]))
        {
            _i++;
            while (_i < _s.Length && char.IsAsciiDigit(_s[_i]))
            {
                _i++;
            }
        }
        return new MathNumber(_s[start.._i]);
    }

    // #h(0.5em), #none, #true: only horizontal space is meaningful inside a formula.
    private MathNode ParseHash()
    {
        _i++;
        string name = ReadName();
        if (TryExpand(name, out var expanded))
        {
            return expanded;
        }

        if (name == "h" && At('('))
        {
            string arg = ReadBalanced('(', ')').Trim();
            if (arg.EndsWith("em", StringComparison.Ordinal)
                && double.TryParse(arg[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out double em))
            {
                return new MathSpace(em);
            }
        }
        _unknown.Add("#" + name);
        return MathNode.Empty;
    }

    private MathNode ParseWord(bool prefixPosition)
    {
        string name = ReadName();
        if (TryExpand(name, out var expanded))
        {
            return expanded;
        }

        if (name.Length == 1 && char.IsLetter(name[0]))
        {
            return new MathIdentifier(name);
        }

        if (At('(') && TryFunction(name, out var call))
        {
            return call;
        }

        if (name is "thin" or "med" or "thick" or "quad" or "wide")
        {
            return new MathSpace(name switch { "thin" => 1.0 / 6, "med" => 2.0 / 9, "thick" => 5.0 / 18, "quad" => 1, _ => 2 });
        }

        if (name is "NN" or "ZZ" or "QQ" or "RR" or "CC")
        {
            return new MathIdentifier(name[..1], MathVariant.DoubleStruck);
        }

        if (name == "dif")
        {
            return MathNode.Row(new MathSpace(1.0 / 6), new MathIdentifier("d", MathVariant.Upright));
        }

        if (name == "oo")
        {
            return new MathIdentifier("∞");
        }

        if (name is "limsup" or "liminf")
        {
            return new MathFunctionName(name == "limsup" ? "lim sup" : "lim inf", HasLimits: true);
        }

        if (MathSymbols.TypstFunctions.Contains(name) || MathSymbols.ByLatex.TryGetValue(name, out var f) && f.Kind is SymbolKind.Function or SymbolKind.LimitFunction)
        {
            bool limits = MathSymbols.ByLatex.TryGetValue(name, out var g) && g.Kind == SymbolKind.LimitFunction;
            return new MathFunctionName(name, limits);
        }
        if (Names.TryGetValue(name, out var text))
        {
            return SymbolNode(text, prefixPosition);
        }

        _unknown.Add(name);
        return new MathIdentifier(name);
    }

    // A Unicode symbol (or ASCII operator character) with the role the symbol table gives it.
    private static MathNode SymbolNode(string text, bool prefixPosition)
    {
        if (text.Length == 1 && char.IsLetter(text[0]) && !MathSymbols.ByText.ContainsKey(text))
        {
            return new MathIdentifier(text);
        }

        if (MathSymbols.ByText.TryGetValue(text, out var sym))
        {
            string latex = "\\" + sym.Latex;
            return sym.Kind switch
            {
                SymbolKind.Identifier => new MathIdentifier(text),
                SymbolKind.Prefix => new MathOperator(text, latex, OperatorForm.Prefix),
                SymbolKind.Postfix => new MathOperator(text, latex, OperatorForm.Postfix),
                SymbolKind.Large => new MathOperator(text, latex, OperatorForm.Large),
                _ => new MathOperator(text, latex),
            };
        }
        return text switch
        {
            "+" or "-" => new MathOperator(text, text, prefixPosition ? OperatorForm.Prefix : OperatorForm.Infix),
            "=" or "<" or ">" or ":" => new MathOperator(text, text),
            "," or ";" => new MathOperator(text, text, OperatorForm.Separator),
            "!" => new MathOperator("!", "!", OperatorForm.Postfix),
            "*" => new MathOperator("∗", "*"),
            "|" => new MathOperator("|", "|", OperatorForm.Postfix),
            "." => new MathOperator(".", ".", OperatorForm.Postfix),
            _ => new MathOperator(text, text, OperatorForm.Postfix),
        };
    }

    // ---- function calls ----

    private bool TryFunction(string name, out MathNode node)
    {
        node = MathNode.Empty;
        int save = _i;
        switch (name)
        {
            case "frac":
            case "binom":
            case "root":
            case "sqrt":
            case "abs":
            case "norm":
            case "floor":
            case "ceil":
            case "lr":
            case "mat":
            case "vec":
            case "cases":
            case "upright":
            case "bold":
            case "bb":
            case "cal":
            case "sans":
            case "italic":
            case "hat":
            case "tilde":
            case "macron":
            case "overline":
            case "dot":
            case "dot.double":
            case "arrow":
            case "op":
            case "attach":
            case "inline":
            case "display":
            case "limits":
            case "scripts":
                break;
            default:
                return false;
        }
        var args = SplitArguments(ReadBalanced('(', ')'));
        MathNode Arg(int k) => k < args.Positional.Count ? Sub(args.Positional[k]) : MathNode.Empty;
        node = name switch
        {
            "frac" => new MathFraction(Arg(0), Arg(1)),
            "binom" => new MathBinomial(Arg(0), Arg(1)),
            "sqrt" => new MathRadical(Arg(0)),
            "root" => new MathRadical(Arg(1), Arg(0)),
            "abs" => Fence("|", Arg(0), "|"),
            "norm" => Fence("‖", Arg(0), "‖"),
            "floor" => Fence("⌊", Arg(0), "⌋"),
            "ceil" => Fence("⌈", Arg(0), "⌉"),
            "lr" => LeftRight(args.Positional.Count > 0 ? args.Positional[0] : ""),
            "mat" => Matrix(args),
            "vec" => new MathTable([.. args.Positional.Select(a => ImmutableArray.Create(Sub(a)))]),
            "cases" => new MathTable([.. args.Positional.Select(a => Cells(a))], MathTableKind.Cases),
            "upright" => Arg(0) is { } inner && inner is MathStyled { Variant: MathVariant.Bold } or MathIdentifier { Variant: MathVariant.Bold }
                ? inner : Styled(Arg(0), MathVariant.Upright),
            "bold" => Styled(Arg(0), MathVariant.Bold),
            "bb" => Styled(Arg(0), MathVariant.DoubleStruck),
            "cal" => Styled(Arg(0), MathVariant.Script),
            "sans" => Styled(Arg(0), MathVariant.SansSerif),
            "italic" => Styled(Arg(0), MathVariant.Italic),
            "hat" => new MathAccent(Arg(0), '^'),
            "tilde" => new MathAccent(Arg(0), '~'),
            "macron" => new MathAccent(Arg(0), '¯'),
            "overline" => new MathAccent(Arg(0), '‾'),
            "dot" => new MathAccent(Arg(0), '˙'),
            "dot.double" => new MathAccent(Arg(0), '¨'),
            "arrow" => new MathAccent(Arg(0), '→'),
            "op" => new MathFunctionName(Arg(0) is MathText t ? t.Text : Arg(0).ToTypst(),
                args.Named.TryGetValue("limits", out var lim) && lim.Trim() == "#true"),
            "attach" => new MathScripts(Arg(0), Named(args, "b"), Named(args, "t")),
            "inline" => Arg(0) is MathFraction fr ? fr with { Small = true } : Arg(0),
            _ => Arg(0),   // display, limits, scripts: layout hints without a LaTeX counterpart here
        };
        return true;

        MathNode? Named(Arguments a, string key) => a.Named.TryGetValue(key, out var v) ? Sub(v) : null;
    }

    private ImmutableArray<MathNode> Cells(string row) => [.. SplitTop(row, '&').Select(Sub)];

    // Styling a single letter styles the identifier itself; anything else becomes a styled group.
    private static MathNode Styled(MathNode body, MathVariant variant) =>
        body is MathIdentifier { Variant: MathVariant.Default } id ? id with { Variant = variant } : new MathStyled(body, variant);

    private static MathNode Fence(string open, MathNode body, string close) => new MathFenced(open, body, close, IsTall(body));

    private MathNode Matrix(Arguments args)
    {
        string delim = args.Named.TryGetValue("delim", out var d) ? d.Trim().Trim('"') : "(";
        (string open, string close) = delim switch
        {
            "#none" or "none" => ("", ""),
            "[" => ("[", "]"),
            "{" => ("{", "}"),
            "|" => ("|", "|"),
            "‖" or "||" => ("‖", "‖"),
            _ => ("(", ")"),
        };
        var rows = args.Rows.Select(r => r.Select(Sub).ToImmutableArray()).ToImmutableArray();
        return new MathTable(rows, MathTableKind.Matrix, open, close);
    }

    private static readonly (string Typst, string Text)[] Delimiters =
    [
        ("\\{", "{"), ("\\}", "}"), ("angle.l", "⟨"), ("angle.r", "⟩"), ("chevron.l", "⟨"), ("chevron.r", "⟩"),
        ("bar.v.double", "‖"), ("bar.v", "|"), ("||", "‖"), ("(", "("), (")", ")"), ("[", "["), ("]", "]"),
        ("{", "{"), ("}", "}"), ("|", "|"), ("‖", "‖"), ("⟨", "⟨"), ("⟩", "⟩"), ("⌊", "⌊"), ("⌋", "⌋"), ("⌈", "⌈"),
        ("⌉", "⌉"),
    ];

    // lr(⟨ u, v ⟩): the outermost delimiters stretch to the content.
    private MathNode LeftRight(string inner)
    {
        string s = inner.Trim();
        var open = Delimiters.FirstOrDefault(d => s.StartsWith(d.Typst, StringComparison.Ordinal));
        var close = Delimiters.FirstOrDefault(d => s.EndsWith(d.Typst, StringComparison.Ordinal) && s.Length > d.Typst.Length);
        if (open.Typst is null || close.Typst is null || open.Typst.Length + close.Typst.Length > s.Length)
        {
            return Sub(s);
        }

        return new MathFenced(open.Text, Sub(s[open.Typst.Length..^close.Typst.Length]), close.Text);
    }

    // ---- argument lists ----

    private sealed record Arguments(List<string> Positional, Dictionary<string, string> Named, List<List<string>> Rows);

    private static readonly FrozenSet<string> ArgumentNames =
        new[] { "delim", "limits", "gap", "row-gap", "column-gap", "augment", "align", "size", "b", "t", "tl", "tr", "bl", "br", "reverse" }
            .ToFrozenSet(StringComparer.Ordinal);

    private static Arguments SplitArguments(string source)
    {
        var positional = new List<string>();
        var named = new Dictionary<string, string>(StringComparer.Ordinal);
        var rows = new List<List<string>>();
        foreach (var rowText in SplitTop(source, ';'))
        {
            var row = new List<string>();
            foreach (var arg in SplitTop(rowText, ','))
            {
                int colon = arg.IndexOf(':', StringComparison.Ordinal);
                if (colon > 0 && ArgumentNames.Contains(arg[..colon].Trim()))
                {
                    named[arg[..colon].Trim()] = arg[(colon + 1)..];
                }
                else if (arg.Trim().Length > 0 || rowText.Contains(',', StringComparison.Ordinal))
                {
                    row.Add(arg);
                }
            }
            if (row.Count > 0)
            {
                rows.Add(row);
            }

            positional.AddRange(row);
        }
        return new Arguments(positional, named, rows);
    }

    // Splits at a separator outside brackets and strings (an escaped \, does not split).
    private static List<string> SplitTop(string s, char separator)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        bool inString = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length) { i++; continue; }
            if (c == '"')
            {
                inString = !inString;
            }

            if (inString)
            {
                continue;
            }

            if (c is '(' or '[' or '{')
            {
                depth++;
            }
            else if (c is ')' or ']' or '}')
            {
                depth--;
            }
            else if (c == separator && depth == 0) { parts.Add(s[start..i]); start = i + 1; }
        }
        parts.Add(s[start..]);
        return parts;
    }

    // ---- lexical helpers ----

    private string ReadBalanced(char open, char close)
    {
        _i++;   // the opening bracket
        int depth = 1, start = _i;
        bool inString = false;
        for (; _i < _s.Length; _i++)
        {
            char c = _s[_i];
            if (c == '\\' && _i + 1 < _s.Length) { _i++; continue; }
            if (c == '"')
            {
                inString = !inString;
            }

            if (inString)
            {
                continue;
            }

            if (c is '(' or '[' or '{')
            {
                depth++;
            }
            else if (c is ')' or ']' or '}' && --depth == 0)
            {
                string inner = _s[start.._i];
                _i++;
                return inner;
            }
        }
        _unknown.Add("unbalanced " + open);
        return _s[start..];
    }

    private string ReadString()
    {
        var sb = new StringBuilder();
        _i++;
        for (; _i < _s.Length && _s[_i] != '"'; _i++)
        {
            if (_s[_i] == '\\' && _i + 1 < _s.Length)
            {
                _i++;
            }

            sb.Append(_s[_i]);
        }
        _i++;
        return sb.ToString();
    }

    // Letters with dotted modifiers: alpha, dot.op, arrow.r.long
    private string ReadName()
    {
        int start = _i;
        while (_i < _s.Length && (char.IsLetter(_s[_i]) || _s[_i] == '.' && _i + 1 < _s.Length && char.IsLetter(_s[_i + 1]) && _i > start))
        {
            _i++;
        }

        return _s[start.._i];
    }

    private void SkipSpace()
    {
        while (_i < _s.Length && char.IsWhiteSpace(_s[_i]))
        {
            _i++;
        }
    }

    private bool At(char c) => _i < _s.Length && _s[_i] == c;

    private bool At(string token) => string.CompareOrdinal(_s, _i, token, 0, token.Length) == 0;

    private static bool IsTall(MathNode n) => n switch
    {
        MathFraction { Small: false } or MathTable or MathBinomial or MathOperator { Form: OperatorForm.Large } => true,
        MathRow r => r.Children.Any(IsTall),
        MathScripts s => IsTall(s.Base),
        _ => false,
    };

    // Typst's ASCII shorthands, longest first.
    private static readonly (string Shorthand, string Text)[] Shorthands =
    [
        ("<==>", "⟺"), ("==>", "⟹"), ("<=>", "⇔"), ("|->", "↦"), ("-->", "⟶"), ("<->", "↔"), ("...", "…"),
        ("->", "→"), ("<-", "←"), ("=>", "⇒"), ("<=", "≤"), (">=", "≥"), ("!=", "≠"), (":=", "≔"), ("<<", "≪"),
        (">>", "≫"), ("||", "‖"), ("-", "-"), ("*", "∗"),
    ];

    // Symbol names: Typst's own names (the writer's table) plus common aliases.
    private static readonly FrozenDictionary<string, string> Names = MathSymbols.TypstNames
        .Select(kv => (Name: kv.Value, Text: kv.Key))
        .Concat(new (string Name, string Text)[]
        {
            ("diff", "∂"), ("plus", "+"), ("minus", "−"), ("eq", "="), ("lt", "<"), ("gt", ">"), ("lt.eq", "≤"),
            ("gt.eq", "≥"), ("eq.not", "≠"), ("arrow.r", "→"), ("arrow.l", "←"), ("arrow.r.double", "⇒"),
            ("arrow.l.r.double", "⇔"), ("arrow.r.bar", "↦"), ("dot.c", "·"), ("ast.op", "∗"), ("integral.surf", "∯"),
            ("bar.v", "|"), ("bar.v.double", "‖"), ("divides", "∣"), ("divides.not", "∤"), ("mid", "∣"),
            ("angle.l", "⟨"), ("angle.r", "⟩"), ("chevron.l", "⟨"), ("chevron.r", "⟩"), ("hat", "^"),
            ("dots", "…"), ("cdots", "⋯"), ("ldots", "…"), ("degree", "°"),
        })
        .GroupBy(t => t.Name).ToFrozenDictionary(g => g.Key, g => g.First().Text, StringComparer.Ordinal);
}
