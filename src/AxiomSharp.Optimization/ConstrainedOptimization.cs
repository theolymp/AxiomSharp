using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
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
public static class ConstrainedOptimization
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
    public record ConstrainedOptimizationResult(
        Vector Solution,
        Expression ObjectiveValue,
        Vector? LagrangeMultipliers,
        Vector? SlackVariables,
        int Iterations,
        bool Converged,
        string Method)
    {
        /// <summary>The solution as exact numbers.</summary>
        public Rational[] Point => ToArray(Solution, null);
    }

    // ------------------------------------------------------------------ constraint set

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
                if (viol > v) v = viol;
            }
            return v;
        }

        public Vector? Slacks(Rational[] x)
        {
            var s = new List<Rational>();
            for (int i = 0; i < M; i++)
                if (T[i] == ConstraintType.Inequality) s.Add(-C[i].F(x));
            return ToVectorOrNull(s.ToArray());
        }
    }

    private static ConstrainedOptimizationResult Result(Smooth f, ConSet cs, Rational[] x, Rational[] lambda, int iterations, bool converged, string method) =>
        new(ToVector(x), Expression.Constant(f.F(x)), ToVectorOrNull(lambda), cs.Slacks(x), iterations, converged, method);

    private static (Expression[] Vars, Rational[] Start) Default(Vector start, EvaluationContext? ctx) =>
        (DefaultVariables(start.Dimension), ToArray(start, ctx));

    // ------------------------------------------------------------------ Lagrange multipliers

    /// <summary>
    /// Lagrange multiplier method for equality constraints
    /// </summary>
    /// <remarks>
    /// Stationarity of $L(x,\lambda)=f(x)+\sum_i\lambda_ih_i(x)$, i.e. $\nabla_xL=0$ and $h(x)=0$, solved by Newton iteration on this system of $n+m$ equations (Jacobian: Hessian of $L$ in the upper left block, $\nabla h^{\top}$ and its transpose in the off-diagonal blocks, $0$ in the lower right block); the linear systems are solved exactly. It finds a stationary point of $L$ near the start, which need not be a minimum (check the second-order condition).
    /// Only equality constraints are allowed (an inequality raises <see cref="ArgumentException"/>; use <see cref="SQP(Expression, List{Constraint}, Vector, int, Rational, EvaluationContext?)"/>, <see cref="AugmentedLagrangian(Expression, List{Constraint}, Vector, int, Rational, EvaluationContext?)"/> or <see cref="BarrierMethod(Expression, List{Constraint}, Vector, Rational, int, Rational, EvaluationContext?)"/>).
    /// </remarks>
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
        if (constraints.Any(c => c.Type != ConstraintType.Equality))
            throw new ArgumentException("The Lagrange multiplier method handles equality constraints only; use SQP, AugmentedLagrangian or BarrierMethod for inequalities.", nameof(constraints));
        var tol = Tol(tolerance);
        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(constraints, variables, context, true);
        int n = variables.Length, m = cs.M;
        if (m == 0)
        {
            var u = UnconstrainedOptimization.NewtonsMethod(objective, variables, start, maxIterations, tol, context);
            return new ConstrainedOptimizationResult(u.Solution, u.ObjectiveValue, null, null, u.Iterations, u.Converged, "Lagrange (unconstrained)");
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
                for (int j = 0; j < m; j++) AAt[i, j] = Dot(rows[i], rows[j]);
            }
            lam = Solve(AAt, rhs0) ?? lam;
        }
        if (Steps.IsRecording)
            Steps.AddFormula("Solve $\\nabla_x L = 0,\\ h = 0$ for $(x,\\lambda)$ by Newton's method", @"L(x,\lambda) = f(x) + \sum_i \lambda_i h_i(x)", rule: "Lagrange multipliers");
        int k = 0;
        bool converged = false;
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
                for (int l = 0; l < n; l++) Jm[j, l] = Hf[j, l];
            }
            for (int i = 0; i < m; i++)
            {
                var Hi = cs.C[i].H!(x);
                for (int j = 0; j < n; j++)
                    for (int l = 0; l < n; l++) Jm[j, l] += lam[i] * Hi[j, l];
                F[n + i] = h[i];
            }
            var norm2 = NormSquared(F);
            Iteration(k, x, f.F(x), norm2, tol);
            if (norm2 < tol * tol) { converged = true; break; }
            if (k >= maxIterations) break;
            var dz = Solve(Jm, Negate(F));
            if (dz is null) { Steps.Add("The KKT matrix is singular: Newton's method cannot continue"); break; }
            x = Limit(Add(x, dz[..n], Rational.One), bits);
            lam = Limit(Add(lam, dz[n..], Rational.One), bits);
        }
        return Result(f, cs, x, lam, k, converged, "Lagrange Multipliers");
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
            Steps.AddFormula("Minimise the penalised function for growing $\\mu$", @"P_\mu(x) = f + \frac{\mu}{2}\Bigl(\sum h_i^2 + \sum \max(0,g_j)^2\Bigr)", rule: "penalty method");

        Rational[] lam = Zeros(cs.M);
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
                        if (cs.T[i] == ConstraintType.Inequality && c < Rational.Zero) continue;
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
                        if (cs.T[i] == ConstraintType.Inequality && c < Rational.Zero) continue;
                        g = Add(g, cs.C[i].G(z), muLocal * c);
                    }
                    return g;
                },
            };
            var r = Solvers.Bfgs(p, x, Math.Max(maxIterations / 10, 1), tol, bits);
            x = r.X;
            total += r.Iterations;
            var viol = cs.Violation(x);
            for (int i = 0; i < cs.M; i++)
            {
                var c = cs.C[i].F(x);
                lam[i] = cs.T[i] == ConstraintType.Equality ? mu * c : mu * (c > Rational.Zero ? c : Rational.Zero);
            }
            if (Steps.IsRecording)
                using (Steps.Section($"Penalty round {outer + 1}"))
                {
                    Value("Penalty parameter", @"\mu", mu);
                    Values("Minimiser of $P_\\mu$", @"\mathbf{x}", x);
                    Value("Largest constraint violation", @"\max\text{viol}", viol);
                }
            if (viol < tol) { converged = true; break; }
            mu *= 10;
        }
        return Result(f, cs, x, lam, total, converged, "Penalty Method");
    }

    // ------------------------------------------------------------------ barrier

    /// <summary>
    /// Barrier method for inequality constraints
    /// </summary>
    /// <remarks>
    /// Minimises $B_\mu(x)=f(x)-\mu\sum_j\ln(-g_j(x))$ with damped Newton steps (exact gradient $\nabla f-\mu\sum\frac{\nabla g_j}{g_j}$ and Hessian $\nabla^2f-\mu\sum\left(\frac{\nabla^2g_j}{g_j}-\frac{\nabla g_j\nabla g_j^{\top}}{g_j^2}\right)$; $\ln$ to context accuracy) for decreasing $\mu$ ($\mu\leftarrow\mu/10$);
    /// the step length is halved until the new point is strictly feasible and the Armijo condition holds. The start point must be strictly feasible ($g_j\lt0$). Stops when $m\mu\lt$ tolerance (the duality gap of the barrier path); the multiplier estimates are $-\mu/g_j$. Only inequality constraints are allowed.
    /// </remarks>
    public static ConstrainedOptimizationResult BarrierMethod(Expression objective, List<Constraint> inequalityConstraints, Vector initialPoint,
        Rational initialBarrier = default, int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return BarrierMethod(objective, inequalityConstraints, v, s, initialBarrier, maxIterations, tolerance, context);
    }

    /// <summary>Barrier method for an objective in the given variables.</summary>
    public static ConstrainedOptimizationResult BarrierMethod(Expression objective, IReadOnlyList<Constraint> inequalityConstraints,
        Expression[] variables, Rational[] start, Rational initialBarrier = default, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        if (inequalityConstraints.Any(c => c.Type != ConstraintType.Inequality))
            throw new ArgumentException("The barrier method handles inequality constraints only.", nameof(inequalityConstraints));
        var tol = Tol(tolerance);
        var mu = initialBarrier == default ? new Rational(10) : initialBarrier;
        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(inequalityConstraints, variables, context, true);
        int bits = Bits(context);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        int n = variables.Length, m = cs.M;
        var x = start;
        if (cs.Values(x).Any(g => g >= Rational.Zero))
            throw new ArgumentException("Initial point must be strictly feasible for barrier method");
        if (Steps.IsRecording)
            Steps.AddFormula("Minimise the barrier function for decreasing $\\mu$", @"B_\mu(x) = f(x) - \mu\sum_j \ln(-g_j(x))", rule: "barrier method");

        Rational B(Rational[] z, Rational muV)
        {
            var val = f.F(z);
            foreach (var c in cs.C) val -= muV * RationalMath.Ln(-c.F(z), digits);
            return val;
        }

        int total = 0;
        bool converged = false;
        var lam = Zeros(m);
        for (int outer = 0; outer < 25; outer++)
        {
            int inner = 0;
            for (; inner < Math.Max(maxIterations / 10, 1); inner++)
            {
                var g = f.G(x);
                var H = f.H!(x);
                for (int j = 0; j < m; j++)
                {
                    var gj = cs.C[j].F(x);
                    var dgj = cs.C[j].G(x);
                    var Hj = cs.C[j].H!(x);
                    g = Add(g, dgj, -mu / gj);
                    for (int a = 0; a < n; a++)
                        for (int b = 0; b < n; b++)
                            H[a, b] += -mu * (Hj[a, b] / gj - dgj[a] * dgj[b] / (gj * gj));
                }
                if (NormSquared(g) < tol * tol) break;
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
                if (xn is null) break;
                x = xn;
            }
            total += inner;
            for (int j = 0; j < m; j++) lam[j] = -mu / cs.C[j].F(x);
            var gap = mu * m;
            if (Steps.IsRecording)
                using (Steps.Section($"Barrier round {outer + 1}"))
                {
                    Value("Barrier parameter", @"\mu", mu);
                    Values("Minimiser of $B_\\mu$", @"\mathbf{x}", x);
                    Steps.AddFormula(gap < tol ? "Stopping criterion met" : "Stopping criterion not met", $"m\\mu = {Fmt(gap)} {(gap < tol ? "<" : @"\ge")} \\text{{tol}}");
                }
            if (gap < tol) { converged = true; break; }
            mu /= 10;
        }
        return Result(f, cs, x, lam, total, converged, "Barrier Method");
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
        if (Steps.IsRecording)
            Steps.AddFormula("Minimise the augmented Lagrangian, then update the multipliers", @"\lambda_i \leftarrow \lambda_i + \rho h_i,\quad \nu_j \leftarrow \max(0,\nu_j + \rho g_j)", rule: "augmented Lagrangian method");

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
                        if (cs.T[i] == ConstraintType.Equality) val += lamL[i] * c + rhoL / 2 * c * c;
                        else { var t = lamL[i] + rhoL * c; if (t > Rational.Zero) val += (t * t - lamL[i] * lamL[i]) / (2 * rhoL); else val -= lamL[i] * lamL[i] / (2 * rhoL); }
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
                        if (!w.IsZero) g = Add(g, cs.C[i].G(z), w);
                    }
                    return g;
                },
            };
            var r = Solvers.Bfgs(p, x, 200, tol / 10, bits);
            x = r.X;
            total += r.Iterations;
            var newLam = new Rational[m];
            Rational compl = Rational.Zero;
            for (int i = 0; i < m; i++)
            {
                var c = cs.C[i].F(x);
                newLam[i] = Limit(cs.T[i] == ConstraintType.Equality ? lam[i] + rho * c : Max(Rational.Zero, lam[i] + rho * c), bits);
                if (cs.T[i] == ConstraintType.Inequality) { var q = Rational.Abs(newLam[i] * c); if (q > compl) compl = q; }
            }
            lam = newLam;
            var viol = cs.Violation(x);
            if (Steps.IsRecording)
                using (Steps.Section($"Outer iteration {outer + 1}"))
                {
                    Value("Penalty weight", @"\rho", rho);
                    Values("Minimiser", @"\mathbf{x}", x);
                    Values("Multipliers", @"\lambda", lam);
                    Value("Largest constraint violation", @"\max\text{viol}", viol);
                }
            if (viol < tol && compl < tol) { converged = true; break; }
            if (viol > previousViolation / 4) rho *= 10;
            previousViolation = viol;
        }
        return Result(f, cs, x, lam, total, converged, "Augmented Lagrangian");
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
        if (Steps.IsRecording)
            Steps.AddFormula("Solve the quadratic subproblem for the step $d$ and the multipliers", @"\min_d\ \tfrac12 d^{\top}H_L d + \nabla f^{\top}d\quad\text{s.t.}\quad h + \nabla h^{\top}d = 0,\ g + \nabla g^{\top}d \le 0", rule: "SQP");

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
                if (lam[i].IsZero) continue;
                var Hi = cs.C[i].H!(x);
                for (int a = 0; a < n; a++)
                    for (int b = 0; b < n; b++) Hl[a, b] += lam[i] * Hi[a, b];
            }
            var viol = cs.Violation(x);

            var active = new bool[m];
            for (int i = 0; i < m; i++)
                active[i] = cs.T[i] == ConstraintType.Equality || cv[i] > -tol || lam[i] > Rational.Zero;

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
                        for (int b = 0; b < n; b++) K[a, b] = Hl[a, b];
                        K[a, a] += tau;
                        rhs[a] = -gf[a];
                    }
                    for (int r = 0; r < na; r++)
                    {
                        for (int a = 0; a < n; a++) { K[n + r, a] = cg[idx[r]][a]; K[a, n + r] = cg[idx[r]][a]; }
                        rhs[n + r] = -cv[idx[r]];
                    }
                    sol = Solve(K, rhs);
                    if (sol is null) tau = tau.IsZero ? Rational.One : tau * 10;
                }
                if (sol is null) break;
                d = sol[..n];
                newLam = Zeros(m);
                for (int r = 0; r < na; r++) newLam[idx[r]] = sol[n + r];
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
            if (rho <= maxLam) rho = maxLam + 1;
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
            if (xn is null) break;
            if (Steps.IsRecording) { Value("Step length", @"\alpha", alpha); Values("Multipliers", @"\lambda", newLam); }
            x = xn;
            lam = newLam;
        }
        return Result(f, cs, x, lam, k, converged, "SQP");
    }
}
