using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;
using Poly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Optimization;

public static partial class ConstrainedOptimization
{
    private const int MaxExactUnknowns = 4, MaxExactDegree = 4;

    // a point that satisfies the KKT conditions; one multiplier per constraint
    private sealed record KktPoint(Expression[] Point, Expression[] Multipliers, Expression Value, Expression[] Slacks);

    // Equality constraints only: the point of the Lagrange system with the smallest objective value.
    private static ConstrainedOptimizationResult Stationary(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, int maxIterations, Rational tolerance, EvaluationContext? context)
    {
        var used = Enumerable.Range(0, constraints.Count).ToArray();
        var (points, complete) = ExactPoints(objective, constraints, used, variables);
        if (complete)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Solve $\\nabla_x L = 0,\\ h = 0$ for $(x,\\lambda)$ exactly: {points.Count} stationary points",
                    @"L(x,\lambda) = f(x) + \sum_i \lambda_i h_i(x)", rule: "Lagrange multipliers");
            }

            if (Best(points) is { } exact)
            {
                return Build(exact, 0, OptimizationMethod.LagrangeMultipliers);
            }

            var f = Smooth.FromExpression(objective, variables, context, false);
            return Result(f, ConSet.Build(constraints, variables, context, false), start, Zeros(constraints.Count), 0, false, OptimizationMethod.LagrangeMultipliers);
        }

        var newton = Newton(objective, constraints, variables, start, maxIterations, tolerance, context);
        if (newton.Converged)
        {
            points.Add(FromNewton(newton, constraints, used, variables, context));
        }

        return Best(points) is { } best ? Build(best, newton.Iterations, OptimizationMethod.LagrangeMultipliers) : newton;
    }

    // Enumerates the active sets of the inequalities and keeps the KKT point with the smallest objective value.
    private static ConstrainedOptimizationResult ActiveSets(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, int maxIterations, Rational tolerance, EvaluationContext? context)
    {
        var inequalities = Enumerable.Range(0, constraints.Count).Where(i => constraints[i].Type == ConstraintType.Inequality).ToArray();
        if (inequalities.Length > 10)
        {
            throw new ArgumentException("The active-set enumeration handles at most 10 inequality constraints; use SQP, AugmentedLagrangian or BarrierMethod.", nameof(constraints));
        }

        var f = Smooth.FromExpression(objective, variables, context, false);
        var cs = ConSet.Build(constraints, variables, context, false);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("KKT conditions: try every active set and keep feasible points with non-negative multipliers",
                @"\nabla f + \sum_i \lambda_i \nabla h_i + \sum_j \mu_j \nabla g_j = 0,\quad g_j \le 0,\quad \mu_j \ge 0,\quad \mu_j g_j = 0",
                rule: "KKT conditions");
        }

        var found = new List<KktPoint>();
        bool allSolved = true;
        int total = 0;
        for (int set = 0; set < 1 << inequalities.Length; set++)
        {
            var used = Enumerable.Range(0, constraints.Count)
                .Where(i => constraints[i].Type == ConstraintType.Equality || (set & 1 << Array.IndexOf(inequalities, i)) != 0)
                .ToArray();
            var names = string.Join(", ", used.Where(i => constraints[i].Type == ConstraintType.Inequality).Select(i => i + 1));
            var (points, complete) = ExactPoints(objective, constraints, used, variables);
            if (!complete)
            {
                allSolved = false;
                ConstrainedOptimizationResult r;
                using (Steps.Suppress())
                {
                    r = Newton(objective, [.. used.Select(i => constraints[i] with { Type = ConstraintType.Equality })],
                        variables, start, Math.Min(maxIterations, 100), tolerance, context);
                }

                total += r.Iterations;
                if (!r.Converged)
                {
                    Steps.Add($"Active set {{{names}}}: no stationary point found");
                }
                else
                {
                    var candidate = FromNewton(r, constraints, used, variables, context);
                    if (cs.Violation(ToArray(r.Solution, context)) > tolerance
                        || inequalities.Any(i => candidate.Multipliers[i].Evaluate(context ?? EvaluationContext.Empty) < -tolerance))
                    {
                        Steps.Add($"Active set {{{names}}}: rejected (infeasible or a negative multiplier)");
                    }
                    else
                    {
                        points.Add(candidate);
                    }
                }
            }
            else if (points.Count == 0)
            {
                Steps.Add($"Active set {{{names}}}: no KKT point");
            }

            if (Steps.IsRecording)
            {
                foreach (var p in points)
                {
                    Steps.Add($"Active set {{{names}}}: KKT point with f = {p.Value}", p.Value, "KKT conditions");
                }
            }

            found.AddRange(points);
        }

        if (!allSolved)
        {
            Steps.Add("Some systems were treated by Newton's method from the start point only: there may be other KKT points");
        }

        return Best(found) is { } best
            ? Build(best, total, OptimizationMethod.KktActiveSets)
            : Result(f, cs, start, Zeros(constraints.Count), total, false, OptimizationMethod.KktActiveSets);
    }

    private static KktPoint? Best(IReadOnlyList<KktPoint> points)
    {
        KktPoint? best = null;
        foreach (var p in points)
        {
            if (best is null || RealOrder.Compare(p.Value, best.Value) < 0)
            {
                best = p;
            }
        }

        return best;
    }

    private static ConstrainedOptimizationResult Build(KktPoint p, int iterations, OptimizationMethod method) =>
        new(new Vector(p.Point), p.Value, p.Multipliers.Length == 0 ? null : new Vector(p.Multipliers),
            p.Slacks.Length == 0 ? null : new Vector(p.Slacks), iterations, true, method);

    private static KktPoint FromNewton(ConstrainedOptimizationResult r, IReadOnlyList<Constraint> constraints, int[] used,
        Expression[] variables, EvaluationContext? context)
    {
        var x = ToArray(r.Solution, context);
        var multipliers = Enumerable.Repeat((Expression)Expression.Constant(Rational.Zero), constraints.Count).ToArray();
        for (int k = 0; k < used.Length; k++)
        {
            multipliers[used[k]] = r.LagrangeMultipliers![k];
        }

        var cs = ConSet.Build(constraints, variables, context, false);
        var slacks = Enumerable.Range(0, constraints.Count).Where(i => constraints[i].Type == ConstraintType.Inequality)
            .Select(i => (Expression)Expression.Constant(-cs.C[i].F(x)));
        return new([.. x.Select(v => (Expression)Expression.Constant(v))], multipliers, r.ObjectiveValue, [.. slacks]);
    }

    // All real solutions of grad f + sum_{i in used} l_i grad c_i = 0, c_i = 0 that satisfy the KKT conditions, checked exactly.
    // Complete is false if the problem is not polynomial or small enough, or the system could not be solved completely.
    private static (List<KktPoint> Points, bool Complete) ExactPoints(Expression objective, IReadOnlyList<Constraint> constraints,
        int[] used, Expression[] variables)
    {
        var found = new List<KktPoint>();
        int n = variables.Length;
        var x = variables.OfType<VariableExpression>().ToArray();
        if (x.Length != n || n > MaxExactUnknowns || x.Any(v => Assumptions.DomainOf(v).IsInteger))
        {
            return (found, false);
        }

        // more equations than unknowns: with independent equality gradients the multipliers live on at most n constraints,
        // so the points of such a set are found by a smaller one
        if (used.Length > n && constraints.Count(c => c.Type == ConstraintType.Equality) <= n
            && used.Any(i => constraints[i].Type == ConstraintType.Inequality))
        {
            return (found, true);
        }

        var scope = new SymbolScope();
        var multipliers = used.Select(i => scope.Variable($"kkt_l{i}", Domain.Reals)).ToArray();
        VariableExpression[] unknowns = [.. x, .. multipliers];
        var ring = new MultivariatePolynomialRing(VariableList.Of(unknowns));
        var f = ring.TryFromExpression(objective);
        var c = constraints.Select(k => ring.TryFromExpression(k.Function)).ToArray();
        if (f is null || c.Any(p => p is null) || f.TotalDegree > MaxExactDegree || c.Any(p => p!.TotalDegree > MaxExactDegree))
        {
            return (found, false);
        }

        var gradients = used.Select(i => Derivatives(c[i]!)).ToArray();
        var df = Derivatives(f);
        var system = Enumerable.Range(0, n)
            .Select(j => Enumerable.Range(0, used.Length).Aggregate(df[j], (s, k) => s + gradients[k][j] * ring.Variable(multipliers[k].Name)))
            .Concat(used.Select(i => c[i]!))
            .Where(p => !p.IsZero)
            .ToArray();
        if (system.Any(p => p.IsConstant))
        {
            return (found, true);
        }

        if (system.Length == 0)
        {
            return (found, false);
        }

        var equations = system.Select(p => Own(p.ToExpression())).ToArray();
        SystemDispatch.Outcome outcome;
        using (Steps.Suppress())
        {
            outcome = SystemDispatch.Solve(equations, unknowns, []);
        }

        bool complete = outcome.Status == SolutionStatus.Complete;
        var zero = Expression.Constant(Rational.Zero);
        foreach (var p in outcome.Points)
        {
            if (!p.IsExact || p.Values.Any(v => !v.GetVariables().IsEmpty))
            {
                complete = false;
                continue;
            }

            if (!p.Values.All(v => SystemDispatch.IsReal(v, zero)) || equations.Any(e => Sign(p, e) != 0)
                || constraints.Select((k, i) => k.Type == ConstraintType.Inequality && Sign(p, Own(c[i]!.ToExpression())) > 0).Any(violated => violated))
            {
                continue;
            }

            var mu = Enumerable.Repeat((Expression)zero, constraints.Count).ToArray();
            for (int k = 0; k < used.Length; k++)
            {
                mu[used[k]] = p.Values[n + k];
            }

            if (used.Any(i => constraints[i].Type == ConstraintType.Inequality && RealOrder.Compare(mu[i], zero) < 0))
            {
                continue;
            }

            var slacks = Enumerable.Range(0, constraints.Count).Where(i => constraints[i].Type == ConstraintType.Inequality)
                .Select(i => p.Substitute(Own((-c[i]!).ToExpression())));
            found.Add(new([.. p.Values.Take(n)], mu, p.Substitute(Own(f.ToExpression())), [.. slacks]));
        }

        return (found, complete);

        Poly[] Derivatives(Poly p) => PolynomialOptimizer.Gradient(p, unknowns, ring)[..n];

        Expression Own(Expression e)
        {
            foreach (var v in unknowns)
            {
                e = e.Substitute(v.Name, v);
            }

            return e;
        }

        int Sign(SolutionPoint p, Expression e) => RealOrder.Compare(p.Substitute(e), zero);
    }
}
