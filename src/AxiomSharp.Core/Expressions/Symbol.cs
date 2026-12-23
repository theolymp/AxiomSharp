#nullable enable

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text;

namespace AxiomSharp.Core.Expressions;

/// <summary>Accent above a symbol: $\hat{x}$, $\bar{x}$, …</summary>
public enum Accent
{
    /// <summary>No accent.</summary>
    None,
    /// <summary>$\hat{x}$</summary>
    Hat,
    /// <summary>$\bar{x}$</summary>
    Bar,
    /// <summary>$\tilde{x}$</summary>
    Tilde,
    /// <summary>$\dot{x}$</summary>
    Dot,
    /// <summary>$\ddot{x}$</summary>
    DoubleDot,
    /// <summary>$\vec{x}$</summary>
    Vec,
}

/// <summary>Typeface style of a symbol.</summary>
public enum SymbolStyle
{
    /// <summary>Italic (the mathematical default).</summary>
    Italic,
    /// <summary>Upright (roman): constants and operators such as $\mathrm{d}$.</summary>
    Upright,
    /// <summary>Bold: vectors and matrices.</summary>
    Bold,
    /// <summary>Blackboard bold: number sets such as $\mathbb{R}$.</summary>
    Blackboard,
    /// <summary>Calligraphic: $\mathcal{L}$.</summary>
    Calligraphic,
}

/// <summary>
/// A mathematical symbol: the thing a <see cref="VariableExpression"/> stands for.
/// </summary>
/// <remarks>
/// <para>
/// <b>Identity is the object, never the name.</b> Two symbols with the same display name are different
/// symbols; a symbol may even have no name. The name is display metadata and a convenience for lookups
/// (<c>f.Differentiate("x")</c>, <c>f.Evaluate(("x", 3))</c>), which resolve against the symbols of the expression.
/// </para>
/// <para>
/// A symbol has a structured name (base, subscripts, superscripts, accent, style) that renders to
/// LaTeX (<see cref="ToLatex()"/>) and MathML (<see cref="ToMathMl"/>), and a declared <see cref="Kind"/>.
/// Create symbols with <see cref="SymbolScope"/> (fresh, distinct), <see cref="Create"/> or <see cref="Unnamed"/>;
/// <see cref="Named"/> returns the shared symbol of that name (what <c>Expression.Variable("x")</c> uses).
/// </para>
/// <para>Name syntax: <c>alpha</c>, <c>x_1</c>, <c>x_{i,j}</c>, <c>T_max</c>, <c>v'</c>, <c>E^*</c>, <c>x^(k)</c>, <c>x1</c> (= <c>x_1</c>).</para>
/// </remarks>
public sealed class Symbol
{
    private static long _nextId;
    private static readonly ConcurrentDictionary<string, Symbol> Shared = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, int> NameCounts = new(StringComparer.Ordinal);

    /// <summary>
    /// True as soon as two different symbols with the same name exist in the process. While it is false,
    /// name-based algorithms are exactly equivalent to symbol-based ones, so the fast name paths are used.
    /// </summary>
    internal static volatile bool HasHomonyms;

    /// <summary>
    /// True as soon as a symbol exists that is not the shared symbol of its name (from a scope, <c>Var.New</c>,
    /// <see cref="Create"/> or <see cref="Unnamed"/>). Name-based algorithms then isolate such symbols
    /// (<see cref="SymbolIsolation"/>) so that their results refer to the same object.
    /// </summary>
    internal static volatile bool HasUnshared;

    private Symbol(string? name, string baseName, ImmutableArray<string> sub, ImmutableArray<string> sup, Accent accent,
        SymbolStyle style, string? latex, string? mathMl, SymbolKind kind, bool shared, Domain? domain = null)
    {
        Domain = domain ?? Domain.Dynamic;
        if (!Domain.IsDynamic)
        {
            Assumptions.Activate();
        }

        Id = Interlocked.Increment(ref _nextId);
        Name = name;
        Base = baseName;
        Subscripts = sub;
        Superscripts = sup;
        Accent = accent;
        Style = style;
        LatexOverride = latex;
        MathMlOverride = mathMl;
        Kind = kind;
        IsShared = shared;
        if (!shared)
        {
            HasUnshared = true;
        }

        if (name is not null && NameCounts.AddOrUpdate(name, 1, (_, n) => n + 1) > 1)
        {
            HasHomonyms = true;
        }
    }

    /// <summary>Process-unique number of this symbol (stable only within one run).</summary>
    public long Id { get; }

    /// <summary>The name as text (<c>"x_1"</c>), or <c>null</c> for an unnamed symbol.</summary>
    public string? Name { get; }

    /// <summary>Base letter or word: <c>x</c>, <c>alpha</c>, <c>E</c>.</summary>
    public string Base { get; }

    /// <summary>Subscripts (<c>x_{i,j}</c> has two).</summary>
    public ImmutableArray<string> Subscripts { get; }

    /// <summary>Superscripts (<c>x^{(k)}</c>, <c>E^{*}</c>, primes are the part <c>′</c>).</summary>
    public ImmutableArray<string> Superscripts { get; }

    /// <summary>Accent above the base.</summary>
    public Accent Accent { get; }

    /// <summary>Typeface style.</summary>
    public SymbolStyle Style { get; }

    /// <summary>The declared kind (scalar, vector, …); <see cref="SymbolKind.Unknown"/> when nothing was declared.</summary>
    public SymbolKind Kind { get; }

    /// <summary>
    /// The domain the symbol ranges over; <see cref="Domain.Dynamic"/> (no assumption) unless one was given at creation.
    /// Shared by-name symbols (<see cref="Named"/>) are always dynamic.
    /// </summary>
    public Domain Domain { get; }

    private ImmutableArray<Guard> _guards = [];

    /// <summary>The guards attached to this symbol (see <see cref="Guard"/>), including sensible defaults.</summary>
    public ImmutableArray<Guard> Guards => _guards;

    internal void AddGuard(Guard guard)
    {
        if (IsShared)
        {
            throw new InvalidOperationException($"'{this}' is the shared by-name symbol and stays dynamic; create the variable with a SymbolScope to give it a domain or guards.");
        }

        lock (this)
        {
            _guards = _guards.Add(guard);
        }

        Assumptions.Activate();
        Optimization.ExpressionCache.ClearCache();
    }

    internal int RemoveGuards(Func<Guard, bool> predicate)
    {
        int removed;
        lock (this)
        {
            var kept = _guards.Where(g => !predicate(g)).ToImmutableArray();
            removed = _guards.Length - kept.Length;
            _guards = kept;
        }
        if (removed > 0)
        {
            Optimization.ExpressionCache.ClearCache();
        }

        return removed;
    }

    /// <summary>True for the canonical symbol of a name (see <see cref="Named"/>).</summary>
    public bool IsShared { get; }

    internal string? LatexOverride { get; }
    internal string? MathMlOverride { get; }

    /// <summary>
    /// The canonical symbol with this name: the same object for the same name. Used by
    /// <c>Expression.Variable("x")</c> so that formulas written independently refer to the same $x$.
    /// </summary>
    public static Symbol Named(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (Shared.TryGetValue(name, out var s))
        {
            return s;
        }

        return Shared.GetOrAdd(name, n => Parse(n, Accent.None, SymbolStyle.Italic, null, null, SymbolKind.Unknown, shared: true));
    }

    // The shared symbol of the name if it has been created, without creating it (SymbolScope.Global.Find).
    internal static Symbol? TryGetNamed(string name) => Shared.TryGetValue(name, out var s) ? s : null;

    /// <summary>
    /// Creates a new symbol, distinct from every other symbol even if the name is equal.
    /// </summary>
    /// <param name="name">Name, see the syntax in the remarks of <see cref="Symbol"/>.</param>
    /// <param name="accent">Accent above the base.</param>
    /// <param name="style">Typeface style.</param>
    /// <param name="latex">LaTeX display name that replaces the generated one.</param>
    /// <param name="mathMl">MathML display fragment (a complete element) that replaces the generated one.</param>
    /// <param name="kind">Declared kind.</param>
    /// <param name="domain">The set the symbol ranges over (dynamic if <c>null</c>).</param>
    public static Symbol Create(string name, Accent accent = Accent.None, SymbolStyle style = SymbolStyle.Italic,
        string? latex = null, string? mathMl = null, SymbolKind? kind = null, Domain? domain = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return Parse(name, accent, style, latex, mathMl, kind ?? SymbolKind.Unknown, shared: false, domain);
    }

    /// <summary>Creates a symbol without a name (rendered as <c>#n</c>).</summary>
    public static Symbol Unnamed(SymbolKind? kind = null, Domain? domain = null)
        => new(null, "", [], [], Accent.None, SymbolStyle.Italic, null, null, kind ?? SymbolKind.Unknown, false, domain);

    /// <summary>Creates a new symbol from structured parts, e.g. <c>Symbol.FromParts("a", ["i", "j"])</c> is $a_{i,j}$.</summary>
    public static Symbol FromParts(string baseName, IEnumerable<string>? subscripts = null, IEnumerable<string>? superscripts = null,
        Accent accent = Accent.None, SymbolStyle style = SymbolStyle.Italic, SymbolKind? kind = null, Domain? domain = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(baseName);
        var sub = subscripts is null ? [] : subscripts.ToImmutableArray();
        var sup = superscripts is null ? [] : superscripts.ToImmutableArray();
        return new(Compose(baseName, sub, sup), baseName, sub, sup, accent, style, null, null, kind ?? SymbolKind.Unknown, false, domain);
    }

    /// <summary>A copy with another kind – a <b>new</b> symbol (identity is the object).</summary>
    public Symbol WithKind(SymbolKind kind)
    {
        var s = new Symbol(Name, Base, Subscripts, Superscripts, Accent, Style, LatexOverride, MathMlOverride, kind, false, Domain);
        foreach (var g in Guards)
        {
            s.AddGuard(g);
        }

        return s;
    }

    /// <summary>Plain-text form: the name, or <c>#id</c> for an unnamed symbol.</summary>
    public override string ToString() => Name ?? "#" + Id;

    #region Parsing

    private static Symbol Parse(string name, Accent accent, SymbolStyle style, string? latex, string? mathMl, SymbolKind kind, bool shared, Domain? domain = null)
    {
        int i = 0;
        while (i < name.Length && name[i] is not ('_' or '^' or '\''))
        {
            i++;
        }

        string baseName = name[..i];
        var sub = ImmutableArray.CreateBuilder<string>();
        var sup = ImmutableArray.CreateBuilder<string>();

        if (i == name.Length)
        {
            // legacy form: trailing digits are a subscript (x1, alpha12)
            int d = name.Length;
            while (d > 0 && char.IsDigit(name[d - 1]))
            {
                d--;
            }

            if (d > 0 && d < name.Length) { baseName = name[..d]; sub.Add(name[d..]); }
        }
        else if (baseName.Length == 0 || !ParseScripts(name, i, sub, sup))
        {
            baseName = name; sub.Clear(); sup.Clear();
        }
        return new(name, baseName, sub.ToImmutable(), sup.ToImmutable(), accent, style, latex, mathMl, kind, shared, domain);
    }

    private static bool ParseScripts(string s, int i, ImmutableArray<string>.Builder sub, ImmutableArray<string>.Builder sup)
    {
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '\'') { sup.Add("′"); continue; }
            if (c is not ('_' or '^') || i >= s.Length)
            {
                return false;
            }

            var target = c == '_' ? sub : sup;
            if (s[i] == '{')
            {
                int close = s.IndexOf('}', i);
                if (close < 0)
                {
                    return false;
                }

                foreach (var part in s[(i + 1)..close].Split(',', StringSplitOptions.TrimEntries)) { if (part.Length == 0) { return false; } target.Add(part); }
                i = close + 1;
            }
            else if (s[i] == '(')
            {
                int close = s.IndexOf(')', i);
                if (close < 0)
                {
                    return false;
                }

                target.Add(s[i..(close + 1)]);
                i = close + 1;
            }
            else if (s[i] == '*') { target.Add("*"); i++; }
            else
            {
                int j = i;
                bool digits = char.IsDigit(s[i]);
                while (j < s.Length && (digits ? char.IsDigit(s[j]) : char.IsLetter(s[j])))
                {
                    j++;
                }

                if (j == i)
                {
                    return false;
                }

                target.Add(s[i..j]);
                i = j;
            }
        }
        return true;
    }

    private static string Compose(string b, ImmutableArray<string> sub, ImmutableArray<string> sup)
    {
        var sb = new StringBuilder(b);
        if (sub.Length == 1 && sub[0].All(char.IsLetterOrDigit))
        {
            sb.Append('_').Append(sub[0]);
        }
        else if (sub.Length > 0)
        {
            sb.Append("_{").Append(string.Join(',', sub)).Append('}');
        }

        foreach (var p in sup.Where(p => p == "′"))
        {
            sb.Append('\'');
        }

        var rest = sup.Where(p => p != "′").ToArray();
        if (rest.Length == 1 && (rest[0] == "*" || rest[0].All(char.IsLetterOrDigit)))
        {
            sb.Append('^').Append(rest[0]);
        }
        else if (rest.Length > 0)
        {
            sb.Append("^{").Append(string.Join(',', rest)).Append('}');
        }

        return sb.ToString();
    }

    #endregion

    #region Rendering

    private static readonly FrozenDictionary<string, (string Latex, string Char)> Greek = new Dictionary<string, (string, string)>
    {
        ["alpha"] = ("\\alpha", "α"),
        ["beta"] = ("\\beta", "β"),
        ["gamma"] = ("\\gamma", "γ"),
        ["delta"] = ("\\delta", "δ"),
        ["epsilon"] = ("\\varepsilon", "ε"),
        ["zeta"] = ("\\zeta", "ζ"),
        ["eta"] = ("\\eta", "η"),
        ["theta"] = ("\\theta", "θ"),
        ["iota"] = ("\\iota", "ι"),
        ["kappa"] = ("\\kappa", "κ"),
        ["lambda"] = ("\\lambda", "λ"),
        ["mu"] = ("\\mu", "μ"),
        ["nu"] = ("\\nu", "ν"),
        ["xi"] = ("\\xi", "ξ"),
        ["pi"] = ("\\pi", "π"),
        ["rho"] = ("\\rho", "ρ"),
        ["sigma"] = ("\\sigma", "σ"),
        ["tau"] = ("\\tau", "τ"),
        ["upsilon"] = ("\\upsilon", "υ"),
        ["phi"] = ("\\varphi", "φ"),
        ["chi"] = ("\\chi", "χ"),
        ["psi"] = ("\\psi", "ψ"),
        ["omega"] = ("\\omega", "ω"),
        ["Gamma"] = ("\\Gamma", "Γ"),
        ["Delta"] = ("\\Delta", "Δ"),
        ["Theta"] = ("\\Theta", "Θ"),
        ["Lambda"] = ("\\Lambda", "Λ"),
        ["Xi"] = ("\\Xi", "Ξ"),
        ["Pi"] = ("\\Pi", "Π"),
        ["Sigma"] = ("\\Sigma", "Σ"),
        ["Phi"] = ("\\Phi", "Φ"),
        ["Psi"] = ("\\Psi", "Ψ"),
        ["Omega"] = ("\\Omega", "Ω"),
        ["α"] = ("\\alpha", "α"),
        ["β"] = ("\\beta", "β"),
        ["γ"] = ("\\gamma", "γ"),
        ["δ"] = ("\\delta", "δ"),
        ["ε"] = ("\\varepsilon", "ε"),
        ["ζ"] = ("\\zeta", "ζ"),
        ["η"] = ("\\eta", "η"),
        ["θ"] = ("\\theta", "θ"),
        ["κ"] = ("\\kappa", "κ"),
        ["λ"] = ("\\lambda", "λ"),
        ["μ"] = ("\\mu", "μ"),
        ["ν"] = ("\\nu", "ν"),
        ["ξ"] = ("\\xi", "ξ"),
        ["π"] = ("\\pi", "π"),
        ["ρ"] = ("\\rho", "ρ"),
        ["σ"] = ("\\sigma", "σ"),
        ["τ"] = ("\\tau", "τ"),
        ["φ"] = ("\\varphi", "φ"),
        ["χ"] = ("\\chi", "χ"),
        ["ψ"] = ("\\psi", "ψ"),
        ["ω"] = ("\\omega", "ω"),
        ["∞"] = ("\\infty", "∞"),
        ["Γ"] = ("\\Gamma", "Γ"),
        ["Δ"] = ("\\Delta", "Δ"),
        ["Θ"] = ("\\Theta", "Θ"),
        ["Λ"] = ("\\Lambda", "Λ"),
        ["Σ"] = ("\\Sigma", "Σ"),
        ["Φ"] = ("\\Phi", "Φ"),
        ["Ω"] = ("\\Omega", "Ω"),
    }.ToFrozenDictionary();

    /// <summary>LaTeX form, e.g. <c>\alpha_{1}</c>, <c>T_{\mathrm{max}}</c>, <c>\hat{x}</c>.</summary>
    public string ToLatex() => ToLatex(null);

    /// <summary>LaTeX form where <paramref name="disambiguation"/> (a number) is added as a subscript <c>(n)</c>.</summary>
    internal string ToLatex(int? disambiguation)
    {
        if (LatexOverride is { } o && disambiguation is null)
        {
            return o;
        }

        string head;
        if (Name is null)
        {
            head = "\\#";
        }
        else if (LatexOverride is { } o2)
        {
            head = o2;
        }
        else
        {
            head = LatexAtom(Base);
            if (Style != SymbolStyle.Italic)
            {
                head = Wrap(Style, head, Base);
            }

            head = AccentLatex(Accent, head);
        }
        var sub = new List<string>();
        if (Name is null)
        {
            sub.Add(Id.ToString());
        }
        else if (LatexOverride is null)
        {
            sub.AddRange(Subscripts.Select(LatexPart));
        }

        if (disambiguation is not null)
        {
            sub.Add("(" + disambiguation + ")");
        }

        var sb = new StringBuilder(head);
        if (sub.Count > 0)
        {
            sb.Append("_{").Append(string.Join(",", sub)).Append('}');
        }

        if (Superscripts.Length > 0 && LatexOverride is null)
        {
            sb.Append("^{").Append(string.Join("", Superscripts.Select(LatexSup))).Append('}');
        }

        return sb.ToString();
    }

    private static string LatexAtom(string b)
    {
        if (Greek.TryGetValue(b, out var g))
        {
            return g.Latex;
        }

        if (b.Length == 1)
        {
            return b;
        }

        return $"\\mathrm{{{Escape(b)}}}";
    }

    private static string LatexPart(string p)
    {
        if (Greek.TryGetValue(p, out var g))
        {
            return g.Latex;
        }

        if (p.Length == 1 || p.All(char.IsDigit) || p.StartsWith('('))
        {
            return p;
        }

        return $"\\mathrm{{{Escape(p)}}}";
    }

    private static string LatexSup(string p) => p == "′" ? "\\prime" : p.StartsWith('(') ? p : LatexPart(p);

    private static string Wrap(SymbolStyle s, string inner, string raw) => s switch
    {
        SymbolStyle.Upright => $"\\mathrm{{{(inner.StartsWith("\\mathrm") ? Escape(raw) : inner)}}}",
        SymbolStyle.Bold => $"\\mathbf{{{inner}}}",
        SymbolStyle.Blackboard => $"\\mathbb{{{inner}}}",
        SymbolStyle.Calligraphic => $"\\mathcal{{{inner}}}",
        _ => inner,
    };

    private static string AccentLatex(Accent a, string inner) => a switch
    {
        Accent.Hat => $"\\hat{{{inner}}}",
        Accent.Bar => $"\\bar{{{inner}}}",
        Accent.Tilde => $"\\tilde{{{inner}}}",
        Accent.Dot => $"\\dot{{{inner}}}",
        Accent.DoubleDot => $"\\ddot{{{inner}}}",
        Accent.Vec => $"\\vec{{{inner}}}",
        _ => inner,
    };

    private static string Escape(string s) => s.Replace("\\", "\\backslash ").Replace("{", "\\{").Replace("}", "\\}")
        .Replace("_", "\\_").Replace("%", "\\%").Replace("#", "\\#").Replace("&", "\\&").Replace("$", "\\$");

    /// <summary>The symbol as a format-neutral formula tree (keeps the exact LaTeX and MathML spellings).</summary>
    public Notation.MathNode ToMathNode() => ToMathNode(null);

    internal Notation.MathNode ToMathNode(int? disambiguation)
    {
        string latex = ToLatex(disambiguation);
        return new Notation.MathRaw(latex, null, disambiguation is null ? ToMathMl() : null, Notation.LatexReader.Parse(latex));
    }

    /// <summary>Typst math form, e.g. <c>alpha_1</c>, <c>hat(x)</c>.</summary>
    public string ToTypst() => ToMathNode().ToTypst();

    /// <summary>Presentation MathML of the symbol, e.g. <c>&lt;msub&gt;&lt;mi&gt;α&lt;/mi&gt;&lt;mn&gt;1&lt;/mn&gt;&lt;/msub&gt;</c>.</summary>
    public string ToMathMl()
    {
        if (MathMlOverride is { } o)
        {
            return o;
        }

        if (Name is null)
        {
            return $"<msub><mi>#</mi><mn>{Id}</mn></msub>";
        }

        string baseText = Greek.TryGetValue(Base, out var g) ? g.Char : Base;
        string attr = Style switch
        {
            SymbolStyle.Upright => " mathvariant=\"normal\"",
            SymbolStyle.Bold => " mathvariant=\"bold\"",
            SymbolStyle.Blackboard => " mathvariant=\"double-struck\"",
            SymbolStyle.Calligraphic => " mathvariant=\"script\"",
            _ => baseText.Length > 1 && !Greek.ContainsKey(Base) ? " mathvariant=\"normal\"" : "",
        };
        string head = $"<mi{attr}>{Xml(baseText)}</mi>";
        if (Accent != Accent.None)
        {
            string mark = Accent switch { Accent.Hat => "^", Accent.Bar => "‾", Accent.Tilde => "~", Accent.Dot => "˙", Accent.DoubleDot => "¨", _ => "→" };
            head = $"<mover accent=\"true\">{head}<mo>{mark}</mo></mover>";
        }
        string? sub = Subscripts.Length == 0 ? null : MlList(Subscripts);
        string? sup = Superscripts.Length == 0 ? null : MlList(Superscripts);
        return (sub, sup) switch
        {
            (null, null) => head,
            (_, null) => $"<msub>{head}{sub}</msub>",
            (null, _) => $"<msup>{head}{sup}</msup>",
            _ => $"<msubsup>{head}{sub}{sup}</msubsup>",
        };
    }

    private static string MlList(ImmutableArray<string> parts)
        => parts.Length == 1 ? MlPart(parts[0]) : "<mrow>" + string.Join("<mo>,</mo>", parts.Select(MlPart)) + "</mrow>";

    private static string MlPart(string p)
    {
        if (p == "′")
        {
            return "<mo>′</mo>";
        }

        if (p == "*")
        {
            return "<mo>*</mo>";
        }

        if (p.StartsWith('('))
        {
            return $"<mrow><mo>(</mo><mi>{Xml(p[1..^1])}</mi><mo>)</mo></mrow>";
        }

        if (Greek.TryGetValue(p, out var g))
        {
            return $"<mi>{g.Char}</mi>";
        }

        if (p.All(char.IsDigit))
        {
            return $"<mn>{p}</mn>";
        }

        return p.Length == 1 ? $"<mi>{Xml(p)}</mi>" : $"<mi mathvariant=\"normal\">{Xml(p)}</mi>";
    }

    private static string Xml(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    #endregion
}

/// <summary>
/// Chooses display names while one expression is rendered: the first symbol of a name keeps it, further
/// distinct symbols with the same name get <c>x_(2)</c> / <c>x_{(2)}</c>. Active only while homonyms exist.
/// </summary>
internal sealed class SymbolNaming
{
    [ThreadStatic] private static SymbolNaming? _current;

    private readonly Dictionary<string, List<Symbol>> _byName = new(StringComparer.Ordinal);

    /// <summary>Runs <paramref name="render"/> with a fresh naming scope unless one is already active.</summary>
    public static T Run<T>(Func<T> render)
    {
        if (!Symbol.HasHomonyms || _current is not null)
        {
            return render();
        }

        _current = new SymbolNaming();
        try { return render(); }
        finally { _current = null; }
    }

    /// <summary>The disambiguation number (2, 3, …) of the symbol in the active scope, or null if it keeps its plain name.</summary>
    public static int? IndexOf(Symbol s)
    {
        if (_current is null || s.Name is null)
        {
            return null;
        }

        if (!_current._byName.TryGetValue(s.Name, out var list))
        {
            _current._byName[s.Name] = list = [];
        }

        int i = list.IndexOf(s);
        if (i < 0) { list.Add(s); i = list.Count - 1; }
        return i == 0 ? null : i + 1;
    }
}

/// <summary>
/// A name-based operation (<c>f.Differentiate("x")</c>) met two different symbols with that name in one expression.
/// Use the symbol object instead.
/// </summary>
public sealed class AmbiguousSymbolException(string name)
    : InvalidOperationException($"The expression contains several different symbols named '{name}'; pass the variable object instead of the name.")
{
    /// <summary>The ambiguous name.</summary>
    public string SymbolName { get; } = name;
}
