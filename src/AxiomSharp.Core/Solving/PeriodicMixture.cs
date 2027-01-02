using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A set $P$ that repeats with a period together with a set $I$ of finitely many intervals: $(P \cap W) \cup I$ or
/// $P \cap I$, as for $\sin x = 0$ or $x \gt 3$. Such a set is neither periodic nor a finite union of intervals.
/// </summary>
/// <param name="Repeating">The periodic set $P$.</param>
/// <param name="Rest">The intervals $I$.</param>
/// <param name="IsUnion"><c>true</c> for a union with $I$, <c>false</c> for $P \cap I$.</param>
public sealed record PeriodicMixture(PeriodicIntervalSet Repeating, IntervalSet Rest, bool IsUnion)
{
    /// <summary>
    /// The intervals $W$ to which the periodic set of a union is restricted, as for
    /// <c>(sin(x) &gt; 0 | x &gt; 5) &amp; x &lt; 20</c> with $W = (-\infty, 5]$; $\mathbb{R}$ if it is not restricted. It is
    /// not read for an intersection.
    /// </summary>
    public IntervalSet Window { get; init; } = IntervalSet.All;

    /// <summary>Whether $x$ belongs to the set.</summary>
    public bool Contains(Rational x) => IsUnion
        ? Rest.Contains(x) || (Window.Contains(x) && Repeating.Contains(x))
        : Rest.Contains(x) && Repeating.Contains(x);

    /// <inheritdoc/>
    public override string ToString() => !IsUnion ? $"({Repeating}) \u2229 {Rest}"
        : Window.IsAll ? $"({Repeating}) \u222a {Rest}" : $"(({Repeating}) \u2229 {Window}) \u222a {Rest}";
}
