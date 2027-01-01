#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>How the search for an optimum ended.</summary>
public enum OptimumKind
{
    /// <summary>The optimum is attained at the listed points.</summary>
    Attained,
    /// <summary>The values come arbitrarily close to a bound, but no allowed point reaches it ($x$ for $x &gt; 0$).</summary>
    NotAttained,
    /// <summary>The objective has no bound on the allowed points.</summary>
    Unbounded,
    /// <summary>No point satisfies the equations and conditions.</summary>
    Infeasible,
}

/// <summary>The result of one optimization method.</summary>
/// <param name="Kind">How the search ended.</param>
/// <param name="Points">Global minimisers (at least one if attained, not necessarily all).</param>
/// <param name="Value">The minimum, or the bound that is not attained.</param>
public sealed partial record OptimizationOutcome(OptimumKind Kind, ImmutableArray<SolutionPoint> Points, Expression? Value)
{
    /// <summary><c>true</c> if <see cref="Points"/> is proven to contain all points with this value.</summary>
    public bool HasAllPoints { get; init; }
}

/// <summary>A method for global minima that <see cref="Problem.Minimize"/> can use; announced with <see cref="SystemSolvers.Register(IProblemOptimizer)"/>.</summary>
public interface IProblemOptimizer
{
    /// <summary>The name shown as <see cref="ProblemSolution.Description"/>.</summary>
    string Name { get; }

    /// <summary>The method reported as <see cref="ProblemSolution.Method"/>; <see cref="SolutionMethod.Registered"/> for a method of another assembly.</summary>
    SolutionMethod Method => SolutionMethod.Registered;

    /// <summary>
    /// Minimises the objective under $f_i = 0$, the conditions and the domains of the unknowns, or returns <c>null</c> if the method
    /// does not apply. The answer must be proven: a local minimum is not enough.
    /// </summary>
    OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns);
}

/// <summary>
/// Extremum problems of analysis courses: the equations are used to eliminate all unknowns but one, then the polynomial or
/// rational function of one variable is compared at its stationary points and at the ends of the allowed set.
/// </summary>
internal sealed class OneVariableOptimizer : IProblemOptimizer
{
    public string Name => Method.Describe();

    public SolutionMethod Method => SolutionMethod.StationaryPoints;

    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        if (unknowns.Any(x => Assumptions.DomainOf(x).IsInteger))
        {
            return null;
        }

        var rest = unknowns.ToList();
        var open = equations.ToList();
        var where = conditions.Concat(unknowns.Where(x => !x.Domain.Range.IsAll).Select(x => x.Domain.ToCondition(x))).ToList();
        var values = new Dictionary<string, Expression>();
        while (open.Count > 0)
        {
            if (Linear(open, rest) is not var (f, x, value))
            {
                return null;
            }

            Steps.Add($"Solve {f} = 0 for {x} and substitute {x} = {value}", value, "substitution");
            open.Remove(f);
            rest.Remove(x);
            open = [.. open.Select(g => Quiet(g.Substitute(x.Name, value))).Where(g => !g.IsZero)];
            if (open.Any(g => g is ConstantExpression))
            {
                return new(OptimumKind.Infeasible, [], null);
            }

            objective = objective.Substitute(x.Name, value);
            where = [.. where.Select(c => c.Substitute(x.Name, value))];
            foreach (var key in values.Keys.ToList())
            {
                values[key] = Quiet(values[key].Substitute(x.Name, value));
            }

            values[x.Name] = value;
        }
        if (rest is not [var t])
        {
            return null;
        }

        var allowed = Assumptions.DomainOf(t).Range;       // conditions that follow from it simplify to true below
        foreach (var c in where)
        {
            var s = Quiet(c);
            if (s is Condition.Constant { Value: true })
            {
                continue;
            }

            if (s is Condition.Constant)
            {
                return new(OptimumKind.Infeasible, [], null);
            }

            if (s.Symbols.Count != 1)
            {
                return null;
            }

            allowed = allowed.Intersect(s.Solve(t).FiniteSolution);
        }

        // before any simplification: x^2/x has a hole at 0
        if (EquationSolver.AsFraction(objective, t.Name) is not { } q || !Polynomial.TryFrom(q.Numerator, t.Name, out var n))
        {
            return null;
        }

        var d = Polynomial.TryFrom(q.Denominator ?? Expression.Constant(Rational.One), t.Name, out var parsed) && !parsed.IsZero ? parsed : null;
        if (d is null)
        {
            return null;
        }

        allowed = allowed.Except(IntervalSet.Points(Roots(d, t)));        // a pole ends an interval
        if (allowed.IsEmpty)
        {
            return new(OptimumKind.Infeasible, [], null);
        }

        Steps.Add($"Minimise {objective} for {t} ∈ {allowed}", objective, "one variable left");
        if (!n.IsZero)
        {
            var g = PolyMath.Gcd(n, d);
            (n, d) = (n.DivRem(g).Quotient, d.DivRem(g).Quotient);
        }

        var slope = n.Derivative() * d - n * d.Derivative();
        var stationary = slope.IsZero ? [] : Roots(slope, t);
        if (!slope.IsZero)
        {
            Steps.Add($"Stationary points: {(stationary.Count == 0 ? "none" : string.Join(", ", stationary))}", slope.ToExpression(t), "f' = 0");
        }

        var attained = new List<(Expression At, Expression Value)>();
        Expression? bound = null;
        Expression Value(Expression at) => Quiet(n.ToExpression(t).Substitute(t.Name, at) / d.ToExpression(t).Substitute(t.Name, at));
        foreach (var i in allowed.Intervals)
        {
            foreach (var s in stationary)
            {
                if ((i.Lower is null || RealOrder.Compare(i.Lower, s) < 0) && (i.Upper is null || RealOrder.Compare(s, i.Upper) < 0))
                {
                    attained.Add((s, Value(s)));
                }
            }

            foreach (var (end, closed, side) in new[] { (i.Lower, i.LowerClosed, 1), (i.Upper, i.UpperClosed, -1) })
            {
                if (end is not null && closed) { attained.Add((end, Value(end))); continue; }
                int infinite = end is null ? AtInfinity(n, d, side) : Sign(d, end, t, side, strict: true) == 0 ? Sign(n, end, t, side) * Sign(d, end, t, side) : 0;
                if (infinite < 0)
                {
                    Steps.Add($"f tends to -∞ for {t} → {end?.ToString() ?? (side > 0 ? "-∞" : "∞")}", rule: "limit");
                    return new(OptimumKind.Unbounded, [], null);
                }
                if (infinite > 0)
                {
                    continue;
                }

                var limit = end is not null ? Value(end) : Expression.Constant(n.Degree < d.Degree || n.IsZero ? Rational.Zero : n.Coefficients[n.Degree] / d.Coefficients[d.Degree]);
                if (bound is null || RealOrder.Compare(limit, bound) < 0)
                {
                    bound = limit;
                }
            }
            if (slope.IsZero && attained.Count == 0)
            {
                attained.Add((Inside(i), bound ?? Value(Inside(i))));
            }
        }
        foreach (var (at, value) in attained.Distinct())
        {
            Steps.Add($"f({at}) = {value}", value, "candidate");
        }

        var best = attained.Count == 0 ? null : attained.Select(a => a.Value).Aggregate((a, b) => RealOrder.Compare(b, a) < 0 ? b : a);
        if (bound is not null && (best is null || RealOrder.Compare(bound, best) < 0))
        {
            Steps.Add($"The values come arbitrarily close to {bound} without reaching it", bound, "limit");
            return new(OptimumKind.NotAttained, [], bound);
        }
        if (best is null)
        {
            return null;
        }

        var points = attained.Where(a => RealOrder.Compare(a.Value, best) == 0).DistinctBy(a => a.At)
            .Select(a => new SolutionPoint(unknowns, unknowns.Select(x => x.Symbol == t.Symbol ? a.At : Quiet(values[x.Name].Substitute(t.Name, a.At)))));
        return new(OptimumKind.Attained, [.. points], best);
    }

    private static (Expression Equation, VariableExpression Unknown, Expression Value)? Linear(List<Expression> equations, List<VariableExpression> unknowns)
    {
        using (Steps.Suppress())
        {
            foreach (var f in equations)
            {
                foreach (var x in unknowns)
                {
                    if (PolynomialSolver.Coefficients(f, x.Name) is { Count: > 0 } c && c.Keys.Max() == 1 && c[1] is ConstantExpression { Value.IsZero: false } a)
                    {
                        return (f, x, SystemDispatch.Expand(-(c.GetValueOrDefault(0) ?? Expression.Constant(Rational.Zero)) / a));
                    }
                }
            }
        }

        return null;
    }

    private static List<Expression> Roots(Polynomial<Rational> p, VariableExpression t)
    {
        if (p.Degree < 1)
        {
            return [];
        }

        using (Steps.Suppress())
        {
            var f = p.ToExpression(Expression.Variable(t.Name));
            return [.. new EquationSolver().Solve(f, t.Name).Solutions.Where(s => SystemDispatch.IsReal(s, f))];
        }
    }

    // the sign of p directly right (side = 1) or left (-1) of the point, from the first derivative that does not vanish there
    private static int Sign(Polynomial<Rational> p, Expression at, VariableExpression t, int side, bool strict = false)
    {
        for (int k = 0; !p.IsZero; k++, p = p.Derivative())
        {
            var v = Quiet(p.ToExpression(t).Substitute(t.Name, at)).Evaluate(60);
            if (Rational.Abs(v) > new Rational(1, BigInteger.Pow(10, 30)))
            {
                return v.CompareTo(Rational.Zero) * (side < 0 && k % 2 == 1 ? -1 : 1);
            }

            if (strict)
            {
                return 0;
            }
        }
        return 0;
    }

    // the sign of the infinite limit of n/d, 0 if the limit is finite; side = 1 is the lower end, -infinity
    private static int AtInfinity(Polynomial<Rational> n, Polynomial<Rational> d, int side)
    {
        if (n.IsZero || n.Degree <= d.Degree)
        {
            return 0;
        }

        int sign = (n.Coefficients[n.Degree] * d.Coefficients[d.Degree]).CompareTo(Rational.Zero);
        return side > 0 && (n.Degree - d.Degree) % 2 == 1 ? -sign : sign;
    }

    private static Expression Inside(RealInterval i) => (i.Lower, i.Upper) switch
    {
        (null, null) => Expression.Constant(Rational.Zero),
        ({ } a, null) => Quiet(a + 1),
        (null, { } b) => Quiet(b - 1),
        ({ } a, { } b) => Quiet((a + b) / 2),
    };

    private static Expression Quiet(Expression e)
    {
        using (Steps.Suppress())
        {
            return e.Simplify();
        }
    }

    private static Condition Quiet(Condition c)
    {
        using (Steps.Suppress())
        {
            return c.Simplify();
        }
    }
}
