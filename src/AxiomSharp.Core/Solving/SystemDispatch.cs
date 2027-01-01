#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Chooses the method for a system of equations: constraint propagation for integers that must differ, integer elimination for integer unknowns, substitution with equivalent steps, the registered methods
/// (<see cref="SystemSolvers"/>), substitution with steps that can lose solutions, and Newton's method.
/// </summary>
internal static class SystemDispatch
{
    internal sealed record Outcome(ImmutableArray<SolutionPoint> Points, SolutionStatus Status, SolutionMethod Method)
    {
        public string? Description { get; init; }
    }

    public static Outcome Solve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions)
    {
        // each attempt records into its own derivation: only the steps of the successful one are shown
        if (Attempt(() => IntegerSearch.Finite(null, equations, unknowns, conditions)) is { } finite)
        {
            return new Outcome([.. finite.Solutions], finite.IsComplete ? SolutionStatus.Complete : SolutionStatus.Partial, SolutionMethod.ConstraintPropagation);
        }

        if (Attempt(() => DiophantineSystem.Solve(equations, unknowns, conditions)) is { } integers)
        {
            return new Outcome(integers, SolutionStatus.Complete, SolutionMethod.LinearDiophantineEquations);
        }

        if (Attempt(() => IntegerSearch.Solve(equations, unknowns, conditions)) is { } found)
        {
            return found;
        }

        if (Attempt(() => Substitute(equations, unknowns, equivalentOnly: true)) is { } safe)
        {
            return new Outcome(safe, SolutionStatus.Complete, SolutionMethod.Substitution);
        }

        foreach (var solver in SystemSolvers.All)
        {
            if (Attempt(() => solver.TrySolve(equations, unknowns)) is { } r && (r.IsComplete || r.Points.Length > 0))
            {
                return new Outcome(r.Points, r.IsComplete ? SolutionStatus.Complete : SolutionStatus.Partial, solver.Method) { Description = solver.Name };
            }
        }

        if (Attempt(() => Substitute(equations, unknowns, equivalentOnly: false)) is { IsEmpty: false } partial)
        {
            return new Outcome(partial, SolutionStatus.Partial, SolutionMethod.Substitution);
        }

        if (Numerically(equations, unknowns) is { IsEmpty: false } numeric)
        {
            return new Outcome(numeric, SolutionStatus.Partial, SolutionMethod.NewtonIteration);
        }

        return new Outcome([], SolutionStatus.Unknown, SolutionMethod.None);
    }

    internal static T? Attempt<T>(Func<T?> method)
    {
        T? result;
        Derivation steps;
        using (var recording = Steps.Record())
        {
            try { result = method(); }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return default; }
            steps = recording.Steps;
        }
        if (result is not null)
        {
            foreach (var s in steps)
            {
                Steps.Add(s);
            }
        }

        return result;
    }

    // ---- one equation in one unknown --------------------------------------------------------------

    /// <summary>Whether the solver result lists all real solutions: $f$ is a polynomial or a quotient of polynomials in $x$.</summary>
    public static bool IsDecided(Expression equation, string variable)
    {
        using (Steps.Suppress())
        {
            return EquationSolver.AsFraction(equation, variable) is { } f && PolynomialSolver.Coefficients(f.Numerator.Simplify(), variable) is { } c
                && (c.Count == 0 || c.Keys.Max() <= 2 || c.Values.All(a => a is ConstantExpression));
        }
    }

    // ---- substitution -----------------------------------------------------------------------------

    private static ImmutableArray<SolutionPoint>? Substitute(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, bool equivalentOnly)
    {
        if (Eliminate([.. equations], [.. unknowns], equivalentOnly) is not { } found)
        {
            return null;
        }

        var points = found.Select(p => new SolutionPoint(unknowns, unknowns.Select(x => p.Values[x.Name]), p.IsExact));
        return equivalentOnly ? [.. points] : [.. points.Where(p => equations.All(f => IsZero(p.Substitute(f)) != false))];
    }

    private sealed record Partial(ImmutableDictionary<string, Expression> Values, bool IsExact);

    // null: no equation can be solved for an unknown (with equivalent steps only, if demanded)
    private static List<Partial>? Eliminate(List<Expression> equations, List<VariableExpression> unknowns, bool equivalentOnly)
    {
        var open = new List<Expression>();
        foreach (var f in equations)
        {
            var g = Quiet(f);
            // y(6 - y) - 6y + y^2 is 0, although it contains y
            if (g is AddExpression or SubtractExpression
                && new MultivariatePolynomialRing([.. g.GetVariables()]).TryFromExpression(g) is { IsConstant: true } same)
            {
                g = same.ToExpression();
            }

            if (unknowns.Any(x => Contains(g, x))) { open.Add(g); continue; }
            switch (IsZero(g))
            {
                case true: break;
                case false:
                    Steps.Add("Contradiction: this is never zero", g, "contradiction");
                    return [];
                default: return null;   // a condition on the parameters
            }
        }
        if (open.Count == 0)
        {
            return [new Partial(unknowns.ToImmutableDictionary(x => x.Name, x => (Expression)x), true)];
        }

        // x occurs linearly with a non-zero constant factor: x = g is equivalent to the equation
        foreach (var f in open)
        {
            foreach (var x in unknowns)
            {
                if (Contains(f, x) && Coefficients(f, x) is { } c && c.Count > 0 && c.Keys.Max() == 1
                    && c[1] is ConstantExpression { Value.IsZero: false } a)
                {
                    var value = Expand(-(c.GetValueOrDefault(0) ?? Expression.Constant(Rational.Zero)) / a);
                    return Continue(open, f, unknowns, x, [(value, true)], equivalentOnly);
                }
            }
        }

        // an equation in one unknown whose real solutions are all known
        foreach (var f in open)
        {
            if (unknowns.Where(x => Contains(f, x)).Take(2).ToList() is [var x] && IsDecided(f, x.Name) && f.GetVariables().Count == 1)
            {
                var r = new EquationSolver().Solve(f, x.Name);
                if (r.Method == SolutionMethod.Identity)
                {
                    return null;
                }

                return Continue(open, f, unknowns, x, [.. r.Solutions.Where(s => IsReal(s, f)).Select(s => (s, r.IsExact))], equivalentOnly);
            }
        }

        if (equivalentOnly)
        {
            return null;
        }

        // any equation that can be solved for an unknown; branches can be lost (a zero factor, a period of the sine)
        foreach (var f in open.OrderBy(f => unknowns.Count(x => Contains(f, x))))
        {
            foreach (var x in unknowns.Where(x => Contains(f, x)))
            {
                using var recording = Steps.Record();
                var r = new EquationSolver().Solve(f, x.Name);
                if (r.Solutions.IsEmpty || r.Solutions.Any(s => Contains(s, x)))
                {
                    continue;
                }

                recording.Dispose();
                foreach (var s in recording.Steps)
                {
                    Steps.Add(s);
                }

                if (Continue(open, f, unknowns, x, [.. r.Solutions.Where(s => IsReal(s, f)).Select(s => (s, r.IsExact))], equivalentOnly) is { Count: > 0 } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static List<Partial>? Continue(List<Expression> open, Expression used, List<VariableExpression> unknowns, VariableExpression x,
        List<(Expression Value, bool IsExact)> values, bool equivalentOnly)
    {
        var result = new List<Partial>();
        var rest = unknowns.Where(u => u.Symbol != x.Symbol).ToList();
        foreach (var (value, isExact) in values)
        {
            Steps.Add($"Solve {used} = 0 for {x} and substitute {x} {(isExact ? "=" : "≈")} {value}", value, "substitution");
            // an approximation cannot decide whether another equation holds exactly
            if (!isExact && open.Count > 1 && open.Any(f => !ReferenceEquals(f, used) && Contains(f, x) && !rest.Any(u => Contains(f, u))))
            {
                return null;
            }

            var others = open.Where(f => !ReferenceEquals(f, used)).Select(f => f.Substitute(x.Name, value)).ToList();
            if (Eliminate(others, rest, equivalentOnly) is not { } tails)
            {
                if (equivalentOnly)
                {
                    return null;
                }

                continue;
            }
            foreach (var t in tails)
            {
                var own = value;
                foreach (var u in rest)
                {
                    if (!t.Values[u.Name].Equals(u))
                    {
                        own = own.Substitute(u.Name, t.Values[u.Name]);
                    }
                }

                result.Add(new Partial(t.Values.SetItem(x.Name, Expand(own)), t.IsExact && isExact));
            }
        }
        return result;
    }

    private static Dictionary<int, Expression>? Coefficients(Expression f, VariableExpression x)
    {
        using (Steps.Suppress())
        {
            return PolynomialSolver.Coefficients(f, x.Name);
        }
    }

    // 10 - y instead of -(y - 10): constant first, then the other terms, if the value is linear with rational numbers
    internal static Expression Expand(Expression e)
    {
        using (Steps.Suppress())
        {
            var result = e.Simplify();
            var variables = result.GetSymbols().Select(s => new VariableExpression(s)).ToList();
            if (variables.Count == 0)
            {
                return result;
            }

            var rest = result;
            Expression? sum = null;
            foreach (var v in variables)
            {
                if (PolynomialSolver.Coefficients(rest, v.Name) is not { Count: > 0 } c || c.Keys.Max() != 1 || c[1] is not ConstantExpression { Value: var a })
                {
                    return result;
                }

                var term = Rational.Abs(a) == Rational.One ? v : Expression.Constant(Rational.Abs(a)) * v;
                rest = (c.GetValueOrDefault(0) ?? Expression.Constant(Rational.Zero)).Simplify();
                sum = sum is null ? (a.IsNegative ? -term : term) : a.IsNegative ? sum - term : sum + term;
            }
            if (rest is not ConstantExpression { Value: var constant })
            {
                return result;
            }

            if (constant.IsZero)
            {
                return sum!;
            }

            return variables.Count == 1 && sum is NegateExpression n ? rest - n.Operand
                : constant.IsNegative ? sum! - Expression.Constant(-constant) : sum! + rest;
        }
    }

    private static Expression Quiet(Expression e)
    {
        using (Steps.Suppress())
        {
            return e.Simplify();
        }
    }

    private static bool Contains(Expression e, VariableExpression x) => e.GetVariables().Contains(x.Name);

    /// <summary>Whether the solution of the equation is real; the solvers write the imaginary unit as a symbol that the equation does not have.</summary>
    internal static bool IsReal(Expression value, Expression equation)
    {
        var variables = value.GetVariables();
        // k counts the periods of trigonometric equations
        if (!variables.IsEmpty)
        {
            return variables.All(v => v == FunctionInversion.PeriodParameter || equation.GetVariables().Contains(v));
        }

        try { value.Evaluate(20); return true; }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return false; }
    }

    // null if the expression contains variables or has no real value
    private static bool? IsZero(Expression e)
    {
        if (e.IsZero)
        {
            return true;
        }

        if (e is ConstantExpression)
        {
            return false;
        }

        if (!e.GetVariables().IsEmpty)
        {
            return null;
        }

        try { return Rational.Abs(e.Evaluate(60)) < new Rational(1, BigInteger.Pow(10, 30)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
    }

    // ---- numerics ---------------------------------------------------------------------------------

    private const int Digits = 30;
    private const int Cube = 25;

    /// <summary>
    /// Newton's method (Gauss-Newton with Levenberg-Marquardt damping if there are more equations than unknowns) from a fixed
    /// set of starting points, refined to 30 digits. A point is accepted only if the Newton step itself vanishes there, so a
    /// function that merely tends to 0 at infinity gives no false solution. A nearby simple fraction that satisfies all
    /// equations exactly replaces the approximation.
    /// </summary>
    public static ImmutableArray<SolutionPoint> Numerically(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns)
    {
        int n = unknowns.Count, m = equations.Count;
        if (m < n || equations.Any(f => f.GetVariables().Any(v => unknowns.All(x => x.Name != v))))
        {
            return [];
        }

        var names = unknowns.Select(x => x.Name).ToArray();
        var coarse = equations.Select(f => f.Compile(EvaluationContext.Empty.WithDigits(18), names)).ToArray();
        var fine = equations.Select(f => f.Compile(EvaluationContext.Empty.WithDigits(2 * Digits), names)).ToArray();

        var found = new List<SolutionPoint>();
        var seen = new List<double[]>();
        using (Steps.Suppress())
        {
            foreach (var start in Starts(unknowns))
            {
                WorkBudget.Current?.Charge(SearchStage.Search, 100L * n);
                if (Search(coarse, start) is not { } x || seen.Any(s => Near(s, x)))
                {
                    continue;
                }

                if (Refine(fine, x) is not { } refined)
                {
                    continue;
                }

                seen.Add(x);
                var simple = refined.Select(v => Rational.FromDouble(v.ToDouble(), 1e-10)).ToArray();
                var exact = new SolutionPoint(unknowns, simple.Select(v => (Expression)Expression.Constant(v)));
                found.Add(equations.All(f => exact.Substitute(f).IsZero) ? exact
                    : new SolutionPoint(unknowns, refined.Select(v => (Expression)Expression.Constant(v)), isExact: false));
            }
        }
        // square systems: the Krawczyk test proves solutions in a cube that Newton's method missed, and may prove the list complete there
        bool complete = false;
        if (m == n && n <= 3)
        {
            CertifiedPointSet proof;
            using (Steps.Suppress())
            {
                proof = CertifiedSystems.Find([.. equations], [.. unknowns], -Cube, Cube, 4000);
            }

            foreach (var p in proof.Points)
            {
                var x = p.Value.Select(v => v.ToDouble()).ToArray();
                if (seen.Any(s => Near(s, x)) || unknowns.Where((u, i) => p.Value[i].IsNegative && Assumptions.IsNonNegative(u)).Any())
                {
                    continue;
                }

                seen.Add(x);
                found.Add(p.IsExact ? new SolutionPoint(unknowns, p.Value.Select(v => (Expression)Expression.Constant(v)))
                    : new SolutionPoint(unknowns, (Refine(fine, x) is { } refined ? refined.AsEnumerable() : p.Value).Select(v => (Expression)Expression.Constant(v)), isExact: false));
            }
            complete = proof.IsComplete;
        }
        if (complete)
        {
            Steps.Add($"No exact method applies: Newton's method and the Krawczyk test find {found.Count} solution(s); interval arithmetic proves that there are no others in [-{Cube}, {Cube}]^{n}", rule: "numerical");
        }
        else if (found.Count > 0)
        {
            Steps.Add($"No exact method applies: Newton's method from several starting points finds {found.Count} solution(s); others may exist", rule: "numerical");
        }

        return [.. found.OrderBy(p => p.Values[0].Evaluate(20))];
    }

    private static bool Near(double[] a, double[] b)
    {
        for (int i = 0; i < a.Length; i++)
        {
            if (Math.Abs(a[i] - b[i]) > 1e-6 * (1 + Math.Abs(a[i])))
            {
                return false;
            }
        }

        return true;
    }

    // the points ±1, ±1/2, ... of a Kronecker sequence, at the scales 1, 5 and 25
    private static IEnumerable<double[]> Starts(IReadOnlyList<VariableExpression> unknowns)
    {
        int n = unknowns.Count;
        var positive = unknowns.Select(x => Assumptions.IsNonNegative(x)).ToArray();
        double root = 2;                                        // the real root of t^(n+1) = t + 1 gives well spread points
        for (int i = 0; i < 50; i++)
        {
            root = Math.Pow(1 + root, 1.0 / (n + 1));
        }

        foreach (double scale in (double[])[1, 5, 25])
        {
            for (int k = 1; k <= 16; k++)
            {
                var p = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double t = k * Math.Pow(root, -(i + 1)) % 1;
                    p[i] = scale * (positive[i] ? t + 0.01 : 2 * t - 1);
                }
                yield return p;
            }
        }
    }

    private static double[]? Values(CompiledExpression[] f, double[] x)
    {
        var arguments = x.Select(v => Rational.FromDouble(v)).ToArray();
        var r = new double[f.Length];
        try
        {
            for (int i = 0; i < f.Length; i++)
            {
                if (!double.IsFinite(r[i] = f[i].Invoke(arguments).ToDouble()))
                {
                    return null;
                }
            }

            return r;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
    }

    private static double[]? Search(CompiledExpression[] f, double[] x)
    {
        int n = x.Length;
        if (Values(f, x) is not { } r)
        {
            return null;
        }

        double damping = 1e-3, error = r.Sum(v => v * v);
        for (int iteration = 0; iteration < 60; iteration++)
        {
            var j = new double[f.Length, n];
            for (int k = 0; k < n; k++)
            {
                double h = 1e-6 * (1 + Math.Abs(x[k]));
                var (up, down) = ((double[])x.Clone(), (double[])x.Clone());
                up[k] += h;
                down[k] -= h;
                if (Values(f, up) is not { } a || Values(f, down) is not { } b)
                {
                    return null;
                }

                for (int i = 0; i < f.Length; i++)
                {
                    j[i, k] = (a[i] - b[i]) / (2 * h);
                }
            }
            bool improved = false;
            for (int attempt = 0; attempt < 12 && !improved; attempt++)
            {
                if (NormalStep(j, r, damping) is not { } step)
                {
                    return null;
                }

                var next = x.Zip(step, (v, s) => v - s).ToArray();
                if (next.Any(v => !(Math.Abs(v) < 1e6)))
                {
                    return null;
                }

                bool tiny = Enumerable.Range(0, n).All(i => Math.Abs(step[i]) <= 1e-11 * (1 + Math.Abs(x[i])));
                if (tiny)
                {
                    return Math.Sqrt(error) < 1e-8 ? x : null;
                }

                if (Values(f, next) is { } q && q.Sum(v => v * v) is var e && e < error)
                {
                    (x, r, error, improved) = (next, q, e, true);
                    damping = Math.Max(damping / 10, 1e-14);
                    if (error == 0)
                    {
                        return x;
                    }
                }
                else
                {
                    damping *= 8;
                }
            }
            if (!improved)
            {
                return Math.Sqrt(error) < 1e-8 ? x : null;
            }
        }
        return null;
    }

    // (J^T J + damping D) s = J^T r
    private static double[]? NormalStep(double[,] j, double[] r, double damping)
    {
        int n = j.GetLength(1);
        var a = new double[n, n];
        var b = new double[n];
        for (int p = 0; p < n; p++)
        {
            for (int i = 0; i < r.Length; i++)
            {
                b[p] += j[i, p] * r[i];
                for (int q = 0; q < n; q++)
                {
                    a[p, q] += j[i, p] * j[i, q];
                }
            }
            a[p, p] += damping * (a[p, p] + 1e-12);
        }
        return Algebra.FieldMath.Solve<double, Algebra.FieldOf<double>>(a, b);
    }

    // Newton with rational arithmetic; the difference quotient is accurate enough that every step gains many digits
    private static Rational[]? Refine(CompiledExpression[] f, double[] start)
    {
        int n = start.Length;
        var x = start.Select(v => Rational.FromDouble(v)).ToArray();
        var h = new Rational(1, BigInteger.Pow(10, Digits / 2));
        var tolerance = new Rational(1, BigInteger.Pow(10, Digits));
        try
        {
            for (int iteration = 0; iteration < 8; iteration++)
            {
                var r = f.Select(g => g.Invoke(x)).ToArray();
                var j = new Rational[f.Length, n];
                for (int k = 0; k < n; k++)
                {
                    var (up, down) = ((Rational[])x.Clone(), (Rational[])x.Clone());
                    up[k] += h;
                    down[k] -= h;
                    for (int i = 0; i < f.Length; i++)
                    {
                        j[i, k] = (f[i].Invoke(up) - f[i].Invoke(down)) / (2 * h);
                    }
                }
                var a = new Rational[n, n];
                var b = new Rational[n];
                for (int p = 0; p < n; p++)
                {
                    for (int i = 0; i < f.Length; i++)
                    {
                        b[p] += j[i, p] * r[i];
                        for (int q = 0; q < n; q++)
                        {
                            a[p, q] += j[i, p] * j[i, q];
                        }
                    }
                }

                if (Algebra.FieldMath.Solve<Rational, Algebra.FieldOf<Rational>>(a, b) is not { } step)
                {
                    return null;
                }

                for (int i = 0; i < n; i++)
                {
                    x[i] = Round(x[i] - step[i]);
                }

                if (step.All(s => Rational.Abs(s) < tolerance))
                {
                    return f.All(g => Rational.Abs(g.Invoke(x)) < new Rational(1, BigInteger.Pow(10, Digits / 2))) ? [.. x.Select(v => Round(v, Digits))] : null;
                }
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        return null;
    }

    private static Rational Round(Rational v, int digits = 2 * Digits) => RationalMath.Round(v, digits);
}
