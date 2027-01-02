using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A set $P$ that repeats with a period together with a set $I$ of finitely many intervals: $P \cup I$ or $P \cap I$, as
/// for $\sin x = 0$ or $x \gt 3$. Such a set is neither periodic nor a finite union of intervals.
/// </summary>
/// <param name="Repeating">The periodic set $P$.</param>
/// <param name="Rest">The intervals $I$.</param>
/// <param name="IsUnion"><c>true</c> for $P \cup I$, <c>false</c> for $P \cap I$.</param>
public sealed record PeriodicMixture(PeriodicIntervalSet Repeating, IntervalSet Rest, bool IsUnion)
{
    /// <summary>Whether $x$ belongs to the set.</summary>
    public bool Contains(Rational x) => IsUnion
        ? Rest.Contains(x) || Repeating.Contains(x)
        : Rest.Contains(x) && Repeating.Contains(x);

    /// <inheritdoc/>
    public override string ToString() => $"({Repeating}) {(IsUnion ? "\u222a" : "\u2229")} {Rest}";
}
