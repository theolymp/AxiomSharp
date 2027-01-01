using System.Collections.Immutable;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Adds systems of differential equations of first order to <see cref="Solver"/>. The right-hand sides are a function of the time and
/// the unknown functions: <c>Solver.DifferentialSystem((t, x, y) => [y, -x])</c> for two, <c>(t, x, y, z) => [...]</c> for three and
/// <c>Solver.DifferentialSystem(4, (t, u) => [...])</c> for any number. The result is a <see cref="DifferentialSystemSolution"/>.
/// </summary>
public static class DifferentialSystemSolver
{
    extension(Solver)
    {
        /// <summary>
        /// Solves $x' = f(t, x, y),\ y' = g(t, x, y)$, given by the right-hand sides: <c>Solver.DifferentialSystem((t, x, y) => [y, -x])</c>.
        /// </summary>
        public static DifferentialSystemSolution DifferentialSystem(Func<Expression, Expression, Expression, Expression[]> rightHandSides)
            => Solve(["x", "y"], (t, u) => rightHandSides(t, u[0], u[1]));

        /// <summary>Solves a system for three functions $x, y, z$, given by the right-hand sides of $x', y', z'$.</summary>
        public static DifferentialSystemSolution DifferentialSystem(Func<Expression, Expression, Expression, Expression, Expression[]> rightHandSides)
            => Solve(["x", "y", "z"], (t, u) => rightHandSides(t, u[0], u[1], u[2]));

        /// <summary>Solves a system for any number of functions $u_0, u_1, \dots$: <c>Solver.DifferentialSystem(4, (t, u) => [u[1], u[2], u[3], u[0]])</c>.</summary>
        public static DifferentialSystemSolution DifferentialSystem(int functions, Func<Expression, IReadOnlyList<Expression>, Expression[]> rightHandSides)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(functions, 1);
            return Solve([.. Enumerable.Range(0, functions).Select(i => $"u{i}")], rightHandSides);
        }
    }

    private static DifferentialSystemSolution Solve(string[] names, Func<Expression, IReadOnlyList<Expression>, Expression[]> rightHandSides)
    {
        ArgumentNullException.ThrowIfNull(rightHandSides);
        var (f, v) = DifferentialSolver.Apart(["t", .. names], w => rightHandSides(w[0], w[1..]));
        var (t, u) = (v[0], v[1..]);
        if (f.Length != u.Length)
        {
            throw new ArgumentException($"{u.Length} functions need {u.Length} right-hand sides, not {f.Length}.", nameof(rightHandSides));
        }

        if (f.SelectMany(e => e.GetVariables()).FirstOrDefault(OdeSolver.IsConstantName) is { } clash)
        {
            throw new ArgumentException($"The name {clash} is reserved for the constants of integration.", nameof(rightHandSides));
        }

        UnitCalculus.Check(t, u, f);
        var system = new DifferentialSystemSolution { RightHandSides = [.. f], T = t, U = [.. u] };
        return system.Closed(Rational.Zero, [.. Enumerable.Range(1, u.Length).Select(i => (Expression)Expression.Symbol($"C{i}"))]) ?? system;
    }
}

/// <summary>The solution of a system of differential equations of first order by <c>Solver.DifferentialSystem</c>.</summary>
public sealed record DifferentialSystemSolution
{
    /// <summary>The right-hand sides of $u_i' = f_i(t, u)$.</summary>
    public required ImmutableArray<Expression> RightHandSides { get; init; }

    /// <summary>The variable $t$ in the solutions. It is called <c>t_(2)</c> if the system contains another symbol <c>t</c> as a letter.</summary>
    public VariableExpression Variable => T;

    internal VariableExpression T { get; init; } = null!;
    internal ImmutableArray<VariableExpression> U { get; init; }
    internal (Rational T0, ImmutableArray<Rational> Values)? Start { get; init; }

    /// <summary>The solution functions of $t$, or empty if there is no closed form. The constants <c>C1</c>, <c>C2</c>, … are the values at $t = 0$.</summary>
    public ImmutableArray<Expression> Functions { get; init; } = [];

    /// <summary>What the parameters of the system must satisfy for this solution; empty without parameters.</summary>
    public ImmutableArray<Requirement> Requirements { get; init; } = [];

    /// <summary>The different solutions if their form depends on the parameters, each with its <see cref="Requirements"/>; otherwise empty.</summary>
    public ImmutableArray<DifferentialSystemSolution> Cases { get; init; } = [];

    // the point and the values given to At
    private (Expression T0, ImmutableArray<Expression> Values)? Given { get; init; }

    /// <summary>The name of the method.</summary>
    public DifferentialMethod Method { get; init; }

    /// <summary>The method as readable text.</summary>
    public string Description { get => _description ?? "No method found a solution"; init => _description = value; }

    private readonly string? _description;

    /// <summary><see cref="SolutionStatus.Complete"/> if there is a closed form (it contains all solutions), otherwise <see cref="SolutionStatus.Unknown"/>.</summary>
    public SolutionStatus Status => Functions.IsEmpty && Cases.IsEmpty ? SolutionStatus.Unknown : SolutionStatus.Complete;

    /// <summary>The worked solution.</summary>
    public Derivation Steps { get; init; } = new();

    /// <summary>
    /// The solution with the given values at $t_0$: <c>Solver.DifferentialSystem((t, x, y) => [y, -x]).At(0, 1, 0)</c> is $\cos t, -\sin t$.
    /// Without a closed form the result is numerical: use <see cref="ValueAt"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Not one value per function.</exception>
    public DifferentialSystemSolution At(Expression t0, params Expression[] values)
    {
        if (values.Length != U.Length)
        {
            throw new ArgumentException($"{U.Length} functions need {U.Length} initial values.", nameof(values));
        }

        var given = this with { Functions = [], Cases = [], Requirements = [], Given = (t0, [.. values]) };
        return given.Closed(t0, values) ?? (t0.GetVariables().Count > 0 || values.Any(v => v.GetVariables().Count > 0) ? given with { Start = null }
            : given with { Start = (t0.Evaluate(30), [.. values.Select(v => v.Evaluate(30))]), Method = DifferentialMethod.DormandPrince, Description = "Dormand-Prince method" });
    }

    /// <summary>
    /// The system with values for its parameters: <c>Solver.DifferentialSystem((t, x, y) => [y, -k * x]).For(k.Is(4))</c>. It is solved again with the
    /// values inserted, so this also works where the general formula does not hold. Initial values from <see cref="At"/> are kept.
    /// </summary>
    public DifferentialSystemSolution For(params Binding[] parameters)
    {
        if (parameters.FirstOrDefault(b => b.Name == T.Name || OdeSolver.IsConstantName(b.Name) || U.Any(u => u.Name == b.Name)) is { Name: not null } wrong)
        {
            throw new ArgumentException($"{wrong.Name} is not a parameter of the system.", nameof(parameters));
        }

        Expression Put(Expression e) => parameters.Aggregate(e, (f, b) => f.Substitute(b.Name, Expression.Constant(b.Value)));
        var system = new DifferentialSystemSolution { RightHandSides = [.. RightHandSides.Select(Put)], T = T, U = U };
        return Given is { } g ? system.At(Put(g.T0), [.. g.Values.Select(Put)])
            : system.Closed(Rational.Zero, [.. Enumerable.Range(1, U.Length).Select(i => (Expression)Expression.Symbol($"C{i}"))]) ?? system;
    }

    // (D - A) u = b gives P(D) u = adj(D - A) b with the characteristic polynomial P: one equation of order n for every function
    private DifferentialSystemSolution? WithParameters(Expression[,] a, Expression[] b, Expression t0, Expression[] values)
    {
        int n = U.Length;
        Expression zero = Expression.Constant(Rational.Zero), one = Expression.Constant(Rational.One);
        Expression Sum(IEnumerable<Expression> terms) => terms.Aggregate(zero, (s, e) => s + e);
        Expression[,] Times(Expression[,] p, Expression[,] q)
        {
            var r = new Expression[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    r[i, j] = OrdinaryDifferentialEquations.Normal(Sum(Enumerable.Range(0, n).Select(k => p[i, k] * q[k, j])));
                }
            }

            return r;
        }
        Expression[] Apply(Expression[,] p, Expression[] v) => [.. Enumerable.Range(0, n).Select(i => Sum(Enumerable.Range(0, n).Select(k => p[i, k] * v[k])).Tidy())];

        // polynomials know names only: the original symbols with their domains are put back at the end
        var own = RightHandSides.Concat(values).SelectMany(e => e.GetSymbols()).Select(s => new VariableExpression(s)).DistinctBy(v => v.Name)
            .Where(v => v.Name != T.Name && !OdeSolver.IsConstantName(v.Name)).ToArray();
        Expression Restore(Expression e) => own.Aggregate(e, (f, v) => f.Substitute(v.Name, v));
        var results = new DifferentialSolution[n];
        using (Core.Expressions.Steps.Suppress())
        {
            // Faddeev and LeVerrier: adj(D - A) = sum of B_k D^k, P = sum of c_k D^k
            var c = new Expression[n + 1];
            var adjoint = new Expression[n][,];
            c[n] = one;
            var m = new Expression[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    m[i, j] = i == j ? one : zero;
                }
            }

            for (int k = n - 1; k >= 0; k--)
            {
                adjoint[k] = m;
                var am = Times(a, m);
                c[k] = OrdinaryDifferentialEquations.Normal(-Sum(Enumerable.Range(0, n).Select(i => am[i, i])) / Expression.Constant(new Rational(n - k)));
                m = new Expression[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        m[i, j] = i == j ? OrdinaryDifferentialEquations.Normal(am[i, j] + c[k]) : am[i, j];
                    }
                }
            }
            var slopes = new Expression[n + 1][];                       // derivatives of b
            slopes[0] = b;
            for (int k = 1; k <= n; k++)
            {
                slopes[k] = [.. slopes[k - 1].Select(e => OdeSolver.Derivative(e, T, 1))];
            }
            // u, u', ... at s = 0 from u' = A u + b
            var start = new Expression[n][];
            start[0] = values;
            for (int k = 1; k < n; k++)
            {
                start[k] = [.. Apply(a, start[k - 1]).Zip(slopes[k - 1], (p, q) => (p + q.Substitute(T.Name, zero)).Tidy())];
            }

            var y = Enumerable.Range(0, n + 1).Select(k => Expression.Variable($"ode_y{k}")).ToArray();
            // the initial values may be the constants C1, C2, ...: other names until the end
            Expression Hide(Expression e) => e.GetVariables().Where(OdeSolver.IsConstantName).Aggregate(e, (f, name) => f.Substitute(name, Expression.Variable("ode_" + name)));
            Expression Show(Expression e) => e.GetVariables().Where(v => v.StartsWith("ode_C", StringComparison.Ordinal)).Aggregate(e, (f, name) => f.Substitute(name, Expression.Symbol(name[4..])));
            for (int i = 0; i < n; i++)
            {
                var right = Sum(Enumerable.Range(0, n).Select(k => Apply(adjoint[k], slopes[k])[i])).Tidy();
                var equation = Sum(Enumerable.Range(0, n + 1).Select(k => c[k] * y[k])) - right;
                int row = i;
                var r = new OdeSolver(Restore(equation), T, y).Solve();
                if (r.Status != SolutionStatus.Complete)
                {
                    return null;
                }

                r = r.At(zero, [.. start.Select(s => Hide(s[row]))]);
                results[i] = r with { Solutions = [.. r.Solutions.Select(Final)], Cases = [.. r.Cases.Select(q => q with { Solutions = [.. q.Solutions.Select(Final)] })] };
            }
            Expression Final(Expression e) => Restore(Show(e)).Substitute(T.Name, t0.IsZero ? T : T - t0);
        }
        DifferentialSystemSolution Join(IEnumerable<DifferentialSolution> parts) => this with
        {
            Functions = [.. parts.Select(p => p.Function)],
            Cases = [],
            Start = null,
            Method = DifferentialMethod.LinearSystemCharacteristicEquation,
            Description = "Linear system, characteristic equation",
            Requirements = [.. parts.SelectMany(p => p.Requirements).Select(r => r with { Condition = own.Aggregate(r.Condition, (q, v) => q.Substitute(v.Name, v)) }).DistinctBy(r => r.Condition)],
        };
        int count = results[0].Cases.Length;
        if (results.Any(r => r.Cases.Length != count))
        {
            return null;
        }

        var captured = Core.Expressions.Steps.Capture(() =>
        {
            Core.Expressions.Steps.Add("Every function satisfies the equation of order n that belongs to the characteristic polynomial of the matrix", rule: "elimination");
            var joined = count == 0 ? Join(results)
                : this with { Functions = [], Start = null, Method = DifferentialMethod.LinearSystemCharacteristicEquation, Description = "Linear system, characteristic equation", Cases = [.. Enumerable.Range(0, count).Select(k => Join(results.Select(r => r.Cases[k])))] };
            foreach (var one in count == 0 ? [joined] : joined.Cases)
            {
                for (int i = 0; i < n; i++)
                {
                    Core.Expressions.Steps.Add($"{U[i]}(t)" + (one.Requirements.IsEmpty ? "" : $" for {string.Join(", ", one.Requirements.Select(r => r.Condition))}"), one.Functions[i], "solution");
                }
            }

            return joined;
        });
        return captured.Value with { Steps = captured.Steps };
    }

    // u' = A u + b(t) with rational A: matrix exponential in s = t - t0, checked by substitution
    internal DifferentialSystemSolution? Closed(Expression t0, Expression[] values)
    {
        try
        {
            int n = U.Length;
            var a = new Expression[n, n];
            var b = RightHandSides.ToArray();
            using (Core.Expressions.Steps.Suppress())
            {
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        a[i, j] = RightHandSides[i].Differentiate(U[j].Name).Tidy();
                        if (a[i, j].DependsOn(T.Name) || U.Any(u => a[i, j].DependsOn(u.Name)))
                        {
                            return null;
                        }

                        b[i] = b[i].Substitute(U[j].Name, Expression.Constant(Rational.Zero));
                    }
                    b[i] = b[i].Substitute(T.Name, T + t0).Tidy();
                }
            }

            if (a.Cast<Expression>().Any(e => e is not ConstantExpression) || b.Any(e => e.GetVariables().Any(v => v != T.Name)))
            {
                return WithParameters(a, b, t0, values);
            }

            var captured = Core.Expressions.Steps.Capture(() =>
            {
                var x = b.All(e => e.IsZero) ? BoundaryValueProblems.SolveSystem(new Matrix(a), new Vector(values), T)
                    : BoundaryValueProblems.SolveSystem(new Matrix(a), new Vector(values), new Vector(b), T);
                var functions = Enumerable.Range(0, n).Select(i => x[i].Substitute(T.Name, T - t0).Tidy()).ToImmutableArray();
                for (int i = 0; i < n; i++)
                {
                    Core.Expressions.Steps.Add($"{U[i]}(t)", functions[i], "solution");
                }

                return functions;
            });
            if (captured.Value.Any(OdeSolver.HasIntegral))
            {
                return null;
            }

            for (int i = 0; i < n; i++)
            {
                var f = RightHandSides[i];
                for (int j = 0; j < n; j++)
                {
                    f = f.Substitute(U[j].Name, captured.Value[j]);
                }

                if (!OdeSolver.Vanishes(OdeSolver.Derivative(captured.Value[i], T, 1) - f))
                {
                    return null;
                }
            }
            return this with { Functions = captured.Value, Start = null, Steps = captured.Steps, Method = DifferentialMethod.LinearSystemMatrixExponential, Description = "Linear system, matrix exponential" };
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
    }

    /// <summary>
    /// The values of all functions at $t$: from the closed form, or numerically from the initial values of <see cref="At"/> with the
    /// adaptive Dormand-Prince method (relative tolerance $10^{-10}$ per step, double precision).
    /// </summary>
    /// <exception cref="InvalidOperationException">No initial values, or the numerical solution cannot be continued up to <paramref name="t"/>.</exception>
    public double[] ValueAt(Rational t)
    {
        CheckParameters();
        if (Start is { } start)
        {
            string[] names = [T.Name, .. U.Select(v => v.Name)];
            var f = RightHandSides.Select(e => e.Compile(EvaluationContext.Empty.WithDigits(18), names)).ToArray();
            return OdeSolver.DormandPrince((s, v) =>
            {
                Rational[] arguments = [Rational.FromDouble(s), .. v.Select(w => Rational.FromDouble(w))];
                return [.. f.Select(g => g.Invoke(arguments).ToDouble())];
            }, start.T0.ToDouble(), [.. start.Values.Select(v => v.ToDouble())], t.ToDouble());
        }
        CheckClosedForm();
        return [.. Functions.Select(e => e.Evaluate(T.Is(t)).ToDouble())];
    }

    /// <summary>
    /// The values of all functions at $t$ with an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>: from the closed form,
    /// or from the initial values of <see cref="At"/> by extrapolation of the modified midpoint rule (Gragg-Bulirsch-Stoer) in rational
    /// arithmetic. The values are computed twice with different precision and steps and are returned only if both agree.
    /// </summary>
    /// <exception cref="InvalidOperationException">No initial values, the solution cannot be continued up to <paramref name="t"/>, or
    /// the accuracy cannot be confirmed.</exception>
    public Rational[] ValueAt(Rational t, int digits)
    {
        HighPrecisionOde.CheckDigits(digits);
        CheckParameters();
        if (Start is { } start)
        {
            string[] names = [T.Name, .. U.Select(v => v.Name)];
            var given = Given;
            return HighPrecisionOde.Integrate(
                work =>
                {
                    var f = RightHandSides.Select(e => e.Compile(EvaluationContext.Empty.WithDigits(work), names)).ToArray();
                    return (s, v) =>
                    {
                        Rational[] arguments = [s, .. v];
                        return [.. f.Select(g => g.Invoke(arguments))];
                    };
                },
                work => given is { } g
                    ? (g.T0.Evaluate(work), [.. g.Values.Select(v => v.Evaluate(work))])
                    : (start.T0, [.. start.Values]),
                t, digits);
        }

        CheckClosedForm();
        return HighPrecisionOde.Certified((work, _) =>
        {
            var context = EvaluationContext.Of(T.Is(t)).WithDigits(work);
            return [.. Functions.Select(e => e.Evaluate(context))];
        }, digits);
    }

    private void CheckParameters()
    {
        var used = RightHandSides.SelectMany(e => e.GetVariables()).Concat(Functions.SelectMany(e => e.GetVariables())).ToHashSet();
        if (used.FirstOrDefault(v => v != T.Name && !OdeSolver.IsConstantName(v) && U.All(u => u.Name != v)) is { } free)
        {
            throw new InvalidOperationException($"The parameter {free} is free: give it a value with For(...).");
        }
    }

    private void CheckClosedForm()
    {
        if (Functions.IsEmpty || Functions.Any(e => e.GetVariables().Any(OdeSolver.IsConstantName)))
        {
            throw new InvalidOperationException("Give initial values with At(...).");
        }
    }

    /// <summary><c>x = ...; y = ...</c></summary>
    public override string ToString() => Cases.Length > 0 ? string.Join("\n", Cases.Select(c => c.ToString())) : !Functions.IsEmpty ? string.Join("; ", Functions.Select((f, i) => $"{U[i]} = {f}")) + (Requirements.IsEmpty ? "" : $" for {string.Join(", ", Requirements.Select(r => r.Condition))}")
        : Start is not null ? "numerical solution (ValueAt)" : "no solution found";
}
