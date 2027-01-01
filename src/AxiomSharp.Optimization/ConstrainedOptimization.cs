using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Poly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

/// <summary>
/// Constrained optimization methods: minimise $f(x)$ subject to $h_i(x)=0$ and $g_j(x)\le0$.
/// </summary>
/// <remarks>
/// <para>
/// Objective and constraints are symbolic <see cref="Expression"/>s in <c>x0</c>, <c>x1</c>, ... (or the variables of the overloads taking
/// <c>Expression[] variables</c>). Inequalities use the convention $g(x)\le0$. Gradients and Hessians are derived symbolically and
/// evaluated exactly. All solvers report the multipliers $\lambda_i$ (one per constraint, in the order given) and, if there are inequalities,
/// the slacks $-g_j(x)$; both are <c>null</c> when empty (a <see cref="Vector"/> cannot have dimension 0).
/// </para>
/// <para>Every iteration (or outer round) is reported through <see cref="Steps"/>.</para>
/// </remarks>
public static partial class ConstrainedOptimization
{
    /// <summary>
    /// Constraint types
    /// </summary>
    public enum ConstraintType
    {
        /// <summary>
        /// Equality constraint $h(x)=0$.
        /// </summary>
        Equality,    // h(x) = 0
        /// <summary>
        /// Inequality constraint $g(x)\le 0$.
        /// </summary>
        Inequality   // g(x) <= 0
    }

    /// <summary>
    /// Represents a constraint
    /// </summary>
    /// <remarks>
    /// $h(x)=0$ for <see cref="ConstraintType.Equality"/>, $g(x)\le0$ for <see cref="ConstraintType.Inequality"/>.
    /// </remarks>
    public record Constraint(Expression Function, ConstraintType Type);

    /// <summary>
    /// Result of constrained optimization
    /// </summary>
    /// <remarks>
    /// <c>LagrangeMultipliers</c>: one value per constraint in the order given (estimates for the penalty and barrier methods); <c>null</c> if there are no constraints.
    /// <c>SlackVariables</c>: $-g_j(x)$ for the inequality constraints in the order given ($\ge0$ at feasible points); <c>null</c> if there are none.
    /// </remarks>
    public partial record ConstrainedOptimizationResult(
        Vector Solution,
        Expression ObjectiveValue,
        Vector? LagrangeMultipliers,
        Vector? SlackVariables,
        int Iterations,
        bool Converged,
        OptimizationMethod Method)
    {
        /// <summary>The method as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;

        /// <summary>The solution as exact numbers.</summary>
        public Rational[] Point => ToArray(Solution, null);
    }

    // ------------------------------------------------------------------ constraint set

    /// <summary>
    /// Second-order sufficient condition for a local minimum at a point of the Lagrange system (equality constraints only).
    /// </summary>
    /// <remarks>
    /// With the Hessian $H=\nabla^2f(x)+\sum_i\lambda_i\nabla^2h_i(x)$ of the Lagrangian and a basis $Z$ of the tangent space
    /// $\{d:\nabla h(x)\,d=0\}$, the test is whether $Z^{\top}HZ$ is positive definite; then $x$ is a strict local minimiser. The basis comes from
    /// exact row reduction of the constraint Jacobian, and definiteness is decided by exact pivots (all pivots of the Schur complements positive).
    /// It returns <c>false</c> when the point is infeasible, the reduced Hessian is not positive definite (a saddle or a degenerate case), so a
    /// <c>false</c> does not prove that the point is not a minimum.
    /// </remarks>
    /// <exception cref="ArgumentException">Some constraint is an inequality, or the dimensions differ.</exception>
    public static bool IsSecondOrderSufficient(Expression objective, IReadOnlyList<Constraint> constraints, Vector point, Vector? multipliers, EvaluationContext? context = null) =>
        IsSecondOrderSufficient(objective, constraints, DefaultVariables(point.Dimension), ToArray(point, context),
            multipliers is null ? [] : ToArray(multipliers, context), context);

    /// <summary>The second-order sufficiency test for an objective in the given variables (see the <see cref="Vector"/> overload).</summary>
    public static bool IsSecondOrderSufficient(Expression objective, IReadOnlyList<Constraint> constraints, Expression[] variables, Rational[] point,
        Rational[] multipliers, EvaluationContext? context = null)
    {
        int n = variables.Length;
        if (point.Length != n)
        {
            throw new ArgumentException("The point must have one coordinate per variable.", nameof(point));
        }

        if (multipliers.Length != constraints.Count)
        {
            throw new ArgumentException("There must be one multiplier per constraint.", nameof(multipliers));
        }

        if (constraints.Any(c => c.Type != ConstraintType.Equality))
        {
            throw new ArgumentException("The second-order test handles equality constraints only.", nameof(constraints));
        }

        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(constraints, variables, context, true);
        if (cs.Values(point).Any(v => !v.IsZero))
        {
            return false;
        }

        int m = cs.M;
        var jac = Zeros(m, n);
        var h = f.H!(point);
        for (int i = 0; i < m; i++)
        {
            var g = cs.C[i].G(point);
            var hi = cs.C[i].H!(point);
            for (int j = 0; j < n; j++)
            {
                jac[i, j] = g[j];
                for (int l = 0; l < n; l++)
                {
                    h[j, l] += multipliers[i] * hi[j, l];
                }
            }
        }
        var basis = TangentBasis(jac, n);
        int k = basis.Count;
        var reduced = Zeros(k, k);
        for (int a = 0; a < k; a++)
        {
            var hz = new Rational[n];
            for (int j = 0; j < n; j++)
            {
                for (int l = 0; l < n; l++)
                {
                    hz[j] += h[j, l] * basis[a][l];
                }
            }

            for (int b = 0; b < k; b++)
            {
                reduced[a, b] = Dot(basis[b], hz);
            }
        }
        return IsPositiveDefinite(reduced, k);
    }

    // basis of the null space of the m x n matrix a (columns of the free variables of its reduced row echelon form)
    private static List<Rational[]> TangentBasis(Rational[,] a, int n)
    {
        var (r, pivots) = RowReduce(a);
        var isPivot = new bool[n];
        foreach (int c in pivots)
        {
            isPivot[c] = true;
        }

        var basis = new List<Rational[]>();
        for (int free = 0; free < n; free++)
        {
            if (isPivot[free])
            {
                continue;
            }

            var z = Zeros(n);
            z[free] = Rational.One;
            for (int i = 0; i < pivots.Count; i++)
            {
                z[pivots[i]] = -r[i, free];
            }

            basis.Add(z);
        }
        return basis;
    }

    // exact Schur-complement test: a symmetric matrix is positive definite iff every pivot in turn is positive
    private static bool IsPositiveDefinite(Rational[,] s, int k)
    {
        for (int i = 0; i < k; i++)
        {
            var d = s[i, i];
            if (!d.IsPositive)
            {
                return false;
            }

            for (int j = i + 1; j < k; j++)
            {
                if (s[j, i].IsZero)
                {
                    continue;
                }

                var factor = s[j, i] / d;
                for (int l = i + 1; l < k; l++)
                {
                    s[j, l] -= factor * s[i, l];
                }
            }
        }
        return true;
    }

    private sealed class ConSet
    {
        public required Smooth[] C { get; init; }
        public required ConstraintType[] T { get; init; }
        public int M => C.Length;

        public static ConSet Build(IReadOnlyList<Constraint> constraints, Expression[] vars, EvaluationContext? ctx, bool hessian) => new()
        {
            C = constraints.Select(c => Smooth.FromExpression(c.Function, vars, ctx, hessian)).ToArray(),
            T = constraints.Select(c => c.Type).ToArray(),
        };

        public Rational[] Values(Rational[] x) => C.Select(c => c.F(x)).ToArray();

        public Rational Violation(Rational[] x)
        {
            var v = Rational.Zero;
            for (int i = 0; i < M; i++)
            {
                var val = C[i].F(x);
                var viol = T[i] == ConstraintType.Equality ? Rational.Abs(val) : (val > Rational.Zero ? val : Rational.Zero);
                if (viol > v)
                {
                    v = viol;
                }
            }
            return v;
        }

        public Vector? Slacks(Rational[] x)
        {
            var s = new List<Rational>();
            for (int i = 0; i < M; i++)
            {
                if (T[i] == ConstraintType.Inequality)
                {
                    s.Add(-C[i].F(x));
                }
            }

            return ToVectorOrNull(s.ToArray());
        }
    }

    private static ConstrainedOptimizationResult Result(Smooth f, ConSet cs, Rational[] x, Rational[] lambda, int iterations, bool converged, OptimizationMethod method) =>
        new(ToVector(x), Expression.Constant(f.F(x)), ToVectorOrNull(lambda), cs.Slacks(x), iterations, converged, method);

    private static (Expression[] Vars, Rational[] Start) Default(Vector start, EvaluationContext? ctx) =>
        (DefaultVariables(start.Dimension), ToArray(start, ctx));

    // ------------------------------------------------------------------ Lagrange multipliers

    /// <summary>
    /// Lagrange multiplier method; inequality constraints are handled through the KKT conditions
    /// </summary>
    /// <remarks>
    /// Solves $\nabla_xL=0$, $h(x)=0$ with $L(x,\lambda)=f(x)+\sum_i\lambda_ih_i(x)$. With inequalities $g_j(x)\le0$ every active set $W$
    /// is tried: the constraints in $W$ become equations, the others are dropped ($\mu_j=0$), and a solution is kept if it is feasible and
    /// $\mu_j\ge0$ for $j\in W$. The KKT point with the smallest objective value is returned; <c>Converged</c> is <c>false</c> if none is found
    /// (for example when the objective is unbounded below).
    /// <para>
    /// If objective and constraints are polynomials with rational coefficients of degree at most 4 in at most 4 variables, each system is
    /// solved exactly (all real solutions, checked exactly against the KKT conditions; the start is not used and irrational coordinates stay
    /// exact expressions). Otherwise, and for a system that cannot be solved completely (for example infinitely many solutions), Newton's
    /// method runs from the start with exact linear solves, at most <c>maxIterations</c> (100 per active set) iterations; it finds at most
    /// one point per set, so a KKT point can be missed. There are $2^k$ sets for $k$ inequalities, therefore $k\le10$.
    /// </para>
    /// <para>A KKT point need not be a minimum, and the smallest value among them is the global minimum only if a minimum exists.</para>
    /// <para>
    /// Polynomial equality constraints that are linear combinations of earlier ones (for example $2x+2y=2$ after $x+y=1$) are removed
    /// first and get the multiplier $0$; the multipliers of dependent constraints are not unique, this is one valid choice. If such a
    /// combination reads $0=d\ne0$ the problem is infeasible: <c>Converged</c> is <c>false</c> and the method name says so.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">More than 10 inequality constraints.</exception>
    public static ConstrainedOptimizationResult LagrangeMultipliers(Expression objective, List<Constraint> constraints, Vector initialPoint,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return LagrangeMultipliers(objective, constraints, v, s, maxIterations, tolerance, context);
    }

    /// <summary>Lagrange multiplier method for an objective in the given variables.</summary>
    public static ConstrainedOptimizationResult LagrangeMultipliers(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (redundant, inconsistent) = DependentEqualities(constraints, variables);
        if (inconsistent)
        {
            Steps.Add("The equality constraints are inconsistent: the problem is infeasible");
            var f = Smooth.FromExpression(objective, variables, context, false);
            var cs = ConSet.Build(constraints, variables, context, false);
            return Result(f, cs, start, Zeros(constraints.Count), 0, false, OptimizationMethod.LagrangeMultipliers) with { Description = "Lagrange (infeasible: inconsistent equalities)" };
        }

        if (redundant.Count > 0)
        {
            Steps.Add($"Constraints {string.Join(", ", redundant.Select(i => i + 1))} are linear combinations of other equalities: they are removed and get the multiplier 0");
            var kept = Enumerable.Range(0, constraints.Count).Where(i => !redundant.Contains(i)).ToArray();
            var reduced = LagrangeMultipliers(objective, [.. kept.Select(i => constraints[i])], variables, start, maxIterations, tolerance, context);
            var multipliers = Enumerable.Repeat((Expression)Expression.Constant(Rational.Zero), constraints.Count).ToArray();
            for (int k = 0; k < kept.Length && reduced.LagrangeMultipliers is not null; k++)
            {
                multipliers[kept[k]] = reduced.LagrangeMultipliers[k];
            }

            return reduced with { LagrangeMultipliers = new Vector(multipliers) };
        }

        if (constraints.Count == 0)
        {
            var u = UnconstrainedOptimization.NewtonsMethod(objective, variables, start, maxIterations, Tol(tolerance), context);
            return new ConstrainedOptimizationResult(u.Solution, u.ObjectiveValue, null, null, u.Iterations, u.Converged, OptimizationMethod.LagrangeMultipliers) { Description = "Lagrange (unconstrained)" };
        }

        return constraints.Any(c => c.Type != ConstraintType.Equality)
            ? ActiveSets(objective, constraints, variables, start, maxIterations, Tol(tolerance), context)
            : Stationary(objective, constraints, variables, start, maxIterations, Tol(tolerance), context);
    }

    // Polynomial equalities that are linear combinations of the earlier ones (as polynomials, constant term included) are redundant; if only
    // the parts without the constant term depend on each other, a combination of the equalities reads 0 = d != 0.
    private static (List<int> Redundant, bool Inconsistent) DependentEqualities(IReadOnlyList<Constraint> constraints, Expression[] variables)
    {
        var redundant = new List<int>();
        var unknowns = variables.OfType<VariableExpression>().ToArray();
        if (unknowns.Length != variables.Length || constraints.All(c => c.Type != ConstraintType.Equality))
        {
            return (redundant, false);
        }

        var ring = new MultivariatePolynomialRing(VariableList.Of(unknowns));
        var polynomials = new List<(int Index, Poly Value)>();
        for (int i = 0; i < constraints.Count; i++)
        {
            if (constraints[i].Type == ConstraintType.Equality && ring.TryFromExpression(constraints[i].Function) is { } p)
            {
                polynomials.Add((i, p));
            }
        }

        var monomials = polynomials.SelectMany(p => p.Value.Terms).Select(t => t.Monomial).Where(m => !m.IsOne).Distinct().ToArray();
        var kept = new List<Rational[]>();
        int rank = 0;
        foreach (var (index, p) in polynomials)
        {
            var row = Zeros(monomials.Length + 1);
            foreach (var (monomial, coefficient) in p.Terms)
            {
                row[monomial.IsOne ? monomials.Length : Array.IndexOf(monomials, monomial)] = coefficient;
            }

            var (_, pivots) = RowReduce(Stack([.. kept, row], monomials.Length + 1));
            int withRow = pivots.Count(c => c < monomials.Length);
            if (withRow > rank)
            {
                kept.Add(row);
                rank = withRow;
            }
            else if (pivots.Count > withRow)
            {
                return (redundant, true);
            }
            else
            {
                redundant.Add(index);
            }
        }

        return (redundant, false);

        static Rational[,] Stack(IReadOnlyList<Rational[]> rows, int columns)
        {
            var matrix = new Rational[rows.Count, columns];
            for (int r = 0; r < rows.Count; r++)
            {
                for (int j = 0; j < columns; j++)
                {
                    matrix[r, j] = rows[r][j];
                }
            }

            return matrix;
        }
    }

    // Newton's method on grad L = 0, h = 0 (equality constraints), one point near the start
    private static ConstrainedOptimizationResult Newton(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, int maxIterations, Rational tol, EvaluationContext? context)
    {
        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(constraints, variables, context, true);
        int n = variables.Length, m = cs.M;
        if (m == 0)
        {
            var u = UnconstrainedOptimization.NewtonsMethod(objective, variables, start, maxIterations, tol, context);
            return new ConstrainedOptimizationResult(u.Solution, u.ObjectiveValue, null, null, u.Iterations, u.Converged, OptimizationMethod.LagrangeMultipliers) { Description = "Lagrange (unconstrained)" };
        }
        int bits = Bits(context);
        var x = start;
        var lam = Zeros(m);
        {
            // least-squares start for the multipliers: minimise |grad f + A^T lambda|, i.e. (A A^T) lambda = -A grad f
            var g0 = f.G(x);
            var rows = cs.C.Select(c => c.G(x)).ToArray();
            var AAt = Zeros(m, m);
            var rhs0 = Zeros(m);
            for (int i = 0; i < m; i++)
            {
                rhs0[i] = -Dot(rows[i], g0);
                for (int j = 0; j < m; j++)
                {
                    AAt[i, j] = Dot(rows[i], rows[j]);
                }
            }
            lam = Solve(AAt, rhs0) ?? lam;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Solve $\\nabla_x L = 0,\\ h = 0$ for $(x,\\lambda)$ by Newton's method", @"L(x,\lambda) = f(x) + \sum_i \lambda_i h_i(x)", rule: "Lagrange multipliers");
        }

        int k = 0;
        bool converged = false;
        var limit = DivergenceLimit(start);
        for (; ; k++)
        {
            var gf = f.G(x);
            var h = cs.Values(x);
            var F = new Rational[n + m];
            var Jm = Zeros(n + m, n + m);
            var Hf = f.H!(x);
            var grads = cs.C.Select(c => c.G(x)).ToArray();
            for (int j = 0; j < n; j++)
            {
                F[j] = gf[j];
                for (int i = 0; i < m; i++) { F[j] += lam[i] * grads[i][j]; Jm[j, n + i] = grads[i][j]; Jm[n + i, j] = grads[i][j]; }
                for (int l = 0; l < n; l++)
                {
                    Jm[j, l] = Hf[j, l];
                }
            }
            for (int i = 0; i < m; i++)
            {
                var Hi = cs.C[i].H!(x);
                for (int j = 0; j < n; j++)
                {
                    for (int l = 0; l < n; l++)
                    {
                        Jm[j, l] += lam[i] * Hi[j, l];
                    }
                }

                F[n + i] = h[i];
            }
            var norm2 = NormSquared(F);
            Iteration(k, x, f.F(x), norm2, tol);
            if (norm2 < tol * tol) { converged = true; break; }
            if (k >= maxIterations)
            {
                break;
            }

            var dz = Solve(Jm, Negate(F));
            if (dz is null) { Steps.Add("The KKT matrix is singular: Newton's method cannot continue"); break; }
            x = Limit(Add(x, dz[..n], Rational.One), bits);
            lam = Limit(Add(lam, dz[n..], Rational.One), bits);
            if (Diverged(x, limit)) { k++; break; }
        }
        return Result(f, cs, x, lam, k, converged, OptimizationMethod.LagrangeMultipliers);
    }

    // Feasible outer rounds whose inner minimisation ran out of iterations in a row: the penalised function has no minimiser in reach.
    private static bool NoMinimiser(int unfinishedRounds)
    {
        if (unfinishedRounds < 3)
        {
            return false;
        }

        Steps.Add("The inner minimisation does not finish although the point is feasible: not converged (the problem may be unbounded)");
        return true;
    }

    // ------------------------------------------------------------------ penalty

    /// <summary>
    /// Penalty method for constrained optimization
    /// </summary>
    /// <remarks>
    /// Minimises $P_\mu(x)=f(x)+\frac{\mu}{2}\sum h_i(x)^2+\frac{\mu}{2}\sum\max(0,g_j(x))^2$ with BFGS for $\mu=\mu_0,10\mu_0,\dots$ (at most 10 outer rounds), using the exact piecewise gradient
    /// $\nabla f+\mu\sum h_i\nabla h_i+\mu\sum\max(0,g_j)\nabla g_j$ (no <c>abs</c> needed). Stops when the largest constraint violation is below the tolerance. The solution of the penalised problem violates the constraints by $O(1/\mu)$; the reported multiplier estimates are $\mu h_i$ and $\mu\max(0,g_j)$.
    /// </remarks>
    public static ConstrainedOptimizationResult PenaltyMethod(Expression objective, List<Constraint> constraints, Vector initialPoint,
        Rational initialPenalty = default, int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return PenaltyMethod(objective, constraints, v, s, initialPenalty, maxIterations, tolerance, context);
    }

    /// <summary>Penalty method for an objective in the given variables.</summary>
    public static ConstrainedOptimizationResult PenaltyMethod(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, Rational initialPenalty = default, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var tol = Tol(tolerance);
        var mu = initialPenalty == default ? new Rational(10) : initialPenalty;
        var f = Smooth.FromExpression(objective, variables, context, false);
        var cs = ConSet.Build(constraints, variables, context, false);
        int bits = Bits(context);
        var x = start;
        int total = 0;
        bool converged = false;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Minimise the penalised function for growing $\\mu$", @"P_\mu(x) = f + \frac{\mu}{2}\Bigl(\sum h_i^2 + \sum \max(0,g_j)^2\Bigr)", rule: "penalty method");
        }

        Rational[] lam = Zeros(cs.M);
        var limit = DivergenceLimit(start);
        int innerLimit = Math.Max(maxIterations / 10, 1), unfinished = 0;
        for (int outer = 0; outer < 10; outer++)
        {
            var muLocal = mu;
            var p = new Smooth
            {
                N = f.N,
                F = z =>
                {
                    var val = f.F(z);
                    for (int i = 0; i < cs.M; i++)
                    {
                        var c = cs.C[i].F(z);
                        if (cs.T[i] == ConstraintType.Inequality && c < Rational.Zero)
                        {
                            continue;
                        }

                        val += muLocal / 2 * c * c;
                    }
                    return val;
                },
                G = z =>
                {
                    var g = f.G(z);
                    for (int i = 0; i < cs.M; i++)
                    {
                        var c = cs.C[i].F(z);
                        if (cs.T[i] == ConstraintType.Inequality && c < Rational.Zero)
                        {
                            continue;
                        }

                        g = Add(g, cs.C[i].G(z), muLocal * c);
                    }
                    return g;
                },
            };
            var r = Solvers.Bfgs(p, x, innerLimit, tol, bits, limit);
            x = r.X;
            total += r.Iterations;
            var viol = cs.Violation(x);
            for (int i = 0; i < cs.M; i++)
            {
                var c = cs.C[i].F(x);
                lam[i] = cs.T[i] == ConstraintType.Equality ? mu * c : mu * (c > Rational.Zero ? c : Rational.Zero);
            }
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Penalty round {outer + 1}"))
                {
                    Value("Penalty parameter", @"\mu", mu);
                    Values("Minimiser of $P_\\mu$", @"\mathbf{x}", x);
                    Value("Largest constraint violation", @"\max\text{viol}", viol);
                }
            }

            if (Diverged(x, limit)) { break; }
            bool exhausted = !r.Converged && r.Iterations >= innerLimit;
            if (viol < tol && !exhausted) { converged = true; break; }
            unfinished = viol < tol ? unfinished + 1 : 0;
            if (NoMinimiser(unfinished)) { break; }
            mu *= 10;
        }
        return Result(f, cs, x, lam, total, converged, OptimizationMethod.Penalty);
    }

    // ------------------------------------------------------------------ barrier

    /// <summary>
    /// Barrier method for inequality constraints and linear equality constraints
    /// </summary>
    /// <remarks>
    /// Minimises $B_\mu(x)=f(x)-\mu\sum_j\ln(-g_j(x))$ with damped Newton steps (exact gradient $\nabla f-\mu\sum\frac{\nabla g_j}{g_j}$ and Hessian $\nabla^2f-\mu\sum\left(\frac{\nabla^2g_j}{g_j}-\frac{\nabla g_j\nabla g_j^{\top}}{g_j^2}\right)$; $\ln$ to context accuracy) for decreasing $\mu$ ($\mu\leftarrow\mu/10$);
    /// the step length is halved until the new point is strictly feasible and the Armijo condition holds. The start point must be strictly feasible ($g_j\lt0$). Stops when $m\mu\lt$ tolerance (the duality gap of the barrier path); the multiplier estimates are $-\mu/g_j$. Linear equality constraints $Ax=b$ are eliminated exactly by row reduction (some variables become affine functions of the others), so every iterate satisfies them exactly;
    /// their multipliers are solved from the stationarity condition $\nabla f+\sum_j\lambda_j\nabla g_j+A^{\top}\nu=0$. Equality constraints that are not linear are rejected.
    /// <c>Converged</c> is <c>false</c> if the iterates diverge (beyond $10^{20}$ times the size of the start point, as for an unbounded
    /// problem) or the last inner minimisation runs out of iterations.
    /// </remarks>
    public static ConstrainedOptimizationResult BarrierMethod(Expression objective, List<Constraint> inequalityConstraints, Vector initialPoint,
        Rational initialBarrier = default, int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return BarrierMethod(objective, inequalityConstraints, v, s, initialBarrier, maxIterations, tolerance, context);
    }

    /// <summary>Barrier method for an objective in the given variables.</summary>
    /// <remarks>
    /// A start point that is not strictly feasible is first moved into the interior by a phase I: the auxiliary problem minimises a slack $s$
    /// subject to $g_j(x) - s \lt 0$, started at $s = \max_j g_j(x_0) + 1$, and stops as soon as an iterate has $g_j(x) \lt 0$ for all $j$.
    /// If the phase I reaches its tolerance with $s \ge 0$, the inequalities have no strictly feasible point and an <see cref="ArgumentException"/> is thrown.
    /// </remarks>
    /// <exception cref="ArgumentException">An equality constraint is not linear, the equalities are inconsistent, or the constraints have no strictly feasible point.</exception>
    public static ConstrainedOptimizationResult BarrierMethod(Expression objective, IReadOnlyList<Constraint> inequalityConstraints,
        Expression[] variables, Rational[] start, Rational initialBarrier = default, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        if (inequalityConstraints.Any(c => c.Type == ConstraintType.Equality))
        {
            return BarrierWithEqualities(objective, inequalityConstraints, variables, start, initialBarrier, maxIterations, tolerance, context);
        }

        var cs = ConSet.Build(inequalityConstraints, variables, context, false);
        if (cs.Values(start).Any(g => g >= Rational.Zero))
        {
            start = StrictlyFeasiblePoint(inequalityConstraints, variables, start, maxIterations, tolerance, context);
        }

        return BarrierCore(objective, inequalityConstraints, variables, start, initialBarrier, maxIterations, tolerance, context, null).Result;
    }

    // Eliminates the linear equalities: pivot variables of the reduced row echelon form of A x = b are affine in the free ones.
    private static ConstrainedOptimizationResult BarrierWithEqualities(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, Rational initialBarrier, int maxIterations, Rational tolerance, EvaluationContext? context)
    {
        int n = variables.Length;
        var equal = Enumerable.Range(0, constraints.Count).Where(i => constraints[i].Type == ConstraintType.Equality).ToArray();
        var unequal = Enumerable.Range(0, constraints.Count).Where(i => constraints[i].Type != ConstraintType.Equality).ToArray();
        var equalities = ConSet.Build(equal.Select(i => constraints[i]).ToArray(), variables, context, true);
        var a = Zeros(equal.Length, n);
        var augmented = new Rational[equal.Length, n + 1];
        var origin = Zeros(n);
        for (int r = 0; r < equal.Length; r++)
        {
            var h = equalities.C[r].ConstantHessian;
            if (h is null || h.Cast<Rational>().Any(v => !v.IsZero))
            {
                throw new ArgumentException("The barrier method handles only linear equality constraints.", nameof(constraints));
            }

            var gradient = equalities.C[r].G(origin);
            for (int j = 0; j < n; j++)
            {
                a[r, j] = augmented[r, j] = gradient[j];
            }

            augmented[r, n] = -equalities.C[r].F(origin);
        }

        var (rows, pivots) = RowReduce(augmented);
        if (pivots.Contains(n))
        {
            throw new ArgumentException("The equality constraints are inconsistent.", nameof(constraints));
        }

        var free = Enumerable.Range(0, n).Where(j => !pivots.Contains(j)).ToArray();
        var replacements = new Expression[pivots.Count];
        for (int r = 0; r < pivots.Count; r++)
        {
            Expression value = Expression.Constant(rows[r, n]);
            foreach (int j in free)
            {
                if (!rows[r, j].IsZero)
                {
                    value -= Expression.Constant(rows[r, j]) * variables[j];
                }
            }

            replacements[r] = value;
        }

        Expression Reduce(Expression f)
        {
            for (int r = 0; r < pivots.Count; r++)
            {
                f = f.Substitute(variables[pivots[r]], replacements[r]);
            }

            return f;
        }

        var x = (Rational[])start.Clone();
        ConstrainedOptimizationResult? inner = null;
        if (free.Length > 0)
        {
            var reduced = unequal.Select(i => new Constraint(Reduce(constraints[i].Function), ConstraintType.Inequality)).ToList();
            inner = BarrierMethod(Reduce(objective), reduced, free.Select(j => variables[j]).ToArray(), free.Select(j => start[j]).ToArray(),
                initialBarrier, maxIterations, tolerance, context);
            var z = ToArray(inner.Solution, context);
            for (int k = 0; k < free.Length; k++)
            {
                x[free[k]] = z[k];
            }
        }

        for (int r = 0; r < pivots.Count; r++)
        {
            var value = rows[r, n];
            foreach (int j in free)
            {
                value -= rows[r, j] * x[j];
            }

            x[pivots[r]] = value;
        }

        var f = Smooth.FromExpression(objective, variables, context, false);
        var all = ConSet.Build(constraints, variables, context, false);
        if (free.Length == 0 && unequal.Any(i => all.C[i].F(x) >= Rational.Zero))
        {
            throw new ArgumentException("The inequality constraints have no strictly feasible point, so the barrier method cannot start.", nameof(constraints));
        }

        var lambda = Zeros(constraints.Count);
        if (inner?.LagrangeMultipliers is { } multipliers)
        {
            var mu = ToArray(multipliers, context);
            for (int k = 0; k < unequal.Length; k++)
            {
                lambda[unequal[k]] = mu[k];
            }
        }

        // stationarity: A^T nu = -(grad f + sum mu_j grad g_j), solved on a set of independent equalities
        var residual = f.G(x);
        foreach (int i in unequal)
        {
            residual = Add(residual, all.C[i].G(x), lambda[i]);
        }

        var transposed = new Rational[n, equal.Length + 1];
        for (int j = 0; j < n; j++)
        {
            for (int r = 0; r < equal.Length; r++)
            {
                transposed[j, r] = a[r, j];
            }

            transposed[j, equal.Length] = -residual[j];
        }

        // only the pivot variables determine nu (the free components vanish at a stationary point of the reduced problem)
        var system = new Rational[pivots.Count, equal.Length + 1];
        for (int r = 0; r < pivots.Count; r++)
        {
            for (int k = 0; k <= equal.Length; k++)
            {
                system[r, k] = transposed[pivots[r], k];
            }
        }

        var (solved, columns) = RowReduce(system);
        for (int r = 0; r < columns.Count; r++)
        {
            if (columns[r] < equal.Length)
            {
                lambda[equal[columns[r]]] = solved[r, equal.Length];
            }
        }

        return Result(f, all, x, lambda, inner?.Iterations ?? 0, inner?.Converged ?? true, OptimizationMethod.Barrier);
    }

    // reduced row echelon form over the rationals; returns the reduced matrix and the pivot column of each non-zero row
    private static (Rational[,] Rows, List<int> Pivots) RowReduce(Rational[,] matrix)
    {
        var r = (Rational[,])matrix.Clone();
        int m = r.GetLength(0), n = r.GetLength(1);
        var pivots = new List<int>();
        for (int c = 0, row = 0; c < n && row < m; c++)
        {
            int p = -1;
            for (int i = row; i < m; i++)
            {
                if (!r[i, c].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            for (int j = 0; j < n; j++)
            {
                (r[row, j], r[p, j]) = (r[p, j], r[row, j]);
            }

            var pivot = r[row, c];
            for (int j = 0; j < n; j++)
            {
                r[row, j] /= pivot;
            }

            for (int i = 0; i < m; i++)
            {
                if (i == row || r[i, c].IsZero)
                {
                    continue;
                }

                var factor = r[i, c];
                for (int j = 0; j < n; j++)
                {
                    r[i, j] -= factor * r[row, j];
                }
            }

            pivots.Add(c);
            row++;
        }

        return (r, pivots);
    }

    // Phase I of the barrier method: min s subject to g_j(x) - s < 0 in the variables (x, s). Named symbols are shared by name,
    // so the slack gets a name that no variable uses.
    private static Rational[] StrictlyFeasiblePoint(IReadOnlyList<Constraint> constraints, Expression[] variables, Rational[] start,
        int maxIterations, Rational tolerance, EvaluationContext? context)
    {
        int n = variables.Length;
        var cs = ConSet.Build(constraints, variables, context, false);
        var names = variables.OfType<VariableExpression>().Select(v => v.Symbol.Name).ToHashSet();
        string slackName = "s";
        while (names.Contains(slackName))
        {
            slackName += "'";
        }

        var slack = Expression.Variable(slackName);
        var aux = new Expression[n + 1];
        variables.CopyTo(aux, 0);
        aux[n] = slack;
        var auxConstraints = constraints.Select(c => new Constraint(c.Function - slack, ConstraintType.Inequality)).ToList();
        var x0 = new Rational[n + 1];
        start.CopyTo(x0, 0);
        x0[n] = cs.Values(start).Max() + Rational.One;
        var (_, x, stopped) = BarrierCore(slack, auxConstraints, aux, x0, default, maxIterations, tolerance, context,
            y => cs.Values(y[..n]).All(g => g < Rational.Zero));
        if (stopped)
        {
            return x[..n];
        }

        throw new ArgumentException("The inequality constraints have no strictly feasible point, so the barrier method cannot start.", nameof(constraints));
    }

    private static (ConstrainedOptimizationResult Result, Rational[] X, bool Stopped) BarrierCore(Expression objective,
        IReadOnlyList<Constraint> inequalityConstraints, Expression[] variables, Rational[] start, Rational initialBarrier,
        int maxIterations, Rational tolerance, EvaluationContext? context, Func<Rational[], bool>? stopWhen)
    {
        var tol = Tol(tolerance);
        var mu = initialBarrier == default ? new Rational(10) : initialBarrier;
        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(inequalityConstraints, variables, context, true);
        int bits = Bits(context);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        int n = variables.Length, m = cs.M;
        var x = start;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Minimise the barrier function for decreasing $\\mu$", @"B_\mu(x) = f(x) - \mu\sum_j \ln(-g_j(x))", rule: "barrier method");
        }

        Rational B(Rational[] z, Rational muV)
        {
            var val = f.F(z);
            foreach (var c in cs.C)
            {
                val -= muV * RationalMath.Ln(-c.F(z), digits);
            }

            return val;
        }

        int total = 0;
        bool converged = false;
        var lam = Zeros(m);
        bool stopped = false;
        bool diverged = false;
        var limit = DivergenceLimit(start);
        int innerLimit = Math.Max(maxIterations / 10, 1);
        for (int outer = 0; outer < 25; outer++)
        {
            int inner = 0;
            for (; inner < innerLimit; inner++)
            {
                if (stopWhen is not null && stopWhen(x)) { stopped = true; break; }
                var g = f.G(x);
                var H = f.H!(x);
                for (int j = 0; j < m; j++)
                {
                    var gj = cs.C[j].F(x);
                    var dgj = cs.C[j].G(x);
                    var Hj = cs.C[j].H!(x);
                    g = Add(g, dgj, -mu / gj);
                    for (int a = 0; a < n; a++)
                    {
                        for (int b = 0; b < n; b++)
                        {
                            H[a, b] += -mu * (Hj[a, b] / gj - dgj[a] * dgj[b] / (gj * gj));
                        }
                    }
                }
                if (NormSquared(g) < tol * tol)
                {
                    break;
                }

                var step = Solve(H, g);
                var d = step is null ? Negate(g) : Negate(step);
                var slope = Dot(g, d);
                if (slope >= Rational.Zero) { d = Negate(g); slope = Dot(g, d); }
                var b0 = B(x, mu);
                var alpha = Rational.One;
                Rational[]? xn = null;
                for (int ls = 0; ls < 60; ls++)
                {
                    var cand = Limit(Add(x, d, alpha), bits);
                    if (cs.Values(cand).All(gv => gv < Rational.Zero) && B(cand, mu) <= b0 + new Rational(1, 10_000) * alpha * slope) { xn = cand; break; }
                    alpha /= 2;
                }
                if (xn is null)
                {
                    break;
                }

                x = xn;
                if (Diverged(x, limit)) { diverged = true; inner++; break; }
            }
            total += inner;
            if (stopped)
            {
                break;
            }

            for (int j = 0; j < m; j++)
            {
                lam[j] = -mu / cs.C[j].F(x);
            }

            var gap = mu * m;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Barrier round {outer + 1}"))
                {
                    Value("Barrier parameter", @"\mu", mu);
                    Values("Minimiser of $B_\\mu$", @"\mathbf{x}", x);
                    Steps.AddFormula(gap < tol ? "Stopping criterion met" : "Stopping criterion not met", $"m\\mu = {Fmt(gap)} {(gap < tol ? "<" : @"\ge")} \\text{{tol}}");
                }
            }

            if (diverged) { break; }
            if (gap < tol)
            {
                converged = inner < innerLimit;
                if (!converged)
                {
                    Steps.Add("The inner iteration limit was reached before $B_\\mu$ was minimised: not converged");
                }

                break;
            }
            mu /= 10;
        }
        return (Result(f, cs, x, lam, total, converged, OptimizationMethod.Barrier), x, stopped);
    }

    // ------------------------------------------------------------------ augmented Lagrangian

    /// <summary>
    /// Augmented Lagrangian method (equality and inequality constraints)
    /// </summary>
    /// <remarks>
    /// Minimises $L_\rho(x,\lambda,\nu)=f+\sum_i\left(\lambda_ih_i+\frac{\rho}{2}h_i^2\right)+\frac{1}{2\rho}\sum_j\left(\max(0,\nu_j+\rho g_j)^2-\nu_j^2\right)$ with BFGS (exact gradient
    /// $\nabla f+\sum(\lambda_i+\rho h_i)\nabla h_i+\sum\max(0,\nu_j+\rho g_j)\nabla g_j$) and updates $\lambda_i\leftarrow\lambda_i+\rho h_i$, $\nu_j\leftarrow\max(0,\nu_j+\rho g_j)$; $\rho$ is multiplied by 10 if the violation does not drop to a quarter.
    /// Converges to the exact multipliers without letting $\rho\to\infty$. Stops when the violation and the complementarity $|\nu_jg_j|$ are below the tolerance.
    /// </remarks>
    public static ConstrainedOptimizationResult AugmentedLagrangian(Expression objective, List<Constraint> constraints, Vector initialPoint,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return AugmentedLagrangian(objective, constraints, v, s, maxIterations, tolerance, context);
    }

    /// <summary>Augmented Lagrangian method for an objective in the given variables.</summary>
    public static ConstrainedOptimizationResult AugmentedLagrangian(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var tol = Tol(tolerance);
        var f = Smooth.FromExpression(objective, variables, context, false);
        var cs = ConSet.Build(constraints, variables, context, false);
        int bits = Bits(context);
        int m = cs.M;
        var x = start;
        var lam = Zeros(m);
        var rho = new Rational(10);
        var previousViolation = cs.Violation(x);
        int total = 0;
        bool converged = false;
        var limit = DivergenceLimit(start);
        const int innerLimit = 200;
        int unfinished = 0;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Minimise the augmented Lagrangian, then update the multipliers", @"\lambda_i \leftarrow \lambda_i + \rho h_i,\quad \nu_j \leftarrow \max(0,\nu_j + \rho g_j)", rule: "augmented Lagrangian method");
        }

        for (int outer = 0; outer < Math.Max(maxIterations / 10, 5); outer++)
        {
            var rhoL = rho;
            var lamL = lam;
            var p = new Smooth
            {
                N = f.N,
                F = z =>
                {
                    var val = f.F(z);
                    for (int i = 0; i < m; i++)
                    {
                        var c = cs.C[i].F(z);
                        if (cs.T[i] == ConstraintType.Equality)
                        {
                            val += lamL[i] * c + rhoL / 2 * c * c;
                        }
                        else
                        {
                            var t = lamL[i] + rhoL * c; if (t > Rational.Zero)
                            {
                                val += (t * t - lamL[i] * lamL[i]) / (2 * rhoL);
                            }
                            else
                            {
                                val -= lamL[i] * lamL[i] / (2 * rhoL);
                            }
                        }
                    }
                    return val;
                },
                G = z =>
                {
                    var g = f.G(z);
                    for (int i = 0; i < m; i++)
                    {
                        var c = cs.C[i].F(z);
                        var w = cs.T[i] == ConstraintType.Equality ? lamL[i] + rhoL * c : Max(Rational.Zero, lamL[i] + rhoL * c);
                        if (!w.IsZero)
                        {
                            g = Add(g, cs.C[i].G(z), w);
                        }
                    }
                    return g;
                },
            };
            var r = Solvers.Bfgs(p, x, innerLimit, tol / 10, bits, limit);
            x = r.X;
            total += r.Iterations;
            var newLam = new Rational[m];
            Rational compl = Rational.Zero;
            for (int i = 0; i < m; i++)
            {
                var c = cs.C[i].F(x);
                newLam[i] = Limit(cs.T[i] == ConstraintType.Equality ? lam[i] + rho * c : Max(Rational.Zero, lam[i] + rho * c), bits);
                if (cs.T[i] == ConstraintType.Inequality)
                {
                    var q = Rational.Abs(newLam[i] * c); if (q > compl)
                    {
                        compl = q;
                    }
                }
            }
            lam = newLam;
            var viol = cs.Violation(x);
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Outer iteration {outer + 1}"))
                {
                    Value("Penalty weight", @"\rho", rho);
                    Values("Minimiser", @"\mathbf{x}", x);
                    Values("Multipliers", @"\lambda", lam);
                    Value("Largest constraint violation", @"\max\text{viol}", viol);
                }
            }

            if (Diverged(x, limit)) { break; }
            bool feasible = viol < tol && compl < tol;
            bool exhausted = !r.Converged && r.Iterations >= innerLimit;
            if (feasible && !exhausted) { converged = true; break; }
            unfinished = feasible ? unfinished + 1 : 0;
            if (NoMinimiser(unfinished)) { break; }

            if (viol > previousViolation / 4)
            {
                rho *= 10;
            }

            previousViolation = viol;
        }
        return Result(f, cs, x, lam, total, converged, OptimizationMethod.AugmentedLagrangian);
    }

    // ------------------------------------------------------------------ SQP

    /// <summary>
    /// Sequential Quadratic Programming (SQP)
    /// </summary>
    /// <remarks>
    /// Each step solves the quadratic subproblem $\min\frac12d^{\top}H_Ld+\nabla f^{\top}d$ s.t. $h_i+\nabla h_i^{\top}d=0$, $g_j+\nabla g_j^{\top}d\le0$ with the exact Hessian of the Lagrangian $H_L=\nabla^2f+\sum\lambda_i\nabla^2h_i+\sum\mu_j\nabla^2g_j$
    /// (an active-set method on the KKT system: inequalities are added when violated by the linearisation and dropped when their multiplier is negative; if the KKT matrix is singular, $H_L$ is regularised by $\tau I$).
    /// The step length is chosen by backtracking on the $\ell_1$ merit function $\phi=f+\rho\left(\sum|h_i|+\sum\max(0,g_j)\right)$, the new multipliers are those of the subproblem. Stops when $\|d\|\lt$ tolerance and the violation is below the tolerance.
    /// Quadratic convergence near a regular solution; no feasible start is required.
    /// </remarks>
    public static ConstrainedOptimizationResult SQP(Expression objective, List<Constraint> constraints, Vector initialPoint,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return SQP(objective, constraints, v, s, maxIterations, tolerance, context);
    }

    /// <summary>SQP for an objective in the given variables.</summary>
    public static ConstrainedOptimizationResult SQP(Expression objective, IReadOnlyList<Constraint> constraints,
        Expression[] variables, Rational[] start, int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var tol = Tol(tolerance);
        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(constraints, variables, context, true);
        int n = variables.Length, m = cs.M;
        int bits = Bits(context);
        var x = start;
        var lam = Zeros(m);
        var rho = Rational.One;
        bool converged = false;
        int k = 0;
        var limit = DivergenceLimit(start);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Solve the quadratic subproblem for the step $d$ and the multipliers", @"\min_d\ \tfrac12 d^{\top}H_L d + \nabla f^{\top}d\quad\text{s.t.}\quad h + \nabla h^{\top}d = 0,\ g + \nabla g^{\top}d \le 0", rule: "SQP");
        }

        Rational Merit(Rational[] z)
        {
            var v = f.F(z);
            for (int i = 0; i < m; i++)
            {
                var c = cs.C[i].F(z);
                v += rho * (cs.T[i] == ConstraintType.Equality ? Rational.Abs(c) : Max(Rational.Zero, c));
            }
            return v;
        }

        for (; k < maxIterations; k++)
        {
            var gf = f.G(x);
            var Hl = f.H!(x);
            var cv = cs.Values(x);
            var cg = cs.C.Select(c => c.G(x)).ToArray();
            for (int i = 0; i < m; i++)
            {
                if (lam[i].IsZero)
                {
                    continue;
                }

                var Hi = cs.C[i].H!(x);
                for (int a = 0; a < n; a++)
                {
                    for (int b = 0; b < n; b++)
                    {
                        Hl[a, b] += lam[i] * Hi[a, b];
                    }
                }
            }
            var viol = cs.Violation(x);

            var active = new bool[m];
            for (int i = 0; i < m; i++)
            {
                active[i] = cs.T[i] == ConstraintType.Equality || cv[i] > -tol || lam[i] > Rational.Zero;
            }

            Rational[] d = Zeros(n);
            Rational[] newLam = Zeros(m);
            bool solved = false;
            for (int pass = 0; pass < 2 * m + 4; pass++)
            {
                var idx = Enumerable.Range(0, m).Where(i => active[i]).ToArray();
                int na = idx.Length;
                Rational[]? sol = null;
                var tau = Rational.Zero;
                for (int reg = 0; reg < 10 && sol is null; reg++)
                {
                    var K = Zeros(n + na, n + na);
                    var rhs = Zeros(n + na);
                    for (int a = 0; a < n; a++)
                    {
                        for (int b = 0; b < n; b++)
                        {
                            K[a, b] = Hl[a, b];
                        }

                        K[a, a] += tau;
                        rhs[a] = -gf[a];
                    }
                    for (int r = 0; r < na; r++)
                    {
                        for (int a = 0; a < n; a++) { K[n + r, a] = cg[idx[r]][a]; K[a, n + r] = cg[idx[r]][a]; }
                        rhs[n + r] = -cv[idx[r]];
                    }
                    sol = Solve(K, rhs);
                    if (sol is null)
                    {
                        tau = tau.IsZero ? Rational.One : tau * 10;
                    }
                }
                if (sol is null)
                {
                    break;
                }

                d = sol[..n];
                newLam = Zeros(m);
                for (int r = 0; r < na; r++)
                {
                    newLam[idx[r]] = sol[n + r];
                }
                // multipliers of the QP are those of the Lagrangian f + sum lam c: for g <= 0 they must be >= 0 with this sign convention
                // KKT system above gives  H d + grad f + A^T y = 0, i.e. y = lambda (non-negative for active inequalities)
                bool changed = false;
                for (int i = 0; i < m; i++)
                {
                    if (active[i] && cs.T[i] == ConstraintType.Inequality && newLam[i] < Rational.Zero) { active[i] = false; changed = true; break; }
                }
                if (!changed)
                {
                    for (int i = 0; i < m; i++)
                    {
                        if (!active[i] && cs.T[i] == ConstraintType.Inequality && cv[i] + Dot(cg[i], d) > tol) { active[i] = true; changed = true; break; }
                    }
                }
                if (!changed) { solved = true; break; }
            }
            if (!solved) { Steps.Add("The quadratic subproblem could not be solved"); break; }

            var d2 = NormSquared(d);
            Iteration(k, x, f.F(x), d2, tol);
            if (d2 < tol * tol && viol < tol) { converged = true; lam = newLam; break; }

            var maxLam = MaxAbs(newLam);
            if (rho <= maxLam)
            {
                rho = maxLam + 1;
            }

            var phi0 = Merit(x);
            var D = Dot(gf, d) - rho * viol;
            var alpha = Rational.One;
            Rational[]? xn = null;
            for (int ls = 0; ls < 50; ls++)
            {
                var cand = Limit(Add(x, d, alpha), bits);
                if (D >= Rational.Zero || Merit(cand) <= phi0 + new Rational(1, 10_000) * alpha * D) { xn = cand; break; }
                alpha /= 2;
            }
            if (xn is null)
            {
                break;
            }

            if (Steps.IsRecording) { Value("Step length", @"\alpha", alpha); Values("Multipliers", @"\lambda", newLam); }
            x = xn;
            lam = newLam;

            if (Diverged(x, limit)) { k++; break; }
        }
        return Result(f, cs, x, lam, k, converged, OptimizationMethod.SequentialQuadraticProgramming);
    }
}
