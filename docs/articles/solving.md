# Solving problems

One entry point for equations, systems, inequalities, optima and differential equations: state what is given and what is wanted, and the method is chosen
for you. The result says which method was used, whether the solutions are exact and whether they are **all** solutions.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#First)]

There are two spellings of the same thing:

| Spelling | Use it for |
|---|---|
| `Solver.Solve(equations, unknowns, conditions...)` | a quick calculation in one line |
| `new Problem("...").Equation(...).Require(..., "reason").Find(x, y).Solve()` | a task with a title, reasons for the conditions and a worked solution |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Problem)]

## What can be solved

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Kinds)]

The methods are tried in this order; the first one that applies gives the result.

| Problem | Method | All real solutions? |
|---|---|---|
| one unknown | `EquationSolver` (see [Equation solving](../modules/core.md#equation-solving)) | yes for polynomials and quotients of polynomials |
| several integer unknowns, linear equations | integer elimination (see [Integer unknowns](#integer-unknowns)) | yes |
| several integer unknowns, polynomial equations | residues, divisors, bounded search, Pell's equation, parabolas and lines (see [Nonlinear equations](#nonlinear-equations)) | yes if bounds follow or for one quadratic equation with two unknowns, otherwise only small numbers |
| integer unknowns with few possible values, some must differ | constraint propagation (see [Puzzles and plans](#puzzles-and-plans)) | yes up to 1000 solutions |
| several unknowns, an equation is linear in one of them | substitution with equivalent steps | yes |
| polynomial system with rational coefficients and finitely many complex solutions | Gröbner basis (needs `AxiomSharp.AlgebraicStructures`) | yes |
| an equation can be solved for an unknown, but a branch may get lost | substitution, every point is checked | not guaranteed |
| one equation with functions ($x \sin x = 1$) | interval Newton method: proves each root and excludes others | yes, if the conditions leave finitely many roots |
| anything else with at least as many equations as unknowns and no parameters | Newton's method from several starting points; square systems with up to three unknowns also through the Krawczyk test | not guaranteed; proved complete in $[-25, 25]^n$ when the worked solution says so |
| no equation, conditions on one unknown | `Condition.Solve`; the answer is the interval set `Set` | yes |
| no equation, linear conditions on several unknowns | simplex method (needs `AxiomSharp.Optimization`) | one example point, or the proof that there is none |
| the same, joined with "or" and "not", also with [yes-or-no unknowns](#yes-or-no-unknowns) | SAT solver with simplex method (see [Alternatives](#alternatives)) | one example point, or the proof that there is none |

Solutions are real. A single unknown keeps complex solutions if its domain is `Domain.Complexes`; otherwise they are
listed in `Discarded` with the reason "not real".

Trigonometric equations have infinitely many solutions: each point is a family with an integer $k$, and `point.At(1)` is one member. Conditions or a domain with a
lower and an upper bound leave single values:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Periodic)]

## Integer unknowns

If all unknowns are integers and the equations are linear, all integer solutions are found:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Integers)]

Integer column operations (Euclid's algorithm on the coefficients) bring $Ax = b$ to the echelon form $(AU)y = b$ with a
unimodular matrix $U$. A division that leaves a remainder proves that there is no solution. Otherwise

$$
x = x_0 + t_1 v_1 + \dots + t_k v_k, \qquad t_1, \dots, t_k \in \mathbb{Z}.
$$

With a single parameter the conditions are solved for $t$. If they allow at most about 1000 values, all points are listed;
otherwise the general solution is given and the bounds of $t$ are in `Requirements`.

A solution with parameters lists them in `Parameters`, and `point.At(3)` gives the solution for $t = 3$.

### Nonlinear equations

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#NonlinearIntegers)]

Polynomial equations with rational coefficients are tried in this order:

1. **Residues:** if no choice of remainders modulo a small number satisfies the equations, there is no solution.
2. **Divisors:** $ax^2 + bxy + cy^2 + dx + ey + f = 0$ with a square $b^2 - 4ac > 0$ is a product of two linear factors equal to a number
   $N$. If $N \ne 0$, every pair of divisors gives at most one solution.
3. **Bounded search:** bounds follow from the equations, conditions and domains, e.g. $x^2 = 25 - y^2 \le 25$. All cases are checked,
   so the list is complete. This also works for `Minimize`, `Maximize` and for conditions without an equation.
4. **Pell's equation:** if $b^2 - 4ac$ is positive and not a square, there is no solution or finitely many families with infinitely many
   solutions each (or only the centre of the curve). The centre $(p_0, q_0)/t$ is moved to the origin with $x' = tx - p_0$, $y' = ty - q_0$. Completing the square gives
   $X^2 - Dy'^2 = N$, and with the least solution of $p^2 - Dq^2 = 1$ (from the continued fraction of $\sqrt D$; for odd $b$ also with halves of integers) every family is
   $X_k + y'_k\sqrt D = (X_0 + y'_0\sqrt D)\,(p + q\sqrt D)^k$. Only members with the right remainders modulo $t$ are kept; the remainders
   are periodic in $k$. Linear conditions such as $x > 0$ cut off the families exactly: then $k$ starts at 0, and solutions outside
   the infinite part are listed one by one.
5. **Parabolas and pairs of lines:** if $b^2 = 4ac$ or the equation is a product of two linear factors, the solutions are families with
   polynomials in $k$. For a parabola, $u = 2ax + by$ gives $y$ as a polynomial in $u$, and the remainders of $u$ decide whether $x$ and $y$
   are integers: $y = x^2$ gives $x = k,\ y = k^2$. A line $px + qy = r$ has solutions if the greatest common divisor of $p$ and $q$ divides $r$. Linear
   conditions cut off the families exactly. The point where two lines cross belongs to both families.
6. **Small numbers:** without bounds only numbers from $-100$ to $100$ are checked, and the status is `Partial`.

### Puzzles and plans

Integer unknowns with few possible values that must differ from each other describe Sudoku, timetables and assignments:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Puzzles)]

* `Domain.Between(1, 9)` contains the integers from 1 to 9; `scope.Variables("x", 81, domain)` creates $x_1, \dots, x_{81}$.
* `Condition.AllDifferent(...)` takes unknowns or expressions and stands for all pairs $u \ne v$.
* Other conditions and equations may be added, also with `|` and `!`, and `Minimize` or `Maximize` finds one best solution.

The method is *constraint propagation*: every unknown has a set of possible values. A value that contradicts a condition is
removed; if a group of $n$ different unknowns has exactly $n$ values left, a value with one possible place is put there. When
nothing more follows, the unknown with the fewest values is tried value by value. It is used if at least one condition demands
that values differ and all possible values lie in a range of at most 512 numbers. Up to 1000 solutions are listed; if there are more, the result
is one example and the status is `Partial`.

## Largest and smallest values

`Minimize` and `Maximize` look for the **global** optimum among all points that satisfy the equations and conditions:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Optima)]

| Problem | Method |
|---|---|
| the equations leave one real unknown, the objective is a polynomial or a quotient of polynomials | stationary points, end points and limits at poles and at infinity are compared; all optimal points are listed |
| polynomials or quotients in two to four real unknowns, and the points with small values are bounded | all critical points inside and on every part of the boundary are compared exactly; all optimal points are listed (systems that need Gröbner bases need `AxiomSharp.AlgebraicStructures`) |
| nothing changes if all unknowns are multiplied by the same positive number, or along a fixed direction | one unknown is set to 1 or 0 and the rest is solved; one point of every optimal ray or line is listed |
| objective, equations and conditions are linear | exact simplex method, branch and bound for integer unknowns (needs `AxiomSharp.Optimization`); one optimal point is listed |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#PolynomialOptima)]

At a minimum with the active conditions $g_1 = \dots = g_s = 0$ the gradients of $f, g_1, \dots, g_s$ are linearly dependent, so all their
minors vanish. These polynomial systems are solved exactly for every set of conditions, and the values are compared. Then it is proven that a minimum
exists: the allowed points where $f$ is at most the least value found must be bounded. This follows from

* the conditions, such as $x^2 + y^2 \le 1$ or $x, y \ge 0,\ x + y \le 6$,
* the objective, such as a positive definite quadratic form, or even powers that outweigh all mixed terms as in $x^6 + y^2 + xy$,
* products: $xyz \ge 4$ and $xy \le 12$ with positive unknowns give $z \ge \frac13$, so the largest open box with a given surface is found.

Some points have no formula with roots, such as the point of an ellipse nearest to a given point. `Values` then contains the exact
number as a root of a polynomial (`RootOfExpression`), which can be evaluated to any number of digits; the text shows `x ≈ 1.665`.

A quotient $a/b$ is replaced by $aw$ with the additional unknown $w$ and the equation $wb = 1$.

The minimum of $\frac xy + \frac yx$ for $x, y \gt 0$ lies on the whole ray $x = y$. The function has the same value at $(tx, ty)$ for
every $t \gt 0$, so $y = 1$ can be chosen, and $x + \frac 1x$ remains. In the same way $(x + y - 1)^2$ does not change along the
direction $(-1, 1)$, so $y = 0$ can be chosen. The result lists one point, and `Steps` tells how the others follow:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#SymmetricOptima)]

`Optimum` says how the search ended: `Attained` (`Points` and `Value`), `NotAttained` (the values approach `Value`, such as
$1/x$ for $x \to \infty$), `Unbounded` or `Infeasible`. It is `null` if no method applies: there is no numerical search, since it
cannot prove a global optimum. For iterative methods see [Optimization](../modules/optimization.md).

## Alternatives

Linear equations and inequalities in several unknowns may be joined with `|`, `&` and `!`, also with integer unknowns and
under `Minimize` and `Maximize`. This covers schedules, regions made of several parts and case distinctions:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Alternatives)]

The method is *satisfiability modulo linear arithmetic*:

1. Every inequality $a \cdot x \le b$ becomes a true-or-false variable, $u = v$ becomes $u \le v \wedge u \ge v$, and $u \ne v$ becomes
   $u < v \vee u > v$.
2. The [SAT solver](../modules/logic.md#satisfiability-of-large-formulas) chooses inequalities that make the whole condition true.
3. The exact simplex method (with branch and bound for integers) checks whether they can hold together.
4. If not, the smallest contradictory part found is excluded with a new clause, and the search goes on. For a minimum, a choice that
   cannot beat the best value so far is excluded in the same way.

If no choice is left, it is proven that there is no solution, or no better one. The steps list the contradictions.

### Yes-or-no unknowns

`scope.Binary(out var p)` declares an unknown with the values 0 and 1 (`Domain.Binary`). In an expression it is a number, so
`10 * p` is a cost that only counts if $p = 1$. With the logical operators it is a condition:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Decisions)]

| Written | Meaning |
|---|---|
| `!p`, `p & q`, `p \| q`, `p \| x <= 5` | not, and, or; the other side may be any condition |
| `p.Implies(x <= 5)` | if $p = 1$, then $x \le 5$; `Implies` also works on conditions |
| `c.IsEquivalentTo(d)` | both conditions hold or neither does |
| `p.IsTrue()` | the condition $p = 1$, where a condition is needed and no operator is used |
| `p + q + r <= 2` | at most two of the three |

If all unknowns are yes-or-no and there are at most 12 of them, the result lists all solutions (up to 64). Otherwise it is one
example point. `point.Holds(condition)` tells whether a condition is true at a solution. For pure logic with many variables
[`SatSolver`](../modules/logic.md#satisfiability-of-large-formulas) is faster.

## Differential equations

`Solver.Differential` takes the equation as a function that must vanish. It comes with `using AxiomSharp.Calculus;`. The unknown is a function here,
so the result is a family with integration constants; `At` gives the initial values $y(x_0), y'(x_0), \dots$ and `Through`
boundary values:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#Ode)]

A solution with the values inserted that is $c\,e^{kx} \mp c\,e^{-kx}$ is written $2c\sinh kx$ or $2c\cosh kx$, and a coefficient
$r/\sinh kx_0$ (or $r/\cosh kx_0$) at a point $x_0$ of the conditions is kept in that form: $y'' = y$, $y(0) = 0$, $y(1) = 1$ gives
$\frac{\sinh x}{\sinh 1}$ and $y'' = 4y$, $y(0) = 1$, $y'(0) = 0$ gives $\cosh 2x$. The rewritten form is used only when it is identical.

The type is recognised. The methods are tried in this order:

| Equation | Method | All solutions? |
|---|---|---|
| linear, first order | integrating factor | yes |
| linear with constant coefficients, any order | characteristic equation; undetermined coefficients, for order 2 also variation of the constants | yes |
| $ax^2y'' + bxy' + cy = g(x)$ (Cauchy-Euler) | $y = x^m$, variation of the constants | yes |
| $y' + p\,y = q\,y^n$ (Bernoulli) | $z = y^{1-n}$ | not guaranteed |
| $y' = g(x)\,h(y)$ (separable) | separation of variables; zeros of $h$ are listed in `ConstantSolutions` | not guaranteed |
| exact: $M + N y' = 0$ with $M_y = N_x$ | potential | not guaranteed |
| $y' = g(y/x)$ | $u = y/x$ | not guaranteed |
| second order without $y$ | $z = y'$ | not guaranteed |
| none of these | no closed form; after `At(...)` the adaptive Dormand-Prince method gives `ValueAt(x)`, extrapolation `ValueAt(x, digits)` | |

Every closed form is checked by substitution into the equation, and a form that fails the check is not returned. If
the solution curve cannot be solved for $y$, `Implicit` holds $G(x, y) - C$. For an order above 2 write
`Solver.Differential(3, (x, y) => y[3] - y[0])`. The names `C`, `C1`, `C2`, ... are reserved for the constants.

### Values to any number of digits

`ValueAt(x)` is a `double`. `ValueAt(x, digits)` returns a `Rational` (an array for systems) with an absolute error below
$10^{-d}$. A closed form is evaluated with $d$ digits. Without one the initial value problem is integrated in rational arithmetic by
Gragg-Bulirsch-Stoer extrapolation: the modified midpoint rule with $2, 4, 6, \dots$ substeps, extrapolated in $h^2$, with adaptive
step length. The value is computed twice, with other steps, more guard digits and a smaller tolerance, and is returned only if both
runs agree; otherwise (singularity, stiff or strongly unstable problem) an `InvalidOperationException` is thrown. This is a check of
convergence, not an interval bound. The cost grows quickly with the digits and the length of the interval.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#OdeDigits)]

### Parameters as coefficients

The constant coefficients may contain letters. The solution then depends on signs: $y'' + k y = 0$ oscillates for $k > 0$ and
grows or decays for $k < 0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#OdeParameters)]

* Letters without a domain are read as real numbers. A domain such as `Domain.PositiveReals` decides signs and leads to fewer cases.
* `Requirements` lists what the parameters must satisfy, for example $\omega \ne 0$ for $y'' + \omega^2 y = 0$.
* If the form depends on a sign, `Cases` holds one result per sign, each with its `Requirements`. `Function` then throws.
  `At` and `Through` work on all cases.
* `For(k.Is(4))` inserts values and picks the matching case. If no case fits, for example at resonance, it throws:
  solve the equation again with the values inserted.
* `At` also takes letters: `.At(0, a, b)`.

The characteristic polynomial is factored over the rational numbers in $\lambda$ and the parameters. Every factor must have degree 1 or
2 in $\lambda$ or the form $a\lambda^3 + c$ or $a\lambda^4 + b\lambda^2 + c$. So $y^{(4)} + k y = 0$ (a beam on an elastic foundation) and two coupled
oscillators are solved, but $y''' + a y' + b y = 0$ is not. Values where roots coincide, such as $k = 0$, belong to no case. The right-hand side may be a sum of terms
$x^n e^{\alpha x}\cos(\beta x + \varphi)$, also with sine and with letters. For order 2 other right-hand sides work if the integrals of the
variation of the constants are found. Cauchy-Euler equations may contain letters too.

### Systems

`Solver.DifferentialSystem` takes the right-hand sides of $x' = f(t, x, y)$, $y' = g(t, x, y)$; three functions are `(t, x, y, z) => ...`, any number is
`Solver.DifferentialSystem(4, (t, u) => ...)`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#OdeSystem)]

Linear systems $\mathbf u' = A\mathbf u + \mathbf b(t)$ with a constant rational matrix $A$ are solved with the matrix exponential, and the solution is
checked by substitution. The constants `C1`, `C2`, ... are the values at $t = 0$. For other systems, `At(...)` and `ValueAt(t)` give
numbers. The matrix and $\mathbf b$ may also contain letters:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#OdeSystemParameters)]

Then every function satisfies the single equation $P(D)\,u_i = g_i$ with the characteristic polynomial $P$ of $A$, and the
rules of [Parameters as coefficients](#parameters-as-coefficients) apply: `Requirements`, `Cases` and the form of the factors. Here `For(...)` inserts the values and solves
the system again, so it also works where the general formula does not hold, such as for two equal decay rates.

An equation of higher order for several functions becomes such a system with the derivatives as further functions.

More methods (series, boundary value problems, partial differential equations) are in
[Calculus](../modules/calculus.md#ordinary-differential-equations).

## Solving with units

With the [Units](../modules/units.md) module (`using AxiomSharp.Units.Solving;`) values carry their unit. The equations are checked before anything is
computed, so a length plus a time is an error and not a number. Irrational values have 30 correct digits relative to their size,
so the answer is the same whether it is asked for in metres, nanometres or kilometres:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitSolverExamples.cs#ValuesWithUnits)]

Every sum, every comparison and every function argument gives a linear equation between the exponents of the dimensions. For
$s = v\,t$ this is $[t] = [s]\,[v]^{-1}$. If the unit of an unknown stays open, the error message says so.

A variable can also carry its unit from the start. The result then comes in this unit, values of another dimension are refused, and
`Solver.Solve`, `Solver.Minimize`, `Solver.Maximize` and `Problem` check every problem that contains such a variable, even without values:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitSolverExamples.cs#DeclaredUnit)]

A third argument gives the kind of number: `Domain.Integers`, `Domain.Rationals`, `Domain.PositiveReals` or a range. It holds for the number in the unit of the
variable, so whole minutes are not whole seconds, and a value given with `Is` is checked too:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitSolverExamples.cs#UnitAndDomain)]

Conditions, systems and optima work in the same way. For a limit with a unit use a letter: `t > limit` and `limit.Is(5.Minutes())`, because `t > 5` compares a
time with a plain number and is an error.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitSolverExamples.cs#ConditionsWithUnits)]

On the offset scales °C and °F (and °De, °N, °Ré, °Rø) even $0$ needs a unit. The solver calculates in kelvin, so a bare number next to such a
temperature, as in `T > 0`, `T.EqualTo(0)` or the equation `T` $= 0$, throws a `DimensionalAnalysisException` that asks for the unit. Kelvin and Rankine
start at absolute zero and keep `T > 0`; differences such as `T - Ta > 0` do not depend on the zero of the scale and stay valid. A declared domain
such as `Domain.PositiveReals` holds for the number in the declared unit, here above $0\,^\circ\mathrm{C}$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitSolverExamples.cs#OffsetTemperatureLimits)]

Values, derivatives, integrals and differential equations take units too. $\int f\,dx$ has the unit of $f$ times that of $x$, and $y^{(k)}$ that of
$y / x^k$. In a differential equation the unit of the argument follows from the parameters, here $[t]^2 = [m] / [k]$, and `At` fixes the unit of $y$ (the one of a `Quantity`; typed values such as `10.Centimeters()` give SI units):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitSolverExamples.cs#CalculusWithUnits)]

| Member of the result | Meaning |
|---|---|
| `r[t]`, `r.All(t)` | the only value of $t$, or all of them, as a `Quantity` in the declared unit or in SI units |
| `r.Exact(t)` | the exact values in the same unit, for example $\sqrt 2\ \mathrm{s}$; needed if they contain letters (those stand for SI values) |
| `r.Value` | the optimum of `Minimize` and `Maximize` with its unit |
| `r.Numbers`, `r.Steps` | the solution as plain numbers in the same units (an optimum in SI units) with all details of the next section; the worked solution with the conversions |

## Reading the result

| Property | Meaning |
|---|---|
| `Points`, `Point` | the solutions, or the only one; `point[x]` is a value, `var (a, b) = point;` takes all |
| `Solutions`, `Single` | the plain values if there is one unknown |
| `Status` | `Complete`: these are all solutions. `Partial`: there may be others. `Unknown`: nothing was found, and nothing is proven |
| `Optimum`, `Value` | for `Minimize` and `Maximize`: how the search ended, and the optimal value |
| `HasNoSolution` | it is proven that there is no real solution |
| `IsExact` | `false` for numerical approximations |
| `Method`, `Description` | the method as a `SolutionMethod` (`None` if nothing was found) and as readable text |
| `Discarded`, `DiscardedPoints` | found, but excluded by a domain or a condition, with the reason |
| `Requirements` | conditions on parameters and free unknowns, such as $y < 10$ |
| `Steps` | the worked solution |

An empty list alone never means "no solution": ask `HasNoSolution`. An unknown that can take any value has itself as its
value, so $x + y = 10$ gives the point $(10 - y,\ y)$.

Domains, guards and their strengths are described in [Domains, guards and assumptions](domains.md#word-problems).

Numeric closed forms are written to be read: a factor or a divisor $q\pi$ of a sum is applied term by term, and a
family over all integers $k$ is turned so that $k$ counts upwards. Expressions with other letters stay factored.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverExamples.cs#ClosedForms)]

## Options for production code

`Problem.Solve(SolverOptions)` takes switches. `RecordSteps = false` skips building the worked steps (`Steps` is empty).
The solutions, `Status`, `Method`, `Description`, `Discarded`, `Requirements` and `Warnings` are the same as with the default options.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverOptionsExamples.cs#SolverOptions)]

`WorkLimit` and a `CancellationToken` end searches that would run too long, for example coupled polynomial systems of
higher degree. The limit counts work (elimination, factorisation, root isolation, weighted by the size of the numbers),
not time, so it gives the same result on every machine. It is off by default. A reached limit is not an error and not
"no solution": `Limit` says during which part it was reached, `Status` is `Unknown` or `Partial`, and `HasNoSolution` is
`false`. Cancellation throws `OperationCanceledException`. `DynamicalSystem.FixedPoints`, `Bifurcations` and `Regions`
of the [dynamics module](../modules/dynamics.md) take the same arguments.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverOptionsExamples.cs#SolverLimit)]

The units have no meaning outside the solver and may change between versions. Methods registered from outside and custom
optimizers are not interrupted while they run; a direct call of `PolynomialIdeal.Solve` or a factorisation has no limit.

Skipping the result checks or a final simplification is not offered: each check
in the solver either filters solutions, which must stay, or decides whether a value is exact, which changes the answer.

## Numerical solutions

One equation with one unknown is solved by the [interval Newton method](../modules/core.md#certified-real-roots): it proves every root and, where possible,
that there are no others; then the status is `Complete` although the values are approximate. Conditions such as $0 \le x \le 10$ limit the search.

For systems without an exact method, Newton's method runs from 48 fixed starting points, so the result is reproducible. It is refined to 30
digits. A point counts only if the Newton step vanishes there: $e^{-x}$, which merely tends to $0$, has no solution.
A simple fraction nearby replaces the approximation if it satisfies the equations exactly. Multiple roots, at which
the Jacobian matrix is singular, can be missed. Square systems with up to three unknowns are also searched with
interval arithmetic (`CertifiedSystems`, see [Core](../modules/core.md)) in the cube $[-25, 25]^n$: solutions Newton's method missed are
added, and when every box of the cube is decided the worked solution states that there are no others there.

## How the solver is built

* **One model, one entry point.** `Problem` is the model (unknowns with domains, constraints, an optional objective) and
  `Solver.Solve` the short form over it. Equations, systems, inequalities, integer problems, optima and yes-or-no unknowns
  all use the same types; differential equations have a front end of their own (`Solver.Differential`), because the unknown
  is a function and the result a family with constants, but report the same status, method and steps.
* **Exact first, numerics last.** Exact methods run before numerical ones; a numerical answer is marked (`IsExact = false`).
* **The status is part of the result.** `Complete`, `Partial` and `Unknown` separate "all solutions", "some solutions" and
  "nothing found". An empty list is never used as a proof, and only equivalent transformations may lead to `Complete`.
* **Modules announce methods.** A module registers an `ISystemSolver` or `IProblemOptimizer` (a method returns `null` when it
  does not apply), so Core needs no reference to the modules that add methods. Core looks the known modules up by type name,
  because .NET runs a module initialiser only after a type of the module was used. Calculus adds the differential-equation
  entry as a static extension of `Solver`; Optimization, Logic and the others plug in the same way.
* **Reasons for stopping are separate from quality.** A solver that cannot handle a problem class returns `null`; the result
  then states what was tried, and `Status` stays next to `IsExact`.

## Adding a method

Implement `ISystemSolver` (return `null` if the method does not apply) and announce it with `SystemSolvers.Register`.
Registered methods run after the equivalent substitution and before the numerical fallback. Optimization methods implement `IProblemOptimizer` in the same way.

## Limitations

* Nonlinear inequalities in several unknowns only filter the solutions of equations; without an equation the status is
  `Unknown`. Linear ones give one example point, not a description of the whole region.
* Optima with two or more remaining real unknowns need a linear problem or polynomials and quotients whose points with small values are bounded; there must be finitely many critical
  points and at most four unknowns. An optimum on a whole curve is found only if the curve is a ray or a line along which the whole problem stays the same. With strict inequalities that contain both integer and
  real unknowns, a minimum is given only if the bound is attained. Branch and bound gives up after 2000 linear programs.
* Nonlinear integer equations with infinitely many solutions have a general formula only for one quadratic equation in two
  unknowns with linear conditions; otherwise conditions that bound the unknowns make the list complete. The search gives up after 100000 cases or 1000 solutions.
* Systems with infinitely many solutions are solved only by substitution.
* Units: systems of differential equations check declared units but take no values with units. Boundary values (`Through`) and indefinite integrals are
  plain numbers and expressions. `Evaluate` and `For` with a plain number do not compare it with a declared unit.
* Differential equations: systems have a closed form only if they are linear with constant coefficients, with letters for up to four functions. For a single equation of order 2 and above the coefficients must be constant or of
  Cauchy-Euler type; with letters as coefficients the factors of the characteristic polynomial must have degree 1 or 2 or the form $a\lambda^3 + c$ or $a\lambda^4 + b\lambda^2 + c$. A numerical solution needs initial values, not boundary values, and is computed in double precision.
* Logical formulas are solved by `SatSolver`, see [Logic](../modules/logic.md#satisfiability-of-large-formulas). Conditions with
  arithmetic are limited to linear ones if there are several unknowns; a product of a yes-or-no unknown and another unknown is not linear, so write
  `p.Implies(...)` instead.
