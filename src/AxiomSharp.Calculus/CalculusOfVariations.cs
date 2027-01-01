using System.Collections.Immutable;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Calculus of variations: functionals $J[y] = \int L(x, y, y', \dots, y^{(n)})\,dx$ of one or several functions, their
/// Euler-Lagrange equations, first integrals, boundary conditions and variations.
/// <c>Variational.Functional((x, y, dy) => Fn.Sqrt(1 + dy * dy))</c> is the arc length.
/// </summary>
/// <remarks>
/// The variables of one function are <c>y</c>, <c>dy</c>, <c>d2y</c>, …, of several functions <c>y1</c>, <c>dy1</c>, …; a letter
/// with the same name is kept apart (the variable is then called <c>y_(2)</c>).
/// </remarks>
public static class Variational
{
    /// <summary>A functional of one function with first derivatives, $\int L(x, y, y')\,dx$.</summary>
    public static VariationalProblem Functional(Func<Expression, Expression, Expression, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Build(["y"], 1, (x, y) => lagrangian(x, y[0][0], y[0][1]));
    }

    /// <summary>A functional of one function with second derivatives, $\int L(x, y, y', y'')\,dx$.</summary>
    public static VariationalProblem Functional(Func<Expression, Expression, Expression, Expression, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Build(["y"], 2, (x, y) => lagrangian(x, y[0][0], y[0][1], y[0][2]));
    }

    /// <summary>
    /// A functional of several functions with first derivatives; <c>y[i]</c> is the $i$-th function, <c>dy[i]</c> its derivative:
    /// <c>Variational.Functional(2, (x, y, dy) => dy[0] * dy[0] + dy[1] * dy[1])</c>.
    /// </summary>
    public static VariationalProblem Functional(int functions, Func<Expression, IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> lagrangian)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(functions, 1);
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Build(Names(functions), 1, (x, y) => lagrangian(x, [.. y.Select(f => f[0])], [.. y.Select(f => f[1])]));
    }

    /// <summary>
    /// A functional of unknown functions given as objects; derivatives are asked for by object and order:
    /// <c>var theta = Var.New(); var phi = Var.New(); var p = Variational.Functional([theta, phi], (t, u, du) => ...);</c>
    /// <c>p.Derivative(phi, 1)</c>. The lambda receives the functions and derivatives in the order of the list.
    /// </summary>
    /// <exception cref="ArgumentException">A function is given twice, is named like the independent variable $x$ or a derivative,
    /// or the integrand uses a function object instead of the lambda argument that stands for it.</exception>
    public static VariationalProblem Functional(IReadOnlyList<VariableExpression> functions, Func<Expression, IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(lagrangian);
        ArgumentOutOfRangeException.ThrowIfLessThan(functions.Count, 1, nameof(functions));
        VariableExpression[] given = [.. functions];
        var problem = Build([.. given.Select(f => f.Name)], 1, (x, y) =>
        {
            var l = lagrangian(x, [.. y.Select(f => f[0])], [.. y.Select(f => f[1])]);
            var letters = l.GetSymbols().ToHashSet();
            for (int i = 0; i < given.Length; i++)
            {
                if (letters.Contains(given[i].Symbol) && !given[i].Symbol.Equals(((VariableExpression)y[i][0]).Symbol))
                {
                    throw new ArgumentException($"The integrand uses the function object {given[i].Name}; use the lambda argument that stands for it.", nameof(lagrangian));
                }
            }

            return l;
        });
        return problem with { Objects = [.. given] };
    }

    /// <summary>A functional of functions with the given names: <c>Variational.Functional(["r", "phi"], (x, y, dy) => ...)</c>.</summary>
    public static VariationalProblem Functional(IReadOnlyList<string> functions, Func<Expression, IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(lagrangian);
        ArgumentOutOfRangeException.ThrowIfLessThan(functions.Count, 1, nameof(functions));
        return Functional([.. functions.Select(n => Expression.Variable(n))], lagrangian) with { Objects = [] };
    }

    /// <summary>A functional of any number of functions and derivatives; <c>y[i][k]</c> is the $k$-th derivative of function $i$.</summary>
    public static VariationalProblem Functional(int functions, int order, Func<Expression, IReadOnlyList<IReadOnlyList<Expression>>, Expression> lagrangian)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(functions, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, 6);
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Build(Names(functions), order, lagrangian);
    }

    private static string[] Names(int functions) => functions == 1 ? ["y"] : [.. Enumerable.Range(1, functions).Select(i => $"y{i}")];

    internal static string DerivativeName(string name, int k) => k switch { 0 => name, 1 => "d" + name, _ => $"d{k}{name}" };

    private static VariationalProblem Build(string[] functions, int order, Func<Expression, IReadOnlyList<IReadOnlyList<Expression>>, Expression> lagrangian)
    {
        // derivatives up to 2n appear in the Euler-Lagrange equations
        int top = 2 * order, m = functions.Length;
        string[] names = ["x", .. functions.SelectMany(f => Enumerable.Range(0, top + 1).Select(k => DerivativeName(f, k)))];
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length)
        {
            throw new ArgumentException($"The names of the functions and derivatives collide: {string.Join(", ", functions)}.", nameof(functions));
        }

        var (l, v) = DifferentialSolver.Apart(names, w => [lagrangian(w[0], [.. Enumerable.Range(0, m).Select(i => (IReadOnlyList<Expression>)[.. w.Skip(1 + i * (top + 1)).Take(order + 1)])])]);
        return new VariationalProblem
        {
            Lagrangian = l[0].Tidy(),
            X = v[0],
            Y = [.. Enumerable.Range(0, m).Select(i => v.Skip(1 + i * (top + 1)).Take(top + 1).ToImmutableArray())],
            Order = order,
        };
    }
}

/// <summary>
/// The functional $J[y] = \int L\,dx$. Every result is an expression in <see cref="Variable"/>, the functions and their derivatives
/// (<see cref="Derivative(int, int)"/>).
/// </summary>
public sealed partial record VariationalProblem
{
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);

    /// <summary>The integrand $L$, including the multiplier terms of side conditions.</summary>
    public required Expression Lagrangian { get; init; }

    internal VariableExpression X { get; init; } = null!;
    internal ImmutableArray<ImmutableArray<VariableExpression>> Y { get; init; }

    internal ImmutableArray<VariableExpression> Objects { get; init; } = [];

    /// <summary>The independent variable $x$.</summary>
    public VariableExpression Variable => X;

    /// <summary>The highest derivative $n$ in $L$.</summary>
    public int Order { get; init; }

    /// <summary>The number of unknown functions.</summary>
    public int Functions => Y.Length;

    /// <summary>The multipliers of the side conditions added by <see cref="Subject(Func{Expression,Expression,Expression,Expression}, string)"/>.</summary>
    public ImmutableArray<VariableExpression> Multipliers { get; init; } = [];

    /// <summary>The variable for the $k$-th derivative of function <paramref name="function"/> ($k = 0$: the function), $k \le 2n$.</summary>
    public VariableExpression Derivative(int k, int function = 0) => Y[function][k];

    /// <summary>The variable for the $k$-th derivative ($k = 0$: the function itself) of the unknown function object, $k \le 2n$.</summary>
    /// <exception cref="ArgumentException">The object is not an unknown function of this problem.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="k"/> is negative or above $2n$.</exception>
    public VariableExpression Derivative(VariableExpression function, int k)
    {
        int i = IndexOf(function);
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(k, 2 * Order);
        return Y[i][k];
    }

    /// <summary>The generalised momentum $p_k$ of the unknown function object, see <see cref="Momentum(int, int)"/>.</summary>
    /// <exception cref="ArgumentException">The object is not an unknown function of this problem.</exception>
    public Expression Momentum(VariableExpression function, int k = 1) => Momentum(IndexOf(function), k);

    private int IndexOf(VariableExpression function)
    {
        ArgumentNullException.ThrowIfNull(function);
        for (int i = 0; i < Objects.Length; i++)
        {
            if (Objects[i].Symbol.Equals(function.Symbol))
            {
                return i;
            }
        }

        throw new ArgumentException($"{function.Name} is not an unknown function object of this problem.", nameof(function));
    }

    private static Expression Simple(Expression e) => OrdinaryDifferentialEquations.Normal(e);

    private static Expression Partial(Expression e, VariableExpression v)
    {
        using (Steps.Suppress())
        {
            return e.DependsOn(v.Name) ? e.Differentiate(v.Name).Tidy() : Zero;
        }
    }

    // d/dx = ∂/∂x + Σ y^{(k+1)} ∂/∂y^{(k)}
    private Expression Total(Expression e)
    {
        var sum = Partial(e, X);
        foreach (var f in Y)
        {
            for (int k = 0; k + 1 < f.Length; k++)
            {
                var d = Partial(e, f[k]);
                if (!d.IsZero)
                {
                    sum += d * f[k + 1];
                }
            }

            if (e.DependsOn(f[^1].Name))
            {
                throw new InvalidOperationException("A derivative of higher order than 2n would be needed.");
            }
        }

        return sum.Tidy();
    }

    /// <summary>
    /// The momentum $p_{i,k} = \sum_{j \ge k} (-1)^{j-k} \frac{d^{j-k}}{dx^{j-k}} \frac{\partial L}{\partial y_i^{(j)}}$, $1 \le k \le n$;
    /// for $n = 1$ this is $\partial L/\partial y'$.
    /// </summary>
    public Expression Momentum(int function = 0, int k = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(k, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(k, Order);
        Expression p = Partial(Lagrangian, Y[function][Order]);
        for (int j = Order - 1; j >= k; j--)
        {
            p = (Partial(Lagrangian, Y[function][j]) - Total(p)).Tidy();
        }

        return Simple(p);
    }

    /// <summary>
    /// The Euler-Lagrange equations $\sum_{k=0}^{n} (-1)^k \frac{d^k}{dx^k} \frac{\partial L}{\partial y_i^{(k)}} = 0$, one per function,
    /// written as expressions that must vanish. They are necessary for an extremum, not sufficient.
    /// </summary>
    public EulerLagrangeEquations EulerLagrange()
    {
        var captured = Steps.Capture(() =>
        {
            Steps.Add("Integrand L", Lagrangian, "given");
            var equations = new List<Expression>();
            for (int i = 0; i < Functions; i++)
            {
                var direct = Partial(Lagrangian, Y[i][0]);
                Steps.Add($"∂L/∂{Y[i][0].Name}", direct, "partial derivative");
                Steps.Add($"∂L/∂{Y[i][1].Name} (momentum)", Momentum(i), "partial derivative");
                var e = Simple(direct - Total(Momentum(i)));
                Steps.Add($"Euler-Lagrange equation for {Y[i][0].Name} (= 0)", e, "∂L/∂y - d/dx ∂L/∂y' = 0");
                equations.Add(e);
            }

            return equations.ToImmutableArray();
        });
        return new EulerLagrangeEquations(captured.Value) { Steps = captured.Steps };
    }

    /// <summary>
    /// Quantities that are constant along every extremal: the momentum of a function that $L$ does not contain (cyclic), and, if $L$ does not contain
    /// $x$, the Beltrami quantity $H = \sum_i \sum_k p_{i,k}\, y_i^{(k)} - L$.
    /// </summary>
    public ImmutableArray<FirstIntegral> FirstIntegrals()
    {
        var found = ImmutableArray.CreateBuilder<FirstIntegral>();
        for (int i = 0; i < Functions; i++)
        {
            if (!Lagrangian.DependsOn(Y[i][0].Name))
            {
                found.Add(new FirstIntegral(Momentum(i), $"L does not contain {Y[i][0].Name}: the momentum is constant"));
            }
        }

        if (!Lagrangian.DependsOn(X.Name))
        {
            Expression h = -Lagrangian;
            for (int i = 0; i < Functions; i++)
            {
                for (int k = 1; k <= Order; k++)
                {
                    h += Momentum(i, k) * Y[i][k];
                }
            }

            found.Add(new FirstIntegral(Simple(h), $"L does not contain {X.Name}: Beltrami identity"));
        }

        return found.ToImmutable();
    }

    /// <summary>
    /// The natural boundary conditions at a free end: the momenta $p_{i,k}$, $k = 1, \dots, n$, vanish there
    /// (only for the values $y_i^{(k-1)}$ that are not prescribed).
    /// </summary>
    public ImmutableArray<Expression> NaturalConditions()
        => [.. Enumerable.Range(0, Functions).SelectMany(i => Enumerable.Range(1, Order).Select(k => Momentum(i, k)))];

    /// <summary>
    /// The transversality condition for an end point that may move on the curve $y = g(x)$:
    /// $L + (g'(x) - y')\,\partial L/\partial y' = 0$ there (one function, first order).
    /// </summary>
    public Expression Transversality(Func<Expression, Expression> curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (Functions != 1 || Order != 1)
        {
            throw new InvalidOperationException("The transversality condition is implemented for one function with first derivatives.");
        }

        Expression slope;
        using (Steps.Suppress())
        {
            slope = curve(X).Differentiate(X.Name).Tidy();
        }

        return Simple(Lagrangian + (slope - Y[0][1]) * Momentum());
    }

    /// <summary>
    /// The problem with the side condition $\int G\,dx = \text{const}$: extremals of $L + \lambda G$ with a multiplier
    /// $\lambda$ (normal case: the extremal is not one of $\int G\,dx$ alone). The constant fixes $\lambda$.
    /// </summary>
    public VariationalProblem Subject(Func<Expression, Expression, Expression, Expression> integrand, string multiplier = "lambda")
    {
        ArgumentNullException.ThrowIfNull(integrand);
        if (Functions != 1 || Order != 1)
        {
            throw new InvalidOperationException("Use Subject(Expression, multiplier) with the variables of Derivative(k, function).");
        }

        return Subject(integrand(X, Y[0][0], Y[0][1]), multiplier);
    }

    /// <summary>The problem with the side condition $\int G\,dx = \text{const}$, $G$ written with <see cref="Derivative(int, int)"/>.</summary>
    public VariationalProblem Subject(Expression integrand, string multiplier = "lambda") => Subject(integrand, Expression.Variable(multiplier));

    /// <summary>Like <see cref="Subject(Func{Expression,Expression,Expression,Expression}, string)"/> with the multiplier as an object.</summary>
    public VariationalProblem Subject(Func<Expression, Expression, Expression, Expression> integrand, VariableExpression multiplier)
    {
        ArgumentNullException.ThrowIfNull(multiplier);
        ArgumentNullException.ThrowIfNull(integrand);
        if (Functions != 1 || Order != 1)
        {
            throw new InvalidOperationException("Use Subject(Expression, multiplier) with the variables of Derivative(k, function).");
        }

        return Subject(integrand(X, Y[0][0], Y[0][1]), multiplier);
    }

    /// <summary>The side condition with the multiplier as an object: <c>var mu = Var.New(); problem.Subject(G, mu)</c>.</summary>
    /// <exception cref="ArgumentException">The multiplier's name already occurs in $L$ or $G$.</exception>
    public VariationalProblem Subject(Expression integrand, VariableExpression multiplier)
    {
        ArgumentNullException.ThrowIfNull(integrand);
        ArgumentNullException.ThrowIfNull(multiplier);
        var lambda = multiplier;
        if (Lagrangian.DependsOn(multiplier.Name) || integrand.DependsOn(multiplier.Name))
        {
            throw new ArgumentException($"The name {multiplier.Name} is already used; give another name for the multiplier.", nameof(multiplier));
        }

        if (Y.Any(f => f.Skip(Order + 1).Any(d => integrand.DependsOn(d.Name))))
        {
            throw new ArgumentException($"The side condition contains derivatives of higher order than {Order}.", nameof(integrand));
        }

        return this with { Lagrangian = (Lagrangian + lambda * integrand).Tidy(), Multipliers = [.. Multipliers, lambda] };
    }

    /// <summary>The integrand $L$ for the given curves $y_i(x)$.</summary>
    public Expression Along(params Expression[] curves) => Simple(Insert(Lagrangian, curves));

    private Expression Insert(Expression e, Expression[] curves)
    {
        if (curves.Length != Functions)
        {
            throw new ArgumentException($"One curve per function is needed ({Functions}).", nameof(curves));
        }

        // placeholders first: a curve may contain letters with the names of the derivative variables
        var all = curves.Select(c =>
        {
            var d = new Expression[2 * Order + 1];
            using (Steps.Suppress())
            {
                d[0] = c;
                for (int k = 1; k < d.Length; k++)
                {
                    d[k] = d[k - 1].Differentiate(X.Name).Tidy();
                }
            }

            return d;
        }).ToArray();
        for (int i = 0; i < Functions; i++)
        {
            for (int k = 2 * Order; k >= 0; k--)
            {
                e = e.Substitute(Y[i][k].Name, all[i][k]);
            }
        }

        return e;
    }

    /// <summary>True if the curves satisfy the Euler-Lagrange equations (checked by substitution).</summary>
    public bool IsExtremal(params Expression[] curves)
        => EulerLagrange().Equations.All(e => OdeSolver.Vanishes(Insert(e, curves)));

    /// <summary>
    /// The integrand of the first variation, $\delta J = \int \sum_{i,k} \frac{\partial L}{\partial y_i^{(k)}} \eta_i^{(k)}\,dx$,
    /// for the variations $\eta_i(x)$.
    /// </summary>
    public Expression FirstVariation(params Expression[] eta)
    {
        var d = Derivatives(eta);
        Expression sum = Zero;
        for (int i = 0; i < Functions; i++)
        {
            for (int k = 0; k <= Order; k++)
            {
                sum += Partial(Lagrangian, Y[i][k]) * d[i][k];
            }
        }

        return sum.Tidy();
    }

    /// <summary>
    /// The integrand of the second variation, $\delta^2 J = \int \sum \frac{\partial^2 L}{\partial y_i^{(k)} \partial y_j^{(m)}}
    /// \eta_i^{(k)} \eta_j^{(m)}\,dx$, for the variations $\eta_i(x)$.
    /// </summary>
    public Expression SecondVariation(params Expression[] eta)
    {
        var d = Derivatives(eta);
        Expression sum = Zero;
        for (int i = 0; i < Functions; i++)
        {
            for (int k = 0; k <= Order; k++)
            {
                var first = Partial(Lagrangian, Y[i][k]);
                for (int j = 0; j < Functions; j++)
                {
                    for (int m = 0; m <= Order; m++)
                    {
                        sum += Partial(first, Y[j][m]) * d[i][k] * d[j][m];
                    }
                }
            }
        }

        return sum.Tidy();
    }

    private Expression[][] Derivatives(Expression[] eta)
    {
        ArgumentNullException.ThrowIfNull(eta);
        if (eta.Length != Functions)
        {
            throw new ArgumentException($"One variation per function is needed ({Functions}).", nameof(eta));
        }

        using (Steps.Suppress())
        {
            return [.. eta.Select(e => Enumerable.Range(0, Order + 1).Select(k => OdeSolver.Derivative(e, X, k)).ToArray())];
        }
    }

    /// <summary>
    /// The Legendre condition: the matrix $\partial^2 L / \partial y_i^{(n)} \partial y_j^{(n)}$ must be positive semidefinite along a
    /// minimum (negative semidefinite along a maximum). This is <b>necessary only</b>: it never proves that an extremal is a minimum.
    /// </summary>
    public Matrix Legendre()
    {
        var a = new Expression[Functions, Functions];
        for (int i = 0; i < Functions; i++)
        {
            var first = Partial(Lagrangian, Y[i][Order]);
            for (int j = 0; j < Functions; j++)
            {
                a[i, j] = Simple(Partial(first, Y[j][Order]));
            }
        }

        return new Matrix(a);
    }

    /// <summary>
    /// Solves the Euler-Lagrange equation of one function with <see cref="DifferentialSolver"/>: initial or boundary values go to the result
    /// (<c>.Through((0, 0), (1, 1))</c>). If there is no closed form, the status is <see cref="SolutionStatus.Unknown"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Several functions, or $L$ is not regular ($\partial^2 L/\partial y^{(n)2} = 0$): the equation then
    /// does not determine the highest derivative.</exception>
    public DifferentialSolution Solve()
    {
        if (Functions != 1)
        {
            throw new InvalidOperationException("Several functions: use SolveSystem().");
        }

        int order = 2 * Order;
        var (highest, a) = Highest();
        var e = EulerLagrange().Equations[0];
        var top = Y[0][order];
        DifferentialSolution Attempt(Expression equation) => Solver.Differential(order, (x, y) =>
        {
            var g = equation.Substitute(X.Name, Expression.Variable("__x"));
            for (int k = order; k >= 0; k--)
            {
                g = g.Substitute(Y[0][k].Name, Expression.Variable($"__y{k}"));
            }

            for (int k = order; k >= 0; k--)
            {
                g = g.Substitute($"__y{k}", y[k]);
            }

            return g.Substitute("__x", x);
        });

        DifferentialSolution? direct = null;
        try { direct = Attempt(e); }
        catch (Exception ex) when (ex is ArithmeticException or NotSupportedException or InvalidOperationException) { }
        if (direct is { Status: not SolutionStatus.Unknown })
        {
            return direct;
        }

        var explicitForm = Simple(top - highest[0]);
        var second = Attempt(explicitForm);
        if (second.Status == SolutionStatus.Unknown || a[0, 0].GetVariables().Count == 0 || Y[0].Any(d => a[0, 0].DependsOn(d.Name)))
        {
            return second;
        }

        return second with { Requirements = [.. second.Requirements, new Requirement(new Condition.Relation(a[0, 0], RelationKind.NotEqual, Zero), "coefficient of the highest derivative")] };
    }

    /// <summary>
    /// Solves the Euler-Lagrange equations of several functions with first derivatives as a system of first order in
    /// $(y_1, \dots, y_m, y_1', \dots, y_m')$ with <see cref="DifferentialSystemSolver"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">$L$ is not regular, or contains second derivatives.</exception>
    public DifferentialSystemSolution SolveSystem()
    {
        if (Order != 1)
        {
            throw new InvalidOperationException("A system is built for first derivatives only.");
        }

        var (highest, _) = Highest();
        int m = Functions;
        return Solver.DifferentialSystem(2 * m, (t, u) =>
        {
            Expression Put(Expression g)
            {
                g = g.Substitute(X.Name, Expression.Variable("__x"));
                for (int i = 0; i < m; i++)
                {
                    g = g.Substitute(Y[i][1].Name, Expression.Variable($"__d{i}")).Substitute(Y[i][0].Name, Expression.Variable($"__y{i}"));
                }

                for (int i = 0; i < m; i++)
                {
                    g = g.Substitute($"__d{i}", u[m + i]).Substitute($"__y{i}", u[i]);
                }

                return g.Substitute("__x", t);
            }

            return [.. u.Skip(m), .. highest.Select(Put)];
        });
    }

    // the highest derivatives from the Euler-Lagrange equations, which are linear in them
    private (Expression[] Values, Expression[,] Coefficients) Highest()
    {
        var e = EulerLagrange().Equations;
        var top = Enumerable.Range(0, Functions).Select(i => Y[i][2 * Order]).ToArray();
        return LinearInHighest.Solve(e, top, "L is not regular: the Euler-Lagrange equations do not determine the highest derivatives");
    }
}

/// <summary>The Euler-Lagrange equations: each expression must vanish.</summary>
public sealed record EulerLagrangeEquations(ImmutableArray<Expression> Equations)
{
    /// <summary>The worked derivation.</summary>
    public Derivation Steps { get; init; } = new();

    /// <summary>The equation of a problem with one function.</summary>
    public Expression Equation => Equations is [var only] ? only : throw new InvalidOperationException("There are several equations: use Equations.");

    /// <summary>LaTeX: every equation with "= 0".</summary>
    public string ToLatex() => string.Join(@",\quad ", Equations.Select(e => e.ToLatex() + " = 0"));

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", Equations.Select(e => $"{e} = 0"));
}

/// <summary>A quantity that is constant along every extremal, with the reason.</summary>
public sealed record FirstIntegral(Expression Value, string Reason)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Value} = const ({Reason})";
}

/// <summary>Solves equations that are linear in the highest derivatives: $A a + r = 0$, by Cramer's rule or elimination.</summary>
internal static class LinearInHighest
{
    // the normal form expands cos(a - b) into cos a cos b + sin a sin b: with several angles the trigonometric simplifier reads better
    internal static Expression Neat(Expression e, bool severalAngles) => severalAngles ? e.Tidy().TrigSimplify() : OrdinaryDifferentialEquations.Normal(e);

    // true if sines and cosines of at least two different variables occur
    internal static bool SeveralAngles(IEnumerable<Expression> expressions)
    {
        var angles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in expressions)
        {
            Collect(e, false, angles);
        }

        return angles.Count > 1;
    }

    private static void Collect(Expression e, bool inside, HashSet<string> angles)
    {
        switch (e)
        {
            case VariableExpression v when inside: angles.Add(v.Name); break;
            case BinaryExpression b:
                Collect(b.Left, inside, angles);
                Collect(b.Right, inside, angles);
                break;
            case NegateExpression n: Collect(n.Operand, inside, angles); break;
            case FunctionExpression f: Collect(f.Argument, inside || f.FunctionName is "sin" or "cos", angles); break;
        }
    }

    public static (Expression[] Values, Expression[,] Coefficients) Solve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, string singular)
    {
        int n = unknowns.Count;
        var a = new Expression[n, n];
        var r = new Expression[n];
        Expression zero = Expression.Constant(Rational.Zero);
        using (Steps.Suppress())
        {
            bool several = SeveralAngles(equations);
            for (int i = 0; i < n; i++)
            {
                var rest = equations[i];
                for (int j = 0; j < n; j++)
                {
                    a[i, j] = equations[i].DependsOn(unknowns[j].Name)
                        ? Neat(equations[i].Differentiate(unknowns[j].Name), several) : zero;
                    if (unknowns.Any(u => a[i, j].DependsOn(u.Name)))
                    {
                        throw new InvalidOperationException("The equations are not linear in the highest derivatives.");
                    }

                    rest = rest.Substitute(unknowns[j].Name, zero);
                }

                r[i] = Neat(-rest, several);
            }

            var det = Neat(LinearSystems.Determinant(new Matrix(a)), several);
            if (det.IsZero || SymbolicIdentity.IsZero(det))
            {
                throw new InvalidOperationException(singular + " (the determinant of the coefficient matrix is zero).");
            }

            var values = new Expression[n];
            for (int k = 0; k < n; k++)
            {
                var replaced = (Expression[,])a.Clone();
                for (int i = 0; i < n; i++)
                {
                    replaced[i, k] = r[i];
                }

                var numerator = LinearSystems.Determinant(new Matrix(replaced));
                values[k] = several ? Neat(numerator, several) / det : Neat(numerator / det, several);
            }

            return (values, a);
        }
    }
}
