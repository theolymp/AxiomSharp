using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Unconstrained optimization methods: minimise $f:\mathbb{R}^n\to\mathbb{R}$ without constraints.
/// </summary>
/// <remarks>
/// <para>
/// The objective is a symbolic <see cref="Expression"/>. The coordinates are the variables <c>x0</c>, <c>x1</c>, ...
/// (one per component of the start point), or the variables you pass explicitly in the overloads taking
/// <c>Expression[] variables</c> and a <c>Rational[]</c> start. Gradient and Hessian are derived symbolically
/// (<see cref="AxiomSharp.Calculus.DifferentialCalculus.Differentiate"/>), compiled once and evaluated in exact rational arithmetic.
/// Core functions such as <c>exp</c>, <c>log</c>, <c>sin</c>, <c>sqrt</c> and <c>abs</c> are evaluated to the accuracy of the optional
/// <see cref="EvaluationContext"/> (default 30 digits). The derivative-free <see cref="NelderMead(Expression, Vector, int, Rational, EvaluationContext?)"/> also accepts non-smooth objectives (<c>abs</c>).
/// </para>
/// <para>
/// The stopping criterion is $\|\nabla f(x_k)\| \lt \text{tol}$ (Euclidean norm, compared exactly as $\|\nabla f\|^2\lt\text{tol}^2$), default $10^{-6}$.
/// Iterates whose denominators exceed the working precision of the context are rounded to it (exact quadratic problems stay exact). Every iteration is reported through
/// <see cref="Steps"/> (iterate, objective value, gradient norm, stopping criterion).
/// </para>
/// </remarks>
public static partial class UnconstrainedOptimization
{
    /// <summary>
    /// Result of optimization
    /// </summary>
    /// <remarks>
    /// <c>Gradient</c> is the gradient at the last iterate (for <see cref="NelderMead(Expression, Vector, int, Rational, EvaluationContext?)"/> evaluated at the best vertex if the objective is differentiable, otherwise zero); <c>Converged</c> reports whether the stopping criterion was met within <c>maxIterations</c>.
    /// </remarks>
    public partial record OptimizationResult(
        Vector Solution,
        Expression ObjectiveValue,
        Vector Gradient,
        int Iterations,
        bool Converged,
        OptimizationMethod Method)
    {
        /// <summary>The method as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;

        /// <summary>The solution as rational numbers; an iteration only approximates the optimum.</summary>
        public Rational[] Point => ToArray(Solution, null);

        /// <summary>The objective value as a rational number, an approximation.</summary>
        public Rational Value => ToRational(ObjectiveValue, null);
    }

    private static OptimizationResult Wrap(Raw r, OptimizationMethod method) =>
        new(ToVector(r.X), ConstantExpression.Approximately(r.F), ToVector(r.G), r.Iterations, r.Converged, method);

    private static (Expression[] Vars, Rational[] Start) Default(Vector start, EvaluationContext? ctx) =>
        (DefaultVariables(start.Dimension), ToArray(start, ctx));

    private static Smooth Build(Expression f, Expression[] vars, EvaluationContext? ctx, bool hessian) =>
        Smooth.FromExpression(f, vars, ctx, hessian);

    // ------------------------------------------------------------------ gradient descent

    /// <summary>
    /// Gradient descent method
    /// </summary>
    /// <remarks>
    /// Fixed step $x_{k+1}=x_k-\alpha\nabla f(x_k)$. For a quadratic $f$ with Hessian eigenvalues in $[\mu,L]$ it converges linearly for $0 \lt \alpha \lt 2/L$ (best rate at $\alpha=\frac{2}{\mu+L}$); for too large $\alpha$ it diverges. No line search.
    /// </remarks>
    public static OptimizationResult GradientDescent(Expression objective, Vector initialPoint, Rational learningRate,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return GradientDescent(objective, v, s, learningRate, maxIterations, tolerance, context);
    }

    /// <summary>Gradient descent for an objective in the given variables.</summary>
    /// <param name="objective">The objective.</param>
    /// <param name="variables">Its variables.</param>
    /// <param name="start">Start point.</param>
    /// <param name="learningRate">Step length $\alpha$.</param>
    /// <param name="maxIterations">Iteration limit.</param>
    /// <param name="tolerance">Gradient norm tolerance, default $10^{-6}$.</param>
    /// <param name="context">Constants, user functions, accuracy.</param>
    public static OptimizationResult GradientDescent(Expression objective, Expression[] variables, Rational[] start, Rational learningRate,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null) =>
        Wrap(Solvers.GradientDescent(Build(objective, variables, context, false), start, learningRate, maxIterations, Tol(tolerance), Bits(context)), OptimizationMethod.GradientDescent);

    /// <summary>Asynchronous gradient descent method</summary>
    public static Task<OptimizationResult> GradientDescentAsync(Expression objective, Vector initialPoint, Rational learningRate,
        int maxIterations = 1000, Rational tolerance = default, CancellationToken cancellationToken = default) =>
        Task.Run(() => GradientDescent(objective, initialPoint, learningRate, maxIterations, tolerance) with { Description = "Gradient Descent (Async)" }, cancellationToken);

    // ------------------------------------------------------------------ Newton

    /// <summary>
    /// Newton's method for optimization
    /// </summary>
    /// <remarks>
    /// Damped Newton method: step $x_{k+1}=x_k-\alpha_kp_k$ with $H_f(x_k)\,p_k=\nabla f(x_k)$, the linear system solved exactly, $\alpha_k\in\{1,\frac12,\frac14,\dots\}$.
    /// A step length is accepted if $\lVert\nabla f\rVert^2$ decreases sufficiently, or, where $H_f$ is positive definite, if $f$ satisfies the Armijo condition; near a solution $\alpha_k=1$ (quadratic convergence), and a quadratic objective is solved in one step.
    /// A singular Hessian is replaced by the regularised system $(H_f^2+\mu I)\,p=H_f\nabla f$. The method finds stationary points, not necessarily minima;
    /// it stops with <c>Converged = false</c> if no step length is accepted (for example at a minimum of $\lVert\nabla f\rVert$ that is no zero) or at the iteration limit.
    /// </remarks>
    public static OptimizationResult NewtonsMethod(Expression objective, Vector initialPoint, int maxIterations = 100,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return NewtonsMethod(objective, v, s, maxIterations, tolerance, context);
    }

    /// <summary>Newton's method for an objective in the given variables.</summary>
    public static OptimizationResult NewtonsMethod(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 100, Rational tolerance = default, EvaluationContext? context = null) =>
        Wrap(Solvers.Newton(Build(objective, variables, context, true), start, maxIterations, Tol(tolerance), Bits(context)), OptimizationMethod.Newton);

    // ------------------------------------------------------------------ conjugate gradient

    /// <summary>
    /// Conjugate gradient method
    /// </summary>
    /// <remarks>
    /// For a quadratic objective (constant Hessian $H$): Fletcher-Reeves conjugate gradients with the exact line search $\alpha_k=-\frac{g_k^{\top}d_k}{d_k^{\top}Hd_k}$, which terminates after at most $n$ steps with the exact minimiser
    /// (in rational arithmetic, no round-off). For other objectives: Polak-Ribière ($\beta_k=\max(0,\frac{g_{k+1}^{\top}(g_{k+1}-g_k)}{g_k^{\top}g_k})$) with restart every $n$ steps and Armijo backtracking.
    /// </remarks>
    public static OptimizationResult ConjugateGradient(Expression objective, Vector initialPoint, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return ConjugateGradient(objective, v, s, maxIterations, tolerance, context);
    }

    /// <summary>Conjugate gradient method for an objective in the given variables.</summary>
    public static OptimizationResult ConjugateGradient(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null) =>
        Wrap(Solvers.ConjugateGradient(Build(objective, variables, context, true), start, maxIterations, Tol(tolerance), Bits(context)), OptimizationMethod.ConjugateGradient);

    // ------------------------------------------------------------------ BFGS / L-BFGS

    /// <summary>
    /// Quasi-Newton method (BFGS)
    /// </summary>
    /// <remarks>
    /// Quasi-Newton with inverse-Hessian approximation $H_{k+1}=(I-\rho s y^{\top})H_k(I-\rho y s^{\top})+\rho s s^{\top}$, $\rho=\frac{1}{y^{\top}s}$, $s=x_{k+1}-x_k$, $y=g_{k+1}-g_k$, started with $H_0=I$ and step lengths from Armijo backtracking. The update is skipped when $y^{\top}s\le0$ (which keeps $H_k$ positive definite).
    /// </remarks>
    public static OptimizationResult BFGS(Expression objective, Vector initialPoint, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return BFGS(objective, v, s, maxIterations, tolerance, context);
    }

    /// <summary>BFGS for an objective in the given variables.</summary>
    public static OptimizationResult BFGS(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null) =>
        Wrap(Solvers.Bfgs(Build(objective, variables, context, false), start, maxIterations, Tol(tolerance), Bits(context)), OptimizationMethod.Bfgs);

    /// <summary>Asynchronous Quasi-Newton method (BFGS)</summary>
    public static Task<OptimizationResult> BFGSAsync(Expression objective, Vector initialPoint, int maxIterations = 1000,
        Rational tolerance = default, CancellationToken cancellationToken = default) =>
        Task.Run(() => BFGS(objective, initialPoint, maxIterations, tolerance) with { Description = "BFGS (Async)" }, cancellationToken);

    /// <summary>
    /// Limited-memory BFGS
    /// </summary>
    /// <remarks>
    /// Stores only the last <paramref name="memory"/> pairs $(s_i,y_i)$ and computes the direction $-H_k\nabla f(x_k)$ by the two-loop recursion
    /// ($\alpha_i=\rho_is_i^{\top}q$, $q\leftarrow q-\alpha_iy_i$; $r=\gamma q$ with $\gamma=\frac{s^{\top}y}{y^{\top}y}$; $\beta=\rho_iy_i^{\top}r$, $r\leftarrow r+s_i(\alpha_i-\beta)$), so the cost per step is $O(mn)$ instead of $O(n^2)$. Armijo backtracking; pairs with $y^{\top}s\le0$ are skipped.
    /// </remarks>
    public static OptimizationResult LBFGS(Expression objective, Vector initialPoint, int memory = 5, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return LBFGS(objective, v, s, memory, maxIterations, tolerance, context);
    }

    /// <summary>L-BFGS for an objective in the given variables.</summary>
    public static OptimizationResult LBFGS(Expression objective, Expression[] variables, Rational[] start, int memory = 5,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null)
    {
        if (memory < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(memory));
        }

        return Wrap(Solvers.LBfgs(Build(objective, variables, context, false), start, maxIterations, Tol(tolerance), memory, Bits(context)), OptimizationMethod.LimitedMemoryBfgs);
    }

    // ------------------------------------------------------------------ steepest descent

    /// <summary>
    /// Steepest descent method
    /// </summary>
    /// <remarks>
    /// Direction $d_k=-\nabla f(x_k)$. For a quadratic objective the step length is the exact line-search minimiser $\alpha_k=\frac{g_k^{\top}g_k}{g_k^{\top}Hg_k}$; otherwise Armijo backtracking $\alpha_k\in\{1,\frac12,\frac14,\dots\}$ ($f(x+\alpha d)\le f(x)+10^{-4}\alpha\,\nabla f^{\top}d$). Zig-zagging on ill-conditioned problems is expected.
    /// </remarks>
    public static OptimizationResult SteepestDescent(Expression objective, Vector initialPoint, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return SteepestDescent(objective, v, s, maxIterations, tolerance, context);
    }

    /// <summary>Steepest descent for an objective in the given variables.</summary>
    public static OptimizationResult SteepestDescent(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 1000, Rational tolerance = default, EvaluationContext? context = null) =>
        Wrap(Solvers.SteepestDescent(Build(objective, variables, context, true), start, maxIterations, Tol(tolerance), Bits(context)), OptimizationMethod.SteepestDescent);

    // ------------------------------------------------------------------ trust region

    /// <summary>
    /// Trust-region Newton method (dogleg)
    /// </summary>
    /// <remarks>
    /// Minimises the quadratic model $m(p)=f+g^{\top}p+\frac12p^{\top}Hp$ inside $\|p\|\le\Delta$ with the dogleg path (steepest-descent point, then the Newton point; negative curvature goes to the boundary along $-g$), compares the actual with the predicted decrease
    /// $\rho=\frac{f(x)-f(x+p)}{m(0)-m(p)}$, shrinks $\Delta$ if $\rho\lt\frac14$ and enlarges it if $\rho\gt\frac34$ at the boundary; a step is accepted if $\rho\gt10^{-4}$.
    /// In contrast to <see cref="NewtonsMethod(Expression, Vector, int, Rational, EvaluationContext?)"/> it converges from poor starts and for non-convex objectives (to a stationary point).
    /// The boundary intersection uses <see cref="RationalMath.Sqrt"/> to context accuracy.
    /// </remarks>
    public static OptimizationResult TrustRegion(Expression objective, Vector initialPoint, int maxIterations = 200,
        Rational tolerance = default, Rational initialRadius = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return TrustRegion(objective, v, s, maxIterations, tolerance, initialRadius, context);
    }

    /// <summary>Trust-region method for an objective in the given variables.</summary>
    public static OptimizationResult TrustRegion(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 200, Rational tolerance = default, Rational initialRadius = default, EvaluationContext? context = null) =>
        Wrap(Solvers.TrustRegion(Build(objective, variables, context, true), start, maxIterations, Tol(tolerance),
            initialRadius == default ? Rational.One : initialRadius, (context ?? EvaluationContext.Empty).Digits, Bits(context)), OptimizationMethod.TrustRegion);

    // ------------------------------------------------------------------ Nelder-Mead

    /// <summary>
    /// Nelder-Mead simplex method
    /// </summary>
    /// <remarks>
    /// Derivative-free simplex method with reflection $\alpha=1$, expansion $\gamma=2$, outside/inside contraction $\rho=\tfrac12$ and shrink $\sigma=\tfrac12$; initial simplex = start point plus $\tfrac{1}{10}$ in each coordinate direction.
    /// Stops when the spread of the vertex values and the diameter of the simplex are below the tolerance. Works for non-smooth objectives such as $|x|+|y|$. The method has no convergence guarantee for general functions.
    /// </remarks>
    public static OptimizationResult NelderMead(Expression objective, Vector initialPoint, int maxIterations = 1000,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return NelderMead(objective, v, s, maxIterations, tolerance, new Rational(1, 10), context);
    }

    /// <summary>Nelder-Mead for an objective in the given variables; <paramref name="edge"/> is the edge length of the initial simplex.</summary>
    public static OptimizationResult NelderMead(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 1000, Rational tolerance = default, Rational edge = default, EvaluationContext? context = null)
    {
        var p = Smooth.ValueOnly(objective, variables, context);
        if (edge == default)
        {
            edge = new Rational(1, 10);
        }

        var raw = Solvers.NelderMead(p, start, maxIterations, Tol(tolerance), edge, Bits(context));
        if (raw.G.All(g => g.IsZero))
        {
            // try the symbolic gradient (smooth objectives); keep zeros for non-smooth ones
            try { raw = raw with { G = Smooth.FromExpression(objective, variables, context, false).G(raw.X) }; } catch (Exception) { }
        }
        return Wrap(raw, OptimizationMethod.NelderMead);
    }

    /// <summary>Asynchronous Nelder-Mead simplex method</summary>
    public static Task<OptimizationResult> NelderMeadAsync(Expression objective, Vector initialPoint, int maxIterations = 1000,
        Rational tolerance = default, CancellationToken cancellationToken = default) =>
        Task.Run(() => NelderMead(objective, initialPoint, maxIterations, tolerance) with { Description = "Nelder-Mead (Async)" }, cancellationToken);
}
