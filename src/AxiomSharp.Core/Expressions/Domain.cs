#nullable enable

using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Expressions;

/// <summary>The number set a variable ranges over, ordered by inclusion: $\mathbb{Z} \subset \mathbb{Q} \subset \mathbb{R} \subset \mathbb{C}$.</summary>
public enum NumberSet
{
    /// <summary>The integers $\mathbb{Z}$.</summary>
    Integer,
    /// <summary>The rational numbers $\mathbb{Q}$.</summary>
    Rational,
    /// <summary>The real numbers $\mathbb{R}$.</summary>
    Real,
    /// <summary>The complex numbers $\mathbb{C}$.</summary>
    Complex,
}

/// <summary>
/// The set of values a variable ranges over (its <i>domain</i>): a number set ($\mathbb{N}$, $\mathbb{Z}$, $\mathbb{Q}$,
/// $\mathbb{R}$, $\mathbb{C}$) restricted to real intervals. Immutable; combine with <see cref="Intersect"/> and
/// <see cref="Where(Func{VariableExpression, Condition})"/>.
/// </summary>
/// <remarks>
/// <para>
/// A variable created without a domain is <see cref="Dynamic"/>: no assumption at all, behaves like the most general
/// carrier ($\mathbb{C}$) and every result records the conditions it needed. <see cref="Complexes"/> is the same
/// carrier chosen explicitly (the difference matters only to the strict policy of <see cref="SymbolScope"/>).
/// </para>
/// <code>
/// Domain.PositiveReals                                     // ℝ⁺
/// Domain.Integers.Where(v => v > 100 &amp; v &lt; 200)         // {101, …, 199}
/// Domain.Closed(0, 1)                                      // [0, 1] ⊂ ℝ
/// Domain.Reals.Except(0)                                   // ℝ \ {0}
/// </code>
/// $\mathbb{N}$ contains 0 here (counting); use <see cref="PositiveIntegers"/> for $\{1, 2, \dots\}$.
/// </remarks>
public sealed class Domain : IEquatable<Domain>, IMathFormattable
{
    private Domain(NumberSet set, IntervalSet range, bool dynamic)
    {
        Set = set;
        Range = range;
        IsDynamic = dynamic;
    }

    /// <summary>No assumption: the variable is unspecified (the default of a variable without domain).</summary>
    public static Domain Dynamic { get; } = new(NumberSet.Complex, IntervalSet.All, true);

    /// <summary>$\mathbb{C}$, chosen explicitly.</summary>
    public static Domain Complexes { get; } = new(NumberSet.Complex, IntervalSet.All, false);

    /// <summary>$\mathbb{R}$.</summary>
    public static Domain Reals { get; } = new(NumberSet.Real, IntervalSet.All, false);

    /// <summary>$\mathbb{Q}$.</summary>
    public static Domain Rationals { get; } = new(NumberSet.Rational, IntervalSet.All, false);

    /// <summary>$\mathbb{Z}$.</summary>
    public static Domain Integers { get; } = new(NumberSet.Integer, IntervalSet.All, false);

    /// <summary>$\mathbb{N} = \{0, 1, 2, \dots\}$.</summary>
    public static Domain Naturals { get; } = new(NumberSet.Integer, IntervalSet.Of(RealInterval.AtLeast(0)), false);

    /// <summary>$\mathbb{N}^+ = \{1, 2, \dots\}$.</summary>
    public static Domain PositiveIntegers { get; } = new(NumberSet.Integer, IntervalSet.Of(RealInterval.AtLeast(1)), false);

    /// <summary>$\mathbb{R}^+ = (0, \infty)$.</summary>
    public static Domain PositiveReals { get; } = new(NumberSet.Real, IntervalSet.Of(RealInterval.GreaterThan(0)), false);

    /// <summary>$[0, \infty)$.</summary>
    public static Domain NonNegativeReals { get; } = new(NumberSet.Real, IntervalSet.Of(RealInterval.AtLeast(0)), false);

    /// <summary>$(-\infty, 0)$.</summary>
    public static Domain NegativeReals { get; } = new(NumberSet.Real, IntervalSet.Of(RealInterval.LessThan(0)), false);

    /// <summary>$(-\infty, 0]$.</summary>
    public static Domain NonPositiveReals { get; } = new(NumberSet.Real, IntervalSet.Of(RealInterval.AtMost(0)), false);

    /// <summary>The probabilities $[0, 1]$.</summary>
    public static Domain UnitInterval { get; } = Closed(0, 1);

    /// <summary>The closed real interval $[a, b]$.</summary>
    public static Domain Closed(Expression a, Expression b) => new(NumberSet.Real, IntervalSet.Of(RealInterval.Closed(a, b)), false);

    /// <summary>The open real interval $(a, b)$.</summary>
    public static Domain Open(Expression a, Expression b) => new(NumberSet.Real, IntervalSet.Of(RealInterval.Open(a, b)), false);

    /// <summary>The real interval $[a, b)$.</summary>
    public static Domain ClosedOpen(Expression a, Expression b) => new(NumberSet.Real, IntervalSet.Of(RealInterval.ClosedOpen(a, b)), false);

    /// <summary>The real interval $(a, b]$.</summary>
    public static Domain OpenClosed(Expression a, Expression b) => new(NumberSet.Real, IntervalSet.Of(RealInterval.OpenClosed(a, b)), false);

    /// <summary>A real domain given by its interval set.</summary>
    public static Domain Of(IntervalSet range, NumberSet set = NumberSet.Real) => new(set > NumberSet.Real ? NumberSet.Real : set, range, false);

    /// <summary>The number set.</summary>
    public NumberSet Set { get; }

    /// <summary>The real intervals the values are restricted to ($\mathbb{R}$ itself: <see cref="IntervalSet.All"/>).</summary>
    public IntervalSet Range { get; }

    /// <summary>True for <see cref="Dynamic"/>: nothing was specified.</summary>
    public bool IsDynamic { get; }

    /// <summary>True if all values are real (the set is $\mathbb{R}$ or smaller).</summary>
    public bool IsReal => Set <= NumberSet.Real;

    /// <summary>True if all values are integers.</summary>
    public bool IsInteger => Set == NumberSet.Integer;

    /// <summary>True if the domain restricts the values at all (more than the unspecified carrier).</summary>
    public bool IsRestricted => !IsDynamic;

    /// <summary>True if every value is known to be positive.</summary>
    public bool IsPositive => IsReal && Bound(positive: true, strict: true);

    /// <summary>True if every value is known to be non-negative.</summary>
    public bool IsNonNegative => IsReal && Bound(positive: true, strict: false);

    /// <summary>True if every value is known to be negative.</summary>
    public bool IsNegative => IsReal && Bound(positive: false, strict: true);

    /// <summary>True if every value is known to be non-positive.</summary>
    public bool IsNonPositive => IsReal && Bound(positive: false, strict: false);

    /// <summary>True if zero is excluded.</summary>
    public bool ExcludesZero => !Range.Contains(Rational.Zero);

    private bool Bound(bool positive, bool strict)
    {
        var zero = IntervalSet.Of(positive ? RealInterval.GreaterThan(0) : RealInterval.LessThan(0));
        var ok = strict ? zero : zero.Union(IntervalSet.Points(Expression.Constant(Rational.Zero)));
        return Range.Except(ok).IsEmpty;
    }

    /// <summary>Whether the value belongs to the domain (a rational number is real).</summary>
    public bool Contains(Rational value)
        => (Set != NumberSet.Integer || value.IsInteger) && Range.Contains(value);

    /// <summary>The intersection of two domains.</summary>
    public Domain Intersect(Domain other)
    {
        if (IsDynamic)
        {
            return other;
        }

        if (other.IsDynamic)
        {
            return this;
        }

        return new((NumberSet)Math.Min((int)Set, (int)other.Set), Range.Intersect(other.Range), false);
    }

    /// <summary>The domain without these points: <c>Domain.Reals.Except(0)</c> is $\mathbb{R} \setminus \{0\}$.</summary>
    public Domain Except(params Expression[] points)
        => new(IsReal ? Set : NumberSet.Real, Range.Except(IntervalSet.Points(points)), false);

    /// <summary>Restricts the domain to the real interval set (this makes a complex domain real).</summary>
    public Domain Restrict(IntervalSet range)
        => new(IsReal ? Set : NumberSet.Real, Range.Intersect(range), false);

    /// <summary>
    /// Restricts the domain by a predicate in one variable. The parameter is the symbolic variable, the operators build
    /// a <see cref="Condition"/> the solver can analyse: <c>Domain.Integers.Where(v =&gt; v &gt; 100 &amp; v &lt; 200)</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">The predicate cannot be reduced to intervals of one variable
    /// (use a guard, see <see cref="Guard"/>, for relations between several symbols).</exception>
    public Domain Where(Func<VariableExpression, Condition> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var v = new VariableExpression(Symbol.Unnamed());
        var c = predicate(v);
        return Where(c, v);
    }

    /// <summary>Restricts the domain by a condition on the given variable.</summary>
    /// <exception cref="NotSupportedException">The condition cannot be reduced to intervals of that variable.</exception>
    public Domain Where(Condition condition, VariableExpression variable)
    {
        var set = condition.ToIntervals(variable)
            ?? throw new NotSupportedException($"The condition '{condition}' cannot be reduced to intervals of '{variable}'; use a guard for relations between several symbols.");
        return Restrict(set);
    }

    /// <summary>The condition "<paramref name="variable"/> belongs to this domain" as far as it is expressible (bounds, exclusions).</summary>
    public Condition ToCondition(Expression variable)
    {
        Condition c = Condition.True;
        if (Range.IsAll)
        {
            return c;
        }

        Condition? any = null;
        foreach (var i in Range.Intervals)
        {
            Condition part = Condition.True;
            if (i.Lower is not null)
            {
                part &= i.LowerClosed ? variable >= i.Lower : variable > i.Lower;
            }

            if (i.Upper is not null)
            {
                part &= i.UpperClosed ? variable <= i.Upper : variable < i.Upper;
            }

            any = any is null ? part : any | part;
        }
        return any ?? Condition.False;
    }

    /// <summary>$\{0, 1\}$: a yes-or-no decision, where 1 means yes. Variables with this domain can be used as conditions
    /// (<see cref="VariableExpression.IsTrue"/>).</summary>
    public static Domain Binary { get; } = new(NumberSet.Integer, IntervalSet.Of(RealInterval.Closed(0, 1)), false);

    /// <summary>The integers from <paramref name="from"/> to <paramref name="to"/>, both included: <c>Domain.Between(1, 9)</c> for digits without 0.</summary>
    public static Domain Between(int from, int to) => from <= to ? new(NumberSet.Integer, IntervalSet.Of(RealInterval.Closed(from, to)), false)
        : throw new ArgumentException($"The range from {from} to {to} is empty.", nameof(to));

    /// <summary>Restricts a domain: <c>Domain.Reals &amp; Domain.Naturals</c>.</summary>
    public static Domain operator &(Domain a, Domain b) => a.Intersect(b);

    /// <inheritdoc/>
    public bool Equals(Domain? other) => other is not null && Set == other.Set && IsDynamic == other.IsDynamic && Range.Equals(other.Range);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Domain);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Set, IsDynamic, Range.Intervals.Length);

    private static string SetSymbol(NumberSet s, bool latex) => s switch
    {
        NumberSet.Integer => latex ? "\\mathbb{Z}" : "ℤ",
        NumberSet.Rational => latex ? "\\mathbb{Q}" : "ℚ",
        NumberSet.Real => latex ? "\\mathbb{R}" : "ℝ",
        _ => latex ? "\\mathbb{C}" : "ℂ",
    };

    /// <summary>The domain as text: <c>ℝ⁺</c>, <c>ℕ</c>, <c>ℤ ∩ (100, 200)</c>, <c>ℝ ∖ {0}</c>; <c>dynamic</c> if unspecified.</summary>
    public override string ToString()
    {
        if (IsDynamic)
        {
            return "dynamic";
        }

        if (Range.IsAll)
        {
            return SetSymbol(Set, false);
        }

        if (this.Equals(Naturals))
        {
            return "ℕ";
        }

        if (this.Equals(Binary))
        {
            return "{0, 1}";
        }

        if (this.Equals(PositiveIntegers))
        {
            return "ℕ⁺";
        }

        if (this.Equals(PositiveReals))
        {
            return "ℝ⁺";
        }

        if (this.Equals(NonNegativeReals))
        {
            return "ℝ₀⁺";
        }

        if (this.Equals(NegativeReals))
        {
            return "ℝ⁻";
        }

        return $"{SetSymbol(Set, false)} ∩ {Range}";
    }

    /// <summary>The domain in LaTeX.</summary>
    public string ToLatex()
    {
        if (IsDynamic)
        {
            return "\\text{dynamic}";
        }

        if (Range.IsAll)
        {
            return SetSymbol(Set, true);
        }

        if (this.Equals(Naturals))
        {
            return "\\mathbb{N}";
        }

        if (this.Equals(Binary))
        {
            return "\\{0, 1\\}";
        }

        if (this.Equals(PositiveIntegers))
        {
            return "\\mathbb{N}^{+}";
        }

        if (this.Equals(PositiveReals))
        {
            return "\\mathbb{R}^{+}";
        }

        if (this.Equals(NonNegativeReals))
        {
            return "\\mathbb{R}_{0}^{+}";
        }

        if (this.Equals(NegativeReals))
        {
            return "\\mathbb{R}^{-}";
        }

        return $"{SetSymbol(Set, true)} \\cap {Range.ToLatex()}";
    }
}
