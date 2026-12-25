using System.Collections.Immutable;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Adds ordinary differential equations to <see cref="Solver"/>: the type is recognised and the method chosen.
/// The equation is written as a function that must vanish: <c>Solver.Differential((x, y, dy) => dy + y - x)</c> is $y' + y = x$,
/// <c>Solver.Differential((x, y, dy, d2y) => d2y + y)</c> is $y'' + y = 0$. Every closed form is checked by substitution into the equation.
/// <c>Solver.Differential(3, (x, y) => y[3] - y[0])</c> takes any order. The result is a <see cref="DifferentialSolution"/>.
/// </summary>
public static class DifferentialSolver
{
    /// <summary>
    /// Builds the equations with variables of the given names. If a letter of the equations is another symbol with such a name, the variable gets the name <c>x_(2)</c>, so that
    /// the two stay apart in everything that goes by name.
    /// </summary>
    internal static (Expression[] Equations, VariableExpression[] Variables) Apart(string[] names, Func<VariableExpression[], Expression[]> build)
    {
        var v = names.Select(n => Expression.Variable(n)).ToArray();
        var f = build(v);
        for (int round = 0; ; round++)
        {
            var letters = f.SelectMany(e => e.GetSymbols()).Distinct().Where(s => v.All(u => u.Symbol != s)).ToList();
            if (letters.GroupBy(s => s.ToString()).FirstOrDefault(g => g.Count() > 1) is { } twice)
            {
                throw new ArgumentException($"The equation contains {twice.Count()} different letters with the name {twice.Key}; rename one of them.");
            }

            var taken = letters.Select(s => s.ToString()).ToHashSet(StringComparer.Ordinal);
            if (!v.Any(u => taken.Contains(u.Name)))
            {
                return (f, v);
            }

            if (round > 0)
            {
                throw new ArgumentException("The equation contains letters with the names of its variables.");
            }

            v = [.. names.Select(n =>
            {
                string name = n;
                for (int k = 2; taken.Contains(name); k++) { name = $"{n}_({k})"; } return Expression.Variable(name);
            })];
            f = build(v);
        }
    }

    extension(Solver)
    {
        /// <summary>Solves the first-order equation $F(x, y, y') = 0$.</summary>
        public static DifferentialSolution Differential(Func<Expression, Expression, Expression, Expression> equation)
            => Solver.Differential(1, (x, y) => equation(x, y[0], y[1]));

        /// <summary>Solves the second-order equation $F(x, y, y', y'') = 0$.</summary>
        public static DifferentialSolution Differential(Func<Expression, Expression, Expression, Expression, Expression> equation)
            => Solver.Differential(2, (x, y) => equation(x, y[0], y[1], y[2]));

        /// <summary>Solves an equation of any order: <c>y[k]</c> is the $k$-th derivative, <c>Solver.Differential(3, (x, y) => y[3] - y[0])</c> is $y''' = y$.</summary>
        public static DifferentialSolution Differential(int order, Func<Expression, IReadOnlyList<Expression>, Expression> equation)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
            ArgumentNullException.ThrowIfNull(equation);
            var (f, v) = Apart(["x", .. Enumerable.Range(0, order + 1).Select(k => k switch { 0 => "y", 1 => "dy", _ => $"d{k}y" })], u => [equation(u[0], u[1..])]);
            return Solve(f[0], v[0], v[1..]);
        }
    }

    private static DifferentialSolution Solve(Expression f, VariableExpression x, VariableExpression[] y)
    {
        UnitCalculus.Check(f, x, y);
        var captured = Steps.Capture(() =>
        {
            Steps.Add("Equation F = 0", f, "given");
            return new OdeSolver(f, x, y).Solve();
        });
        return captured.Value with { Steps = captured.Steps };
    }
}

/// <summary>The solution of an ordinary differential equation by <see cref="DifferentialSolver"/>.</summary>
public sealed record DifferentialSolution
{
    /// <summary>The equation $F(x, y, y', \dots) = 0$ with the derivatives as variables <c>dy</c>, <c>d2y</c>, ….</summary>
    public required Expression Equation { get; init; }

    /// <summary>The variable $x$ in the solutions. It is called <c>x_(2)</c> if the equation contains another symbol <c>x</c> as a letter.</summary>
    public VariableExpression Variable => X;

    internal VariableExpression X { get; init; } = null!;
    internal ImmutableArray<VariableExpression> Y { get; init; }
    internal (Rational X0, ImmutableArray<Rational> Values)? Start { get; init; }

    // the unrounded initial values behind Start, evaluated anew for more digits
    private (Expression X0, ImmutableArray<Expression> Values)? Exactly { get; init; }

    /// <summary>The order of the equation.</summary>
    public int Order => Y.Length - 1;

    /// <summary>The explicit solutions $y(x)$; several if solving for $y$ gives several branches.</summary>
    public ImmutableArray<Expression> Solutions { get; init; } = [];

    /// <summary>The implicit solution $G(x, y) - C$, which is zero on every solution curve, if the method gives one.</summary>
    public Expression? Implicit { get; init; }

    /// <summary>Constant solutions that are lost when the equation is divided by a function of $y$.</summary>
    public ImmutableArray<Expression> ConstantSolutions { get; init; } = [];

    /// <summary>
    /// What the parameters must satisfy for this solution: $y'' + \omega^2 y = 0$ needs $\omega \ne 0$ for
    /// $C_1\cos\omega x + C_2\sin\omega x$. Empty without parameters.
    /// </summary>
    public ImmutableArray<Requirement> Requirements { get; init; } = [];

    /// <summary>
    /// The different solutions if their form depends on the parameters, each with its <see cref="Requirements"/>:
    /// $y'' + k y = 0$ has the cases $k &gt; 0$, $k &lt; 0$ and $k = 0$. <see cref="For"/> picks one. Otherwise empty.
    /// </summary>
    public ImmutableArray<DifferentialSolution> Cases { get; init; } = [];

    /// <summary>The name of the method.</summary>
    public string Method { get; init; } = "No method found a solution";

    /// <summary>
    /// <see cref="SolutionStatus.Complete"/> for linear equations: the family contains all solutions.
    /// <see cref="SolutionStatus.Partial"/> for other closed forms, <see cref="SolutionStatus.Unknown"/> if there is none.
    /// </summary>
    public SolutionStatus Status { get; init; } = SolutionStatus.Unknown;

    /// <summary>The worked solution.</summary>
    public Derivation Steps { get; init; } = new();

    /// <summary>The only explicit solution $y(x)$; throws if there is none or more than one.</summary>
    public Expression Function => Solutions.Length == 1 ? Solutions[0]
        : throw new InvalidOperationException(Cases.Length > 0 ? "The form depends on the parameters: use Cases, or give values with For(...)."
            : Solutions.Length == 0 ? "There is no explicit solution; see Implicit, or use At(...) and ValueAt." : "There are several branches: use Solutions.");

    /// <summary>The integration constants that are still free.</summary>
    public ImmutableArray<VariableExpression> Constants => [.. Solutions.Concat(Cases.SelectMany(c => c.Solutions)).Concat(Implicit is null ? [] : [Implicit]).SelectMany(e => e.GetSymbols())
        .Select(s => new VariableExpression(s)).Where(v => OdeSolver.IsConstantName(v.Name)).DistinctBy(v => v.Name).OrderBy(v => v.Name, StringComparer.Ordinal)];

    /// <summary>
    /// The solution with $y(x_0), y'(x_0), \dots$ given: <c>Solver.Differential((x, y, dy, d2y) => d2y + y).At(0, 1, 0)</c> is $\cos x$.
    /// Without a closed form the result is numerical: use <see cref="ValueAt"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Not one value per order.</exception>
    /// <exception cref="InvalidOperationException">No solution of the family has these values.</exception>
    public DifferentialSolution At(Expression x0, params Expression[] values)
    {
        if (values.Length != Order)
        {
            throw new ArgumentException($"An equation of order {Order} needs {Order} initial value(s).", nameof(values));
        }

        if (Status == SolutionStatus.Unknown)
        {
            return this with { Start = (x0.Evaluate(30), [.. values.Select(v => v.Evaluate(30))]), Method = "Dormand-Prince method", Exactly = (x0, [.. values]) };
        }

        return Fix(values.Select((v, k) => (x0, k, v)).ToList());
    }

    /// <summary>The solution through the given points (boundary values): <c>.Through((0, 0), (1, 1))</c>.</summary>
    /// <exception cref="InvalidOperationException">No closed form, or no solution of the family passes through the points.</exception>
    public DifferentialSolution Through(params (Expression X, Expression Y)[] points)
        => Status == SolutionStatus.Unknown ? throw new InvalidOperationException("Boundary values need a closed form.")
            : Fix(points.Select(p => (p.X, 0, p.Y)).ToList());

    /// <summary>
    /// The solution for given values of the parameters: <c>Solver.Differential((x, y, dy, d2y) => m * d2y + k * y).For(m.Is(1), k.Is(4))</c>.
    /// Of several <see cref="Cases"/> the matching one is chosen; cases that other parameters still decide remain.
    /// </summary>
    /// <exception cref="InvalidOperationException">The values violate the <see cref="Requirements"/>.</exception>
    public DifferentialSolution For(params Binding[] parameters)
    {
        if (parameters.FirstOrDefault(b => b.Name == X.Name || OdeSolver.IsConstantName(b.Name) || Y.Any(d => d.Name == b.Name)) is { Name: not null } wrong)
        {
            throw new ArgumentException($"{wrong.Name} is not a parameter of the equation.", nameof(parameters));
        }

        Expression Put(Expression e) => parameters.Aggregate(e, (f, b) => f.Substitute(b.Name, Expression.Constant(b.Value)));
        var matching = new List<DifferentialSolution>();
        foreach (var c in Cases.Length > 0 ? Cases : [this])
        {
            var open = c.Requirements.Select(r => r with { Condition = parameters.Aggregate(r.Condition, (q, b) => q.Substitute(b.Name, Expression.Constant(b.Value))).Simplify() })
                .Where(r => r.Condition is not Condition.Constant { Value: true }).ToImmutableArray();
            if (open.Any(r => r.Condition is Condition.Constant))
            {
                continue;
            }

            matching.Add(c with
            {
                Equation = Put(c.Equation),
                Requirements = open,
                Solutions = [.. c.Solutions.Select(s => Put(s).Tidy())],
                Implicit = c.Implicit is { } g ? Put(g).Tidy() : null,
                ConstantSolutions = [.. c.ConstantSolutions.Select(s => Put(s).Tidy())],
            });
        }
        return matching switch
        {
            [] => throw new InvalidOperationException($"The solution does not hold for these values ({string.Join("; ", (Cases.Length > 0 ? Cases : [this]).SelectMany(c => c.Requirements).Distinct())}): solve the equation with the values inserted."),
            [var one] => one,
            _ => this with { Equation = Put(Equation), Cases = [.. matching] },
        };
    }

    private DifferentialSolution Fix(List<(Expression X, int K, Expression Value)> conditions)
    {
        if (Cases.Length > 0)
        {
            var fixedCases = new List<DifferentialSolution>();
            foreach (var c in Cases)
            {
                try { fixedCases.Add(c.Fix(conditions)); }
                catch (InvalidOperationException) { }
            }

            return fixedCases.Count == 0 ? throw new InvalidOperationException("No solution of the family satisfies the conditions.")
                : this with { Cases = [.. fixedCases] };
        }
        var captured = Core.Expressions.Steps.Capture(() =>
        {
            foreach (var s in Steps)
            {
                Core.Expressions.Steps.Add(s);
            }

            var found = new List<Expression>();
            foreach (var f in Solutions)
            {
                if ((HasParameters(f, conditions) ? Cramer(f, conditions) ?? Particular(f, conditions) : Particular(f, conditions) ?? Cramer(f, conditions)) is { } p && !found.Contains(p))
                {
                    found.Add(p);
                }
            }

            foreach (var c in ConstantSolutions)
            {
                if (found.Count == 0 && conditions.All(q => SymbolicIdentity.IsZero((q.K == 0 ? c : Expression.Constant(Rational.Zero)) - q.Value)))
                {
                    found.Add(c);
                }
            }

            Expression? g = null;
            if (found.Count == 0 && Implicit is { } form && conditions is [var only] && Constants is [var constant])
            {
                // G(x, y) - C = 0 at the point gives C
                var at = form.Substitute(X.Name, only.X).Substitute(Y[0].Name, only.Value);
                if (new EquationSolver().Solve(at, constant).Solutions is [var value])
                {
                    g = form.Substitute(constant.Name, value).Tidy();
                }
            }
            if (found.Count == 0 && g is null)
            {
                throw new InvalidOperationException("No solution of the family satisfies the conditions.");
            }

            for (int i = 0; i < found.Count; i++)
            {
                found[i] = Hyperbolic(found[i], conditions);
            }

            foreach (var p in found)
            {
                Core.Expressions.Steps.Add("Solution with the given values", p, "constants of integration");
            }

            return this with { Solutions = [.. found], Implicit = g, ConstantSolutions = [] };
        });
        return captured.Value with { Steps = captured.Steps };
    }

    // a solution c e^{kx} - c e^{-kx} (or + c e^{-kx}) is written 2c sinh kx (2c cosh kx); a coefficient r/sinh(kx_i) or r/cosh(kx_i)
    // with a rational r and a point x_i of the conditions is recognised as such: y'' = y, y(0) = 0, y(1) = 1 gives sinh x / sinh 1.
    // Only used when every term is such an exponential and the rewritten form is identical
    private Expression Hyperbolic(Expression f, List<(Expression X, int K, Expression Value)> conditions)
    {
        var terms = new List<(Expression Coefficient, Rational K)>();
        bool ok = true;
        void Walk(Expression e, Expression c)
        {
            if (!ok)
            {
                return;
            }

            switch (e)
            {
                case AddExpression a when a.GetType() == typeof(AddExpression): Walk(a.Left, c); Walk(a.Right, c); return;
                case SubtractExpression d when d.GetType() == typeof(SubtractExpression): Walk(d.Left, c); Walk(d.Right, -c); return;
                case NegateExpression n: Walk(n.Operand, -c); return;
                case MultiplyExpression m when !m.Left.DependsOn(X.Name): Walk(m.Right, c * m.Left); return;
                case MultiplyExpression m when !m.Right.DependsOn(X.Name): Walk(m.Left, c * m.Right); return;
                case DivideExpression d when !d.Right.DependsOn(X.Name): Walk(d.Left, c / d.Right); return;
                case FunctionExpression { FunctionName: "exp" } x when x.Argument.Differentiate(X.Name).Tidy() is ConstantExpression { Value: var k } && !k.IsZero
                    && x.Argument.Substitute(X.Name, Expression.Constant(Rational.Zero)).Tidy() is ConstantExpression { Value.IsZero: true }:
                    terms.Add((c, k)); return;
                default: ok = false; return;
            }
        }
        Walk(f, Expression.Constant(Rational.One));
        if (!ok || terms.Count != 2 || terms[0].K != -terms[1].K)
        {
            return f;
        }

        var (a, k1) = terms[0].K.IsPositive ? terms[0] : terms[1];
        var b = terms[0].K.IsPositive ? terms[1].Coefficient : terms[0].Coefficient;
        Func<Expression, Expression> shape;
        if (SymbolicIdentity.IsZero(a + b))
        {
            shape = Expression.Sinh;
        }
        else if (SymbolicIdentity.IsZero(a - b))
        {
            shape = Expression.Cosh;
        }
        else
        {
            return f;
        }

        var kx = (Expression.Constant(k1) * X).Tidy();
        var coefficient = (2 * a).Tidy();
        Expression? result = coefficient is ConstantExpression ? (coefficient * shape(kx)).Tidy() : null;
        if (result is null)
        {
            foreach (var point in conditions.Select(q => q.X).Distinct())
            {
                foreach (var h in result is null ? new Func<Expression, Expression>[] { Expression.Sinh, Expression.Cosh } : [])
                {
                    var at = h((Expression.Constant(k1) * point).Tidy());
                    Rational value;
                    try { value = (coefficient * at).Evaluate(30); } catch (Exception e) when (e is ArithmeticException or InvalidOperationException or ArgumentException) { continue; }
                    if (value.ToDouble() is var v && (double.IsNaN(v) || v == 0))
                    {
                        continue;
                    }

                    var r = Rational.FromDouble(Math.Round(v * 1e6) / 1e6);
                    if (!SymbolicIdentity.IsZero(coefficient * at - Expression.Constant(r)))
                    {
                        continue;
                    }

                    result = (r.IsOne ? shape(kx) : Expression.Constant(r) * shape(kx)) / at;
                    break;
                }
            }
        }

        return result is not null && SymbolicIdentity.IsZero(result - f) ? result : f;
    }

    private bool HasParameters(Expression f, List<(Expression X, int K, Expression Value)> conditions)
        => f.GetVariables().Concat(conditions.SelectMany(c => c.Value.GetVariables().Concat(c.X.GetVariables()))).Any(v => v != X.Name && !OdeSolver.IsConstantName(v));

    // linear equations, up to four constants: f = f0 + C1 f1 + C2 f2 + ... and Cramer's rule. The values of f0 stay symbols until the
    // end: they may be large fractions, and a common denominator of all of them takes very long
    private Expression? Cramer(Expression f, List<(Expression X, int K, Expression Value)> conditions)
    {
        var names = f.GetVariables().Where(OdeSolver.IsConstantName).Order(StringComparer.Ordinal).ToArray();
        if (Status != SolutionStatus.Complete || names.Length is 0 or > 4 || conditions.Count != names.Length)
        {
            return null;
        }

        Expression zero = Expression.Constant(Rational.Zero);
        var f0 = names.Aggregate(f, (e, n) => e.Substitute(n, zero)).Tidy();
        try
        {
            using (Core.Expressions.Steps.Suppress())
            {
                Expression At(Expression e, int i) => OdeSolver.Derivative(e, X, conditions[i].K).Substitute(X.Name, conditions[i].X).Tidy();
                // without roots a common denominator is cheap and cancels (a - b)/(a - b), which the solution requires to be defined anyway
                static bool HasRoot(Expression e) => e is PowerExpression { Exponent: not ConstantExpression { Value.IsInteger: true } } or FunctionExpression || e.GetChildren().Any(HasRoot);
                static Expression Short(Expression e) => e.GetVariables().Count > 0 && !HasRoot(e) ? OrdinaryDifferentialEquations.Normal(e) : e.Tidy();
                var basis = names.Select(n => f.Differentiate(n).Tidy()).ToArray();
                var held = new List<(string Name, Expression Value)>();
                int n = names.Length;
                var right = new Expression[n];
                var a = new Expression[n, n];
                for (int i = 0; i < n; i++)
                {
                    var offset = At(f0, i);
                    if (offset is not ConstantExpression)
                    {
                        held.Add(($"ode_h{i}", offset));
                        offset = Expression.Variable($"ode_h{i}");
                    }
                    right[i] = (conditions[i].Value - offset).Tidy();
                    for (int j = 0; j < n; j++)
                    {
                        a[i, j] = At(basis[j], i);
                    }
                }
                // column j replaced by the right-hand sides, or the matrix itself for j = -1
                Expression Determinant(int j, int row, int[] columns) => row == n ? Expression.Constant(Rational.One)
                    : columns.Select((k, i) => (Entry: k == j ? right[row] : a[row, k], Sign: i % 2, Others: columns.Where(q => q != k).ToArray())).Where(q => !q.Entry.IsZero)
                        .Aggregate(zero, (s, q) => q.Sign == 0 ? s + q.Entry * Determinant(j, row + 1, q.Others) : s - q.Entry * Determinant(j, row + 1, q.Others));
                int[] columns = [.. Enumerable.Range(0, n)];
                var det = Determinant(-1, 0, columns).Tidy();
                if (SymbolicIdentity.IsZero(det))
                {
                    return null;
                }

                Expression[] c = [.. columns.Select(j => Determinant(j, 0, columns) / det)];
                var homogeneous = basis.Select((b, j) => Short(c[j]) * b).Aggregate((p, q) => p + q).Tidy();
                return f0.IsZero ? homogeneous : held.Aggregate(homogeneous, (e, t) => e.Substitute(t.Name, t.Value)) + f0;
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
    }

    private Expression? Particular(Expression f, List<(Expression X, int K, Expression Value)> conditions)
    {
        var constants = f.GetSymbols().Select(s => new VariableExpression(s)).Where(v => OdeSolver.IsConstantName(v.Name)).ToList();
        var equations = new List<Expression>();
        try
        {
            foreach (var (x, k, value) in conditions)
            {
                equations.Add((OdeSolver.Derivative(f, X, k).Substitute(X.Name, x) - value).Tidy());
            }

            if (constants.Count == 0)
            {
                return equations.All(SymbolicIdentity.IsZero) ? f : null;
            }

            var problem = new Problem().Find(VariableList.Of([.. constants.Where(c => equations.Any(e => e.DependsOn(c.Name)))]));
            foreach (var e in equations)
            {
                problem.Equation(e);
            }

            ProblemSolution solution;
            using (Core.Expressions.Steps.Suppress())
            {
                solution = problem.Solve();
            }

            foreach (var point in solution.Points)
            {
                if (!point.IsExact)
                {
                    continue;
                }

                var p = point.Substitute(f).Tidy();
                if (conditions.All(c => SymbolicIdentity.IsZero(OdeSolver.Derivative(p, X, c.K).Substitute(X.Name, c.X) - c.Value)))
                {
                    return p;
                }
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        return null;
    }

    /// <summary>
    /// The value $y(x)$: from the closed form, or numerically from the initial values of <see cref="At"/> with the adaptive
    /// Dormand-Prince method (relative tolerance $10^{-10}$ per step, double precision).
    /// </summary>
    /// <exception cref="InvalidOperationException">Constants or parameters are free, or the numerical solution cannot be continued up to <paramref name="x"/>.</exception>
    public double ValueAt(Rational x)
    {
        CheckParameters();

        if (Start is { } start)
        {
            return OdeSolver.Integrate(Equation, X, Y, start.X0, start.Values, x);
        }

        CheckConstants();
        return Function.Evaluate(X.Is(x)).ToDouble();
    }

    /// <summary>
    /// The value $y(x)$ with an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>: from the closed form, or from the
    /// initial values of <see cref="At"/> by extrapolation of the modified midpoint rule (Gragg-Bulirsch-Stoer) in rational arithmetic.
    /// The value is computed twice with different precision and steps and is returned only if both agree.
    /// </summary>
    /// <exception cref="InvalidOperationException">Constants or parameters are free, the solution cannot be continued up to
    /// <paramref name="x"/>, or the accuracy cannot be confirmed.</exception>
    public Rational ValueAt(Rational x, int digits)
    {
        HighPrecisionOde.CheckDigits(digits);
        CheckParameters();
        if (Start is { } start)
        {
            var given = Exactly;
            var right = OdeSolver.RightHandSide(Equation, Y);
            string[] names = [X.Name, .. Y.Take(Y.Length - 1).Select(v => v.Name)];
            return HighPrecisionOde.Integrate(
                work =>
                {
                    var slope = right.Compile(EvaluationContext.Empty.WithDigits(work), names);
                    return (t, v) => [.. v.Skip(1), slope.Invoke([t, .. v])];
                },
                work => given is { } g
                    ? (g.X0.Evaluate(work), [.. g.Values.Select(v => v.Evaluate(work))])
                    : (start.X0, [.. start.Values]),
                x, digits)[0];
        }

        CheckConstants();
        var function = Function;
        return HighPrecisionOde.Certified((work, _) => [function.Evaluate(EvaluationContext.Of(X.Is(x)).WithDigits(work))], digits)[0];
    }

    private void CheckParameters()
    {
        var known = Y.Select(v => v.Name).Append(X.Name).ToHashSet();
        if ((Start is null ? Cases.Length > 0 ? Cases[0].Equation : Solutions.Length == 1 ? Solutions[0] : X : Equation).GetVariables()
            .FirstOrDefault(v => !known.Contains(v) && !OdeSolver.IsConstantName(v)) is { } free)
        {
            throw new InvalidOperationException($"The parameter {free} is free: give it a value with For(...).");
        }
    }

    private void CheckConstants()
    {
        if (Constants.Length > 0)
        {
            throw new InvalidOperationException("Integration constants are free: give initial values with At(...).");
        }
    }

    /// <summary><c>y = ...</c>, or the implicit form.</summary>
    public override string ToString()
        => Cases.Length > 0 ? string.Join("; ", Cases.Select(c => c.ToString()))
            : Solutions.Length > 0 ? string.Join("; ", Solutions.Select(s => $"y = {s}"))
                + (Requirements.Length > 0 ? $" for {string.Join(", ", Requirements.Select(r => r.Condition))}" : "")
            : Implicit is { } g ? $"{g} = 0"
            : Start is not null ? "numerical solution (ValueAt)" : "no solution found";
}

/// <summary>Recognises the type of $F(x, y, y', \dots) = 0$ and solves it.</summary>
internal sealed class OdeSolver(Expression f, VariableExpression x, VariableExpression[] y)
{
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);
    private static readonly Expression One = Expression.Constant(Rational.One);
    private readonly int _order = y.Length - 1;
    private readonly string _x = x.Name, _y = y[0].Name;

    internal static bool IsConstantName(string name) => name[0] == 'C' && name.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;

    internal static Expression Derivative(Expression f, VariableExpression x, int order)
    {
        using (Steps.Suppress())
        {
            for (int k = 0; k < order; k++)
            {
                f = f.Differentiate(x.Name).Tidy();
            }
        }

        return f;
    }

    public DifferentialSolution Solve()
    {
        var empty = new DifferentialSolution { Equation = f, X = x, Y = [.. y] };
        if (y.All(d => !f.DependsOn(d.Name)) || !f.DependsOn(y[_order].Name))
        {
            throw new ArgumentException($"The equation does not contain the derivative of order {_order}.");
        }

        if (f.GetVariables().FirstOrDefault(IsConstantName) is { } clash)
        {
            throw new ArgumentException($"The name {clash} is reserved for the constants of integration.");
        }

        foreach (var method in _order switch
        {
            1 => new[] { Linear, Bernoulli, Separable, Exact, Homogeneous },
            2 => [Linear, MissingFunction],
            _ => new Func<DifferentialSolution?>[] { Linear },
        })
        {
            if (Attempt(method) is { } found)
            {
                return found with { Equation = f, X = x, Y = [.. y] };
            }
        }

        Steps.Add("No closed form was found; with initial values the solution can be computed numerically", rule: "numerical");
        return empty;
    }

    // a failed attempt leaves no steps
    private static DifferentialSolution? Attempt(Func<DifferentialSolution?> method)
    {
        using var recording = Steps.Record();
        DifferentialSolution? result;
        try { result = method(); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
        recording.Dispose();
        if (result is null)
        {
            return null;
        }

        foreach (var s in recording.Steps)
        {
            Steps.Add(s);
        }

        return result;
    }

    // ---- checks -----------------------------------------------------------------------------------

    internal static bool HasIntegral(Expression e) => e is MultiArgFunctionExpression { FunctionName: "integral" } || e is IndefiniteIntegral || e.GetChildren().Any(HasIntegral);

    // the second test uses positive values only: logarithms and roots
    internal static bool Vanishes(Expression e)
    {
        using (Steps.Suppress())
        {
            if (SymbolicIdentity.IsZero(e))
            {
                return true;
            }

            foreach (var v in e.GetVariables())
            {
                e = e.Substitute(v, Expression.Variable(v) * Expression.Variable(v));
            }

            return SymbolicIdentity.IsZero(e);
        }
    }

    private bool Satisfies(Expression solution)
    {
        if (HasIntegral(solution) || solution.DependsOn(_y))
        {
            return false;
        }

        var e = f;
        for (int k = _order; k >= 0; k--)
        {
            e = e.Substitute(y[k].Name, Derivative(solution, x, k));
        }

        return Vanishes(e);
    }

    private Expression With(Expression e, Expression value) => e.Substitute(_y, value);

    // ---- linear equations -------------------------------------------------------------------------

    private DifferentialSolution? Linear()
    {
        var a = new Expression[_order + 1];
        var rest = f;
        using (Steps.Suppress())
        {
            for (int k = 0; k <= _order; k++)
            {
                a[k] = f.Differentiate(y[k].Name).Tidy();
                if (y.Any(d => a[k].DependsOn(d.Name)))
                {
                    return null;
                }

                rest = rest.Substitute(y[k].Name, Zero);
            }
            rest = (-rest).Tidy();
        }
        bool constant = !a.Any(c => c.DependsOn(_x));
        if (constant && a.Any(c => c.GetVariables().Count > 0 || _order > 1 && c is not ConstantExpression))
        {
            return Parametric(a, rest, false);
        }

        if (_order == 2 && !constant && EulerCoefficients(a) is { } e && e.Any(c => c is not ConstantExpression))
        {
            return Parametric([e[0], (e[1] - One).Tidy(), One], OrdinaryDifferentialEquations.Normal(rest * Expression.Pow(x, 2) / a[2]), true, a[2], rest);
        }

        return Attempt(() => Classic(a, rest)) ?? (constant ? Parametric(a, rest, false) : null);
    }

    private DifferentialSolution? Parametric(Expression[] a, Expression right, bool euler, Expression? leading = null, Expression? rest = null)
    {
        Expression? Variation(Expression homogeneous) => _order == 2 ? Forced(homogeneous, leading ?? a[2], rest ?? right, null) : null;
        var template = new DifferentialSolution { Equation = f, X = x, Y = [.. y], Method = euler ? "Cauchy-Euler equation" : "Linear equation with constant coefficients" };
        if (ParametricLinearOde.Solve(a, right, x, template, euler, Variation) is not { } cases)
        {
            return null;
        }

        return cases is [var only] ? only : template with { Cases = [.. cases], Status = cases[0].Status };
    }

    // b_k with a_k = r(x) b_k x^k, b_2 = 1
    private Expression[]? EulerCoefficients(Expression[] a)
    {
        var b = a.Select((c, i) => OrdinaryDifferentialEquations.Normal(c * Expression.Pow(x, 2 - i) / a[2])).ToArray();
        return b.Any(c => c.DependsOn(_x)) ? null : b;
    }

    private DifferentialSolution? Classic(Expression[] a, Expression rest)
    {
        Expression? general;
        string method;
        if (_order == 1)
        {
            general = OrdinaryDifferentialEquations.SolveLinearFirstOrder((a[0] / a[1]).Tidy(), (rest / a[1]).Tidy(), _x).AnalyticalSolution;
            method = "Linear equation, integrating factor";
        }
        else if (a.All(c => c is ConstantExpression))
        {
            var coefficients = a.Select(c => ((ConstantExpression)c).Value).ToArray();
            var homogeneous = LinearODESolver.BuildHomogeneousSolution(new(coefficients), _x);
            if (Forced(homogeneous, a[_order], rest, coefficients) is not { } particular)
            {
                return null;
            }

            general = (homogeneous + particular).Tidy();
            method = "Linear equation with constant coefficients";
        }
        else if (_order == 2 && CauchyEuler(a) is { } homogeneous)
        {
            if (Forced(homogeneous, a[2], rest, null) is not { } particular)
            {
                return null;
            }

            general = (homogeneous + particular).Tidy();
            method = "Cauchy-Euler equation";
        }
        else
        {
            return null;
        }

        if (general is null || !Satisfies(general))
        {
            return null;
        }

        Steps.Add("General solution, checked by substitution", general, "linear equation");
        return new DifferentialSolution { Equation = f, Solutions = [general], Method = method, Status = SolutionStatus.Complete };
    }

    // a particular solution: undetermined coefficients term by term, otherwise variation of the constants
    private Expression? Forced(Expression homogeneous, Expression leading, Expression right, Rational[]? coefficients)
    {
        if (right.IsZero)
        {
            return Zero;
        }

        if (coefficients is not null)
        {
            Expression sum = Zero;
            foreach (var term in Terms(right))
            {
                Expression? part = null;
                try
                {
                    part = LinearODESolver.FindParticularSolution(new(coefficients, term), _x);
                    Expression check = -term;
                    for (int k = 0; k < coefficients.Length; k++)
                    {
                        check += Expression.Constant(coefficients[k]) * Derivative(part, x, k);
                    }

                    if (!Vanishes(check))
                    {
                        part = null;
                    }
                }
                catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { part = null; }
                if (part is null) { sum = null!; break; }
                sum += part;
            }
            if (sum is not null)
            {
                Steps.Add("Particular solution", sum.Tidy(), "undetermined coefficients");
                return sum.Tidy();
            }
        }
        if (_order != 2)
        {
            return null;
        }

        Expression Fundamental(int one) => homogeneous.Substitute("C1", one == 1 ? One : Zero).Substitute("C2", one == 2 ? One : Zero).Tidy();
        var (y1, y2) = (Fundamental(1), Fundamental(2));
        var wronskian = (y1 * Derivative(y2, x, 1) - Derivative(y1, x, 1) * y2).Tidy();
        if (wronskian.GetVariables().Any(v => v != _x))
        {
            wronskian = OrdinaryDifferentialEquations.Normal(wronskian);    // w cos^2 + w sin^2 = w
        }

        var g = (right / (leading * wronskian)).Tidy();
        if (Antiderivatives.TryIntegrate((y2 * g).Tidy(), _x) is not { } i1 || Antiderivatives.TryIntegrate((y1 * g).Tidy(), _x) is not { } i2)
        {
            return null;
        }

        var result = (y2 * i2 - y1 * i1).Tidy();
        Steps.Add("Wronski determinant", wronskian, "variation of the constants");
        Steps.Add("Particular solution", result, "variation of the constants");
        return result;
    }

    // y' = f(x, y) = g(x) h(y)? Products and quotients are split factor by factor; otherwise the identity
    // f(x, y) f(x0, y0) = f(x, y0) f(x0, y) is tested, which holds exactly for separable f, and then g = f(x, y0), h = f(x0, y)/f(x0, y0)
    private static bool IsSeparable(Expression f, string x, string y, out Expression? g, out Expression? h)
    {
        g = null;
        h = null;

        // structural split
        var gx = new List<Expression>();
        var hy = new List<Expression>();
        bool ok = true;
        void Walk(Expression e, bool inverse)
        {
            if (!ok)
            {
                return;
            }

            switch (e)
            {
                case MultiplyExpression m: Walk(m.Left, inverse); Walk(m.Right, inverse); return;
                case DivideExpression d: Walk(d.Left, inverse); Walk(d.Right, !inverse); return;
            }
            var part = inverse ? Expression.Constant(Rational.One) / e : e;
            bool dx = e.DependsOn(x), dy = e.DependsOn(y);
            if (dx && dy)
            {
                ok = false;
            }
            else if (dy)
            {
                hy.Add(part);
            }
            else
            {
                gx.Add(part);
            }
        }
        Walk(f, false);
        if (ok)
        {
            g = CoreCompat.Product(gx).Tidy();
            h = CoreCompat.Product(hy).Tidy();
            return true;
        }

        // identity test at a base point
        foreach (var (x0, y0) in new (Rational, Rational)[] { (0, 0), (1, 1), (new Rational(1, 2), new Rational(3, 2)), (2, -1) })
        {
            Rational f00;
            try { f00 = f.Evaluate(EvaluationContext.Of((x, x0), (y, y0))); }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException) { continue; }
            if (f00.IsZero)
            {
                continue;
            }

            var fx = f.Substitute(y, Expression.Constant(y0)).Tidy();
            var fy = f.Substitute(x, Expression.Constant(x0)).Tidy();
            if (!SymbolicIdentity.IsZero(f * Expression.Constant(f00) - fx * fy))
            {
                return false;
            }

            g = fx;
            h = (fy / Expression.Constant(f00)).Tidy();
            return true;
        }
        return false;
    }

    private static IEnumerable<Expression> Terms(Expression e) => e switch
    {
        AddExpression a => Terms(a.Left).Concat(Terms(a.Right)),
        SubtractExpression s => Terms(s.Left).Concat(Terms(s.Right).Select(t => (-t).Tidy())),
        _ => [e],
    };

    // x^2 y'' + k_1 x y' + k_0 y = 0 (the coefficients divided by the leading one): y = x^m with m(m-1) + k_1 m + k_0 = 0
    private Expression? CauchyEuler(Expression[] a)
    {
        if (EulerCoefficients(a) is not [ConstantExpression c0, ConstantExpression c1Value, _])
        {
            return null;
        }

        Rational[] k = [c0.Value, c1Value.Value];
        var (p, q) = (k[1] - 1, k[0]);                                  // m^2 + p m + q = 0
        Steps.AddFormula("Indicial equation for y = x^m", $"m^2 + ({p})m + ({q}) = 0", "Cauchy-Euler equation");
        var (c1, c2) = (Expression.Symbol("C1"), Expression.Symbol("C2"));
        var half = -p / 2;
        var d = half * half - q;
        var root = Expression.Sqrt(Expression.Constant(Rational.Abs(d))).Tidy();
        Expression Power(Expression m) => m.Tidy() is var t && t.IsZero ? One : Expression.Pow(x, t);
        var h = Expression.Constant(half);
        if (d.IsZero)
        {
            return ((c1 + c2 * Expression.Ln(x)) * Power(h)).Tidy();
        }

        return d.IsNegative
            ? (Power(h) * (c1 * Expression.Cos(root * Expression.Ln(x)) + c2 * Expression.Sin(root * Expression.Ln(x)))).Tidy()
            : (c1 * Power(h + root) + c2 * Power(h - root)).Tidy();
    }

    // ---- nonlinear equations of first order ---------------------------------------------------------

    // y' = f(x, y), if the equation is linear in y'
    private Expression? Slope()
    {
        using (Steps.Suppress())
        {
            var a = f.Differentiate(y[^1].Name).Tidy();
            return a.DependsOn(y[^1].Name) ? null : (-f.Substitute(y[^1].Name, Zero) / a).Tidy();
        }
    }

    // y' + p y = q y^n
    private DifferentialSolution? Bernoulli()
    {
        if (Slope() is not { } s)
        {
            return null;
        }

        Expression p, q;
        Rational n;
        using (Steps.Suppress())
        {
            // y (f/y)_y = (n-1) q y^(n-1) =: g, hence y g_y = (n-1) g
            var g = (y[0] * (s / y[0]).Differentiate(_y)).Tidy();
            var at = EvaluationContext.Of((_x, new Rational(3, 2)), (_y, new Rational(5, 4)));
            foreach (var v in s.GetVariables().Where(v => v != _x && v != _y))
            {
                at = at.With(v, new Rational(7, 5));
            }

            var exponent = (y[0] * g.Differentiate(_y)).Evaluate(at) / g.Evaluate(at);
            n = Rational.FromDouble(exponent.ToDouble(), 1e-9) + 1;
            if (n.Denominator > 12 || n == Rational.One || n.IsZero || !Vanishes(y[0] * g.Differentiate(_y) - Expression.Constant(n - 1) * g))
            {
                return null;
            }

            q = With(g / Expression.Constant(n - 1), One).Tidy();
            p = (q - With(s, One)).Tidy();
        }
        if (p.DependsOn(_y) || q.DependsOn(_y))
        {
            return null;
        }

        var solution = OrdinaryDifferentialEquations.SolveBernoulli(p, q, n, _x).AnalyticalSolution;
        if (solution is null)
        {
            return null;
        }
        // an even root has two signs
        var all = new[] { solution, (-solution).Tidy() }.Where(Satisfies).ToImmutableArray();
        if (all.IsEmpty)
        {
            return null;
        }

        return new DifferentialSolution
        {
            Equation = f,
            Solutions = all,
            Method = "Bernoulli equation",
            Status = SolutionStatus.Partial,
            ConstantSolutions = n.IsPositive ? [Zero] : [],
        };
    }

    private DifferentialSolution? Separable()
    {
        if (Slope() is not { } s || !IsSeparable(s, _x, y[0].Name, out var g, out var h) || g is null || h is null)
        {
            return null;
        }

        Steps.AddFormula("Separate the variables", $@"\int \frac{{dy}}{{{h.ToLatex()}}} = \int {g.ToLatex()}\,dx + C", "separation of variables");
        if (Antiderivatives.TryIntegrate((One / h).Tidy(), _y) is not { } left || Antiderivatives.TryIntegrate(g, _x) is not { } right)
        {
            return null;
        }

        var constant = new List<Expression>();
        if (h.DependsOn(_y))
        {
            using (Steps.Suppress())
            {
                constant.AddRange(new EquationSolver().Solve(h, _y).Solutions.Where(c => !c.DependsOn(_x) && c.GetVariables().IsEmpty && Satisfies(c)));
            }
        }

        return FromImplicit(left - right, s, "Separation of variables") is { } r ? r with { ConstantSolutions = [.. constant] } : null;
    }

    private DifferentialSolution? Exact()
    {
        Expression m, n;
        using (Steps.Suppress())
        {
            n = f.Differentiate(y[1].Name).Tidy();
            m = f.Substitute(y[1].Name, Zero).Tidy();
        }
        if (n.DependsOn(y[1].Name) || !OrdinaryDifferentialEquations.IsExact(m, n, _x, _y) || Slope() is not { } s)
        {
            return null;
        }

        if (Antiderivatives.TryIntegrate(m, _x) is not { } potential)
        {
            return null;
        }

        var rest = OrdinaryDifferentialEquations.Normal(n - potential.Differentiate(_y));
        if (rest.DependsOn(_x) || (rest.IsZero ? Zero : Antiderivatives.TryIntegrate(rest, _y)) is not { } g)
        {
            return null;
        }

        return FromImplicit(potential + g, s, "Exact equation");
    }

    // y' = g(y/x): u = y/x gives x u' = g(u) - u
    private DifferentialSolution? Homogeneous()
    {
        if (Slope() is not { } s)
        {
            return null;
        }

        var u = Expression.Variable("u");
        Expression g;
        using (Steps.Suppress())
        {
            var scaled = With(s, u * x).Tidy();
            g = scaled.Substitute(_x, One).Tidy();
            if (!Vanishes(scaled - g))
            {
                return null;
            }
        }
        Steps.AddFormula("Substitution u = y/x", $"x u' = {(g - u).Tidy().ToLatex()}", "homogeneous equation");
        if (Antiderivatives.TryIntegrate((One / (g - u)).Tidy(), "u") is not { } left)
        {
            return null;
        }

        return FromImplicit(left.Substitute("u", y[0] / x) - Expression.Ln(x), s, "Homogeneous equation, substitution u = y/x");
    }

    // G(x, y) = C, checked by G_x + G_y y' = 0 and solved for y if possible
    private DifferentialSolution? FromImplicit(Expression g, Expression slope, string method)
    {
        g = g.Tidy();
        if (HasIntegral(g) || !Vanishes(g.Differentiate(_x) + g.Differentiate(_y) * slope))
        {
            return null;
        }

        var form = (g - Expression.Symbol("C")).Tidy();
        Steps.Add("Implicit solution, checked by differentiation", form, "integration");
        ImmutableArray<Expression> branches = [];
        try
        {
            using (Steps.Suppress())
            {
                branches = [.. new EquationSolver().Solve(form, _y).Solutions.Select(b => b.Tidy()).Where(Satisfies).Distinct()];
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        foreach (var b in branches)
        {
            Steps.Add("Solve for y", b, "checked by substitution");
        }

        return new DifferentialSolution { Equation = f, Solutions = branches, Implicit = form, Method = method, Status = SolutionStatus.Partial };
    }

    // ---- second order -----------------------------------------------------------------------------

    // y does not occur: z = y' satisfies an equation of first order
    private DifferentialSolution? MissingFunction()
    {
        if (f.DependsOn(_y))
        {
            return null;
        }

        var (z, dz) = (Expression.Variable("y"), Expression.Variable("dy"));
        var reduced = f.Substitute(y[1].Name, z).Substitute(y[2].Name, dz);
        Steps.Add("y does not occur: z = y' satisfies an equation of first order", rule: "reduction of the order");
        var first = new OdeSolver(reduced, x, [z, dz]).Solve();
        var all = new List<Expression>();
        foreach (var s in first.Solutions)
        {
            if (Antiderivatives.TryIntegrate(s.Substitute("C", Expression.Symbol("C1")), _x) is { } integral
                && (integral + Expression.Symbol("C2")).Tidy() is var candidate && Satisfies(candidate))
            {
                all.Add(candidate);
            }
        }

        if (all.Count == 0)
        {
            return null;
        }

        return new DifferentialSolution { Equation = f, Solutions = [.. all], Method = "Reduction of the order", Status = SolutionStatus.Partial };
    }

    // ---- numerics ---------------------------------------------------------------------------------

    internal static double Integrate(Expression f, VariableExpression x, ImmutableArray<VariableExpression> y, Rational x0, ImmutableArray<Rational> start, Rational end)
    {
        int n = y.Length - 1;
        var slope = RightHandSide(f, y).Compile(EvaluationContext.Empty.WithDigits(18), [x.Name, .. y.Take(n).Select(v => v.Name)]);
        double[] Slope(double t, double[] v)
        {
            var arguments = new Rational[n + 1];
            arguments[0] = Rational.FromDouble(t);
            for (int i = 0; i < n; i++)
            {
                arguments[i + 1] = Rational.FromDouble(v[i]);
            }

            return [.. v.Skip(1), slope.Invoke(arguments).ToDouble()];
        }
        return DormandPrince(Slope, x0.ToDouble(), [.. start.Select(v => v.ToDouble())], end.ToDouble())[0];
    }

    // the equation solved for the highest derivative
    internal static Expression RightHandSide(Expression f, ImmutableArray<VariableExpression> y)
    {
        var highest = y[^1].Name;
        using (Steps.Suppress())
        {
            var a = f.Differentiate(highest).Tidy();
            if (a.DependsOn(highest))
            {
                throw new InvalidOperationException("The equation is not linear in the highest derivative.");
            }

            return (-f.Substitute(highest, Expression.Constant(Rational.Zero)) / a).Tidy();
        }
    }

    // v' = slope(t, v) from (at, value) to the argument "to", adaptive steps of order 5 with an error estimate of order 4
    internal static double[] DormandPrince(Func<double, double[], double[]> slope, double at, double[] value, double to)
    {
        int n = value.Length;
        double[][] b =
        [
            [], [1.0 / 5], [3.0 / 40, 9.0 / 40], [44.0 / 45, -56.0 / 15, 32.0 / 9],
            [19372.0 / 6561, -25360.0 / 2187, 64448.0 / 6561, -212.0 / 729],
            [9017.0 / 3168, -355.0 / 33, 46732.0 / 5247, 49.0 / 176, -5103.0 / 18656],
            [35.0 / 384, 0, 500.0 / 1113, 125.0 / 192, -2187.0 / 6784, 11.0 / 84],
        ];
        double[] c = [0, 1.0 / 5, 3.0 / 10, 4.0 / 5, 8.0 / 9, 1, 1];
        double[] e = [71.0 / 57600, 0, -71.0 / 16695, 71.0 / 1920, -17253.0 / 339200, 22.0 / 525, -1.0 / 40];
        double h = (to - at) / 20;
        for (int steps = 0; at != to; steps++)
        {
            if (steps > 20000 || Math.Abs(h) < 1e-13 * (1 + Math.Abs(at)))
            {
                throw new InvalidOperationException($"The numerical solution cannot be continued beyond {at:G6} (singularity or stiff equation).");
            }

            if ((to - at) * Math.Sign(h) < Math.Abs(h))
            {
                h = to - at;
            }

            double error = double.PositiveInfinity;
            var next = value;
            try
            {
                var k = new double[7][];
                for (int s = 0; s < 7; s++)
                {
                    next = [.. value.Select((v, i) => v + h * b[s].Select((w, j) => w * k[j][i]).Sum())];
                    k[s] = slope(at + c[s] * h, next);
                }
                error = Enumerable.Range(0, n).Max(i => Math.Abs(h * e.Select((w, j) => w * k[j][i]).Sum()) / (1e-12 + 1e-10 * Math.Max(Math.Abs(value[i]), Math.Abs(next[i]))));
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { }          // outside the domain: a smaller step
            if (error <= 1)
            {
                bool last = h == to - at;
                (at, value) = (last ? to : at + h, next);
            }
            h *= double.IsFinite(error) ? Math.Clamp(0.9 * Math.Pow(error + 1e-16, -0.2), 0.2, 5) : 0.2;
        }
        return value;
    }
}
