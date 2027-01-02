# Dynamical systems

`AxiomSharp.Dynamics` analyses autonomous systems $x_i' = f_i(x_1, \dots, x_n)$ exactly: fixed points, their type, and
functions that are constant along the solutions. The states are variables, every other letter is a parameter. It also
analyses iterated maps $x_{n+1} = f(x_n)$: fixed points, periodic orbits and period doublings.

What is not proved is reported as `Undecided` or as not complete. It is never guessed from approximations.

## Fixed points and their type

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#LotkaVolterra)]

`FixedPoints()` returns single points, families with integer parameters and sets (lines, curves) together with a status.
A result with status `Complete` contains all fixed points, under the listed conditions on the parameters. Where the
search divides by an expression in the letters, `Conditions` says that it must not vanish; the cases where it does are not
analysed. In the Brusselator $x' = a + x^2 y - (b+1) x$, $y' = b x - x^2 y$ the point is $(a, b/a)$ if $a \ne 0$; for
$a = 0$ the whole axis $x = 0$ consists of fixed points. `ToString` shows the conditions.

Nothing is listed twice: a set inside another set, and a point on a set or in a family, gets no entry of its own.

With the Jacobian $J$ at a fixed point, $\tau = \operatorname{tr} J$ and $\Delta = \det J$, a plane system has:

| Proved | Shape | Stability |
|---|---|---|
| $\Delta < 0$ | `Saddle` | `Unstable` |
| $\Delta > 0$, $\tau < 0$ | `Node`, `Focus` or `Degenerate` by the sign of $\tau^2 - 4\Delta$ | `AsymptoticallyStable` |
| $\Delta > 0$, $\tau > 0$ | the same | `Unstable` |
| $\Delta > 0$, $\tau = 0$ | `LinearCentre` | `Undecided` (affine systems: `Centre`, `Stable`) |
| $\Delta = 0$ | `Degenerate` | `Unstable` if $\tau > 0$, else `Undecided` |

The signs come from the values, from the domains of the letters and from `Assumptions.That`. With one state the sign of
$f'$ decides. With three to six states the Hurwitz determinants of the characteristic polynomial count the eigenvalues
with a positive real part; a vanishing or unknown determinant leaves the stability open.

## Families

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#DampedPendulum)]

`Periods` says how the type repeats in the parameters, `Classes` holds one representative per class and `At` classifies any
member. A member that an equation gives on its own and whose type differs from its class is kept in `SpecialMembers`, such as
$k = 0$ in $x' = x \sin x$.

## First integrals and Hamiltonian systems

`Check` differentiates a given function along the flow. `Decide` uses a first integral whose gradient vanishes at a fixed
point and whose Hessian is definite there: the point is stable, and a centre of the linear part is a centre. `Hamiltonian()`
tests whether a plane system is $x' = \partial H/\partial y$, $y' = -\partial H/\partial x$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#Hamiltonian)]

`Divergence` and `Nullclines` give the remaining local data; a phase portrait can be drawn from them and `Jacobian`.

## Type by the values of the parameters

`FixedPoint.Regions()` splits the parameters by the conditions that decide the type. For one state it is the sign of the
derivative; for two states the determinant $\det J$, the trace $\operatorname{tr} J$ and the discriminant
$(\operatorname{tr} J)^2 - 4\det J$; for three to six states only the region of asymptotic stability, by the Hurwitz
minors of the characteristic polynomial. A region that the domains of the parameters rule out is left out.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#TypeRegions)]

## Bifurcations

`Bifurcations(parameter)` solves $F = 0$ together with $\det J = 0$ or, for two states, $\operatorname{tr} J = 0$, with
the parameter as an unknown, and tests the conditions of the generic bifurcations of codimension one. A `Bifurcation`
carries the kind, the critical value and point, the transversality number, the coefficient that decides the type, the
side on which the new objects exist and a verdict.

With one state, or with a simple eigenvalue 0 of $J$, right null vector $v$ and left null vector $w$, let $g(u, \mu)$ be
the Lyapunov-Schmidt reduction of $w \cdot F$ to one equation:

| Kind | Conditions | Side or type |
|---|---|---|
| Fold | $g_\mu \ne 0$, $g_{uu} \ne 0$ | two fixed points above if $g_\mu g_{uu} < 0$ |
| Transcritical | $g_\mu = 0$, $g_{uu} \ne 0$, $g_{u\mu}^2 - g_{uu} g_{\mu\mu} > 0$ | |
| Pitchfork | $g_\mu = 0$, $g_{uu} = 0$, $g_{u\mu} \ne 0$, $g_{uuu} \ne 0$ | supercritical if $g_{uuu} < 0$ |

A Hopf bifurcation of a plane system needs $\operatorname{tr} J = 0$, $\det J > 0$ (at $\det J < 0$ the point is a
neutral saddle), a crossing of the eigenvalues with $\alpha = \frac{d}{d\mu}\operatorname{Re}\lambda \ne 0$ and a first
Lyapunov coefficient $\ell_1 \ne 0$. It is supercritical (a stable periodic orbit) if $\ell_1 < 0$ and subcritical if
$\ell_1 > 0$; the orbit exists above the critical value if $\alpha\,\ell_1 < 0$. `Coefficient` is $\ell_1$ in the
coordinates $u = \delta x$, $s = -(J_{11}\,\delta x + J_{12}\,\delta y)$; its size depends on the coordinates, its sign
does not.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#Bifurcations)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#Hopf)]

In the FitzHugh-Nagumo model of a nerve cell the rest state loses its stability with growing stimulus by a subcritical
Hopf bifurcation and regains it by a second one:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#FitzHughNagumo)]

`Undecided` is a result of its own: it is reported when a sign cannot be proved or a deciding coefficient vanishes. In
the Van der Pol equation $\ddot x - \mu (1 - x^2)\dot x + x = 0$ the system is linear at $\mu = 0$, so $\ell_1 = 0$ and
there is no generic Hopf bifurcation.

## Iterated maps

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#LogisticMap)]

An `IteratedMap` takes a rule per state, like a `DynamicalSystem` takes a rate. `PeriodicOrbits(n)` returns the orbits
whose smallest period is $n$: points of smaller period are removed from $f^n(x) = x$, and every orbit is checked again,
because at a bifurcation value the reduced equation can still contain them. The multiplier is $(f^n)'$, the product of
$f'$ over the orbit: $|\lambda| < 1$ attracts, $|\lambda| > 1$ repels, $|\lambda| = 1$ is `Undecided`.

A map built from $|u|$ with rational numbers is affine between its kinks, so every periodic point is a fraction:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#TentOrbits)]

`PeriodDoublings(r, n)` looks for parameter values where $\lambda = -1$. It reports one only as proved if $\lambda$
crosses $-1$ there ($d\lambda/dr \neq 0$) and, for $g = f^n$,

$$\tfrac12 g_{xx}^2 + \tfrac13 g_{xxx} \neq 0 .$$

A positive value means a supercritical doubling; `Side` says on which side of the parameter the new orbit exists.

### Orbits

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#MapOrbits)]

`Orbit` computes with `Rational`, `Compile<T>` gives a fast version for any number type. `Cobweb` lists the corners of
the cobweb diagram of a map with one state.

## Numerical trajectories

`system.Compile<double>(...)` inserts values for the parameters and returns a
<xref:AxiomSharp.Dynamics.CompiledFlow`1> for work in floating point numbers; everything it computes is an
approximation and none of it is a proof. It integrates with the
[adaptive integrator](calculus.md#adaptive-integration-with-dense-output-and-events) of Calculus.

- `Trajectory(duration, start)` gives the states at the steps, at any time between them (`At`) and as points of the
  phase portrait (`Phase`). The duration may be negative.
- `Poincare(section, direction, count, duration, start)` locates the crossings of the zero set of an expression in the
  states and parameters, rising or falling. A start on the section is no point of it, several crossings within one step
  are found, a tangency is listed in `Tangencies` and not as a point, and `Status` says whether the time ran out.
- `LargestLyapunovExponent(duration, transient, start)` follows a deviation $v' = J(x)v$ and returns a
  <xref:AxiomSharp.Dynamics.LyapunovEstimate`1>: the value with the standard error over 20 blocks of the run and the
  difference between its two halves. Both are indications, not bounds.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#NumericalFlow)]

For maps the same exponent is taken per step from the exact Jacobian, and `BifurcationDiagram` gives the data of a
bifurcation diagram: the orbit after a transient for equally spaced values of one parameter. A column whose orbit
leaves the finite numbers is marked as escaped.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DynamicsExamples.cs#NumericalMap)]

## Limitations and known issues

- `FixedPoints` and `Bifurcations` take [`SolverOptions`](../articles/solving.md#options-for-production-code) and a `CancellationToken`. The work limit covers the search for the points, not their classification; `Regions` searches nothing and only takes the token.
- Only autonomous systems: a parameter named `t` or `time` is rejected. Derivatives in right-hand sides are rejected.
- Domains of states do not remove fixed points: a positive state variable still gets the point 0.
- Fixed points are found by factoring, common factors, linear elimination, the zeros of `sin`, `cos` and `tan`, and the
  general equation solver. The solver may miss solutions with parameters; the status is then `Partial` or `Unknown`.
- Points without closed form are approximations (`IsExact` is false) and are not classified.
- Two families can have members in common (for example in $x' = \sin x \sin 2x$).
- A `FixedSet` lists equations; over the reals they may have no solution. Its points are not classified.
- Conditions such as $d \neq 0$ state for which parameter values the list is complete; the other cases are not analysed.
- `Decide` needs a definite Hessian. A strict extremum with a degenerate Hessian stays undecided.
- `Hamiltonian()` draws no conclusion for right-hand sides with denominators, logarithms or roots of the states.
- Numerical results: the tolerance bounds the error of one step, not the accumulated error; on a chaotic attractor a
  trajectory loses all accuracy after a finite time, only averages stay meaningful.
- The integrator is explicit and not suited to stiff systems.
- A Lyapunov exponent is an estimate from a finite run, with a bias of the order of one over the time that its error
  indications do not show. Only the largest exponent is computed.
- Bifurcation diagrams are computed for maps only, every column from the same start values: of coexisting attractors
  only the one reached from there appears. For flows, take `Poincare` for each parameter value.
- `Bifurcations` finds local bifurcations of fixed points in one parameter only. Not found: bifurcations of periodic
  orbits, global bifurcations (homoclinic, heteroclinic) and bifurcations of codimension two; degenerate cases are
  reported as `Undecided` or as failing, not analysed further.
- Hopf bifurcations are analysed for two states only. From three states on a centre manifold reduction would be needed;
  this is listed in `Gaps`. At most six states.
- Bifurcations that come in families with an integer parameter are not listed: for $x' = r - \sin x$ the folds at
  $r = \pm 1$, $x = \frac{\pi}{2} + n\pi$ are missing, the status is `Unknown` with a gap.
- Where the fixed points at a critical value form a line or cannot be solved exactly, the status is not `Complete`.
- `Bifurcations` runs the general equation solver on the fixed point equations; for coupled polynomial systems of higher
  degree this can take very long.
- Parameters in coefficients need domains (for example `Domain.PositiveReals`) where a sign or a division depends on
  them.
- `Regions` for three to six states lists only the region of asymptotic stability.

Iterated maps:

- Periodic orbits are complete for one state and numbers as coefficients as long as the reduced equation has degree 16
  at most. With letters, period 1 uses the fixed point search and longer periods are solved only if the reduced equation
  is at most quadratic; otherwise the status is not `Complete` and `Equation` states what is left.
- The degree of the $n$-th iterate of a polynomial or rational map is limited to 64 (`NotSupportedException`).
- Maps of one state built from `abs` with numbers (the tent map) have complete periodic orbits up to 4096 affine pieces
  of the iterate; a whole interval of periodic points is not listed (status `Partial` or `Unknown`). Right-hand sides with
  `sin`, `cos` and the like, whose periodic points have no closed form, and `abs` with letters have exact orbits, but no
  complete periodic orbits.
- Maps with several states use the equation search on the iterate without removing the points of smaller period first;
  with letters this often gives no result (the Hénon map with letters has no 2-cycle). Stability is decided for one and
  two states.
- A multiplier of absolute value 1 is `Undecided`.
- `PeriodDoublings` needs one state and one parameter. A doubling is reported as proved only with a transversal crossing
  and a cubic coefficient different from 0. Other bifurcations (saddle-node, pitchfork, Neimark-Sacker) are not searched.
- Exact orbits roughly double their digits with each step of a quadratic map; beyond $10^6$ bits they stop with an
  exception. Use `Compile` for long orbits.
