using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public static partial class InequalitySolver
{
    // a periodic inequality after the substitution t = x - Shift (or t = Factor x - Shift for a letter Factor)
    private sealed record Wave(Inequality Rewritten, Expression Shift);

    // Letters in the arguments of trigonometric functions that SolveShifted cannot express with one moved set: a letter
    // that multiplies the variable, two different shifts, or one shift next to bounds. null: not of this form.
    private static InequalityResult? SolveParametric(List<Inequality> list, string variable, EvaluationContext? context)
    {
        var letters = list.SelectMany(q => q.Left.GetVariables().Concat(q.Right.GetVariables()))
            .Where(v => v != variable && v != "i").Distinct().Order(StringComparer.Ordinal).ToImmutableArray();
        if (letters.IsEmpty)
        {
            return null;
        }

        var waves = new List<Wave>();
        var bounds = new List<Inequality>();
        var factors = new List<Expression?>();
        // the expressions built here must mean the symbols of the inequalities, not new ones of the same name
        var symbols = list.SelectMany(q => q.Left.GetSymbols().Concat(q.Right.GetSymbols())).Distinct().ToList();
        var x = SymbolIsolation.Meant(symbols, variable);
        foreach (var q in list)
        {
            if (!HasWave(q.Left, variable) && !HasWave(q.Right, variable))
            {
                if (BoundOf(q, variable) is null)
                {
                    return null;
                }

                bounds.Add(q);
                continue;
            }

            Expression? shift = null, factor = null;
            var first = true;
            var bad = false;
            if (Rewrite(q.Left) is not { } left || Rewrite(q.Right) is not { } right || bad || shift is null)
            {
                return null;
            }

            waves.Add(new(q with { Left = left, Right = right }, shift));
            factors.Add(factor);

            Expression? Rewrite(Expression e)
            {
                var own = e.GetVariables();
                if (own.IsEmpty)
                {
                    return e;
                }

                if (IsTrigonometric(e, out var wave) && own.Contains(variable))
                {
                    if (ArgumentForm(wave.Argument, variable, symbols) is not var (slope, sigma, part, number)
                        || DefinitionOfEquation.Parts(wave.Argument, real: true).Any(p => p.Condition.Left.GetVariables().Any() || p.Condition.Right.GetVariables().Any()))
                    {
                        return null;
                    }

                    if (first)
                    {
                        (shift, factor, first) = (part, sigma, false);
                    }
                    else if (!Same(shift!, part) || (factor is null) != (sigma is null) || (factor is not null && !Same(factor, sigma!)))
                    {
                        bad = true;
                    }

                    var argument = slope * x;
                    return Expression.Function(wave.FunctionName, (number.IsZero ? argument : argument + number).Simplify());
                }

                return Map(e, Rewrite);
            }
        }

        if (waves.Count == 0)
        {
            return null;
        }

        if (factors.Any(f => (f is null) != (factors[0] is null) || (f is not null && !Same(f, factors[0]!))))
        {
            return null;
        }

        var shifts = new List<Expression>();
        foreach (var wave in waves)
        {
            if (!shifts.Any(s => Same(s, wave.Shift)))
            {
                shifts.Add(wave.Shift);
            }
        }

        var sigmaFactor = factors[0];
        if (shifts.Count > (sigmaFactor is null ? 2 : 1))
        {
            return null;
        }

        // the sets for t, one per shift
        var sets = new List<(PeriodicIntervalSet? Set, bool All)>();
        var exact = true;
        foreach (var shift in shifts)
        {
            InequalityResult found;
            using (Steps.Suppress())
            {
                try
                {
                    found = SolveSystem(waves.Where(w => Same(w.Shift, shift)).Select(w => w.Rewritten).ToList(), variable, context);
                }
                catch (NotSupportedException)
                {
                    return null;
                }
            }

            exact &= found.IsExact;
            if (found.Periodic is { } periodic)
            {
                sets.Add((periodic, false));
            }
            else if (found is { Mixture: null, Shifted: null, Parametric: null, Families.IsDefaultOrEmpty: true } && (found.Solution.IsEmpty || found.Solution.IsAll))
            {
                sets.Add((null, found.Solution.IsAll));
            }
            else
            {
                return null;
            }
        }

        var index = Expression.Var(Expression.Variable(PeriodIndex.Name));
        var lines = new List<string>();
        ImmutableArray<ParametricPeriodicCase> cases;
        try
        {
            cases = shifts.Count == 1
                ? sigmaFactor is null ? ShiftCases(sets[0], shifts[0], bounds, variable, index, lines) : FactorCases(sets[0], sigmaFactor, shifts[0], index, lines, variable)
                : TwoShiftCases(sets, shifts, bounds, variable, index, lines);
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }

        if (cases.IsDefault)
        {
            return null;
        }

        var set = new ParametricPeriodicSet(cases, [.. bounds], x, index, letters)
        {
            Difference = shifts.Count == 2 && sets.All(s => s.Set is not null) ? Reduced((shifts[1] - shifts[0]).Simplify(), sets[0].Set!.Common(sets[1].Set!).Period) : null,
        };
        lines.Add($"Solution set: {set}");
        foreach (var line in lines)
        {
            Steps.Add(line, null, "cases");
        }

        return new InequalityResult(IntervalSet.Empty, exact, InequalityMethod.EquationSolver, [.. lines]) { Parametric = set };
    }

    // one shift s: t = x - s, the intervals of t moved by s and numbered by n
    private static ImmutableArray<ParametricPeriodicCase> ShiftCases((PeriodicIntervalSet? Set, bool All) set, Expression shift,
        List<Inequality> bounds, string variable, VariableExpression index, List<string> lines)
    {
        lines.Add($"With t = {variable} - ({shift}) the letters drop out of the periodic part; for t: {Text(set)}");
        if (set.Set is not { } periodic)
        {
            var period = (2 * Expression.Pi).Simplify();
            return [new(null, period, set.All ? [Everything(period, index, bounds, variable)] : [])];
        }

        return [new(null, periodic.Period, [.. periodic.Cells.Intervals.Select(i => Member(
            (i.Lower! + shift).Simplify(), i.LowerClosed, (i.Upper! + shift).Simplify(), i.UpperClosed, periodic.Period, index, bounds, variable))])];
    }

    // a letter k in front: t = k x - s, cases by the sign of k
    private static ImmutableArray<ParametricPeriodicCase> FactorCases((PeriodicIntervalSet? Set, bool All) set, Expression factor,
        Expression shift, VariableExpression index, List<string> lines, string variable)
    {
        var zero = Expression.Constant(Rational.Zero);
        var positive = new Condition.Relation(factor, RelationKind.Greater, zero);
        var negative = new Condition.Relation(factor, RelationKind.Less, zero);
        var none = new Condition.Relation(factor, RelationKind.Equal, zero);
        lines.Add($"With t = {factor} * {variable} - ({shift}) the letters drop out; for t: {Text(set)}. Divide by {factor} according to its sign, and take t = -({shift}) for {factor} = 0");
        var full = (2 * Expression.Pi).Simplify();
        if (set.Set is not { } periodic)
        {
            return [new(null, full, set.All ? [new(RealInterval.ClosedOpen(zero, full), null, null)] : [])];
        }

        ParametricPeriodicCase Side(Condition when, bool reverse)
        {
            // the period T / |k| is positive; the members are (c + s + T n) / k, for k < 0 in the opposite order
            var period = ((reverse ? -periodic.Period : periodic.Period) / factor).Simplify();
            return new(when, period, [.. periodic.Cells.Intervals.Select(i =>
            {
                Expression End(Expression c)
                {
                    var start = (c + shift).Simplify();
                    var turns = periodic.Period * index;
                    var numerator = start.IsZero ? reverse ? -turns : turns
                        : reverse ? start - turns : start + turns;
                    return numerator / factor;
                }

                var member = reverse
                    ? new RealInterval(End(i.Upper!), i.UpperClosed, End(i.Lower!), i.LowerClosed)
                    : new RealInterval(End(i.Lower!), i.LowerClosed, End(i.Upper!), i.UpperClosed);
                return new ParametricInterval(member, null, null);
            })]);
        }

        // k = 0: the argument is -s, and every x satisfies the inequalities or none does
        var start = Reduced((-shift).Simplify(), periodic.Period);
        Condition? inside = null;
        foreach (var i in periodic.Cells.Intervals)
        {
            Condition part = new Condition.Relation(start, i.LowerClosed ? RelationKind.GreaterOrEqual : RelationKind.Greater, i.Lower!)
                & new Condition.Relation(start, i.UpperClosed ? RelationKind.LessOrEqual : RelationKind.Less, i.Upper!);
            inside = inside is null ? part : inside | part;
        }

        ImmutableArray<ParametricPeriodicCase> zeros;
        if (shift.GetVariables().IsEmpty)
        {
            var holds = periodic.Cells.Intervals.Any(i => Between(start, i));
            zeros = [new(none, full, holds ? [new(RealInterval.ClosedOpen(zero, full), null, null)] : [])];
        }
        else
        {
            zeros = [new(none & inside!, full, [new(RealInterval.ClosedOpen(zero, full), null, null)]), new(none & !inside!, full, [])];
        }

        return [Side(positive, false), .. zeros, Side(negative, true)];
    }

    // two shifts s1 and s2: t = x - s1 gives A and (B + d) with d = s2 - s1 mod T; the ends change order only where d
    // is a difference of ends, so between those values every end is a number or a number plus d
    private static ImmutableArray<ParametricPeriodicCase> TwoShiftCases(List<(PeriodicIntervalSet? Set, bool All)> sets,
        List<Expression> shifts, List<Inequality> bounds, string variable, VariableExpression index, List<string> lines)
    {
        if (sets[0].Set is not { } first || sets[1].Set is not { } second)
        {
            // one side holds nowhere or everywhere
            if (sets.Any(s => s.Set is null && !s.All))
            {
                var empty = (2 * Expression.Pi).Simplify();
                return [new(null, empty, [])];
            }

            var k = sets[0].Set is null ? 1 : 0;
            return ShiftCases(sets[k], shifts[k], bounds, variable, index, lines);
        }

        var (period, mine, theirs) = first.Common(second);
        var difference = (shifts[1] - shifts[0]).Simplify();
        var d = Reduced(difference, period);
        lines.Add($"With t = {variable} - ({shifts[0]}): t in {first} and t - ({difference}) in {second}; cases by d = ({difference}) mod {period}");
        var zero = Expression.Constant(Rational.Zero);
        var own = Ends(mine).ToList();
        var other = Ends(theirs).ToList();
        var critical = new List<Expression> { zero };
        foreach (var a in own.Append(zero))
        {
            foreach (var b in other)
            {
                var value = Modulo((a - b).Simplify(), period);
                if (!critical.Any(c => RealOrder.Compare(c, value) == 0))
                {
                    critical.Add(value);
                }
            }
        }

        critical.Sort(RealOrder.Compare);
        if (critical.Count > 16)
        {
            return default;
        }

        var cases = new List<ParametricPeriodicCase>();
        for (int j = 0; j < critical.Count; j++)
        {
            var low = critical[j];
            var high = j + 1 < critical.Count ? critical[j + 1] : period;
            var at = Cell(low);
            cases.Add(new(new Condition.Relation(d, RelationKind.Equal, low), period,
                [.. at.Select(i => Member((i.Lower! + shifts[0]).Simplify(), i.LowerClosed, (i.Upper! + shifts[0]).Simplify(), i.UpperClosed, period, index, bounds, variable))]));
            var middle = ((low + high) / 2).Simplify();
            var open = Cell(middle);
            var when = new Condition.Relation(d, RelationKind.Greater, low) & new Condition.Relation(d, RelationKind.Less, high);
            cases.Add(new(when, period, [.. open.Select(i => Member(
                Symbolic(i.Lower!, middle), i.LowerClosed, Symbolic(i.Upper!, middle), i.UpperClosed, period, index, bounds, variable))]));
        }

        return [.. cases];

        IEnumerable<RealInterval> Cell(Expression value)
        {
            var moved = PeriodicIntervalSet.Of(period, theirs.Intervals.Select(i =>
                new RealInterval((i.Lower! + value).Simplify(), i.LowerClosed, (i.Upper! + value).Simplify(), i.UpperClosed)));
            return mine.Intersect(Lifted(moved, period)).Intervals;
        }

        // an end of the cell for the sample value: fixed (an end of A, 0 or T) or an end of B moved by d
        Expression Symbolic(Expression end, Expression sample)
        {
            if (own.Append(zero).Append(period).Any(a => RealOrder.Compare(a, end) == 0))
            {
                return (end + shifts[0]).Simplify();
            }

            foreach (var b in other)
            {
                for (int w = 0; w <= 2; w++)
                {
                    var shifted = (b + sample - (w * period)).Simplify();
                    if (RealOrder.Compare(shifted, end) == 0)
                    {
                        // not simplified: d stays one part, which the text names
                        var rest = (b - (w * period) + shifts[0]).Simplify();
                        return rest.IsZero ? d : rest + d;
                    }
                }
            }

            throw new InvalidOperationException($"The end {end} is not explained.");
        }
    }

    private static IntervalSet Lifted(PeriodicIntervalSet set, Expression period)
        => set.IsEmpty ? IntervalSet.Empty
            : set.Intersect(RealInterval.ClosedOpen(Expression.Constant(Rational.Zero), period));

    private static IEnumerable<Expression> Ends(IntervalSet cells)
        => cells.Intervals.SelectMany(i => new[] { i.Lower!, i.Upper! });

    private static ParametricInterval Everything(Expression period, VariableExpression index, List<Inequality> bounds, string variable)
        => Member(Expression.Constant(Rational.Zero), true, period, false, period, index, bounds, variable);

    // (low + nT, high + nT) with the integers n whose interval meets the bounds
    private static ParametricInterval Member(Expression low, bool lowClosed, Expression high, bool highClosed, Expression period,
        VariableExpression index, List<Inequality> bounds, string variable)
    {
        var lower = new List<(Expression Value, bool Closed)>();
        var upper = new List<(Expression Value, bool Closed)>();
        var other = false;
        foreach (var q in bounds)
        {
            if (BoundOf(q, variable) is not var (value, kind))
            {
                other = true;
                continue;
            }

            if (value is null)
            {
                other = true;
            }
            else if (kind is InequalityKind.Greater or InequalityKind.GreaterOrEqual)
            {
                lower.Add((value, kind == InequalityKind.GreaterOrEqual));
            }
            else
            {
                upper.Add((value, kind == InequalityKind.LessOrEqual));
            }
        }

        Expression? first = null, last = null;
        if (!other && lower.Count == 1)
        {
            // the interval reaches above L: high + nT > L, or >= L where both ends belong to it
            var quotient = Quotient(lower[0].Value, high, period);
            first = lower[0].Closed && highClosed ? Expression.Function(KnownFunctions.Ceiling, quotient)
                : Expression.Function(KnownFunctions.Floor, quotient) + 1;
        }

        if (!other && upper.Count == 1)
        {
            var quotient = Quotient(upper[0].Value, low, period);
            last = upper[0].Closed && lowClosed ? Expression.Function(KnownFunctions.Floor, quotient)
                : Expression.Function(KnownFunctions.Ceiling, quotient) - 1;
        }

        var turns = period * index;
        return new(new RealInterval(low + turns, lowClosed, high + turns, highClosed), first, last);
    }

    // (bound - end) / T; an end that holds d = s2 - s1 mod T is not simplified, so that d stays one part
    private static Expression Quotient(Expression bound, Expression end, Expression period)
    {
        var quotient = (bound - end) / period;
        return Holds(end, KnownFunctions.Floor) ? quotient : quotient.Simplify();

        static bool Holds(Expression e, string function)
            => (e is FunctionExpression f && f.FunctionName == function) || e.GetChildren().Any(c => Holds(c, function));
    }

    // a bound x R b from a linear inequality a x + c R 0; (null, _) for an inequality without letters that is not linear,
    // which the ordinary solver handles; null if the inequality has letters and is not linear
    private static (Expression? Value, InequalityKind Kind)? BoundOf(Inequality q, string variable)
    {
        var difference = (q.Left - q.Right).Simplify();
        var letters = difference.GetVariables().Any(v => v != variable && v != "i");
        if (q.Kind != InequalityKind.NotEqual && PolynomialSolver.Coefficients(difference, variable) is { } c && c.Keys.All(k => k is 0 or 1)
            && c.TryGetValue(1, out var slope) && slope.Simplify() is ConstantExpression { IsApproximate: false, Value: { IsZero: false } a }
            && c.GetValueOrDefault(0, Expression.Constant(Rational.Zero)) is var offset
            && !DefinitionOfEquation.Parts(offset, real: true).Any())
        {
            var kind = a.IsNegative ? Flip(q.Kind) : q.Kind;
            return ((-offset / Expression.Constant(a)).Simplify(), kind);
        }

        return letters ? null : (null, q.Kind);
    }

    // arguments slope t + number with t = x - shift, or t = sigma x - shift for a letter sigma
    private static (Expression Slope, Expression? Factor, Expression Shift, Expression Number)? ArgumentForm(Expression argument, string variable, List<Symbol> symbols)
    {
        if (FunctionInversion.LinearWithLetters(argument, variable) is not var (slope, letter, number))
        {
            return null;
        }

        var names = slope.GetVariables();
        if (names.IsEmpty)
        {
            return (slope, null, (-letter / slope).Simplify(), number);
        }

        if (names.Count != 1)
        {
            return null;
        }

        // q sigma x + q m + r with a rational q
        var sigma = SymbolIsolation.Meant(symbols, names.First());
        var q = (slope / sigma).Simplify();
        if (q is not ConstantExpression { IsApproximate: false, Value.IsZero: false })
        {
            return null;
        }

        return (q, sigma, (-letter / q).Simplify(), number);
    }

    private static bool Same(Expression a, Expression b) => (a - b).Expand().Simplify().IsZero;

    // value - T floor(value / T), in [0, T)
    private static Expression Reduced(Expression value, Expression period)
        => value.GetVariables().IsEmpty ? Modulo(value, period)
            : value - period * Expression.Function(KnownFunctions.Floor, (value / period).Simplify());

    private static Expression Modulo(Expression value, Expression period)
    {
        var k = Rational.Floor(RealOrder.Value(value) / RealOrder.Value(period));
        var result = (value - Expression.Constant(k) * period).Simplify();
        while (RealOrder.Compare(result, Expression.Constant(Rational.Zero)) < 0)
        {
            result = (result + period).Simplify();
        }

        while (RealOrder.Compare(result, period) >= 0)
        {
            result = (result - period).Simplify();
        }

        return result;
    }

    private static bool Between(Expression value, RealInterval i)
    {
        int low = RealOrder.Compare(value, i.Lower!), high = RealOrder.Compare(value, i.Upper!);
        return (low > 0 || (low == 0 && i.LowerClosed)) && (high < 0 || (high == 0 && i.UpperClosed));
    }

    private static string Text((PeriodicIntervalSet? Set, bool All) set)
        => set.Set?.ToString() ?? (set.All ? "ℝ" : "∅");

    private static bool IsTrigonometric(Expression e, out FunctionExpression wave)
    {
        wave = (e as FunctionExpression)!;
        return e is FunctionExpression
        {
            FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan
            or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc,
        };
    }

    private static bool HasWave(Expression e, string variable)
        => (IsTrigonometric(e, out var wave) && wave.Argument.GetVariables().Contains(variable))
            || e.GetChildren().Any(c => HasWave(c, variable));

    // outside the waves neither the variable nor a letter may occur
    private static Expression? Map(Expression e, Func<Expression, Expression?> rewrite) => e switch
    {
        AddExpression a when rewrite(a.Left) is { } l && rewrite(a.Right) is { } r => l + r,
        SubtractExpression s when rewrite(s.Left) is { } l && rewrite(s.Right) is { } r => l - r,
        MultiplyExpression m when rewrite(m.Left) is { } l && rewrite(m.Right) is { } r => l * r,
        DivideExpression d when rewrite(d.Left) is { } l && rewrite(d.Right) is { } r => l / r,
        NegateExpression n when rewrite(n.Operand) is { } o => -o,
        PowerExpression { Exponent: ConstantExpression exponent } p when rewrite(p.Base) is { } b => Expression.Pow(b, exponent),
        _ => null,
    };
}
