using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A periodic set of real numbers $A = \bigcup_{k \in \mathbb{Z}} (C + kT)$: the <see cref="Cells"/> $C \subseteq [0, T)$
/// repeated with the <see cref="Period"/> $T$, such as the solutions of $\sin x \gt \tfrac12$. The period is reduced to the
/// smallest one and the cells are a normal form, so two sets with exact endpoints are equal exactly if they contain the
/// same numbers. The empty set and $\mathbb{R}$ are periodic with every period and compare equal for any of them.
/// </summary>
public sealed class PeriodicIntervalSet : IEquatable<PeriodicIntervalSet>, IMathFormattable
{
    private const int MaxRepetitions = 10_000;

    private readonly string _index = FunctionInversion.PeriodParameter;

    private PeriodicIntervalSet(Expression period, IntervalSet cells) => (Period, Cells) = (period, cells);

    /// <summary>The smallest period $T \gt 0$ (for the empty set and $\mathbb{R}$ the period they were given with).</summary>
    public Expression Period { get; }

    /// <summary>
    /// The integer that numbers the repetitions in <see cref="ToString"/> and <see cref="ToLatex"/>: $k$, or another letter
    /// if the solved problem uses $k$ itself.
    /// </summary>
    public VariableExpression Index => new(_index);

    /// <summary>The part of the set in $[0, T)$.</summary>
    public IntervalSet Cells { get; }

    /// <summary>True if the set has no element.</summary>
    public bool IsEmpty => Cells.IsEmpty;

    /// <summary>True if the set is $\mathbb{R}$.</summary>
    public bool IsAll => Cells.Equals(Cell(Period));

    /// <summary>The union of the given bounded intervals and all their shifts by multiples of the period.</summary>
    /// <exception cref="ArgumentException">The period is not a positive number, or an interval is unbounded.</exception>
    public static PeriodicIntervalSet Of(Expression period, params IEnumerable<RealInterval> intervals)
    {
        ArgumentNullException.ThrowIfNull(period);
        ArgumentNullException.ThrowIfNull(intervals);
        if (!period.GetVariables().IsEmpty || RealOrder.Compare(period, Number(0)) <= 0)
        {
            throw new ArgumentException($"The period {period} is not a positive number.", nameof(period));
        }

        var parts = new List<RealInterval>();
        foreach (var i in intervals)
        {
            if (i.IsEmpty)
            {
                continue;
            }

            if (i.Lower is not { } low || i.Upper is not { } high)
            {
                throw new ArgumentException($"The interval {i} is unbounded.", nameof(intervals));
            }

            var k = Floor(low, period);
            var (a, b) = (Shift(low, -k, period), Shift(high, -k, period));
            if (RealOrder.Compare(b, period) < 0 || (RealOrder.Compare(b, period) == 0 && !i.UpperClosed))
            {
                parts.Add(new(a, i.LowerClosed, b, i.UpperClosed));
                continue;
            }

            // the interval runs over the end of the cell: its rest starts again at 0
            parts.Add(new(a, i.LowerClosed, period, false));
            var rest = Shift(b, -Rational.One, period);
            parts.Add(RealOrder.Compare(rest, period) < 0
                ? new(Number(0), true, rest, i.UpperClosed)
                : new(Number(0), true, period, false));
        }

        return Reduce(period, IntervalSet.Of(parts));
    }

    /// <summary>Whether $x \in A$.</summary>
    public bool Contains(Rational x)
    {
        var point = Number(x);
        var reduced = Shift(point, -Floor(point, Period), Period);
        return Cells.Intervals.Any(i => Holds(i, reduced));
    }

    /// <summary>$\mathbb{R} \setminus A$.</summary>
    public PeriodicIntervalSet Complement() => Reduce(Period, Cell(Period).Except(Cells));

    /// <summary>$A \cup B$.</summary>
    /// <exception cref="NotSupportedException">The ratio of the periods is not a rational number.</exception>
    public PeriodicIntervalSet Union(PeriodicIntervalSet other)
    {
        var (period, mine, theirs) = Common(other);
        return Reduce(period, mine.Union(theirs));
    }

    /// <summary>$A \cap B$.</summary>
    /// <exception cref="NotSupportedException">The ratio of the periods is not a rational number.</exception>
    public PeriodicIntervalSet Intersect(PeriodicIntervalSet other)
    {
        var (period, mine, theirs) = Common(other);
        return Reduce(period, mine.Intersect(theirs));
    }

    /// <summary>$A \cap [a, b]$ for a bounded interval: a finite list of intervals.</summary>
    /// <exception cref="ArgumentException">The interval is unbounded or holds more than 10000 periods.</exception>
    public IntervalSet Intersect(RealInterval window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.Lower is not { } low || window.Upper is not { } high)
        {
            throw new ArgumentException($"The interval {window} is unbounded.", nameof(window));
        }

        var (first, last) = (Floor(low, Period), Floor(high, Period));
        if (last - first > MaxRepetitions)
        {
            throw new ArgumentException($"The interval {window} holds more than {MaxRepetitions} periods.", nameof(window));
        }

        var parts = new List<RealInterval>();
        for (var k = first; k <= last; k++)
        {
            parts.AddRange(Cells.Intervals.Select(i => Move(i, k, Period)));
        }

        return IntervalSet.Of(parts).Intersect(IntervalSet.Of(window));
    }

    /// <summary>Text such as <c>(π/6 + 2πk, 5π/6 + 2πk), k ∈ ℤ</c>.</summary>
    public override string ToString()
        => IsEmpty || IsAll ? Cells.IsEmpty ? "∅" : IntervalSet.All.ToString()
            : Write(shift: null, latex: false);

    /// <summary>LaTeX of the intervals with the integer parameter $k$.</summary>
    public string ToLatex()
        => IsEmpty ? "\\emptyset" : IsAll ? IntervalSet.All.ToLatex()
            : Write(shift: null, latex: true);

    // the repetitions of the cells, moved by a shift that may contain letters
    internal string Write(Expression? shift, bool latex) => latex
        ? $"{string.Join(" \\cup ", Members(shift, latex))},\\ {_index} \\in \\mathbb{{Z}}"
        : $"{string.Join(" ∪ ", Members(shift, latex))}, {_index} ∈ ℤ";

    /// <inheritdoc/>
    public bool Equals(PeriodicIntervalSet? other)
        => other is not null && (IsEmpty ? other.IsEmpty : IsAll ? other.IsAll
            : RealOrder.Compare(Period, other.Period) == 0 && Cells.Equals(other.Cells));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PeriodicIntervalSet);

    /// <inheritdoc/>
    public override int GetHashCode() => IsEmpty || IsAll ? 0 : Cells.Intervals.Length;

    // the intervals shifted by kT; an interval over the end of the cell is written in one piece, from below 0. The ends
    // hold the parameter k, so they are written here: RealInterval would compare them
    private IEnumerable<string> Members(Expression? offset, bool latex)
    {
        var cells = Cells.Intervals.ToList();
        var (head, tail) = (cells[0], cells[^1]);
        if (cells.Count > 1 && head.LowerClosed && RealOrder.Compare(head.Lower!, Number(0)) == 0
            && !tail.UpperClosed && RealOrder.Compare(tail.Upper!, Period) == 0)
        {
            cells[0] = new(Shift(tail.Lower!, -Rational.One, Period), tail.LowerClosed, head.Upper, head.UpperClosed);
            cells.RemoveAt(cells.Count - 1);
        }

        var shift = Period * Expression.Variable(_index);
        if (offset is not null)
        {
            shift = offset + shift;
        }

        return cells.Select(i =>
        {
            string End(Expression e) => latex ? (e + shift).Simplify().ToLatex() : (e + shift).Simplify().ToString()!;
            if (i.IsPoint)
            {
                return latex ? $"\\{{{End(i.Lower!)}\\}}" : $"{{{End(i.Lower!)}}}";
            }

            return $"{(i.LowerClosed ? '[' : '(')}{End(i.Lower!)}, {End(i.Upper!)}{(i.UpperClosed ? ']' : ')')}";
        });
    }

    internal (Expression Period, IntervalSet Mine, IntervalSet Theirs) Common(PeriodicIntervalSet other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (IsEmpty || IsAll || RealOrder.Compare(Period, other.Period) == 0)
        {
            var common = IsEmpty || IsAll ? other.Period : Period;
            return (common, IsEmpty ? IntervalSet.Empty : IsAll ? Cell(common) : Cells, other.Cells);
        }

        if (other.IsEmpty || other.IsAll)
        {
            return (Period, Cells, other.IsEmpty ? IntervalSet.Empty : Cell(Period));
        }

        // the simplest fraction next to the quotient of the periods; for a rational ratio it is that ratio
        var near = RealOrder.Value(other.Period) / RealOrder.Value(Period);
        var margin = near / new Rational(1_000_000_000_000_000_000L);
        var ratio = CertifiedRoots.Simplest(near - margin, near + margin);
        if (ratio.Numerator > MaxRepetitions || ratio.Denominator > MaxRepetitions
            || RealOrder.Compare(other.Period, (Period * Number(ratio)).Simplify()) != 0)
        {
            throw new NotSupportedException($"The periods {Period} and {other.Period} have no common multiple that is known.");
        }

        var period = (Period * Number(new Rational(ratio.Numerator))).Simplify();
        return (period, Repeat(Cells, Period, ratio.Numerator), Repeat(other.Cells, other.Period, ratio.Denominator));

        static IntervalSet Repeat(IntervalSet cells, Expression step, System.Numerics.BigInteger times)
            => IntervalSet.Of(Enumerable.Range(0, (int)times).SelectMany(k => cells.Intervals.Select(i => Move(i, new Rational(k), step))));
    }

    // the smallest period: T/n for the largest n for which a shift by T/n maps the set onto itself
    private static PeriodicIntervalSet Reduce(Expression period, IntervalSet cells)
    {
        var whole = new PeriodicIntervalSet(period, cells);
        if (whole.IsEmpty || whole.IsAll)
        {
            return whole;
        }

        var length = RealOrder.Value(period);
        var margin = length / new Rational(System.Numerics.BigInteger.Pow(10, 30));
        var ends = cells.Intervals.SelectMany(i => new[] { RealOrder.Value(i.Lower!), RealOrder.Value(i.Upper!) }).ToList();
        for (int n = (2 * cells.Intervals.Length) + 1; n > 1; n--)
        {
            // first with approximate values, which is cheap: every end shifted by T/n must be an end again
            if (!MayRepeat(ends, length, length / new Rational(n), margin))
            {
                continue;
            }

            var step = (period / Number(n)).Simplify();
            var first = cells.Intersect(Cell(step));
            var repeated = IntervalSet.Of(Enumerable.Range(0, n).SelectMany(k => first.Intervals.Select(i => Move(i, new Rational(k), step))));
            if (repeated.Equals(cells))
            {
                return new PeriodicIntervalSet(step, first);
            }
        }

        return whole;
    }

    private static bool MayRepeat(List<Rational> ends, Rational period, Rational step, Rational margin)
    {
        bool Near(Rational a, Rational b) => Rational.Abs(a - b) <= margin;
        bool Join(Rational a) => Near(a, Rational.Zero) || Near(a, period);

        // 0 and T are where the cell is cut, not necessarily ends of the set
        return ends.Where(e => !Join(e)).All(e =>
        {
            var moved = e + step;
            if (moved > period + margin)
            {
                moved -= period;
            }

            return Join(moved) || ends.Any(other => Near(other, moved));
        });
    }

    private static Expression Number(Rational value) => Expression.Constant(value);

    private static IntervalSet Cell(Expression period) => IntervalSet.Of(RealInterval.ClosedOpen(Number(0), period));

    private static Expression Shift(Expression value, Rational k, Expression period)
        => k.IsZero ? value : (value + (Number(k) * period)).Simplify();

    private static RealInterval Move(RealInterval i, Rational k, Expression period)
        => new(Shift(i.Lower!, k, period), i.LowerClosed, Shift(i.Upper!, k, period), i.UpperClosed);

    private static bool Holds(RealInterval i, Expression x)
    {
        int low = RealOrder.Compare(x, i.Lower!), high = RealOrder.Compare(x, i.Upper!);
        return (low > 0 || (low == 0 && i.LowerClosed)) && (high < 0 || (high == 0 && i.UpperClosed));
    }

    // floor(x / T), from approximations and corrected by exact comparisons
    private static Rational Floor(Expression x, Expression period)
    {
        var k = Rational.Floor(RealOrder.Value(x) / RealOrder.Value(period));
        while (RealOrder.Compare(Shift(x, -k, period), Number(0)) < 0)
        {
            k -= Rational.One;
        }

        while (RealOrder.Compare(Shift(x, -k, period), period) >= 0)
        {
            k += Rational.One;
        }

        return k;
    }
}
