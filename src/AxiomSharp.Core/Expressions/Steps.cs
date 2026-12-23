#nullable enable

using System.Text;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>One step of a worked solution.</summary>
/// <param name="Description">What happens in this step, in words (e.g. "Apply the quotient rule").</param>
/// <param name="Expression">The state after the step (optional), rendered with <see cref="Expression.ToLatex"/>.</param>
/// <param name="Rule">Name of the rule or formula used (optional, e.g. "quotient rule").</param>
/// <param name="Latex">A formula for this step in LaTeX (optional; used when there is no <paramref name="Expression"/>).</param>
/// <param name="Depth">Nesting level for sub-derivations (0 = top level).</param>
/// <param name="IsApproximate">True if the step rounds an irrational value.</param>
public sealed record DerivationStep(
    string Description,
    Expression? Expression = null,
    string? Rule = null,
    string? Latex = null,
    int Depth = 0,
    bool IsApproximate = false)
{
    /// <summary>The formula of this step: <see cref="Latex"/> if given, otherwise the LaTeX of <see cref="Expression"/>.</summary>
    public string? Formula => Latex ?? Expression?.ToLatex();

    /// <summary>The formula of this step as a format-neutral tree (<see cref="Formula"/> in LaTeX, Typst or MathML).</summary>
    public Notation.MathNode? FormulaNode => Latex is not null ? Notation.LatexReader.Parse(Latex) : Expression?.ToMathNode();

    /// <summary>The formula of this step in Typst math syntax, e.g. <c>frac(x + 1, 2)</c>.</summary>
    public string? TypstFormula => FormulaNode?.ToTypst();

    /// <summary>The formula of this step as presentation MathML (a <c>&lt;math&gt;</c> element).</summary>
    public string? MathMlFormula => FormulaNode?.ToMathMl();

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append(' ', 2 * Depth).Append(Description);
        if (Rule is not null)
        {
            sb.Append(" [").Append(Rule).Append(']');
        }

        if (Expression is not null)
        {
            sb.Append(": ").Append(IsApproximate ? "≈ " : "").Append(Expression.ToString("G", null));
        }
        else if (Latex is not null)
        {
            sb.Append(": ").Append(Latex);
        }

        return sb.ToString();
    }
}

/// <summary>An ordered list of <see cref="DerivationStep"/>s – the worked solution of a computation.</summary>
public sealed class Derivation : IReadOnlyList<DerivationStep>
{
    private readonly List<DerivationStep> _steps = [];

    internal int Depth { get; set; }

    /// <summary>Appends a step (at the current nesting depth).</summary>
    public void Add(DerivationStep step) => _steps.Add(step with { Depth = step.Depth + Depth });

    /// <inheritdoc/>
    public DerivationStep this[int index] => _steps[index];

    /// <inheritdoc/>
    public int Count => _steps.Count;

    /// <inheritdoc/>
    public IEnumerator<DerivationStep> GetEnumerator() => _steps.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Plain-text rendering, one numbered step per line.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < _steps.Count; i++)
        {
            sb.Append(i + 1).Append(". ").AppendLine(_steps[i].ToString());
        }

        return sb.ToString();
    }

    /// <summary>
    /// LaTeX rendering: a <c>\begin{aligned}</c> block with one line per step that has a formula,
    /// annotated with the step description.
    /// </summary>
    public string ToLatex()
    {
        var lines = _steps.Where(s => s.Formula is not null)
            .Select(s => $"{(s.IsApproximate ? "&\\approx " : "&= ")}{s.Formula} && \\text{{{EscapeText(s.Description)}}}");
        return "\\begin{aligned}\n" + string.Join(" \\\\\n", lines) + "\n\\end{aligned}";
    }

    /// <summary>Markdown rendering (numbered list, formulas as <c>$...$</c>).</summary>
    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        int n = 0;
        foreach (var s in _steps)
        {
            sb.Append(' ', 3 * s.Depth).Append(++n).Append(". ").Append(s.Description);
            if (s.Rule is not null)
            {
                sb.Append(" (*").Append(s.Rule).Append("*)");
            }

            if (s.Formula is not null)
            {
                sb.Append(": $").Append(s.IsApproximate ? "\\approx " : "").Append(s.Formula).Append('$');
            }

            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>
    /// Typst rendering, the counterpart of <see cref="ToMarkdown"/>: a numbered list, formulas as <c>$...$</c> in
    /// Typst math syntax (paste into a <c>.typ</c> document).
    /// </summary>
    public string ToTypst()
    {
        var sb = new StringBuilder();
        foreach (var s in _steps)
        {
            sb.Append(' ', 2 * s.Depth).Append("+ ").Append(EscapeTypstMarkup(s.Description));
            if (s.Rule is not null)
            {
                sb.Append(" (_").Append(EscapeTypstMarkup(s.Rule)).Append("_)");
            }

            if (s.TypstFormula is { } f)
            {
                sb.Append(": $").Append(s.IsApproximate ? "approx " : "").Append(f).Append('$');
            }

            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>
    /// MathML rendering, the counterpart of <see cref="ToLatex"/>: one display formula with a table row per step
    /// that has a formula (<c>= formula</c> and the step description).
    /// </summary>
    public string ToMathMl()
    {
        var rows = _steps.Where(s => s.FormulaNode is not null).Select(s => ImmutableArray.Create<Notation.MathNode>(
            Notation.MathNode.Row(new Notation.MathOperator(s.IsApproximate ? "≈" : "=", s.IsApproximate ? "\\approx" : "="), s.FormulaNode!),
            new Notation.MathText(s.Description)));
        return new Notation.MathTable([.. rows], Notation.MathTableKind.Aligned).ToMathMl(display: true);
    }

    private static string EscapeTypstMarkup(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c is '\\' or '*' or '_' or '`' or '$' or '#' or '@' or '<' or '[' or ']' or '~')
            {
                sb.Append('\\');
            }

            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string EscapeText(string s) => s.Replace("\\", "\\textbackslash{}").Replace("{", "\\{").Replace("}", "\\}")
        .Replace("_", "\\_").Replace("%", "\\%").Replace("#", "\\#").Replace("&", "\\&").Replace("$", "\\$");
}

/// <summary>The result of a computation together with its worked solution.</summary>
/// <typeparam name="T">Type of the result.</typeparam>
/// <param name="Value">The result.</param>
/// <param name="Steps">The steps that led to it.</param>
public sealed record Solution<T>(T Value, Derivation Steps)
{
    /// <summary>The result.</summary>
    public static implicit operator T(Solution<T> solution) => solution.Value;

    /// <inheritdoc/>
    public override string ToString() => $"{Steps}=> {Value}";
}

/// <summary>
/// Interpolated string handler for step descriptions: when nothing is recording, the holes are not evaluated and
/// nothing is allocated. Created by the compiler for <c>Steps.Add($"...")</c>.
/// </summary>
[System.Runtime.CompilerServices.InterpolatedStringHandler]
public ref struct StepTextHandler
{
    private System.Runtime.CompilerServices.DefaultInterpolatedStringHandler _inner;
    private readonly bool _active;

    /// <summary>Compiler entry point.</summary>
    public StepTextHandler(int literalLength, int formattedCount, out bool shouldAppend)
    {
        _active = shouldAppend = Steps.IsRecording;
        _inner = _active ? new(literalLength, formattedCount) : default;
    }

    /// <summary>Appends literal text.</summary>
    public void AppendLiteral(string value)
    {
        if (_active)
        {
            _inner.AppendLiteral(value);
        }
    }

    /// <summary>Appends a hole.</summary>
    public void AppendFormatted<T>(T value)
    {
        if (_active)
        {
            _inner.AppendFormatted(value);
        }
    }

    /// <summary>Appends a hole with a format string.</summary>
    public void AppendFormatted<T>(T value, string? format)
    {
        if (_active)
        {
            _inner.AppendFormatted(value, format);
        }
    }

    /// <summary>Appends a hole with an alignment.</summary>
    public void AppendFormatted<T>(T value, int alignment)
    {
        if (_active)
        {
            _inner.AppendFormatted(value, alignment);
        }
    }

    /// <summary>Appends a hole with alignment and format.</summary>
    public void AppendFormatted<T>(T value, int alignment, string? format)
    {
        if (_active)
        {
            _inner.AppendFormatted(value, alignment, format);
        }
    }

    /// <summary>Appends a string hole.</summary>
    public void AppendFormatted(string? value)
    {
        if (_active)
        {
            _inner.AppendFormatted(value);
        }
    }

    /// <summary>Returns the text and releases the buffer; empty when nothing was recording.</summary>
    public string ToStringAndClear() => _active ? _inner.ToStringAndClear() : "";
}

/// <summary>
/// Records worked solutions ("show the steps") for any computation in AxiomSharp.
/// </summary>
/// <remarks>
/// <para>
/// Algorithms report their intermediate results with <see cref="Add(string, Expression?, string?)"/>. When nobody
/// is recording this is a no-op, so the normal API stays fast. To get the steps, wrap the call:
/// </para>
/// <code>
/// Solution&lt;Rational&gt; s = Steps.Capture(() =&gt; RootFinding.Newton(f, x, 1));
/// Console.WriteLine(s.Steps);      // numbered steps
/// Rational root = s.Value;
/// </code>
/// <para>
/// Recording is per asynchronous flow (<see cref="AsyncLocal{T}"/>): parallel computations do not mix
/// their steps. Nested captures produce independent derivations.
/// </para>
/// </remarks>
public static class Steps
{
    private static readonly AsyncLocal<Derivation?> CurrentDerivation = new();

    /// <summary>True while a derivation is being recorded; guard expensive step descriptions with it.</summary>
    public static bool IsRecording => CurrentDerivation.Value is not null;

    /// <summary>The derivation currently being recorded, or <c>null</c>.</summary>
    public static Derivation? Current => CurrentDerivation.Value;

    /// <summary>Records a step if a derivation is being recorded.</summary>
    /// <param name="description">What happens, in words.</param>
    /// <param name="expression">The resulting expression (optional).</param>
    /// <param name="rule">The rule or formula that was applied (optional).</param>
    public static void Add(string description, Expression? expression = null, string? rule = null)
        => CurrentDerivation.Value?.Add(new DerivationStep(description, expression, rule));

    /// <summary>Records a step; the interpolated holes are only evaluated while a derivation is recording.</summary>
    public static void Add(StepTextHandler description, Expression? expression = null, string? rule = null)
        => CurrentDerivation.Value?.Add(new DerivationStep(description.ToStringAndClear(), expression, rule));

    /// <summary>Records a step with a LaTeX formula (e.g. <c>"\\bar x = \\frac{1}{n}\\sum x_i = 5"</c>).</summary>
    public static void AddFormula(string description, string latex, string? rule = null, bool approximate = false)
        => CurrentDerivation.Value?.Add(new DerivationStep(description, null, rule, latex, 0, approximate));

    /// <summary>Records a formula step; interpolated holes are only evaluated while recording.</summary>
    public static void AddFormula(StepTextHandler description, string latex, string? rule = null, bool approximate = false)
        => CurrentDerivation.Value?.Add(new DerivationStep(description.ToStringAndClear(), null, rule, latex, 0, approximate));

    /// <summary>Records a formula step; interpolated holes are only evaluated while recording.</summary>
    public static void AddFormula(string description, StepTextHandler latex, string? rule = null, bool approximate = false)
        => CurrentDerivation.Value?.Add(new DerivationStep(description, null, rule, latex.ToStringAndClear(), 0, approximate));

    /// <summary>Records a formula step; interpolated holes are only evaluated while recording.</summary>
    public static void AddFormula(StepTextHandler description, StepTextHandler latex, string? rule = null, bool approximate = false)
        => CurrentDerivation.Value?.Add(new DerivationStep(description.ToStringAndClear(), null, rule, latex.ToStringAndClear(), 0, approximate));

    /// <summary>Records a numeric intermediate result as a step (interpolated description, holes only evaluated while recording).</summary>
    public static void AddValue(StepTextHandler description, string symbolLatex, Rational value, bool approximate = false)
    {
        if (CurrentDerivation.Value is { } d)
        {
            d.Add(new DerivationStep(description.ToStringAndClear(), null, null, $"{symbolLatex} = {LatexFormatter.Format(value)}", 0, approximate));
        }
    }

    /// <summary>Records a numeric intermediate result as a step (<c>name = value</c>).</summary>
    public static void AddValue(string description, string symbolLatex, Rational value, bool approximate = false)
    {
        if (CurrentDerivation.Value is { } d)
        {
            d.Add(new DerivationStep(description, null, null, $"{symbolLatex} = {LatexFormatter.Format(value)}", 0, approximate));
        }
    }

    /// <summary>Records a prepared step.</summary>
    public static void Add(DerivationStep step) => CurrentDerivation.Value?.Add(step);

    /// <summary>
    /// Starts a nested section (indented steps) until the returned scope is disposed:
    /// <c>using (Steps.Section("Iteration 3")) { … }</c>.
    /// </summary>
    public static IDisposable Section(string title)
    {
        var d = CurrentDerivation.Value;
        if (d is null)
        {
            return NoopScope.Instance;
        }

        d.Add(new DerivationStep(title));
        d.Depth++;
        return new SectionScope(d);
    }

    /// <summary>
    /// Pauses recording until the returned scope is disposed, for helpers whose inner steps would only clutter the
    /// caller's derivation: <c>using (Steps.Suppress()) { … }</c>. Without a recording, a no-op.
    /// </summary>
    public static IDisposable Suppress()
    {
        var d = CurrentDerivation.Value;
        if (d is null)
        {
            return NoopScope.Instance;
        }

        CurrentDerivation.Value = null;
        return new SuppressScope(d);
    }

    /// <summary>Runs <paramref name="computation"/> and returns its result together with the recorded steps.</summary>
    public static Solution<T> Capture<T>(Func<T> computation)
    {
        ArgumentNullException.ThrowIfNull(computation);
        var previous = CurrentDerivation.Value;
        var derivation = new Derivation();
        CurrentDerivation.Value = derivation;
        try
        {
            var value = computation();
            return new Solution<T>(value, derivation);
        }
        finally
        {
            CurrentDerivation.Value = previous;
        }
    }

    /// <summary>Starts recording until the returned recording is disposed; read the steps from <see cref="Recording.Steps"/>.</summary>
    public static Recording Record() => new();

    /// <summary>An active recording (see <see cref="Record"/>).</summary>
    public sealed class Recording : IDisposable
    {
        private readonly Derivation? _previous;
        private bool _disposed;

        internal Recording()
        {
            _previous = CurrentDerivation.Value;
            CurrentDerivation.Value = Steps;
        }

        /// <summary>The steps recorded so far.</summary>
        public Derivation Steps { get; } = new();

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CurrentDerivation.Value = _previous;
        }
    }

    private sealed class SectionScope(Derivation derivation) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            derivation.Depth--;
        }
    }

    private sealed class SuppressScope(Derivation derivation) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CurrentDerivation.Value = derivation;
        }
    }

    private sealed class NoopScope : IDisposable
    {
        public static readonly NoopScope Instance = new();
        public void Dispose() { }
    }
}
