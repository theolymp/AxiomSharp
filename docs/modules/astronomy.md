# Astronomy

`AxiomSharp.Astronomy` treats astronomy as exact mathematics: values fixed by definition are exact, quantities carry their
units, and results come with their derivation. The module ships no measured data.

## Installation / namespaces

```bash
dotnet add package AxiomSharp.Astronomy
```

Namespace `AxiomSharp.Astronomy`; the units (`au`, `ly`, `pc`, `yr`) are in [AxiomSharp.Units](units.md#astronomical-units).

## Nominal constants

`NominalConstants` has the solar and planetary conversion constants of resolution B3 (2015) of the International Astronomical
Union: gravitational parameters $GM$, radii, and the luminosity and effective temperature of the Sun. The names say *nominal*:
they are exact by definition and close to, but not the same as, measured values.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#Nominal)]

## Orbits in their plane

An `Orbit` is the path of a small body around a central body with gravitational parameter $\mu$, described by the periapsis
distance $q$ and the eccentricity $e$: $r(\nu) = p/(1+e\cos\nu)$ with $p = q(1+e)$ and the true anomaly $\nu$. The factories are
`Orbit.FromPeriapsis(mu, q, e)`, `FromSemiMajorAxis(mu, a, e)` ($a<0$ for a hyperbola), `FromApsides(mu, rp, ra)` and, also
for letters, `Ellipse`, `Circle`, `Parabola` and `Hyperbola`. The exact sign of $e-1$ decides the `Kind` and the type:

| Type | Members of this conic only |
|---|---|
| `EllipticOrbit` | `SemiMajorAxis`, `ApoapsisDistance`, `ApoapsisSpeed`, `Period`, `MeanMotion`, eccentric and mean anomaly |
| `ParabolicOrbit` | `SolveBarker` |
| `HyperbolicOrbit` | `SemiMajorAxis` (negative), `ExcessSpeed`, `AsymptoteAnomaly`, `MeanMotion`, hyperbolic anomaly |
| `UndecidedOrbit` | none; `Conditions` says what was assumed |

Every orbit has `SemiLatusRectum`, `SpecificEnergy`, `SpecificAngularMomentum`, `PeriapsisSpeed`, `Radius(ν)`, `Speed(r)`
(vis-viva), `PointAt(ν)`, `TimeSincePeriapsis(ν)` and `After(t)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#Orbit)]

## Kepler's and Barker's equations

On an ellipse the mean anomaly $M = nt$ and the eccentric anomaly $E$ are related by $M = E - e\sin E$, on a hyperbola by
$M = e\sinh F - F$. `SolveKepler` uses Newton steps inside a bracket that contains the only root, so it converges for every
eccentricity, and rounds to the requested decimal places (1 to 1000). On a parabola Barker's equation
$t = \sqrt{2q^3/\mu}\,(D + D^3/3)$, $D = \tan(\nu/2)$, is a cubic with one real root that `SolveBarker` gives in closed form.
`After(t)` is therefore exact for circles, parabolas and $t = 0$, and rounded otherwise (`IsExact` is false).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#Kepler)]

## Equations in every direction

`OrbitFormulas` has the vis-viva law, Kepler's third law, the energy, periapsis, apoapsis, angular momentum, circular and
escape speed as formulas that solve for any one of their quantities.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#Formulas)]

## Orbits in space

`OrbitState.From(mu, position, velocity)` takes two vector quantities (length and speed, three rational components).
`ToElements()` returns the elements; the type says which of them exist:

| Type | When | Angles |
|---|---|---|
| `InclinedElements` | inclined, $e>0$ | $i$, node $\Omega$, argument of periapsis $\omega$, true anomaly $\nu$ |
| `CircularInclinedElements` | inclined, $e=0$ | $i$, $\Omega$, argument of latitude $u$ |
| `EquatorialElements` | $i=0$ or $180^\circ$, $e>0$ | sense, longitude of periapsis, $\nu$ |
| `CircularEquatorialElements` | $i=0$ or $180^\circ$, $e=0$ | sense, true longitude |
| `RadialElements` | $\vec r\times\vec v=0$ | none; bound, marginal or escaping by the sign of the energy |

Only an exact zero is degenerate. There is no tolerance: an inclination of $10^{-30}$ is an inclined orbit, an eccentricity of
$10^{-30}$ has a periapsis. Numbers rounded by `Evaluate(digits)` are taken as they are, so a rounded circle is usually a
slightly eccentric ellipse.

The kind of conic follows from the exact sign of the energy. The eccentricity vector
$\vec e=(\vec v\times\vec h)/\mu-\vec r/r$ gives $e^2=v^2h^2/\mu^2-2h^2/(\mu r)+1$, which contains the square root of
$\vec r\cdot\vec r$ unless that is a rational square. Angles of a plane orbit are in $[0, 2\pi)$, measured in the direction of
motion; the inclination is in $[0,\pi]$. The position in space is $\vec r=x\vec P+y\vec Q$ with the columns of
$R_z(\Omega)R_x(i)R_z(\omega)$. Exact expressions grow quickly; `ToState().Evaluate(digits)` gives numbers.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#State)]

## Transfers and the rocket equation

`OrbitTransfer.Hohmann` and `BiElliptic` give the signed burns, their total and the duration; `PlaneChange` is
$2v\sin(i/2)$ and `CombinedChange` $\sqrt{v_1^2+v_2^2-2v_1v_2\cos\theta}$. `OrbitFormulas.Rocket`, $\Delta v=v_e\ln R$ with the
mass ratio $R=m_0/m_1$, solves for each of the three.

With $R$ the ratio of the circle radii, `Compare` answers whether a bi-elliptic transfer can save. With an intermediate
radius going to infinity it costs $(\sqrt2-1)(1+1/\sqrt R)$ circular speeds. Equating this with the Hohmann total and
squaring gives $R^3-(7+4\sqrt2)R^2+(3+4\sqrt2)R-1=0$; of its roots only the largest, $11.938\ldots$, solves the equation
before squaring. The derivative of the bi-elliptic total at an intermediate radius equal to the target vanishes at the root
$15.581\ldots$ of $R^3-15R^2-9R-1=0$. Below the first Hohmann never loses, above the second every larger intermediate radius
wins, between them it depends on the radius.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#Transfer)]

## Restricted three-body problem

`RestrictedThreeBody.Normalised(mu)` is the circular restricted problem with $\mu=m_2/(m_1+m_2)\in(0,\tfrac12]$ in the turning
frame: the larger body at $(-\mu,0)$, the smaller one at $(1-\mu,0)$; `FromMasses` and `FromGravitationalParameters` take the two
bodies, and $G$ cancels. `ThreeBodySystem` with a distance gives the points as lengths from the barycentre, and the period.

With masses, `ThreeBodySystem.FromMasses` requires the constant of gravitation $G$ (`GravitationalConstant`, m³/(kg s²)) as an
argument. $G$ is a measured value and the library ships only constants fixed by definition, such as the IAU nominal values.
Prefer `FromGravitationalParameters` where possible: the products $GM$ of Sun and planets are known far more precisely than $G$
and the masses on their own.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#LagrangePoints)]

* L1 to L3 solve $x(x+\mu)^2(x-1+\mu)^2-s_1(1-\mu)(x-1+\mu)^2-s_2\mu(x+\mu)^2=0$ with $s_1,s_2$ the signs of $x+\mu$
  and $x-1+\mu$; the root is exact (`RootOfExpression`, or a fraction) and evaluates to any number of digits.
* L4 and L5 are $(\tfrac12-\mu,\pm\tfrac{\sqrt3}{2})$ for every $\mu$, letters included.
* `ZeroVelocity` is $2U=x^2+y^2+2(1-\mu)/r_1+2\mu/r_2$ (without the term $\mu(1-\mu)$ that some books add); its gradient
  vanishes at the five points, and $C=2U-v^2$ is the Jacobi constant.
* `Stability` is linear stability only. L1 to L3 are unstable. The eigenvalues at L4 and L5 satisfy
  $\lambda^4+\lambda^2+\tfrac{27}{4}\mu(1-\mu)=0$, so they are linearly stable exactly if $27\mu(1-\mu)\lt1$, that is
  $\mu\lt(1-\sqrt{69}/9)/2=0.03852\ldots$

## Fast positions for pictures

`orbit.Compile<T>()` gives the position after a time in a floating point type for ellipse, parabola and hyperbola, and
`system.Compile<T>()` the zero-velocity function of the three-body problem with its gradient. Neither allocates per call.
The exact forms stay the reference; the error bounds are in the API documentation of `CompiledOrbit<T>` and
`CompiledThreeBody<T>`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AstronomyExamples.cs#Compiled)]

## Limitations and known issues


* Three bodies: circular restricted problem only. L1 to L3 need a rational mass ratio (with letters or irrational numbers
  there is no closed form; `CollinearPolynomial` gives the equation). No orbit integration, zero-velocity curves as data,
  elliptic restricted problem or nonlinear stability.
* Two bodies with the mass of the orbiting body neglected (or included by hand in $\mu$), no perturbations or three bodies. Transfers are
  impulsive burns between coplanar circles; no finite burn time, no Lambert problem, no gravity assists.
* Angles of an orbit are measured from the periapsis. `TimeSincePeriapsis` on an ellipse returns the time relative to
  the nearest periapsis passage, in $(-T/2, T/2]$: whole turns are dropped, so $270^\circ$ gives a negative time and
  $450^\circ$ the same time as $90^\circ$.
* Elliptic and hyperbolic positions after a time are numerical and need numbers; with letters they throw
  `NotSupportedException`. Rounded results are absolute decimal places, not significant digits, and magnitudes above
  $10^{200}$ are refused.
* The sign of $e-1$ is decided with 100 digits for irrational constants; an undecided value gives an `UndecidedOrbit`.
  `Assumptions` are not consulted.
* The formulas are algebraic: they do not check that the values belong to a possible orbit (for example $q > a$ solves to a
  negative eccentricity). Only a result that is not real, such as the vis-viva speed for $r > 2a > 0$, throws
  `ArgumentException`.

* Elements come from rational state vectors only; a state with letters or irrational components has to be evaluated
  first. $\mu$ may be irrational (such as $4\pi^2$); a sign that 100 digits cannot decide is refused.
* Elements measured from the periapsis of an orbit with a letter eccentricity hold under the condition $e>0$.
* Radial motion has no position as a function of time.
* No measured masses, radii or orbital elements, and no catalogues of bodies.
* No sky coordinates, ephemerides or stars.

## See also

* [Units](units.md)
* [Physics](physics.md)
