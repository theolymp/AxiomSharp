#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// An interval of real numbers with exact endpoints. An endpoint is an <see cref="Expression"/> without variables
/// (so irrational endpoints such as $\sqrt 2$ or $\tfrac{1 + \sqrt{13}}{2}$ stay exact) or <c>null</c> for
/// $-\infty$ (lower) and $+\infty$ (upper). Infinite endpoints are always open.
/// </summary>
/// <param name="Lower">Lower endpoint; <c>null</c> means $-\infty$.</param>
/// <param name="LowerClosed">Whether the lower endpoint belongs to the interval (<c>[</c>) or not (<c>(</c>).</param>
/// <param name="Upper">Upper endpoint; <c>null</c> means $+\infty$.</param>
/// <param name="UpperClosed">Whether the upper endpoint belongs to the interval (<c>]</c>) or not (<c>)</c>).</param>
public sealed record RealInterval(Expression? Lower, bool LowerClosed, Expression? Upper, bool UpperClosed) : IMathFormattable
{
    /// <summary>Whether the lower endpoint is included (always <c>false</c> for $-\infty$).</summary>
    public bool LowerClosed { get; init; } = Lower is not null && LowerClosed;

    /// <summary>Whether the upper endpoint is included (always <c>false</c> for $+\infty$).</summary>
    public bool UpperClosed { get; init; } = Upper is not null && UpperClosed;

    /// <summary>$(-\infty, \infty) = \mathbb{R}$.</summary>
    public static RealInterval All { get; } = new(null, false, null, false);

    /// <summary>The open interval $(a, b)$.</summary>
    public static RealInterval Open(Expression a, Expression b) => new(a, false, b, false);

    /// <summary>The closed interval $[a, b]$.</summary>
    public static RealInterval Closed(Expression a, Expression b) => new(a, true, b, true);

    /// <summary>The half-open interval $[a, b)$.</summary>
    public static RealInterval ClosedOpen(Expression a, Expression b) => new(a, true, b, false);

    /// <summary>The half-open interval $(a, b]$.</summary>
    public static RealInterval OpenClosed(Expression a, Expression b) => new(a, false, b, true);

    /// <summary>The single point $\{a\} = [a, a]$.</summary>
    public static RealInterval Point(Expression a) => new(a, true, a, true);

    /// <summary>$(-\infty, b)$.</summary>
    public static RealInterval LessThan(Expression b) => new(null, false, b, false);

    /// <summary>$(-\infty, b]$.</summary>
    public static RealInterval AtMost(Expression b) => new(null, false, b, true);

    /// <summary>$(a, \infty)$.</summary>
    public static RealInterval GreaterThan(Expression a) => new(a, false, null, false);

    /// <summary>$[a, \infty)$.</summary>
    public static RealInterval AtLeast(Expression a) => new(a, true, null, false);

    /// <summary>True if the interval contains no number ($a &gt; b$, or $a = b$ with an open end).</summary>
    public bool IsEmpty
    {
        get
        {
            if (Lower is null || Upper is null)
            {
                return false;
            }

            int c = RealOrder.Compare(Lower, Upper);
            return c > 0 || (c == 0 && !(LowerClosed && UpperClosed));
        }
    }

    /// <summary>True for a single point $[a, a]$.</summary>
    public bool IsPoint => Lower is not null && Upper is not null && LowerClosed && UpperClosed && RealOrder.Compare(Lower, Upper) == 0;

    /// <summary>Whether $x$ lies in the interval (exact for rational endpoints, otherwise decided by a high-precision comparison).</summary>
    public bool Contains(Rational x)
    {
        var e = Expression.Constant(x);
        if (Lower is not null)
        {
            int c = RealOrder.Compare(e, Lower);
            if (c < 0 || (c == 0 && !LowerClosed))
            {
                return false;
            }
        }
        if (Upper is not null)
        {
            int c = RealOrder.Compare(e, Upper);
            if (c > 0 || (c == 0 && !UpperClosed))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Interval notation, e.g. <c>[-2, ∞)</c> or <c>{3}</c>.</summary>
    public override string ToString()
    {
        if (IsPoint)
        {
            return $"{{{Lower}}}";
        }

        var lo = Lower is null ? "-∞" : Lower.ToString();
        var hi = Upper is null ? "∞" : Upper.ToString();
        return $"{(LowerClosed ? '[' : '(')}{lo}, {hi}{(UpperClosed ? ']' : ')')}";
    }

    /// <summary>LaTeX interval notation, e.g. <c>[-2, \infty)</c> or <c>\{3\}</c>.</summary>
    public string ToLatex()
    {
        if (IsPoint)
        {
            return $"\\{{{Lower!.ToLatex()}\\}}";
        }

        var lo = Lower is null ? "-\\infty" : Lower.ToLatex();
        var hi = Upper is null ? "\\infty" : Upper.ToLatex();
        return $"{(LowerClosed ? "[" : "(")}{lo}, {hi}{(UpperClosed ? "]" : ")")}";
    }
}

/// <summary>
/// A finite union of pairwise disjoint real intervals, stored sorted and merged (normal form): the solution set of an
/// inequality. Supports union, intersection, complement and difference; the normal form makes two sets equal iff
/// they contain the same numbers.
/// </summary>
public sealed class IntervalSet : IEquatable<IntervalSet>, IMathFormattable
{
    private IntervalSet(ImmutableArray<RealInterval> intervals) => Intervals = intervals;

    /// <summary>The disjoint intervals in increasing order; no two of them touch.</summary>
    public ImmutableArray<RealInterval> Intervals { get; }

    /// <summary>The empty set $\emptyset$.</summary>
    public static IntervalSet Empty { get; } = new([]);

    /// <summary>All real numbers $\mathbb{R} = (-\infty, \infty)$.</summary>
    public static IntervalSet All { get; } = new([RealInterval.All]);

    /// <summary>The union of the given intervals (in any order, possibly overlapping).</summary>
    public static IntervalSet Of(params IEnumerable<RealInterval> intervals) => new(Normalize(intervals));

    /// <summary>The finite set $\{a_1, \dots, a_n\}$.</summary>
    public static IntervalSet Points(params IEnumerable<Expression> points) => Of(points.Select(RealInterval.Point));

    /// <summary>True if the set contains no number.</summary>
    public bool IsEmpty => Intervals.IsEmpty;

    /// <summary>True if the set is $\mathbb{R}$.</summary>
    public bool IsAll => Intervals.Length == 1 && Intervals[0].Lower is null && Intervals[0].Upper is null;

    /// <summary>$A \cup B$.</summary>
    public IntervalSet Union(IntervalSet other) => Of(Intervals.Concat(other.Intervals));

    /// <summary>$A \cap B$.</summary>
    public IntervalSet Intersect(IntervalSet other)
    {
        var parts = new List<RealInterval>();
        foreach (var a in Intervals)
        {
            foreach (var b in other.Intervals)
            {
                var (lo, loC) = MaxLower(a, b);
                var (hi, hiC) = MinUpper(a, b);
                var i = new RealInterval(lo, loC, hi, hiC);
                if (!i.IsEmpty)
                {
                    parts.Add(i);
                }
            }
        }

        return Of(parts);
    }

    /// <summary>$\mathbb{R} \setminus A$.</summary>
    public IntervalSet Complement()
    {
        var parts = new List<RealInterval>();
        Expression? prev = null;
        bool prevClosed = false, start = true;
        foreach (var i in Intervals)
        {
            if (i.Lower is not null)
            {
                parts.Add(new RealInterval(start ? null : prev, !start && !prevClosed, i.Lower, !i.LowerClosed));
            }

            start = false;
            prev = i.Upper;
            prevClosed = i.UpperClosed;
            if (prev is null)
            {
                return Of(parts);
            }
        }
        parts.Add(new RealInterval(start ? null : prev, !start && !prevClosed, null, false));
        return Of(parts);
    }

    /// <summary>$A \setminus B$.</summary>
    public IntervalSet Except(IntervalSet other) => Intersect(other.Complement());

    /// <summary>Whether $x \in A$.</summary>
    public bool Contains(Rational x) => Intervals.Any(i => i.Contains(x));

    /// <summary>Union notation, e.g. <c>(-∞, 2) ∪ (3, ∞)</c>; <c>∅</c> for the empty set.</summary>
    public override string ToString() => IsEmpty ? "∅" : string.Join(" ∪ ", Intervals.Select(i => i.ToString()));

    /// <summary>LaTeX, e.g. <c>(-\infty, 2) \cup [3, \infty)</c>; <c>\emptyset</c> for the empty set.</summary>
    public string ToLatex() => IsEmpty ? "\\emptyset" : string.Join(" \\cup ", Intervals.Select(i => i.ToLatex()));

    /// <inheritdoc/>
    public bool Equals(IntervalSet? other)
    {
        if (other is null || other.Intervals.Length != Intervals.Length)
        {
            return false;
        }

        for (int k = 0; k < Intervals.Length; k++)
        {
            var (a, b) = (Intervals[k], other.Intervals[k]);
            if (a.LowerClosed != b.LowerClosed || a.UpperClosed != b.UpperClosed)
            {
                return false;
            }

            if (!SameEnd(a.Lower, b.Lower) || !SameEnd(a.Upper, b.Upper))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as IntervalSet);

    /// <inheritdoc/>
    public override int GetHashCode() => Intervals.Length;

    private static bool SameEnd(Expression? a, Expression? b) => a is null ? b is null : b is not null && RealOrder.Compare(a, b) == 0;

    // ---- normal form ------------------------------------------------------------------------------

    private static int CompareLower(RealInterval a, RealInterval b)
    {
        if (a.Lower is null)
        {
            return b.Lower is null ? 0 : -1;
        }

        if (b.Lower is null)
        {
            return 1;
        }

        int c = RealOrder.Compare(a.Lower, b.Lower);
        if (c != 0)
        {
            return c;
        }

        return a.LowerClosed == b.LowerClosed ? 0 : a.LowerClosed ? -1 : 1;
    }

    private static (Expression?, bool) MaxLower(RealInterval a, RealInterval b)
    {
        if (a.Lower is null)
        {
            return (b.Lower, b.LowerClosed);
        }

        if (b.Lower is null)
        {
            return (a.Lower, a.LowerClosed);
        }

        int c = RealOrder.Compare(a.Lower, b.Lower);
        return c > 0 ? (a.Lower, a.LowerClosed) : c < 0 ? (b.Lower, b.LowerClosed) : (a.Lower, a.LowerClosed && b.LowerClosed);
    }

    private static (Expression?, bool) MinUpper(RealInterval a, RealInterval b)
    {
        if (a.Upper is null)
        {
            return (b.Upper, b.UpperClosed);
        }

        if (b.Upper is null)
        {
            return (a.Upper, a.UpperClosed);
        }

        int c = RealOrder.Compare(a.Upper, b.Upper);
        return c < 0 ? (a.Upper, a.UpperClosed) : c > 0 ? (b.Upper, b.UpperClosed) : (a.Upper, a.UpperClosed && b.UpperClosed);
    }

    private static (Expression?, bool) MaxUpper(RealInterval a, RealInterval b)
    {
        if (a.Upper is null || b.Upper is null)
        {
            return (null, false);
        }

        int c = RealOrder.Compare(a.Upper, b.Upper);
        return c > 0 ? (a.Upper, a.UpperClosed) : c < 0 ? (b.Upper, b.UpperClosed) : (a.Upper, a.UpperClosed || b.UpperClosed);
    }

    private static ImmutableArray<RealInterval> Normalize(IEnumerable<RealInterval> intervals)
    {
        var list = intervals.Where(i => !i.IsEmpty).ToList();
        list.Sort(CompareLower);
        var result = new List<RealInterval>();
        foreach (var next in list)
        {
            if (result.Count > 0)
            {
                var cur = result[^1];
                bool touches = cur.Upper is null || next.Lower is null;
                if (!touches)
                {
                    int c = RealOrder.Compare(next.Lower!, cur.Upper!);
                    touches = c < 0 || (c == 0 && (cur.UpperClosed || next.LowerClosed));
                }
                if (touches)
                {
                    var (hi, hiC) = MaxUpper(cur, next);
                    result[^1] = new RealInterval(cur.Lower, cur.LowerClosed, hi, hiC);
                    continue;
                }
            }
            result.Add(next);
        }
        return [.. result];
    }
}

/// <summary>Order of real constants given as variable-free expressions.</summary>
internal static class RealOrder
{
    private const int Digits = 60;
    private static readonly Rational Tolerance = new(BigInteger.One, BigInteger.Pow(10, 45));

    /// <summary>
    /// Compares two variable-free expressions: exactly for rational constants and identical expressions, otherwise by
    /// evaluation to 60 digits; values closer than $10^{-45}$ are compared through <see cref="Real"/> (exact for algebraic
    /// numbers up to its digit limit) and count as equal only if that cannot separate them.
    /// </summary>
    public static int Compare(Expression a, Expression b)
    {
        if (a is ConstantExpression ca && b is ConstantExpression cb)
        {
            return ca.Value.CompareTo(cb.Value);
        }

        if (a.Equals(b))
        {
            return 0;
        }

        var d = Value(a) - Value(b);
        if (Rational.Abs(d) > Tolerance)
        {
            return d.IsNegative ? -1 : 1;
        }

        // the same sum of the same terms, such as -2(-u - π) and 2u + 2π: proved without the costly paths below
        var terms = new Dictionary<Expression, Rational>();
        Collect(a, Rational.One, terms);
        Collect(b, -Rational.One, terms);
        if (terms.Values.All(c => c.IsZero))
        {
            return 0;
        }

        using (Steps.Record())
        {
            if ((a - b).Simplify() is ConstantExpression { Value: var exact })
            {
                return exact.CompareTo(Rational.Zero);
            }
        }
        // closer than the tolerance: the exact order of the real numbers decides whenever it can be proved (close irrational roots)
        try
        {
            var (ra, rb) = (a.ToReal(), b.ToReal());
            if (ra.IsExact && rb.IsExact)
            {
                return ra.CompareTo(rb);
            }

            return Real.TryCompare(ra, rb, Real.ComparisonDigits, out int sign) ? sign : 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException and not OperationCanceledException and not SearchLimitException)
        {
            return 0; // no Real form (for example RootOf): equal to the precision available
        }
    }

    // writes factor * e as a sum of terms with rational coefficients; a number is the term 1
    private static void Collect(Expression e, Rational factor, Dictionary<Expression, Rational> terms)
    {
        switch (e)
        {
            case ConstantExpression { IsApproximate: false } c: Add(Expression.Constant(Rational.One), factor * c.Value); break;
            case AddExpression s: Collect(s.Left, factor, terms); Collect(s.Right, factor, terms); break;
            case SubtractExpression s: Collect(s.Left, factor, terms); Collect(s.Right, -factor, terms); break;
            case NegateExpression n: Collect(n.Operand, -factor, terms); break;
            case MultiplyExpression { Left: ConstantExpression { IsApproximate: false } c } m: Collect(m.Right, factor * c.Value, terms); break;
            case MultiplyExpression { Right: ConstantExpression { IsApproximate: false } c } m: Collect(m.Left, factor * c.Value, terms); break;
            case DivideExpression { Right: ConstantExpression { IsApproximate: false, Value.IsZero: false } c } d: Collect(d.Left, factor / c.Value, terms); break;
            default: Add(e, factor); break;
        }

        void Add(Expression term, Rational c) => terms[term] = terms.TryGetValue(term, out var sum) ? sum + c : c;
    }

    // Sorting and merging interval endpoints compares the same endpoint expressions many times; their 60-digit values
    // are memoised per expression instance in a small per-thread ring buffer (valid while the function registry is unchanged).
    private static readonly EvaluationContext Context = EvaluationContext.Empty.WithDigits(Digits);
    private const int CacheSize = 32;
    [ThreadStatic] private static (Expression Key, object Registry, Rational Value)[]? _cache;
    [ThreadStatic] private static int _next;

    /// <summary>The memoised 60-digit value used for ordering.</summary>
    internal static Rational Value(Expression e)
    {
        if (e is ConstantExpression c)
        {
            return c.Value;
        }

        var registry = FunctionRegistry.Snapshot;
        var cache = _cache ??= new (Expression, object, Rational)[CacheSize];
        foreach (var entry in cache)
        {
            if (ReferenceEquals(entry.Key, e) && ReferenceEquals(entry.Registry, registry))
            {
                return entry.Value;
            }
        }

        var value = e.Evaluate(Context);
        cache[_next] = (e, registry, value);
        _next = (_next + 1) % CacheSize;
        return value;
    }
}
