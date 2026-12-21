#nullable enable

using System.Collections.Frozen;

namespace AxiomSharp.Core.Notation;

/// <summary>What a LaTeX control word stands for (used by <see cref="LatexReader"/> and the writers).</summary>
internal enum SymbolKind { Identifier, Infix, Prefix, Postfix, Large, Function, LimitFunction }

/// <summary>The shared table of LaTeX control words, their Unicode characters and roles.</summary>
internal static class MathSymbols
{
    private static readonly (string Latex, string Text, SymbolKind Kind)[] Table =
    [
        // Greek (\varepsilon/\varphi are the usual forms; \epsilon/\phi the lunate ones)
        ("alpha", "α", SymbolKind.Identifier), ("beta", "β", SymbolKind.Identifier), ("gamma", "γ", SymbolKind.Identifier),
        ("delta", "δ", SymbolKind.Identifier), ("varepsilon", "ε", SymbolKind.Identifier), ("epsilon", "ϵ", SymbolKind.Identifier),
        ("zeta", "ζ", SymbolKind.Identifier), ("eta", "η", SymbolKind.Identifier), ("theta", "θ", SymbolKind.Identifier),
        ("vartheta", "ϑ", SymbolKind.Identifier), ("iota", "ι", SymbolKind.Identifier), ("kappa", "κ", SymbolKind.Identifier),
        ("lambda", "λ", SymbolKind.Identifier), ("mu", "μ", SymbolKind.Identifier), ("nu", "ν", SymbolKind.Identifier),
        ("xi", "ξ", SymbolKind.Identifier), ("pi", "π", SymbolKind.Identifier), ("varpi", "ϖ", SymbolKind.Identifier),
        ("rho", "ρ", SymbolKind.Identifier), ("varrho", "ϱ", SymbolKind.Identifier), ("sigma", "σ", SymbolKind.Identifier),
        ("varsigma", "ς", SymbolKind.Identifier), ("tau", "τ", SymbolKind.Identifier), ("upsilon", "υ", SymbolKind.Identifier),
        ("varphi", "φ", SymbolKind.Identifier), ("phi", "ϕ", SymbolKind.Identifier), ("chi", "χ", SymbolKind.Identifier),
        ("psi", "ψ", SymbolKind.Identifier), ("omega", "ω", SymbolKind.Identifier),
        ("Gamma", "Γ", SymbolKind.Identifier), ("Delta", "Δ", SymbolKind.Identifier), ("Theta", "Θ", SymbolKind.Identifier),
        ("Lambda", "Λ", SymbolKind.Identifier), ("Xi", "Ξ", SymbolKind.Identifier), ("Pi", "Π", SymbolKind.Identifier),
        ("Sigma", "Σ", SymbolKind.Identifier), ("Upsilon", "Υ", SymbolKind.Identifier), ("Phi", "Φ", SymbolKind.Identifier),
        ("Psi", "Ψ", SymbolKind.Identifier), ("Omega", "Ω", SymbolKind.Identifier),
        // other letters and constants
        ("infty", "∞", SymbolKind.Identifier), ("ell", "ℓ", SymbolKind.Identifier), ("partial", "∂", SymbolKind.Identifier),
        ("nabla", "∇", SymbolKind.Identifier), ("emptyset", "∅", SymbolKind.Identifier), ("varnothing", "∅", SymbolKind.Identifier),
        ("top", "⊤", SymbolKind.Identifier), ("bot", "⊥", SymbolKind.Identifier), ("square", "□", SymbolKind.Identifier),
        ("hbar", "ℏ", SymbolKind.Identifier), ("aleph", "ℵ", SymbolKind.Identifier), ("Re", "ℜ", SymbolKind.Identifier),
        ("Im", "ℑ", SymbolKind.Identifier), ("dots", "…", SymbolKind.Identifier), ("ldots", "…", SymbolKind.Identifier),
        ("cdots", "⋯", SymbolKind.Identifier), ("vdots", "⋮", SymbolKind.Identifier), ("ddots", "⋱", SymbolKind.Identifier),
        ("backslash", "∖", SymbolKind.Infix), ("textbackslash", "\\", SymbolKind.Identifier),
        // binary operators and relations
        ("cdot", "⋅", SymbolKind.Infix), ("times", "×", SymbolKind.Infix), ("div", "÷", SymbolKind.Infix),
        ("pm", "±", SymbolKind.Infix), ("mp", "∓", SymbolKind.Infix), ("ast", "∗", SymbolKind.Infix),
        ("star", "⋆", SymbolKind.Infix), ("circ", "∘", SymbolKind.Infix), ("bullet", "∙", SymbolKind.Infix),
        ("oplus", "⊕", SymbolKind.Infix), ("otimes", "⊗", SymbolKind.Infix), ("cup", "∪", SymbolKind.Infix),
        ("cap", "∩", SymbolKind.Infix), ("setminus", "∖", SymbolKind.Infix), ("wedge", "∧", SymbolKind.Infix),
        ("land", "∧", SymbolKind.Infix), ("vee", "∨", SymbolKind.Infix), ("lor", "∨", SymbolKind.Infix),
        ("le", "≤", SymbolKind.Infix), ("leq", "≤", SymbolKind.Infix), ("ge", "≥", SymbolKind.Infix),
        ("geq", "≥", SymbolKind.Infix), ("lt", "<", SymbolKind.Infix), ("gt", ">", SymbolKind.Infix),
        ("ne", "≠", SymbolKind.Infix), ("neq", "≠", SymbolKind.Infix), ("approx", "≈", SymbolKind.Infix),
        ("equiv", "≡", SymbolKind.Infix), ("sim", "∼", SymbolKind.Infix), ("simeq", "≃", SymbolKind.Infix),
        ("cong", "≅", SymbolKind.Infix), ("propto", "∝", SymbolKind.Infix), ("ll", "≪", SymbolKind.Infix),
        ("gg", "≫", SymbolKind.Infix), ("in", "∈", SymbolKind.Infix), ("notin", "∉", SymbolKind.Infix),
        ("ni", "∋", SymbolKind.Infix), ("subset", "⊂", SymbolKind.Infix), ("subseteq", "⊆", SymbolKind.Infix),
        ("supset", "⊃", SymbolKind.Infix), ("supseteq", "⊇", SymbolKind.Infix), ("to", "→", SymbolKind.Infix),
        ("rightarrow", "→", SymbolKind.Infix), ("leftarrow", "←", SymbolKind.Infix), ("gets", "←", SymbolKind.Infix),
        ("Rightarrow", "⇒", SymbolKind.Infix), ("Leftarrow", "⇐", SymbolKind.Infix), ("Leftrightarrow", "⇔", SymbolKind.Infix),
        ("leftrightarrow", "↔", SymbolKind.Infix), ("iff", "⟺", SymbolKind.Infix), ("implies", "⟹", SymbolKind.Infix),
        ("mapsto", "↦", SymbolKind.Infix), ("longmapsto", "⟼", SymbolKind.Infix), ("longrightarrow", "⟶", SymbolKind.Infix),
        ("mid", "∣", SymbolKind.Infix), ("nmid", "∤", SymbolKind.Infix), ("parallel", "∥", SymbolKind.Infix),
        ("perp", "⟂", SymbolKind.Infix), ("vert", "|", SymbolKind.Identifier), ("Vert", "‖", SymbolKind.Identifier),
        ("colon", ":", SymbolKind.Infix),
        ("lnot", "¬", SymbolKind.Prefix), ("neg", "¬", SymbolKind.Prefix), ("forall", "∀", SymbolKind.Prefix),
        ("exists", "∃", SymbolKind.Prefix), ("nexists", "∄", SymbolKind.Prefix), ("prime", "′", SymbolKind.Postfix),
        // large operators
        ("sum", "∑", SymbolKind.Large), ("prod", "∏", SymbolKind.Large), ("coprod", "∐", SymbolKind.Large),
        ("int", "∫", SymbolKind.Large), ("iint", "∬", SymbolKind.Large), ("iiint", "∭", SymbolKind.Large),
        ("oint", "∮", SymbolKind.Large), ("bigcup", "⋃", SymbolKind.Large), ("bigcap", "⋂", SymbolKind.Large),
        ("bigoplus", "⨁", SymbolKind.Large), ("bigotimes", "⨂", SymbolKind.Large),
        // named functions
        ("sin", "sin", SymbolKind.Function), ("cos", "cos", SymbolKind.Function), ("tan", "tan", SymbolKind.Function),
        ("cot", "cot", SymbolKind.Function), ("sec", "sec", SymbolKind.Function), ("csc", "csc", SymbolKind.Function),
        ("sinh", "sinh", SymbolKind.Function), ("cosh", "cosh", SymbolKind.Function), ("tanh", "tanh", SymbolKind.Function),
        ("coth", "coth", SymbolKind.Function), ("arcsin", "arcsin", SymbolKind.Function), ("arccos", "arccos", SymbolKind.Function),
        ("arctan", "arctan", SymbolKind.Function), ("exp", "exp", SymbolKind.Function), ("ln", "ln", SymbolKind.Function),
        ("log", "log", SymbolKind.Function), ("lg", "lg", SymbolKind.Function), ("det", "det", SymbolKind.Function),
        ("gcd", "gcd", SymbolKind.Function), ("ker", "ker", SymbolKind.Function), ("deg", "deg", SymbolKind.Function),
        ("dim", "dim", SymbolKind.Function), ("arg", "arg", SymbolKind.Function), ("hom", "hom", SymbolKind.Function),
        ("Pr", "Pr", SymbolKind.Function),
        ("lim", "lim", SymbolKind.LimitFunction), ("limsup", "lim sup", SymbolKind.LimitFunction),
        ("liminf", "lim inf", SymbolKind.LimitFunction), ("max", "max", SymbolKind.LimitFunction),
        ("min", "min", SymbolKind.LimitFunction), ("sup", "sup", SymbolKind.LimitFunction), ("inf", "inf", SymbolKind.LimitFunction),
    ];

    /// <summary>Control word (without backslash) to meaning.</summary>
    public static readonly FrozenDictionary<string, (string Text, SymbolKind Kind)> ByLatex =
        Table.ToFrozenDictionary(t => t.Latex, t => (t.Text, t.Kind), StringComparer.Ordinal);

    /// <summary>Unicode character to the preferred LaTeX control word (first entry wins).</summary>
    public static readonly FrozenDictionary<string, string> LatexOf = Table
        .Where(t => t.Kind is not (SymbolKind.Function or SymbolKind.LimitFunction))
        .GroupBy(t => t.Text).ToFrozenDictionary(g => g.Key, g => "\\" + g.First().Latex, StringComparer.Ordinal);

    /// <summary>Function names LaTeX writes as <c>\name</c> (all others become <c>\operatorname{name}</c>).</summary>
    public static readonly FrozenSet<string> LatexFunctions = Table
        .Where(t => t.Kind is SymbolKind.Function or SymbolKind.LimitFunction).Select(t => t.Latex).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Role and LaTeX control word of a Unicode symbol (first table entry wins).</summary>
    public static readonly FrozenDictionary<string, (string Latex, SymbolKind Kind)> ByText = Table
        .GroupBy(t => t.Text).ToFrozenDictionary(g => g.Key, g => (g.First().Latex, g.First().Kind), StringComparer.Ordinal);

    /// <summary>Typst names of symbols (<c>∑</c> → <c>sum</c>, <c>α</c> → <c>alpha</c>), so the Typst output reads like
    /// hand-written Typst; characters missing here are written as themselves (Typst accepts any Unicode symbol).</summary>
    public static readonly FrozenDictionary<string, string> TypstNames = new (string Text, string Name)[]
    {
        ("α", "alpha"), ("β", "beta"), ("γ", "gamma"), ("δ", "delta"), ("ε", "epsilon"), ("ϵ", "epsilon.alt"), ("ζ", "zeta"), ("η", "eta"), ("θ", "theta"), ("ϑ", "theta.alt"), ("ι", "iota"), ("κ", "kappa"), ("λ", "lambda"), ("μ", "mu"), ("ν", "nu"), ("ξ", "xi"), ("π", "pi"), ("ϖ", "pi.alt"), ("ρ", "rho"), ("ϱ", "rho.alt"), ("σ", "sigma"), ("ς", "sigma.alt"), ("τ", "tau"), ("υ", "upsilon"), ("φ", "phi"), ("ϕ", "phi.alt"), ("χ", "chi"), ("ψ", "psi"), ("ω", "omega"), ("Γ", "Gamma"), ("Δ", "Delta"), ("Θ", "Theta"), ("Λ", "Lambda"), ("Ξ", "Xi"), ("Π", "Pi"), ("Σ", "Sigma"), ("Υ", "Upsilon"), ("Φ", "Phi"), ("Ψ", "Psi"), ("Ω", "Omega"), ("∑", "sum"), ("∏", "product"), ("∐", "product.co"), ("∫", "integral"), ("∬", "integral.double"), ("∭", "integral.triple"), ("∮", "integral.cont"), ("∞", "infinity"), ("∂", "partial"), ("∇", "nabla"), ("≤", "<="), ("≥", ">="), ("≠", "!="), ("≈", "approx"), ("≡", "equiv"), ("≅", "tilde.equiv"), ("∝", "prop"), ("∼", "tilde.op"), ("≪", "lt.double"), ("≫", "gt.double"), ("≺", "prec"), ("≻", "succ"), ("→", "->"), ("←", "<-"), ("↔", "<->"), ("⇒", "=>"), ("⇐", "arrow.l.double"), ("⇔", "<=>"), ("↦", "|->"), ("↑", "arrow.t"), ("↓", "arrow.b"), ("⟶", "arrow.r.long"), ("⟹", "==>"), ("⟺", "<==>"), ("∈", "in"), ("∉", "in.not"), ("∋", "in.rev"), ("⊂", "subset"), ("⊆", "subset.eq"), ("⊃", "supset"), ("⊇", "supset.eq"), ("⊄", "subset.not"), ("∪", "union"), ("∩", "sect"), ("⋃", "union.big"), ("⋂", "sect.big"), ("∖", "without"), ("∅", "emptyset"), ("∀", "forall"), ("∃", "exists"), ("∄", "exists.not"), ("¬", "not"), ("∧", "and"), ("∨", "or"), ("⊗", "times.circle"), ("⊙", "dot.circle"), ("±", "plus.minus"), ("∓", "minus.plus"), ("×", "times"), ("÷", "div"), ("⋅", "dot.op"), ("·", "dot.c"), ("∘", "compose"), ("∗", "ast"), ("⋆", "star"), ("…", "dots.h"), ("⋯", "dots.c"), ("⋮", "dots.v"), ("⋱", "dots.down"), ("⊥", "perp"), ("∥", "parallel"), ("∠", "angle"), ("△", "triangle"), ("°", "degree"), ("′", "prime"), ("⊤", "top"), ("⊢", "tack.r"), ("⊨", "models"), ("ℵ", "aleph"), ("ℓ", "ell"), ("ℏ", "planck.reduce"), ("ℜ", "Re"), ("ℑ", "Im"), ("ℕ", "NN"), ("ℤ", "ZZ"), ("ℚ", "QQ"), ("ℝ", "RR"), ("ℂ", "CC"), ("∴", "therefore"), ("∵", "because"), ("∎", "qed")
    }.ToFrozenDictionary(t => t.Text, t => t.Name, StringComparer.Ordinal);

    /// <summary>Operator names Typst defines in math mode (others are written <c>op("name")</c>).</summary>
    public static readonly FrozenSet<string> TypstFunctions = new[]
    {
        "arccos", "arcsin", "arctan", "arg", "cos", "cosh", "cot", "coth", "csc", "ctg", "deg", "det", "dim", "exp", "gcd",
        "hom", "id", "im", "inf", "ker", "lg", "lim", "liminf", "limsup", "ln", "log", "max", "min", "mod", "Pr", "sec",
        "sin", "sinh", "sup", "tan", "tanh", "tg",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>LaTeX delimiter spelling for <c>\left</c>/<c>\right</c> (Unicode in, LaTeX out).</summary>
    public static string LatexDelimiter(string d) => d switch
    {
        "" => ".",
        "{" => "\\{",
        "}" => "\\}",
        "‖" => "\\|",
        "⟨" => "\\langle",
        "⟩" => "\\rangle",
        "⌊" => "\\lfloor",
        "⌋" => "\\rfloor",
        "⌈" => "\\lceil",
        "⌉" => "\\rceil",
        _ => d,
    };

    /// <summary>Unicode delimiter for a LaTeX delimiter token, or <see langword="null"/> if it is none.</summary>
    public static string? DelimiterFromLatex(string token) => token switch
    {
        "." => "",
        "(" or ")" or "[" or "]" or "|" or "/" => token,
        "\\{" or "\\lbrace" => "{",
        "\\}" or "\\rbrace" => "}",
        "\\|" or "\\Vert" or "\\lVert" or "\\rVert" => "‖",
        "\\vert" or "\\lvert" or "\\rvert" => "|",
        "\\langle" => "⟨",
        "\\rangle" => "⟩",
        "\\lfloor" => "⌊",
        "\\rfloor" => "⌋",
        "\\lceil" => "⌈",
        "\\rceil" => "⌉",
        "\\lbrack" => "[",
        "\\rbrack" => "]",
        _ => null,
    };
}
