#nullable enable

using System.Collections.Concurrent;
using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Expressions;

/// <summary>What a <see cref="Guard"/> does when it is violated.</summary>
public enum GuardStrength
{
    /// <summary>Part of the model: solutions violating it are discarded, evaluation outside it fails.</summary>
    Require,
    /// <summary>Used for simplification and solving; results record that they depend on it.</summary>
    Assume,
    /// <summary>Plausibility check only: a violation becomes a warning in the steps.</summary>
    Expect,
}

/// <summary>
/// Knowledge beyond a type: a <see cref="Condition"/> with a reason and a <see cref="GuardStrength"/>, attached to a
/// symbol (<see cref="VariableExpression.Guard(Condition, string, GuardStrength)"/>) or to a <see cref="Solving.Problem"/>.
/// </summary>
public sealed class Guard : IEquatable<Guard>
{
    private readonly ConcurrentDictionary<Symbol, IntervalSet?> _intervals = new();

    /// <summary>Creates a guard.</summary>
    /// <param name="condition">What must hold.</param>
    /// <param name="reason">Why (shown in worked solutions: "since lengths are non-negative, ...").</param>
    /// <param name="strength">What a violation means.</param>
    /// <param name="isDefault">True for a guard derived from the meaning of a symbol (length, count), as opposed to one the user wrote.</param>
    public Guard(Condition condition, string reason, GuardStrength strength = GuardStrength.Require, bool isDefault = false)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        Reason = reason ?? "";
        Strength = strength;
        IsDefault = isDefault;
    }

    /// <summary>What must hold.</summary>
    public Condition Condition { get; }

    /// <summary>Why it holds.</summary>
    public string Reason { get; }

    /// <summary>What a violation means.</summary>
    public GuardStrength Strength { get; }

    /// <summary>True for a sensible default derived from the meaning of the symbol.</summary>
    public bool IsDefault { get; }

    /// <summary>The same guard with another strength.</summary>
    public Guard WithStrength(GuardStrength strength) => new(Condition, Reason, strength, IsDefault);

    /// <summary>The real values of <paramref name="symbol"/> the guard allows, if it only restricts that symbol.</summary>
    internal IntervalSet? IntervalsFor(Symbol symbol)
        => _intervals.GetOrAdd(symbol, s =>
        {
            var syms = Condition.Symbols;
            return syms.Count == 1 && syms[0] == s ? Condition.ToIntervals(new VariableExpression(s)) : null;
        });

    /// <inheritdoc/>
    public bool Equals(Guard? other) => other is not null && Strength == other.Strength && Reason == other.Reason && Condition.Equals(other.Condition);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Guard);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Condition, Reason, Strength);

    /// <inheritdoc/>
    public override string ToString() => Reason.Length == 0 ? $"{Strength}: {Condition}" : $"{Strength}: {Condition} ({Reason})";
}

/// <summary>
/// What is known about symbols and expressions: declared domains, guards and ambient assumptions
/// (<c>using (Assumptions.That(x &gt; 0)) { ... }</c>), and the ranges and signs that follow from them.
/// </summary>
/// <remarks>
/// Ambient assumptions are per logical thread (<see cref="AsyncLocal{T}"/>), nest, and end with the <c>using</c> block.
/// While one is active, <c>Simplify()</c> bypasses its cache, because the result depends on the assumption.
/// Ranges are proven supersets computed by interval arithmetic, so a negative answer ("not known positive") only means
/// the analysis cannot prove it.
/// </remarks>
public static class Assumptions
{
    private static readonly AsyncLocal<ImmutableList<Guard>?> Ambient = new();
    private static volatile bool _active;

    /// <summary>True as soon as any symbol with a domain or guard exists or an assumption was made (otherwise all analysis is skipped).</summary>
    internal static bool Active => _active;

    /// <summary>True while an ambient assumption is in effect on this logical thread.</summary>
    internal static bool HasAmbient => Ambient.Value is { Count: > 0 } || StandIns.Value is not null;

    internal static void Activate() { _active = true; }

    /// <summary>The ambient assumptions in effect (innermost last).</summary>
    public static IReadOnlyList<Guard> Current => (IReadOnlyList<Guard>?)Ambient.Value ?? [];

    /// <summary>
    /// Assumes a condition until the returned scope is disposed: <c>using (Assumptions.That(x &gt; 0)) { ... }</c>.
    /// Simplification and solving inside use it (and report that they did).
    /// </summary>
    public static IDisposable That(Condition condition, string? reason = null)
        => Push(new Guard(condition, reason ?? "assumed", GuardStrength.Assume));

    /// <summary>Makes a guard (of any strength) ambient until the returned scope is disposed.</summary>
    internal static IDisposable Push(Guard guard)
    {
        var before = Ambient.Value;
        Ambient.Value = (before ?? []).Add(guard);
        Activate();
        return new Scope(before);
    }

    /// <summary>Forgets the ambient assumptions for a block (guards and domains of symbols stay known).</summary>
    private static readonly AsyncLocal<IReadOnlyDictionary<Symbol, Symbol>?> StandIns = new();

    /// <summary>Runs the action while shared symbols stand in for others: what is known about the original holds for its stand-in.</summary>
    internal static T WithStandIns<T>(IReadOnlyDictionary<Symbol, Symbol> originals, Func<T> action)
    {
        if (!originals.Values.Any(s => !s.Domain.IsDynamic || s.Guards.Length > 0) && Ambient.Value is null)
        {
            return action();
        }

        var before = StandIns.Value;
        StandIns.Value = originals;
        try { return action(); }
        finally { StandIns.Value = before; }
    }

    internal static IDisposable Suspend()
    {
        var before = Ambient.Value;
        Ambient.Value = null;
        return new Scope(before);
    }

    private sealed class Scope(ImmutableList<Guard>? before) : IDisposable
    {
        public void Dispose() => Ambient.Value = before;
    }

    /// <summary>
    /// The domain of a symbol with everything known about it: the declared domain, restricted by its <c>Require</c>
    /// and <c>Assume</c> guards and by ambient assumptions that concern only that symbol.
    /// </summary>
    public static Domain DomainOf(Symbol symbol)
    {
        if (symbol.IsShared && StandIns.Value is { } standIns && standIns.TryGetValue(symbol, out var original))
        {
            symbol = original;
        }

        var d = symbol.Domain;
        if (!_active)
        {
            return d;
        }

        foreach (var g in symbol.Guards)
        {
            if (g.Strength != GuardStrength.Expect && g.IntervalsFor(symbol) is { } s)
            {
                d = d.Restrict(s);
            }
        }

        if (Ambient.Value is { } amb)
        {
            foreach (var g in amb)
            {
                if (g.Strength != GuardStrength.Expect && g.IntervalsFor(symbol) is { } s)
                {
                    d = d.Restrict(s);
                }
            }
        }

        return d;
    }

    /// <summary>
    /// Why <paramref name="value"/> is not allowed for the symbol (declared domain or a <c>Require</c> guard on that
    /// symbol alone), or <c>null</c> if it is allowed.
    /// </summary>
    internal static string? Violation(Symbol symbol, Rational value)
    {
        if (!_active)
        {
            return null;
        }

        if (!symbol.Domain.Contains(value))
        {
            return $"{symbol} ∈ {symbol.Domain}";
        }

        foreach (var g in symbol.Guards)
        {
            if (g.Strength != GuardStrength.Require)
            {
                continue;
            }

            var syms = g.Condition.Symbols;
            if (syms.Count == 1 && syms[0] == symbol && !g.Condition.Holds(new Binding(symbol.ToString(), value, symbol)))
            {
                return g.Reason.Length == 0 ? g.Condition.ToString() : $"{g.Condition} ({g.Reason})";
            }
        }
        return null;
    }

    /// <summary>The domain of a variable with everything known about it, see <see cref="DomainOf(Symbol)"/>.</summary>
    public static Domain DomainOf(VariableExpression variable) => DomainOf(variable.Symbol);

    /// <summary>
    /// A proven superset of the real values the expression can take, or <c>null</c> if it is not known to be real.
    /// </summary>
    public static IntervalSet? RangeOf(Expression expression) => RangeAnalysis.ToSet(RangeAnalysis.Of(expression));

    /// <summary>
    /// Applies what is known about the symbols and leaves everything else as it is: $\sqrt{x^2} = x$, $\ln|x| = \ln x$ and
    /// $e^{2 \ln x} = x^2$ for $x &gt; 0$. <see cref="Expression.Simplify"/> uses the same rules, but also reorders and collects terms.
    /// </summary>
    public static Expression Refine(Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return _active ? expression.Accept(new AssumptionRules.Refiner()) : expression;
    }

    /// <summary>True if the expression is known to be real.</summary>
    public static bool IsReal(Expression expression) => RangeAnalysis.Of(expression) is not null;

    /// <summary>True if the expression is proven to be positive.</summary>
    public static bool IsPositive(Expression expression) => Sign(expression, positive: true, strict: true);

    /// <summary>True if the expression is proven to be non-negative.</summary>
    public static bool IsNonNegative(Expression expression) => Sign(expression, positive: true, strict: false);

    /// <summary>True if the expression is proven to be negative.</summary>
    public static bool IsNegative(Expression expression) => Sign(expression, positive: false, strict: true);

    /// <summary>True if the expression is proven to be non-positive.</summary>
    public static bool IsNonPositive(Expression expression) => Sign(expression, positive: false, strict: false);

    /// <summary>True if the expression is proven to be non-zero.</summary>
    public static bool IsNonZero(Expression expression)
        => RangeAnalysis.Of(expression) is { } l && l.All(i => !i.ContainsZero);

    private static bool Sign(Expression e, bool positive, bool strict)
    {
        if (RangeAnalysis.Of(e) is not { } l)
        {
            return false;
        }

        var kind = positive ? (strict ? RelationKind.Greater : RelationKind.GreaterOrEqual) : (strict ? RelationKind.Less : RelationKind.LessOrEqual);
        return l.All(i => ConditionAnalysis.Holds(i, kind));
    }
}

/// <summary>Simplification of conditions with the help of range analysis.</summary>
internal static class ConditionAnalysis
{
    public static Condition SimplifyRelation(Condition.Relation r)
    {
        Expression l = r.Left, rt = r.Right;
        var k = r.Kind;
        for (int guard = 0; guard < 16; guard++)
        {
            if (l is NegateExpression n) { l = n.Operand; k = Mirror(k); rt = Negate(rt); continue; }
            if (rt is ConstantExpression rc)
            {
                if (l is AddExpression { Right: ConstantExpression c1 } a1) { l = a1.Left; rt = Constant(rc.Value - c1.Value); continue; }
                if (l is AddExpression { Left: ConstantExpression c2 } a2) { l = a2.Right; rt = Constant(rc.Value - c2.Value); continue; }
                if (l is SubtractExpression { Right: ConstantExpression c3 } s1) { l = s1.Left; rt = Constant(rc.Value + c3.Value); continue; }
                if (l is MultiplyExpression { Left: ConstantExpression m1 } mm && !m1.Value.IsZero) { l = mm.Right; rt = Constant(rc.Value / m1.Value); if (m1.Value.IsNegative) { k = Mirror(k); } continue; }
                if (l is MultiplyExpression { Right: ConstantExpression m2 } mm2 && !m2.Value.IsZero) { l = mm2.Left; rt = Constant(rc.Value / m2.Value); if (m2.Value.IsNegative) { k = Mirror(k); } continue; }
                if (l is DivideExpression { Right: ConstantExpression d1 } dd && !d1.Value.IsZero) { l = dd.Left; rt = Constant(rc.Value * d1.Value); if (d1.Value.IsNegative) { k = Mirror(k); } continue; }
                if (rc.Value.IsZero && l is DivideExpression { Left: ConstantExpression num } rec && !num.Value.IsZero)
                {
                    // c/g never vanishes: sign(c/g) = sign(c) * sign(g)
                    switch (k)
                    {
                        case RelationKind.Equal: return Condition.False;
                        case RelationKind.NotEqual: return Condition.True;
                    }
                    bool wantNegative = k is RelationKind.Less or RelationKind.LessOrEqual;
                    if (num.Value.IsNegative)
                    {
                        wantNegative = !wantNegative;
                    }

                    l = rec.Right;
                    k = wantNegative ? RelationKind.Less : RelationKind.Greater;
                    continue;
                }
            }
            break;
        }

        if (Decide(l, k, rt) is { } b)
        {
            return b ? Condition.True : Condition.False;
        }

        return new Condition.Relation(l, k, rt);
    }

    private static Expression Constant(Rational v) => Expression.Constant(v);

    private static Expression Negate(Expression e) => e is ConstantExpression c ? Constant(-c.Value) : new NegateExpression(e);

    private static RelationKind Mirror(RelationKind k) => k switch
    {
        RelationKind.Less => RelationKind.Greater,
        RelationKind.Greater => RelationKind.Less,
        RelationKind.LessOrEqual => RelationKind.GreaterOrEqual,
        RelationKind.GreaterOrEqual => RelationKind.LessOrEqual,
        _ => k,
    };

    /// <summary>True/false if the relation holds for all/none of the values of <c>l - r</c>; otherwise null.</summary>
    private static bool? Decide(Expression l, RelationKind k, Expression r)
    {
        List<Iv>? range;
        try { range = RangeAnalysis.Of(r.IsZero ? l : l - r); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException) { return null; }
        if (range is null)
        {
            return null;
        }

        bool all = range.All(i => Holds(i, k));
        if (all)
        {
            return true;
        }

        return range.All(i => Holds(i, Condition.Flip(k))) ? false : null;
    }

    // Does the relation "value ⋈ 0" hold for every value of the interval?
    internal static bool Holds(Iv i, RelationKind k)
    {
        var zero = Ext.Of(Rational.Zero);
        int hiVsZero = Ext.Compare(i.Hi, zero);
        int loVsZero = Ext.Compare(i.Lo, zero);
        switch (k)
        {
            case RelationKind.Less: return hiVsZero < 0 || (hiVsZero == 0 && !i.HiC);
            case RelationKind.LessOrEqual: return hiVsZero <= 0;
            case RelationKind.Greater: return loVsZero > 0 || (loVsZero == 0 && !i.LoC);
            case RelationKind.GreaterOrEqual: return loVsZero >= 0;
            case RelationKind.Equal: return loVsZero == 0 && hiVsZero == 0 && i.LoC && i.HiC;
            default: return !i.Contains(Rational.Zero);
        }
    }
}
