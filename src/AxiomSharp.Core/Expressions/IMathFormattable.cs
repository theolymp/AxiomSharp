#nullable enable

using AxiomSharp.Core.Notation;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// A mathematical object that can be written as a formula: LaTeX, Typst and presentation MathML.
/// </summary>
/// <remarks>
/// Implementers provide <see cref="ToLatex"/>; <see cref="ToMathNode"/> defaults to reading that LaTeX back
/// (<see cref="LatexReader"/>), so Typst (<c>ToTypst()</c>) and MathML (<c>ToMathMl()</c>) are available for every
/// implementer. Types that build their formula tree directly (such as <see cref="Expression"/>) override it.
/// </remarks>
public interface IMathFormattable
{
    /// <summary>LaTeX form (math mode, without <c>$</c>).</summary>
    string ToLatex();

    /// <summary>Format-neutral formula tree; written as LaTeX, Typst or MathML by <see cref="MathWriter"/>.</summary>
    MathNode ToMathNode() => LatexReader.Parse(ToLatex());
}

/// <summary>Typst and MathML output for every <see cref="IMathFormattable"/>.</summary>
public static class MathFormattableExtensions
{
    extension<T>(T value) where T : IMathFormattable
    {
        /// <summary>Typst math form (the content between <c>$ … $</c>), e.g. <c>frac(x + 1, 2)</c>.</summary>
        public string ToTypst() => value.ToMathNode().ToTypst();

        /// <summary>Presentation MathML: a complete <c>&lt;math&gt;</c> element.</summary>
        /// <param name="display">True for a display (block) formula.</param>
        public string ToMathMl(bool display = false) => value.ToMathNode().ToMathMl(display);
    }
}
