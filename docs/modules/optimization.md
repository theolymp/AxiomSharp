# Optimization

`AxiomSharp.Optimization` offers minimisation methods for symbolic objective functions (unconstrained and
constrained) and linear programming. The underlying theory comes from differential calculus and linear algebra.
Objectives are <xref:AxiomSharp.Core.Expressions.Expression> trees; gradients and Hessians are derived
symbolically with the [Calculus](calculus.md) module, compiled once and evaluated with exact
<xref:AxiomSharp.Core.NumberSystems.Rational> arithmetic. Iterates are exact fractions: they are rounded only
when the denominator grows beyond the working accuracy of the
<xref:AxiomSharp.Core.Expressions.EvaluationContext> (default 30 digits), so quadratic problems stay exact and long runs stay cheap.

## Namespaces

```csharp
using AxiomSharp.Core.Expressions;      // Expression, EvaluationContext, Steps
using AxiomSharp.Core.NumberSystems;    // Rational
using AxiomSharp.LinearAlgebra;         // Vector, Matrix
using AxiomSharp.Optimization;          // UnconstrainedOptimization, ConstrainedOptimization, LinearProgramming, QuadraticProgramming
```

By default the coordinates of the objective are the variables `x0`, `x1`, ... (one per component of the start point):

```csharp
Expression f = Expression.Variable("x0") * Expression.Variable("x0") + Expression.Variable("x1") * Expression.Variable("x1");
```

Every method also has an overload taking the variables explicitly, `Method(objective, Expression[] variables, Rational[] start, ...)`,
and an optional `EvaluationContext` (constants, user functions, accuracy of `exp`, `ln`, `sqrt`, ...). Core functions
including `abs` are evaluable; the derivative-free methods (`NelderMead`, `Powell`) accept non-smooth objectives.

Every method reports its work through <xref:AxiomSharp.Core.Expressions.Steps>: one section per iteration with the iterate, the objective value
and the stopping criterion (use `Steps.Capture(() => ...)`).

## Unconstrained optimization

Minimise $f:\mathbb{R}^n\to\mathbb{R}$. A local minimum $x^*$ satisfies the necessary condition
$\nabla f(x^*)=0$ and, if the Hessian $H_f(x^*)$ is positive definite, is a strict local minimum. All gradient-based solvers stop when
$\|\nabla f(x_k)\|\lt\text{tol}$ (default $10^{-6}$, compared exactly as $\|\nabla f\|^2\lt\text{tol}^2$) and return an
<xref:AxiomSharp.Optimization.UnconstrainedOptimization.OptimizationResult> with solution, objective value,
gradient, iteration count and a `Converged` flag (`Point` and `Value` give the exact numbers).

| Method | Step | Convergence |
|---|---|---|
| `GradientDescent` | $x_{k+1}=x_k-\alpha\nabla f(x_k)$, fixed $\alpha$ | linear for $0\lt\alpha\lt 2/L$ |
| `SteepestDescent` | same direction; exact line search $\alpha=\frac{g^{\top}g}{g^{\top}Hg}$ for quadratics, else Armijo backtracking | linear |
| `NewtonsMethod` | damped Newton: $x_{k+1}=x_k-\alpha_kH_f(x_k)^{-1}\nabla f(x_k)$ (exact solve) | quadratic near $x^*$, exact in one step for quadratic $f$ |
| `TrustRegion` | dogleg step inside $\|p\|\le\Delta$, radius adapted from $\rho=\frac{f(x)-f(x+p)}{m(0)-m(p)}$ | quadratic near $x^*$; works for indefinite Hessians |
| `BFGS` | $x_{k+1}=x_k-\alpha_kH_k\nabla f(x_k)$ with BFGS update of $H_k\approx H_f^{-1}$ | superlinear |
| `LBFGS` | same, $H_k\nabla f$ from the last $m$ pairs $(s_i,y_i)$ by the two-loop recursion | superlinear in practice, $O(mn)$ per step |
| `ConjugateGradient` | Fletcher-Reeves with exact line search on quadratics; Polak-Ribière with restart and Armijo otherwise | $n$ steps (exact) on quadratics |
| `NelderMead` | derivative-free simplex: reflect $\alpha=1$, expand $\gamma=2$, contract/shrink $\tfrac12$ | none guaranteed |
| `Powell` | derivative-free: line searches along a set of directions that becomes conjugate | $n$ cycles on quadratics (in theory) |
| `SimulatedAnnealing` | random neighbour, accepted with probability $e^{-\Delta f/T}$, $T$ falls geometrically | global heuristic (floating point, seeded) |

`NewtonsMethod` accepts $\alpha_k\in\{1,\frac12,\frac14,\dots\}$ if $\lVert\nabla f\rVert^2$ decreases sufficiently or,
where $H_f$ is positive definite, if $f$ satisfies the Armijo condition; a singular Hessian is replaced by
$(H_f^2+\mu I)\,p=H_f\nabla f$. It finds stationary points (also maxima and saddles) and reports `Converged = false` if no
step length is accepted.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#DampedNewton)]

For a quadratic $f(x)=\tfrac12x^{\top}Ax-b^{\top}x$ with $A$ symmetric positive definite and eigenvalues in $[\mu,L]$,
gradient descent contracts the error by $\max(|1-\alpha\mu|,|1-\alpha L|)$ per step. Exact line search steepest
descent contracts the energy error by $\left(\frac{\kappa-1}{\kappa+1}\right)^2$ per step, $\kappa=L/\mu$. Conjugate gradients
use the directions $d_{k+1}=-g_{k+1}+\beta_kd_k$, $\beta_k=\frac{\|g_{k+1}\|^2}{\|g_k\|^2}$, that are $A$-conjugate, and
therefore reach the exact minimiser after $n$ steps. The BFGS update is

$$
H_{k+1}=\left(I-\rho_k s_k y_k^{\top}\right)H_k\left(I-\rho_k y_k s_k^{\top}\right)+\rho_k s_k s_k^{\top},\quad
\rho_k=\frac{1}{y_k^{\top}s_k},\ s_k=x_{k+1}-x_k,\ y_k=\nabla f(x_{k+1})-\nabla f(x_k);
$$

it is skipped if $y_k^{\top}s_k\le0$, which keeps $H_k$ positive definite. L-BFGS computes $r=H_k\nabla f$ with
$\alpha_i=\rho_is_i^{\top}q$, $q\leftarrow q-\alpha_iy_i$ (newest to oldest), $r=\gamma q$ with
$\gamma=\frac{s^{\top}y}{y^{\top}y}$, $\beta=\rho_iy_i^{\top}r$, $r\leftarrow r+s_i(\alpha_i-\beta)$ (oldest to newest).
The trust-region method minimises the quadratic model $m(p)=f+g^{\top}p+\tfrac12p^{\top}Hp$ along the dogleg path
(steepest-descent point, then the Newton point; for negative curvature to the boundary along $-g$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#GradientDescent)]

With exact arithmetic Newton's method on a quadratic objective lands exactly on the minimiser:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#NewtonQuadratic)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#NewtonCrossTerm)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#ConjugateGradient)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#BFGS)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#LBFGSTrustRegion)]

For objectives given as delegates, `BFGS`, `LBFGS` (two-loop recursion, $O(mn)$ per step) and
`ConjugateGradient` (Polak–Ribière+) also run in any number type with roots (`double`, `float`, `Half`,
<xref:AxiomSharp.Core.NumberSystems.Real>): $f$ and $\nabla f$ are passed as functions of `T[]`, the step is found by
Armijo backtracking and the result is an `OptimizationResult<T>` (converged when $\|\nabla f\|_\infty\lt10^{-10}$ by default).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#BFGSApproximate)]

## Constrained optimization

Minimise $f(x)$ subject to $h_i(x)=0$ and $g_j(x)\le0$. The constraint type is given by
<xref:AxiomSharp.Optimization.ConstrainedOptimization.ConstraintType> (`Equality` for $h$, `Inequality` for $g$,
always in the form "$\le 0$"). Every solver returns the solution, the objective value, one multiplier per constraint
(in the order given) and the slacks $-g_j(x)$ of the inequalities; both vectors are `null` when empty.

**Lagrange multipliers.** With $L(x,\lambda)=f(x)+\sum_i\lambda_ih_i(x)$ a regular
minimiser satisfies

$$
\nabla_x L = \nabla f+\sum_i\lambda_i\nabla h_i=0,\qquad h_i(x)=0.
$$

`LagrangeMultipliers` solves these $n+m$ equations and returns the stationary point of $L$ with the smallest objective
value. A stationary point need not be a minimum: check the second-order condition.

Polynomial equalities that are linear combinations of earlier ones (such as $2x+2y=2$ after $x+y=1$) are removed first and
get the multiplier $0$. The multipliers of dependent constraints are not unique; this is one valid choice. If such a
combination reads $0=d\ne0$ the problem is infeasible: `Converged` is `false` and `Description` says "infeasible" (`Method` is an `OptimizationMethod`).

**KKT conditions (with inequalities).** For $L=f+\sum\lambda_ih_i+\sum\mu_jg_j$ a regular local minimiser satisfies
$\nabla_xL=0$, $h=0$, $g\le0$, $\mu_j\ge0$ and the complementarity $\mu_jg_j(x)=0$. With inequalities
`LagrangeMultipliers` tries every active set $W$: the constraints in $W$ become equations, the others get $\mu_j=0$, and a
solution is kept if it is feasible and $\mu_j\ge0$. It returns the KKT point with the smallest objective value
(`Converged` is `false` if there is none):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#KktActiveSets)]

**How the systems are solved.** If the objective and the constraints are polynomials with rational coefficients of degree
at most 4 in at most 4 variables, every system is solved exactly: all real solutions are computed and checked exactly
against the KKT conditions. The start point is then not used, irrational coordinates and multipliers stay exact
expressions (`Point` evaluates them) and `Iterations` is $0$. Otherwise, and for a system that cannot be solved
completely (for example with infinitely many solutions), Newton's method with exact linear solves runs from the start
point; it finds at most one point of that system, and the steps say that there may be others.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#KktAllPoints)]

**Penalty, barrier, augmented Lagrangian.** These methods report `Converged = false`, with a step saying why, if the
iterates diverge (larger than $10^{20}$ times the size of the start point, the typical sign of an unbounded problem) or if
the inner minimisation keeps running out of iterations. SQP and Newton's method on the Lagrange system also stop on
divergence.

$$
P_\mu(x)=f+\tfrac{\mu}{2}\Bigl(\sum h_i^2+\sum\max(0,g_j)^2\Bigr),\qquad
B_\mu(x)=f-\mu\sum_j\ln(-g_j(x)),\qquad
L_\rho(x,\lambda)=f+\sum\lambda_ih_i+\tfrac{\rho}{2}\sum h_i^2
$$

* `PenaltyMethod` minimises $P_\mu$ (gradient $\nabla f+\mu\sum h_i\nabla h_i+\mu\sum\max(0,g_j)\nabla g_j$, no `abs`
  needed) for $\mu=10,100,\dots$; the violation of the solution of $P_\mu$ is $O(1/\mu)$ and $\mu h_i$ estimates $\lambda_i$.
* `BarrierMethod` takes damped Newton steps on $B_\mu$ from a strictly feasible start (a start that is not strictly feasible
  first goes through a phase I that minimises a slack $s$ with $g_j(x)-s\lt0$ and stops as soon as all $g_j\lt0$), halving the step until the
  point stays feasible and the Armijo condition holds, and lets $\mu\to0^{+}$; it stops when $m\mu\lt$ tol, the multiplier estimates are $-\mu/g_j$.
* `AugmentedLagrangian` minimises $L_\rho$ (for inequalities the term $\frac1{2\rho}(\max(0,\nu_j+\rho g_j)^2-\nu_j^2)$)
  and updates $\lambda_i\leftarrow\lambda_i+\rho h_i$, $\nu_j\leftarrow\max(0,\nu_j+\rho g_j)$; $\rho$ grows only if the
  violation does not drop to a quarter, so the multipliers converge to their exact values without an ill-conditioned penalty.
* `SQP` solves in every step the quadratic subproblem
  $\min\frac12d^{\top}H_Ld+\nabla f^{\top}d$ s.t. $h+\nabla h^{\top}d=0$, $g+\nabla g^{\top}d\le0$ with the exact Hessian
  $H_L$ of the Lagrangian, by an active-set method on the KKT system
  $\begin{pmatrix}H_L&A^{\top}\\A&0\end{pmatrix}\begin{pmatrix}d\\\lambda\end{pmatrix}=\begin{pmatrix}-\nabla f\\-c\end{pmatrix}$
  (inequalities are added when the linearisation violates them and dropped when their multiplier is negative), and chooses the step length by backtracking on the
  $\ell_1$ merit function $f+\rho\left(\sum|h_i|+\sum\max(0,g_j)\right)$. It converges quadratically and does not need a feasible start.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#LagrangeMultipliers)]

`IsSecondOrderSufficient(objective, constraints, point, multipliers)` tests the second-order sufficient condition: with $H=\nabla^2 f+\sum_i\lambda_i\nabla^2 h_i$ and a basis $Z$ of the tangent space $\{d : \nabla h(x)\,d = 0\}$, the reduced matrix $Z^{\top}HZ$ must be positive definite. The basis comes from exact row reduction and definiteness from exact pivots. A true result means a strict local minimum; the curvature of the constraints enters through $\lambda_i\nabla^2 h_i$.

**Whole curves of critical points.** Where the critical points are not finitely many, `CriticalSet(objective, constraints, variables)`
returns them grouped by the exact critical value: polynomial equations of the set, its complex dimension and one exact real
point of it. It eliminates from $\nabla f+\sum_i\lambda_i\nabla h_i=0$, $h=0$, $f=t$ first everything but $t$, then, per real value,
$\lambda$. On the sphere $x^2+y^2+z^2=1$ the function $x^2+y^2$ has the value $1$ on the equator and $0$ at the poles.
An irrational value is a square root or a `RootOf`, and the equations contain it.

Inequalities $g_j\le0$ are treated by every set of active constraints with the Karush-Kuhn-Tucker signs $\mu_j\ge0$ of a minimum,
which must be the same on the whole set of a value (a multiplier takes finitely many values there). The inactive inequalities that
cut the set are listed in `Inequalities`. On $x^2+y^2\le1$ the function $x+y$ therefore has the single value $-\sqrt2$; the
maximum is the negated smallest value for $-f$. The range of a variable has to be stated as an inequality: with a declared
domain smaller than $\mathbb{R}$ both `CriticalSet` and `KktPoints` return `null`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#CriticalSet)]

`null` is returned where this cannot be proved (see the limitations).

**All KKT points.** `KktPoints(objective, constraints, variables)` returns every KKT point of a polynomial problem, ordered by
the objective value, each with its exact coordinates (rational, radicals, or polynomials in a root), one multiplier per
constraint and a `SecondOrderVerdict`: `Minimum` or `Maximum` (strict, local), `Saddle` or `Undecided`. An empty list proves
that there is no KKT point; `null` means that completeness cannot be proved (see the limitations).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#EveryKktPoint)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#SQP)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#BarrierAugmented)]

`BarrierMethod` also takes linear equality constraints $Ax=b$: exact row reduction expresses some variables by the others,
the barrier iteration runs on the remaining ones (so $Ax=b$ holds exactly at every iterate), and the equality multipliers
$\nu$ are solved from $\nabla f+\sum_j\lambda_j\nabla g_j+A^{\top}\nu=0$ (redundant equations get $0$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#BarrierEquality)]

The stationarity condition of the Lagrangian can also be solved with `NewtonsMethod` by treating
$\lambda$ as an additional variable (here $x_2=\lambda$). For
$\min x_0^2+x_1^2$ s.t. $x_0+x_1=1$ the system $2x_0+\lambda=0$, $2x_1+\lambda=0$, $x_0+x_1=1$ has the solution
$x=(\tfrac12,\tfrac12)$, $\lambda=-1$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#LagrangeViaNewton)]

Note that this only finds a stationary point of $L$ (a saddle of $L$, not a minimum), so check the second-order
condition yourself.

## Linear programming

Standard form: minimise $c^{\top}x$ subject to $Ax=b$, $x\ge0$; inequalities become equations by adding slack
variables, and maximisation is minimisation of $-c^{\top}x$. The dual problem is
$\max b^{\top}y$ s.t. $A^{\top}y\le c$ (strong duality: equal optimal values). For a basis $B$ with non-basic part
$N$: $x_B=B^{-1}b$, $y=B^{-\top}c_B$, reduced costs $r_N=c_N-N^{\top}y$. The basis is optimal if $x_B\ge0$ and
$r_N\ge0$. The simplex step enters the column $q$ with $r_q\lt0$ and leaves the row given by the ratio test

$$
\min_{d_i\gt0}\frac{(B^{-1}b)_i}{d_i},\qquad d=B^{-1}a_q;
$$

if no $d_i\gt0$ exists the problem is unbounded.

| Method | Idea |
|---|---|
| `SimplexMethod` | tableau primal simplex with two phases: Phase I minimises the sum of artificial variables (infeasible if positive), Phase II optimises; Dantzig's rule with Bland's rule after many degenerate pivots prevents cycling |
| `RevisedSimplex` | same pivots, but only $B$ is kept: $x_B$, $y$, $r_j$ and $d$ are solved for in every iteration |
| `DualSimplex` | for a dual-feasible basis ($r\ge0$) repairs primal infeasibility: the row with the most negative $x_B$ leaves, the entering column minimises $\frac{r_j}{-a_{ij}}$ over $a_{ij}\lt0$; falls back to the primal simplex if the start basis is not dual feasible |
| `InteriorPointMethod` | primal-dual path following: Newton steps on $A^{\top}y+s=c$, $Ax=b$, $x_is_i=\sigma\mu$ via the normal equations, iterates rounded to 128 bits; the result is an approximation. Without convergence (iteration limit, iterates above $10^{15}$, singular normal equations) the exact two-phase simplex decides: status "Infeasible", "Unbounded" or its exact optimum |
| `SolveInequalityForm` | maximise or minimise $c^{\top}x$ s.t. $Ax\le b$, $x\ge0$ (adds the slacks); `DualVariables` are the shadow prices |

The simplex methods work in exact rational arithmetic without any tolerance: the result is the exact vertex, and
`Status` is a `ProgramStatus`: `Optimal`, `Infeasible`, `Unbounded` or `IterationLimit`. The textbook example
*maximise $3x+5y$ s.t. $x\le4$, $2y\le12$, $3x+2y\le18$* has the optimum
$(x,y)=(2,6)$ with value $36$; the shadow prices $y=(0,\tfrac32,1)$ satisfy $b^{\top}y=4\cdot0+12\cdot\tfrac32+18\cdot1=36$ (strong duality).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#LinearProgram)]

Each pivot is a section of the steps: entering variable with its reduced cost, leaving variable with the minimum ratio, new objective value.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#SimplexSteps)]

Linear programs can be written with expressions and conditions instead of matrices: `Solver.Maximize(3 * x + 5 * y, [x, y], x <= 4, ...)`.
Unknowns may be negative unless a condition forbids it, integer unknowns use branch and bound, and strict inequalities are
handled exactly. See [Largest and smallest values](../articles/solving.md#largest-and-smallest-values).

## Quadratic programming

`QuadraticProgramming.Minimize` solves convex quadratic programs exactly: minimise $\tfrac12x^{\top}Qx+c^{\top}x$ subject to $Ax\le b$ and $Ex=d$ with a
positive semidefinite $Q$ (checked exactly). A point is a minimum exactly if there are multipliers $\lambda\ge0$ and $\mu$ with

$$
Qx+c+A^{\top}\lambda+E^{\top}\mu=0,\qquad \lambda_i\,(b-Ax)_i=0 .
$$

These conditions are a linear complementarity problem, which Lemke's method solves by pivoting like the simplex method, in finitely many steps and without a
tolerance. The status is `"Optimal"`, `"Infeasible"` or `"Unbounded"`. The problem can be given by matrices or by expressions.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#QuadraticProgram)]

If $Q$ is not positive semidefinite, there can be many local minima. `QuadraticProgramming.MinimizeGlobally` finds the global one and proves it, provided that the
constraints leave a bounded set. The conditions above still hold at a minimum, and at every point that satisfies them the objective is the linear function
$\tfrac12(c^{\top}x-b^{\top}\lambda-d^{\top}\mu)$. Branch and bound decides for one inequality after the other whether $\lambda_i=0$ or $(b-Ax)_i=0$, with exact linear programs
as lower bounds.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OptimizationExamples.cs#GlobalQuadraticProgram)]

## Game theory

`GameTheory.SolveMatrixGame` gives value and optimal mixed strategies of a zero-sum game by the exact simplex method.
`NashEquilibria` enumerates all supports of a bimatrix game and returns the extreme equilibria; `IsDegenerate` says when there
may be infinitely many. `EliminateDominated` removes strategies strictly dominated by a pure or mixed strategy, and
`ShapleyValue` splits the value of a cooperative game. Everything is exact.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GameTheoryExamples.cs#GameTheory)]

## Scheduling

Times are quantities (`10.Milliseconds()`); plain numbers mean seconds. A `TaskSet` of `PeriodicTask`s on one processor has
an exact `Utilization`; `Analyze` decides rate monotonic and deadline monotonic priorities by response-time analysis and
earliest deadline first by the processor demand, and gives a `Schedulability` with its reason. `PassesUtilizationBound` is
the sufficient bound for rate monotonic priorities, `Simulate` gives the schedule job by job and its Gantt chart.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SchedulingExamples.cs#Scheduling)]

`ProjectPlan.Of` is the critical path method for activities with predecessors: earliest and latest times, total and free
slack. `TwoMachineFlowShop.Johnson` orders jobs on two machines in series for the smallest makespan.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SchedulingExamples.cs#Projects)]

## Exact vs. approximate

* All iterates are exact `Rational`s: Newton on a quadratic is exact, conjugate gradients on a quadratic form
  terminate in $n$ steps with the exact minimiser, and the simplex methods and `QuadraticProgramming` give exact optima. For non-quadratic
  objectives the sizes of the fractions would grow quickly, therefore iterates are rounded to the working accuracy of
  the context once their denominators exceed it.
* The convergence test compares $\|\nabla f\|^2$ with $\text{tol}^2$ exactly (no square root).
* Results of iterative methods (gradient descent, BFGS, penalty/barrier, interior point) are rational approximations of the
  minimiser, not exact solutions. `SimulatedAnnealing` uses floating-point random numbers (seed for reproducibility).

## Limitations and known issues

| # | Where | Limitation |
|---|---|---|
| 1 | `LagrangeMultipliers` | complete only for polynomial problems (degree $\le4$, $\le4$ variables) whose systems have finitely many solutions; otherwise Newton's method from the start point, so a KKT point can be missed (also with constraint gradients that are dependent only at the solution, or dependent non-polynomial equalities). At most 10 inequalities. `LagrangeMultipliers` returns one point; `KktPoints` returns the list under the same restrictions (and `null` beyond them), its verdict at irrational points uses 60 digits and counts pivots below $10^{-30}$ as zero. `IsSecondOrderSufficient` decides the sufficient condition for a strict local minimum exactly, but a `false` result does not prove a saddle. `CriticalSet` handles infinitely many solutions, but returns `null` for critical values of degree above 6, for dependent gradients of the active constraints at any complex point, for a multiplier whose sign changes or varies on a set, with more than 6 inequalities, and where no real point of a set has a small rational coordinate choice; its sets are not split into connected components, and the sets of different active constraints can overlap |
| 2 | `BarrierMethod` | equality constraints must be linear; a phase I finds the interior point, and an empty interior is reported by an exception (not by a proof for every case: the phase I stops after its own iteration limit) |
| 3 | `SQP` | active-set QP solver for the local problem; non-convex Lagrangian Hessians are regularised by $\tau I$; no global convergence guarantee |
| 4 | `InteriorPointMethod` | approximate (rounded iterates); infeasibility, unboundedness and rank-deficient $A$ are decided by the exact simplex fallback only after the interior iteration has failed (cost of both methods) |
| 5 | `SimulatedAnnealing` | stochastic heuristic without convergence test; polish with a local method |
| 6 | `QuadraticProgramming` | the number of pivots of `Minimize` can grow exponentially in the worst case; `MinimizeGlobally` is meant for small problems (up to about eight variables in a box), because its time can double with every inequality |
| 7 | Non-smooth objectives | gradient-based methods need derivatives; use `NelderMead` or `Powell` |

The skipped tests and pinning tests of earlier versions (constrained solvers failing on `Vector.Zero(0)`, the
`default(Rational)` simplex tableau, `abs` in the penalty method, conjugate gradients not terminating in $n$ steps, missing
L-BFGS, trust region, steepest descent with line search, Powell and simulated annealing) are now regular tests
in `tests/AxiomSharp.Optimization.Tests`.

* **Game theory**: equilibria only for two players with at most 10 strategies each; for degenerate games the extreme
  equilibria are listed, not which of their combinations are equilibria. The Shapley value allows at most 20 players.

Scheduling: one processor, independent tasks without blocking, jitter or switching costs, all first releases at time 0,
deadlines up to the period. The critical path method assumes unlimited resources; Johnson's rule covers two machines.

## See also

* <xref:AxiomSharp.Optimization.UnconstrainedOptimization>, <xref:AxiomSharp.Optimization.ConstrainedOptimization>,
  <xref:AxiomSharp.Optimization.LinearProgramming>
* [Calculus](calculus.md): the symbolic gradients and Hessians used by the solvers
* [LinearAlgebra](linear-algebra.md): `Vector` and `Matrix`
* [NumericalAnalysis](numerical-analysis.md): one-dimensional minimisation (golden section) and Newton's method for systems
