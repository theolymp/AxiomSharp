using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// One interval of a <see cref="ParametricPeriodicCase"/> for the integer $n$: <paramref name="Member"/> has the ends
/// $a + nP$ and $b + nP$, written with $n$ and the letters. With one lower and one upper bound the integers whose
/// interval meets the bounds run from <paramref name="First"/> to <paramref name="Last"/>.
/// </summary>
/// <param name="Member">The interval for the integer $n$.</param>
/// <param name="First">The smallest $n$ whose interval reaches above the lower bound, which the bound clips; <c>null</c> without exactly one lower bound.</param>
/// <param name="Last">The largest $n$ whose interval starts below the upper bound; <c>null</c> without exactly one upper bound.</param>
public sealed record ParametricInterval(RealInterval Member, Expression? First, Expression? Last);

/// <summary>
/// The solutions under one condition on the letters: the intervals repeated with the period, before the bounds of the
/// <see cref="ParametricPeriodicSet"/> clip them.
/// </summary>
/// <param name="When">The condition on the letters, such as $k \gt 0$; <c>null</c> if the case always holds.</param>
/// <param name="Period">The period $P \gt 0$.</param>
/// <param name="Intervals">The intervals of one period; empty for the empty set.</param>
public sealed partial record ParametricPeriodicCase(Condition? When, Expression Period, ImmutableArray<ParametricInterval> Intervals);

/// <summary>
/// The solutions of periodic inequalities whose description depends on letters: a letter that multiplies the variable
/// (cases by its sign), two different shifts (cases by their difference modulo the period) or a shift next to bounds
/// (intervals numbered by an integer $n$, the first one clipped). Exactly one of the <see cref="Cases"/> holds for given
/// letters; the set is the intervals of that case together with the <see cref="Bounds"/>.
/// </summary>
public sealed record ParametricPeriodicSet : IMathFormattable
{
    private readonly ImmutableArray<string> _letters;

    internal ParametricPeriodicSet(ImmutableArray<ParametricPeriodicCase> cases, ImmutableArray<Inequality> bounds,
        VariableExpression variable, VariableExpression index, ImmutableArray<string> letters)
    {
        (Cases, Bounds, Index, _letters) = (cases, bounds, index, letters);
        Variable = variable;
    }

    /// <summary>The cases; their conditions exclude each other and cover all real values of the letters.</summary>
    public ImmutableArray<ParametricPeriodicCase> Cases { get; }

    /// <summary>The inequalities without periodic parts, which every case is intersected with.</summary>
    public ImmutableArray<Inequality> Bounds { get; }

    /// <summary>
    /// $d = (s_2 - s_1) \bmod P$ for two different shifts $s_1$, $s_2$, which the conditions and ends of the cases contain
    /// and the text names $d$; <c>null</c> otherwise.
    /// </summary>
    public Expression? Difference { get; internal init; }

    /// <summary>The variable that was solved for.</summary>
    public VariableExpression Variable { get; }

    /// <summary>The integer $n$ that numbers the repetitions.</summary>
    public VariableExpression Index { get; }

    /// <summary>
    /// The set for the given values of the letters, <c>set.At(k.Is(2))</c>: a periodic set (<see cref="InequalityResult.Periodic"/>),
    /// a periodic set cut by half-lines (<see cref="InequalityResult.Mixture"/>) or finitely many intervals.
    /// </summary>
    /// <exception cref="ArgumentException">A letter has no value or a value is for a letter that does not occur.</exception>
    /// <exception cref="NotSupportedException">The case conditions cannot be decided for these values.</exception>
    public InequalityResult At(params ReadOnlySpan<Binding> values)
    {
        var given = new Dictionary<string, Rational>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            if (!_letters.Contains(value.Name))
            {
                throw new ArgumentException($"The set does not contain the letter {value.Name}.", nameof(values));
            }

            given[value.Name] = value.Value;
        }

        var missing = _letters.Where(l => !given.ContainsKey(l)).ToList();
        if (missing.Count > 0)
        {
            throw new ArgumentException($"The set needs a value for {string.Join(", ", missing)}.", nameof(values));
        }

        var chosen = Cases.FirstOrDefault(c => c.When is null || c.When.Holds(given))
            ?? throw new NotSupportedException("No case of the set could be decided for these values.");
        var period = Insert(chosen.Period);
        var periodic = PeriodicIntervalSet.Of(period, chosen.Intervals.Select(i => new RealInterval(
            Insert(i.Member.Lower!), i.Member.LowerClosed, Insert(i.Member.Upper!), i.Member.UpperClosed)));
        var window = IntervalSet.All;
        if (!Bounds.IsEmpty)
        {
            using (Steps.Suppress())
            {
                window = InequalitySolver.SolveSystem(Bounds.Select(b => b with { Left = Insert(b.Left), Right = Insert(b.Right) }), Variable.Name).Solution;
            }
        }

        var found = new InequalityResult(IntervalSet.Empty, true, InequalityMethod.EquationSolver, []);
        if (periodic.IsEmpty || window.IsEmpty)
        {
            return found;
        }

        if (periodic.IsAll)
        {
            return found with { Solution = window };
        }

        if (window.IsAll)
        {
            return found with { Periodic = periodic };
        }

        return window.Intervals.All(i => i.Lower is not null && i.Upper is not null)
            ? found with { Solution = window.Intervals.Aggregate(IntervalSet.Empty, (all, i) => all.Union(periodic.Intersect(i))) }
            : found with { Mixture = new PeriodicMixture(periodic, window, false) };

        Expression Insert(Expression e)
        {
            // n = 0 gives the members of the first period
            e = e.Substitute(Index.Name, Expression.Constant(Rational.Zero));
            foreach (var (name, value) in given)
            {
                e = e.Substitute(name, Expression.Constant(value));
            }

            return Floors(e.Simplify()).Simplify();
        }
    }

    // floor of a number, decided by exact comparisons, so that the members of a case print without it
    private static Expression Floors(Expression e)
    {
        var children = e.GetChildren();
        if (children.Count > 0)
        {
            e = e.WithChildren([.. children.Select(Floors)]);
        }

        if (e is not FunctionExpression { FunctionName: KnownFunctions.Floor } floor || !floor.Argument.GetVariables().IsEmpty)
        {
            return e;
        }

        var k = Rational.Floor(RealOrder.Value(floor.Argument));
        while (RealOrder.Compare(floor.Argument, Expression.Constant(k)) < 0)
        {
            k -= Rational.One;
        }

        while (RealOrder.Compare(floor.Argument, Expression.Constant(k + Rational.One)) >= 0)
        {
            k += Rational.One;
        }

        return Expression.Constant(k);
    }

    /// <summary>Text with one part per case, such as <c>k > 0: (2nπ / k, (π + 2nπ) / k), n ∈ ℤ</c>.</summary>
    public override string ToString()
    {
        var cases = string.Join("; ", Cases.Select(c => Write(c, latex: false)));
        return Difference is null ? cases : $"with d = {Difference}: {cases.Replace(Difference.ToString()!, "d", StringComparison.Ordinal)}";
    }

    /// <summary>LaTeX with one line per case.</summary>
    public string ToLatex()
    {
        var cases = string.Join(",\\quad ", Cases.Select(c => Write(c, latex: true)));
        return Difference is null ? cases : $"d = {Difference.ToLatex()}:\\ {cases.Replace(Difference.ToLatex(), "d", StringComparison.Ordinal)}";
    }

    private string Write(ParametricPeriodicCase c, bool latex)
    {
        string Text(Expression e) => latex ? e.ToLatex() : e.ToString()!;
        var when = c.When is null ? string.Empty : latex ? $"{c.When.ToLatex()}:\\ " : $"{c.When}: ";
        if (c.Intervals.IsEmpty)
        {
            return when + (latex ? "\\emptyset" : "∅");
        }

        var sets = c.Intervals.Select(i =>
        {
            var m = i.Member;
            var text = $"{(m.LowerClosed ? '[' : '(')}{Text(m.Lower!)}, {Text(m.Upper!)}{(m.UpperClosed ? ']' : ')')}";
            var range = new List<string>();
            if (i.First is { } first)
            {
                range.Add(latex ? $"{Index.Name} \\ge {Text(first)}" : $"{Index.Name} ≥ {Text(first)}");
            }

            if (i.Last is { } last)
            {
                range.Add(latex ? $"{Index.Name} \\le {Text(last)}" : $"{Index.Name} ≤ {Text(last)}");
            }

            return range.Count == 0 ? text : $"{text} ({string.Join(", ", range)})";
        });
        var union = string.Join(latex ? " \\cup " : " ∪ ", sets) + (latex ? $",\\ {Index.Name} \\in \\mathbb{{Z}}" : $", {Index.Name} ∈ ℤ");
        if (Bounds.IsEmpty)
        {
            return when + union;
        }

        var bounds = string.Join(latex ? ",\\ " : ", ", Bounds.Select(b => latex ? b.ToLatex() : b.ToString()));
        return latex ? $"{when}({union}) \\cap \\{{{bounds}\\}}" : $"{when}({union}) ∩ {{{bounds}}}";
    }
}
