#nullable enable

using System.Collections.Immutable;

namespace AxiomSharp.Core.Notation;

/// <summary>
/// A formula as a small typesetting tree, independent of the output format. One tree is written as LaTeX,
/// Typst or presentation MathML by <see cref="MathWriter"/>, so the three formats always show the same formula.
/// </summary>
/// <remarks>
/// Expressions build the tree directly (<see cref="Expressions.Expression.ToMathNode"/>); types that only produce
/// LaTeX get theirs from <see cref="LatexReader"/>. Text and identifiers hold Unicode (<c>α</c>, <c>≤</c>);
/// each writer chooses the format's spelling (<c>\alpha</c>, <c>alpha</c>/<c>α</c>, <c>&lt;mi&gt;α&lt;/mi&gt;</c>).
/// </remarks>
public abstract record MathNode
{
    /// <summary>LaTeX form of the tree.</summary>
    public string ToLatex() => MathWriter.Latex(this);

    /// <summary>Typst math form of the tree (the content between <c>$ … $</c>).</summary>
    public string ToTypst() => MathWriter.Typst(this);

    /// <summary>Presentation MathML: a complete <c>&lt;math&gt;</c> element.</summary>
    /// <param name="display">True for a display (block) formula, false for inline.</param>
    public string ToMathMl(bool display = false) => MathWriter.MathMl(this, display);

    /// <summary>A row of nodes typeset one after the other.</summary>
    public static MathNode Row(params IEnumerable<MathNode> nodes) => new MathRow([.. nodes]);

    /// <summary>The empty row.</summary>
    public static MathNode Empty { get; } = new MathRow([]);
}

/// <summary>How an identifier or a styled group is drawn.</summary>
public enum MathVariant
{
    /// <summary>Default: italic for one letter, upright for longer names.</summary>
    Default,
    /// <summary>Italic.</summary>
    Italic,
    /// <summary>Upright (roman).</summary>
    Upright,
    /// <summary>Bold upright (vectors, matrices).</summary>
    Bold,
    /// <summary>Double-struck (ℝ, ℕ).</summary>
    DoubleStruck,
    /// <summary>Calligraphic / script (𝓛, 𝓕).</summary>
    Script,
    /// <summary>Sans-serif.</summary>
    SansSerif,
}

/// <summary>Role of an operator, which decides the spacing around it.</summary>
public enum OperatorForm
{
    /// <summary>Binary operator or relation with space on both sides (<c>a + b</c>, <c>a ≤ b</c>).</summary>
    Infix,
    /// <summary>Prefix operator without space after it (<c>-x</c>, <c>¬p</c>).</summary>
    Prefix,
    /// <summary>Postfix operator (<c>n!</c>, <c>f′</c>).</summary>
    Postfix,
    /// <summary>Separator followed by a space (<c>a, b</c>).</summary>
    Separator,
    /// <summary>Large operator with limits (<c>∑</c>, <c>∫</c>, <c>lim</c>).</summary>
    Large,
}

/// <summary>A number, written as given (<c>3</c>, <c>2.5</c>).</summary>
public sealed record MathNumber(string Text) : MathNode;

/// <summary>An identifier (variable or constant name) in Unicode, e.g. <c>x</c>, <c>α</c>, <c>ℓ</c>.</summary>
public sealed record MathIdentifier(string Text, MathVariant Variant = MathVariant.Default) : MathNode;

/// <summary>
/// An operator or relation: <see cref="Text"/> is the Unicode character(s), <see cref="Latex"/> the LaTeX
/// spelling (e.g. <c>"⋅"</c>/<c>\cdot</c>, <c>"≤"</c>/<c>\le</c>, <c>"+"</c>/<c>+</c>).
/// </summary>
public sealed record MathOperator(string Text, string Latex, OperatorForm Form = OperatorForm.Infix) : MathNode;

/// <summary>A named function or operator such as <c>sin</c>, <c>det</c> or <c>arsinh</c>, set upright.</summary>
/// <param name="Name">The name.</param>
/// <param name="HasLimits">True for operators that take limits below/above in display style (<c>lim</c>, <c>max</c>).</param>
public sealed record MathFunctionName(string Name, bool HasLimits = false) : MathNode;

/// <summary>Upright running text inside a formula (<c>\text{…}</c>).</summary>
public sealed record MathText(string Text) : MathNode;

/// <summary>Horizontal space: in em (LaTeX <c>\,</c> = 1/6, <c>\quad</c> = 1, <c>\qquad</c> = 2).</summary>
public sealed record MathSpace(double Em) : MathNode;

/// <summary>Nodes typeset in sequence.</summary>
public sealed partial record MathRow(ImmutableArray<MathNode> Children) : MathNode
{
    /// <inheritdoc/>
    public bool Equals(MathRow? other) => other is not null && Children.SequenceEqual(other.Children);

    /// <inheritdoc/>
    public override int GetHashCode() => Children.Aggregate(17, (h, c) => h * 31 + c.GetHashCode());
}

/// <summary>A fraction with a bar.</summary>
/// <param name="Numerator">Upper part.</param>
/// <param name="Denominator">Lower part.</param>
/// <param name="Small">True for a text-size fraction (<c>\tfrac</c>).</param>
public sealed record MathFraction(MathNode Numerator, MathNode Denominator, bool Small = false) : MathNode;

/// <summary>A base with optional subscript and superscript (<c>x_i</c>, <c>x^2</c>, <c>∑_{k=0}^n</c>).</summary>
public sealed record MathScripts(MathNode Base, MathNode? Subscript, MathNode? Superscript) : MathNode;

/// <summary>A root: square root without <see cref="Index"/>, otherwise the <see cref="Index"/>-th root.</summary>
public sealed record MathRadical(MathNode Radicand, MathNode? Index = null) : MathNode;

/// <summary>
/// A body between delimiters that grow with it (<c>\left( … \right)</c>). An empty string means no delimiter on
/// that side. Delimiters are Unicode: <c>( ) [ ] { } | ‖ ⟨ ⟩ ⌊ ⌋ ⌈ ⌉</c>.
/// </summary>
/// <param name="Open">Opening delimiter.</param>
/// <param name="Body">Content.</param>
/// <param name="Close">Closing delimiter.</param>
/// <param name="Stretchy">False for fixed-size delimiters (<c>(x)</c> written without <c>\left</c>).</param>
public sealed record MathFenced(string Open, MathNode Body, string Close, bool Stretchy = true) : MathNode;

/// <summary>An accent over the base: <c>^</c>, <c>¯</c>, <c>~</c>, <c>˙</c>, <c>¨</c>, <c>→</c> or a full-width overline <c>‾</c>.</summary>
public sealed record MathAccent(MathNode Base, char Mark) : MathNode;

/// <summary>Content drawn in a font variant (<c>\mathbf{…}</c>, <c>\mathbb{…}</c>).</summary>
public sealed record MathStyled(MathNode Body, MathVariant Variant) : MathNode;

/// <summary>Layout of a <see cref="MathTable"/>.</summary>
public enum MathTableKind
{
    /// <summary>Matrix inside the delimiters of <see cref="MathTable.Open"/>/<see cref="MathTable.Close"/>.</summary>
    Matrix,
    /// <summary>Case distinction with a left brace.</summary>
    Cases,
    /// <summary>Aligned equations (columns alternately right/left aligned).</summary>
    Aligned,
}

/// <summary>A grid of cells: matrix, case distinction or aligned equations.</summary>
public sealed partial record MathTable(ImmutableArray<ImmutableArray<MathNode>> Rows, MathTableKind Kind = MathTableKind.Matrix,
    string Open = "(", string Close = ")") : MathNode
{
    /// <inheritdoc/>
    public bool Equals(MathTable? other) => other is not null && Kind == other.Kind && Open == other.Open && Close == other.Close
        && Rows.Length == other.Rows.Length && Rows.Zip(other.Rows).All(p => p.First.SequenceEqual(p.Second));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Kind, Open, Close, Rows.Length);
}

/// <summary>A binomial coefficient <c>(n choose k)</c>.</summary>
public sealed record MathBinomial(MathNode Top, MathNode Bottom) : MathNode;

/// <summary>
/// Pre-rendered markup for all three formats, used where a caller supplies its own spelling (e.g. a symbol created
/// with an explicit LaTeX form). A format left <see langword="null"/> falls back to <see cref="Fallback"/>.
/// </summary>
public sealed record MathRaw(string? Latex, string? Typst, string? MathMl, MathNode Fallback) : MathNode;
