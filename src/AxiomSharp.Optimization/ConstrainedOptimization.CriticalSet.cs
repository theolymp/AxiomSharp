using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;
using Poly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Optimization;

/// <summary>The critical points of one critical value, from <see cref="ConstrainedOptimization.CriticalSet"/>.</summary>
/// <param name="Value">The exact objective value on the set: rational, with a square root, or a <c>RootOf</c>.</param>
/// <param name="Equations">Polynomials in the variables whose common zeros are the critical points of this value.</param>
/// <param name="Dimension">The dimension of the complex solution set: $0$ for finitely many points, $1$ for curves.</param>
/// <param name="Point">One exact real point of the set, which proves that it is not empty.</param>
public sealed partial record CriticalComponent(Expression Value, IReadOnlyList<Expression> Equations, int Dimension, Vector Point)
{
    /// <summary>Expressions $g \le 0$ that restrict the common zeros of <see cref="Equations"/>: inactive inequality constraints.</summary>
    public IReadOnlyList<Expression> Inequalities { get; init; } = [];
}

public static partial class ConstrainedOptimization
{
    private const int WitnessAttempts = 200;
    private const int MaxCriticalInequalities = 6;
    private const int MaxValueDegree = 6;

    // A critical point in the interior of R says nothing about the ends of a declared range, and may lie outside it.
    private static bool IsWholeLine(VariableExpression v) =>
        Assumptions.DomainOf(v) is var d && d.Set >= NumberSet.Real && d.Range.Equals(IntervalSet.All);

    // Listed variables that share a name: the polynomial ring behind the exact methods needs one name per variable.
    private static bool Homonyms(Expression[] variables) =>
        variables.All(v => v is VariableExpression)
        && variables.Cast<VariableExpression>().Select(v => v.Name).Distinct().Count() < variables.Length
        && variables.Distinct().Count() == variables.Length;

    /// <summary>
    /// All critical points of a polynomial on the set $h_i = 0$, also whole curves and surfaces of them, grouped by the objective
    /// value and ordered by it, or <c>null</c> if the answer cannot be proved. With inequalities $g_j \le 0$ these are the
    /// Karush-Kuhn-Tucker points of a minimum only.
    /// </summary>
    /// <remarks>
    /// <para>The ideal of $\nabla f + \sum_i\lambda_i\nabla h_i + \sum_j\mu_j\nabla g_j = 0$, $h_i = 0$, $g_j = 0$ (active $j$), $f = t$ is
    /// eliminated to the polynomial of the critical values $t$; for each real value the multipliers are eliminated, which gives the
    /// equations of the critical points of that value. With an irrational value the equations contain it.</para>
    /// <para>Inequalities are treated by every set of active constraints, with the Karush-Kuhn-Tucker signs $\mu_j \ge 0$ of a minimum.
    /// The sign of $\mu_j$ must be the same on the whole set of a value: it takes finitely many values there, all of them
    /// nonnegative (the set is listed) or all negative (it is left out). The inactive inequalities are listed in
    /// <see cref="CriticalComponent.Inequalities"/>. A value has one component per active set, and these can overlap.</para>
    /// <para><c>null</c> for non-polynomial problems, degree above $4$, more than $4$ variables or $6$ inequalities, for a critical
    /// value of degree above $6$, where the gradients of the active constraints are dependent at a (real or complex) point, where
    /// a multiplier sign is not decided as above, for a variable whose declared domain is smaller than $\mathbb{R}$ (state the
    /// range as an inequality), and where no real point of a set is found by giving some of the variables small
    /// rational values. An empty list proves that there is no such point. If the feasible set is compact and not empty, the
    /// smallest value is the minimum. The largest value is the maximum only without inequalities; with them, the maximum is
    /// the negated smallest value for $-f$.</para>
    /// </remarks>
    public static IReadOnlyList<CriticalComponent>? CriticalSet(Expression objective, IReadOnlyList<Constraint> constraints, params Expression[] variables)
    {
        ArgumentNullException.ThrowIfNull(objective);
        ArgumentNullException.ThrowIfNull(constraints);
        ArgumentNullException.ThrowIfNull(variables);

        if (Homonyms(variables))
        {
            return SymbolIsolation.Distinct([objective, .. constraints.Select(c => c.Function)], [.. variables.Cast<VariableExpression>()],
                (e, v) => CriticalSet(e[0], [.. constraints.Select((c, i) => c with { Function = e[i + 1] })], v),
                (result, back) => result?.Select(r => r with
                {
                    Equations = [.. r.Equations.Select(back)],
                    Inequalities = [.. r.Inequalities.Select(back)],
                }).ToList());
        }

        int n = variables.Length, m = constraints.Count;
        var inequalities = Enumerable.Range(0, m).Where(i => constraints[i].Type == ConstraintType.Inequality).ToArray();
        var x = variables.OfType<VariableExpression>().ToArray();
        if (n == 0 || x.Length != n || n > MaxExactUnknowns || m - inequalities.Length > MaxExactUnknowns
            || inequalities.Length > MaxCriticalInequalities || !x.All(IsWholeLine))
        {
            return null;
        }

        var scope = new SymbolScope();
        var multipliers = Enumerable.Range(0, m).Select(i => scope.Variable($"crit_l{i}", Domain.Reals)).ToArray();
        var level = scope.Variable("crit_t", Domain.Reals);
        var slack = scope.Variable("crit_s", Domain.Reals);
        VariableExpression[] unknowns = [.. x, .. multipliers, level, slack];
        var ring = new MultivariatePolynomialRing(VariableList.Of(unknowns));
        var f = ring.TryFromExpression(objective);
        var h = constraints.Select(c => ring.TryFromExpression(c.Function)).ToArray();
        if (f is null || h.Any(p => p is null) || f.TotalDegree > MaxExactDegree || h.Any(p => p!.TotalDegree > MaxExactDegree))
        {
            return null;
        }

        var allowed = x.Select(v => v.Name).ToHashSet();
        if (objective.GetVariables().Concat(constraints.SelectMany(c => c.Function.GetVariables())).Any(v => !allowed.Contains(v)))
        {
            return null;    // parameters would change the critical values
        }

        var gradients = h.Select(p => PolynomialOptimizer.Gradient(p!, unknowns, ring)[..n]).ToArray();
        var df = PolynomialOptimizer.Gradient(f, unknowns, ring)[..n];
        var result = new List<CriticalComponent>();
        var quiet = Steps.Suppress();
        using (quiet)
        {
            for (int set = 0; set < 1 << inequalities.Length; set++)
            {
                var active = Enumerable.Range(0, m)
                    .Where(i => constraints[i].Type == ConstraintType.Equality || (set & 1 << Array.IndexOf(inequalities, i)) != 0)
                    .ToArray();
                Poly[] system =
                [
                    .. Enumerable.Range(0, n).Select(j => active.Aggregate(df[j], (s, i) => s + gradients[i][j] * ring.Variable(multipliers[i].Name))),
                    .. active.Select(i => h[i]!),
                ];

                // independent gradients on the whole constraint set: every extremum is stationary, lambda stays bounded on it and so
                // every point of the closure of the projection is critical
                if (active.Length > 0)
                {
                    var equations = active.Select(i => h[i]!).ToArray();
                    if (new PolynomialIdeal(ring, equations).IsWholeRing)
                    {
                        continue;    // these constraints are never active together
                    }

                    var minors = PolynomialOptimizer.Minors([.. active.Select(i => gradients[i])], n).ToArray();
                    if (active.Length > n || !new PolynomialIdeal(ring, [.. equations, .. minors]).IsWholeRing)
                    {
                        return null;
                    }
                }

                var whole = new PolynomialIdeal(ring, [.. system, f - ring.Variable(level.Name)]);
                if (Univariate(whole, unknowns, level, out var eliminant) is var kind && kind == Elimination.Empty)
                {
                    continue;
                }

                if (kind != Elimination.Finite)
                {
                    return null;
                }

                foreach (var (value, factor) in RealValues(eliminant!))
                {
                    if (value is null)
                    {
                        return null;
                    }

                    var rational = value is ConstantExpression;
                    Poly[] fibreSystem = rational
                        ? [.. system, f - value.Evaluate(EvaluationContext.Empty) * ring.One, ring.Variable(level.Name), ring.Variable(slack.Name)]
                        : [.. system, f - ring.Variable(level.Name), factor.Reverse().Aggregate(ring.Zero, (sum, c) => sum * ring.Variable(level.Name) + c * ring.One),
                            ring.Variable(slack.Name)];
                    var fibre = new PolynomialIdeal(ring, fibreSystem);

                    // the multiplier signs of the active inequalities
                    var dropped = false;
                    foreach (int i in active.Where(i => constraints[i].Type == ConstraintType.Inequality))
                    {
                        if (Signs(fibre, unknowns, multipliers[i], level, rational ? null : value) is not var (negative, zero, positive))
                        {
                            return null;
                        }

                        if (!negative)
                        {
                            dropped |= !zero && !positive;
                        }
                        else if (zero || positive)
                        {
                            return null;
                        }
                        else
                        {
                            dropped = true;
                        }
                    }

                    // inactive inequalities: decided if g takes finitely many values on the set, otherwise a restriction
                    var restrictions = new List<Expression>();
                    foreach (int i in inequalities.Except(active))
                    {
                        if (dropped)
                        {
                            break;
                        }

                        var graph = new PolynomialIdeal(ring, [.. fibreSystem[..^1], h[i]! - ring.Variable(slack.Name)]);
                        if (Signs(graph, unknowns, slack, level, rational ? null : value) is var (negative, zero, positive))
                        {
                            if (!positive)
                            {
                                continue;
                            }

                            if (!negative && !zero)
                            {
                                dropped = true;
                                break;
                            }
                        }

                        restrictions.Add(constraints[i].Function);
                    }

                    if (dropped)
                    {
                        continue;
                    }

                    var projected = fibre.Eliminate([.. multipliers.Select(v => v.Name), slack.Name, .. rational ? [level.Name] : Array.Empty<string>()]);
                    var ideal = new PolynomialIdeal(projected.Ring, projected.GroebnerBasis);
                    int dimension = ideal.Decompose().Dimension;
                    VariableExpression[] names = rational ? x : [.. x, level];
                    var polynomials = projected.GroebnerBasis.Select(p => Own(p.ToExpression(), names)).ToArray();
                    var (point, empty) = RealPoint(polynomials, x, names, rational ? null : value, restrictions, dimension);
                    if (empty)
                    {
                        continue;
                    }

                    if (point is null)
                    {
                        return null;
                    }

                    var shown = rational ? polynomials : [.. polynomials
                        .Where(e => x.Any(v => e.ContainsVariable(v.Name)))
                        .Select(e => e.Substitute(level.Name, value).Simplify())];
                    if (!result.Any(c => c.Value.Equals(value) && c.Equations.SequenceEqual(shown) && c.Inequalities.SequenceEqual(restrictions)))
                    {
                        result.Add(new CriticalComponent(value, shown, dimension, new Vector(point)) { Inequalities = restrictions });
                    }
                }
            }

            result = [.. result.Order(Comparer<CriticalComponent>.Create((a, b) => RealOrder.Compare(a.Value, b.Value)))];
        }

        foreach (var component in result)
        {
            Steps.Add($"critical value f = {component.Value} on {{{string.Join(", ", component.Equations.Select(e => $"{e} = 0")
                    .Concat(component.Inequalities.Select(e => $"{e} <= 0")))}}}",
                component.Value, "Lagrange multipliers with elimination");
        }

        return result;
    }

    private enum Elimination
    {
        Empty,      // no solution at all
        Finite,     // the variable takes the roots of a polynomial
        Other,
    }

    // the polynomial of one variable on the solutions of the ideal
    private static Elimination Univariate(PolynomialIdeal ideal, VariableExpression[] unknowns, VariableExpression variable, out Rational[]? coefficients)
    {
        coefficients = null;
        var values = ideal.Eliminate([.. unknowns.Where(v => v.Name != variable.Name).Select(v => v.Name)]);
        if (values.IsWholeRing)
        {
            return Elimination.Empty;
        }

        if (values.GroebnerBasis is not [var eliminant])
        {
            return Elimination.Other;
        }

        coefficients = new Rational[eliminant.TotalDegree + 1];
        foreach (var (monomial, coefficient) in eliminant.Terms)
        {
            coefficients[monomial[0]] = coefficient;
        }

        return Elimination.Finite;
    }

    // the real roots with the coefficients of their irreducible factor; a null value for a degree above the limit
    private static IEnumerable<(Expression? Value, Rational[] Factor)> RealValues(Rational[] coefficients)
    {
        foreach (var (factor, _) in PolynomialRoots.Factor(coefficients).Factors)
        {
            Rational[] c = [.. factor.Coefficients];
            var real = PolynomialRoots.Roots(c).Where(r => r.IsReal).ToArray();
            if (real.Length == 0)
            {
                continue;
            }

            if (c.Length - 1 > MaxValueDegree)
            {
                yield return (null, c);
                continue;
            }

            if (c.Length <= 3)
            {
                foreach (var root in real)
                {
                    yield return (root.Exact?.ToExpression(), c);
                }
            }
            else
            {
                for (int k = 0; k < real.Length; k++)
                {
                    yield return (new RootOfExpression(c, k), c);
                }
            }
        }
    }

    // Whether the variable takes negative, zero and positive real values on the solutions, null if that is not decided. With an
    // irrational value the ideal also holds the conjugate values of t, so only roots that belong to the value count.
    private static (bool Negative, bool Zero, bool Positive)? Signs(PolynomialIdeal ideal, VariableExpression[] unknowns,
        VariableExpression variable, VariableExpression level, Expression? value)
    {
        if (Univariate(ideal, unknowns, variable, out var coefficients) != Elimination.Finite)
        {
            return null;
        }

        if (value is not null)
        {
            var pair = ideal.Eliminate([.. unknowns.Where(v => v.Name != variable.Name && v.Name != level.Name).Select(v => v.Name)]);
            var relations = pair.GroebnerBasis.Select(p => Own(p.ToExpression(), [variable, level]).Substitute(level.Name, value)).ToArray();
            var zeroExpression = Expression.Constant(Rational.Zero);
            var found = (Negative: false, Zero: false, Positive: false);
            foreach (var (root, _) in RealValues(coefficients!))
            {
                if (root is null)
                {
                    return null;
                }

                if (relations.All(r => RealOrder.Compare(r.Substitute(variable.Name, root), zeroExpression) == 0))
                {
                    int sign = RealOrder.Compare(root, zeroExpression);
                    found = (found.Negative || sign < 0, found.Zero || sign == 0, found.Positive || sign > 0);
                }
            }

            return found;
        }

        var p = AxiomSharp.Core.Algebra.Polynomial.Of(coefficients!);
        var lead = coefficients![p.Degree];
        var bound = 1 + coefficients.Max(c => Rational.Abs(c / lead));
        var sturm = p.SturmSequence();
        var zero = coefficients[0].IsZero;
        return (AxiomSharp.Core.Algebra.Polynomial.CountRoots(sturm, -bound, Rational.Zero) - (zero ? 1 : 0) > 0, zero,
            AxiomSharp.Core.Algebra.Polynomial.CountRoots(sturm, Rational.Zero, bound) > 0);
    }

    private static Expression Own(Expression e, IReadOnlyList<VariableExpression> variables)
    {
        foreach (var v in variables)
        {
            e = e.Substitute(v.Name, v);
        }

        return e;
    }

    // A real common zero with g <= 0, found by giving as many variables as the dimension small rational values. With an
    // irrational value the last unknown is t, and t must be that value. Empty: proved that there is no such point.
    private static (Expression[]? Point, bool Empty) RealPoint(Expression[] equations, VariableExpression[] x, VariableExpression[] unknowns,
        Expression? value, IReadOnlyList<Expression> restrictions, int dimension)
    {
        Rational[] samples = [Rational.Zero, Rational.One, -Rational.One, new(1, 2), new(-1, 2), 2, -2];
        var zero = Expression.Constant(Rational.Zero);
        int attempts = 0;
        // bit masks of the variables that get a value
        foreach (var chosen in Enumerable.Range(0, 1 << x.Length)
            .Select(mask => Enumerable.Range(0, x.Length).Where(i => (mask & 1 << i) != 0).ToArray())
            .Where(s => s.Length == dimension))
        {
            for (long code = 0, end = (long)Math.Pow(samples.Length, dimension); code < end && attempts < WitnessAttempts; code++, attempts++)
            {
                var fixes = new Expression[dimension];
                var rest = code;
                for (int i = 0; i < dimension; i++, rest /= samples.Length)
                {
                    fixes[i] = x[chosen[i]] - Expression.Constant(samples[rest % samples.Length]);
                }

                var outcome = SystemDispatch.Solve([.. equations, .. fixes], unknowns, []);
                var decided = outcome.Status == SolutionStatus.Complete;
                foreach (var p in outcome.Points)
                {
                    if (!p.IsExact || !p.Values.All(v => v.GetVariables().IsEmpty && SystemDispatch.IsReal(v, zero))
                        || !equations.All(e => RealOrder.Compare(p.Substitute(e), zero) == 0))
                    {
                        decided = false;
                        continue;
                    }

                    if (value is not null && RealOrder.Compare(p.Values[^1], value) != 0)
                    {
                        continue;
                    }

                    var signs = restrictions.Select(g => RealOrder.Compare(p.Substitute(g), zero)).ToArray();
                    if (signs.All(s => s <= 0))
                    {
                        return ([.. p.Values.Take(x.Length)], false);
                    }

                    decided &= signs.Any(s => s > 0);
                }

                if (dimension == 0 && decided)
                {
                    return (null, true);
                }
            }
        }

        return (null, false);
    }
}
