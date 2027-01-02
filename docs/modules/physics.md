# Physics

`AxiomSharp.Physics` contains elementary physical laws as exact, symbolic formulas. A law such as
$F = m\,a$ is stored as a pair of <xref:AxiomSharp.Core.Expressions.Expression>s together with the SI unit and
the dimension of every variable. It can be solved exactly for each unknown, reports its derivation through
`Steps`, and checks itself for dimensional consistency. Physics is not part of classical engineering mathematics;
the module therefore has no area mapping.

## Installation / namespaces

```csharp
using AxiomSharp.Physics;             // PhysicsFormulas, PhysicalFormula, PhysicalVariable, PhysicalConstants
using AxiomSharp.Core.Expressions;    // Expression, Steps, EvaluationContext
using AxiomSharp.Core.NumberSystems;  // Rational
using AxiomSharp.Units.Core;          // Dimensions, Quantity, PhysicalUnit
```

The assembly references `AxiomSharp.Core`, `AxiomSharp.Units`, `AxiomSharp.LinearAlgebra` (vectors) and `AxiomSharp.Calculus`
(mechanics).

## Concepts

### Formulas, variables and units

A <xref:AxiomSharp.Physics.PhysicalFormula> is a law $L = R$:

* `Left` and `Right` are expression trees (for example $v^2$ and $v_0^2 + 2as$);
* every variable is described by a <xref:AxiomSharp.Physics.PhysicalVariable>: its name, LaTeX symbol, the physical quantity,
  and its unit as a `PhysicalUnit` (written as text, `"m/s"`, when the variable is created); the dimension, an element of
  $\mathrm{L}^a\mathrm{M}^b\mathrm{T}^c\mathrm{I}^d\Theta^e\mathrm{N}^f$, follows from the unit;
* `SolveFor("t")` returns the law solved for a variable as an expression, $t = \frac{v - v_0}{a}$. The catalogue stores
  rearrangements for the usual variables; any other variable that occurs exactly once is isolated on demand (see below).

All values are SI base or derived units (m, kg, s, A, K, mol, N, J, W, Pa). Convert other units first with
[Units](units.md), then bind the numbers.

### Solving with variables and quantities

The variables of the catalogue are objects in `PhysicsVariables`. `variable.Is(value)` pairs a variable with its value, and
`Solve` returns a typed result (`SiResult<TKind>`) in the coherent SI unit:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#TypedSolve)]

- A value is a typed quantity (`3.Amperes()`, `2.Kilometers()`), or a plain number or expression in the unit of the variable.
  A mass that is certainly negative is refused; an expression with letters is taken.
  A quantity of another kind does not compile. Variables without a unit (`PhysicsVariables.FrictionCoefficient`,
  refractive indices, efficiency) are `DimensionlessVariable` and take an `Expression`.
- The result is exact: the values are inserted into the rearranged law, so $\pi$ and roots stay symbolic and letters are
  allowed. Constants such as $g$ take their exact default unless a value is given.
- Without letters the result is checked in the law itself: a value without a real solution throws `ArgumentException`.
- A variable that is not one of the formula is refused, also when it has the same letter (`GasConstant` and `Resistance`
  are both $R$).
- `SolveAll` returns every real root, `SolveFor(variable)` the rearranged expression:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#TypedRoots)]

Inside `Steps.Capture` the typed forms record the same four steps as the string forms, with the unit of the result.

### Solving for an unknown

The string forms name variables by their letter. They are the way out for formulas whose variables you do not have as
objects; values are plain numbers in SI units.

`Solve(unknown, bindings)` rearranges the law, inserts the known values and evaluates. All arithmetic is
exact `Rational` arithmetic; results with roots, $\pi$ or trigonometric functions are approximated to the number of
digits of the `EvaluationContext` (see [evaluation](../articles/evaluation.md)). A missing value is reported by
name.

`SolveAll(unknown, bindings)` returns **every** real solution in ascending order. It inserts the known values into
$L - R = 0$; when the result is a polynomial $\sum_k c_k u^k$ with rational coefficients in the unknown $u$, its real roots are
the solutions (rational roots exactly, irrational ones from the exact quadratic/quartic formulas or certified numerical roots,
to `Digits` digits). This also covers unknowns without a stored rearrangement: the time in $s = v_0 t + \tfrac12 a t^2$ is a
root of $\tfrac12 a\,t^2 + v_0 t - s = 0$, i.e. $t = \frac{-v_0 \pm \sqrt{v_0^2 + 2as}}{a}$ for $a \ne 0$, and
$v^2 = v_0^2 + 2as$ gives both $v = \pm\sqrt{v_0^2 + 2as}$. If the unknown $u$ occurs in a denominator, $L - R$ is combined
into one quotient $N(u)/D(u)$ of polynomials, the real roots of $N$ are computed and the zeros of $D$ (poles) are discarded:
Coulomb's law $F = k q_1 q_2 / r^2$ gives $F r^2 - k q_1 q_2 = 0$, so $r = \pm\sqrt{k q_1 q_2 / F}$. Unknowns under roots and
inside functions are handled as described in the next section. `Solve` for an unknown without a stored rearrangement returns the solution when it
is unique and raises an `ArgumentException` (listing the roots) when there are several or none. For `v` and `v_0` in
`VelocitySquared` and `v` in the kinetic energy law, `Solve` uses the stored rearrangement and returns the non-negative root
(a speed); `SolveAll` gives both signs.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#SolveForUnknown)]

### Unknowns under roots and inside functions

**Symbolic isolation.** If the unknown $u$ occurs exactly once in $L = R$, `SolveFor` undoes the operations around it from the
outside in, applying the inverse operation to the other side each time:

$$
a + b = R \Rightarrow a = R - b, \qquad a\,b = R \Rightarrow a = \frac{R}{b}, \qquad a^{k} = R \Rightarrow a = R^{1/k}, \qquad
f(a) = R \Rightarrow a = f^{-1}(R),
$$

with $f^{-1}$ the inverse function ($\exp \leftrightarrow \ln$, $\sin \to \arcsin$, $\cos \to \arccos$, $\tan \to \arctan$, the
hyperbolic functions and their area functions, $b^{a} = R \Rightarrow a = \ln R / \ln b$). For the pendulum
$T = 2\pi\sqrt{L/g}$ this gives $\sqrt{L/g} = \frac{T}{2\pi}$, $\frac{L}{g} = \left(\frac{T}{2\pi}\right)^2$ and
$L = \left(\frac{T}{2\pi}\right)^2 g$, without a stored rearrangement. Even powers and periodic functions are inverted on the
principal branch (the non-negative root, $\arcsin \in [-\tfrac{\pi}{2}, \tfrac{\pi}{2}]$), which is the physical one for magnitudes;
`SolveAll` returns all real roots where the equation is algebraic.

**Radical elimination.** When the unknown enters under roots, `SolveAll` frees $L - R = 0$ of them before solving. A radical
$y = B(u)^{1/n}$ that does not lie inside another radical is treated as a new unknown; the equation becomes a polynomial in $y$
whose coefficients are free of $y$, reduced with $y^n = B$ to $c_0 + c_1 y + \dots + c_{n-1} y^{n-1} = 0$, and $y$ is eliminated:

$$
n = 2:\quad c_0 + c_1\sqrt{B} = 0 \;\Rightarrow\; c_0^2 - c_1^2 B = 0, \qquad
n = 3:\quad c_0^3 + c_1^3 B + c_2^3 B^2 - 3 c_0 c_1 c_2 B = 0
$$

(for a single term $c_0 + c_1 y$ with any $n$: $(-c_0)^n - c_1^n B = 0$). For $n = 2$ this is "isolate the root and square". The
step is repeated for every further or nested radical, for example $\sqrt{u} + \sqrt{u + 1} = 3$ needs two squarings and gives
$u = \tfrac{16}{9}$. The final polynomial or rational equation is solved as above. Raising to a power can add solutions, so
every candidate is inserted into the original law and kept only if both sides agree: exactly when the values are rational,
otherwise up to $10^{-d/2}(1 + |L| + |R|)$ at $d$ working digits. In $\sqrt{u + 7} - u = -5$ squaring gives
$u^2 - 11u + 18 = 0$ with the candidates $2$ and $9$; only $u = 9$ satisfies the law ($\sqrt{9} - 2 = 1 \ne -5$).
If the unknown occurs once inside a transcendental function without a stored rearrangement (the time in
$N = N_0 e^{-\lambda t}$, the angle $\theta_1$ in Snell's law), `SolveAll` and `Solve` evaluate the isolated form; an argument
outside the domain of the inverse ($\arcsin$ of a number above 1, total internal reflection) means no real solution.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#SolveUnderRoots)]

### Steps

Inside `Steps.Capture`, `Solve` records four steps: the law, the rearrangement for the unknown, the substitution of the
known values and the result with its unit (marked approximate when an irrational function is involved).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#NewtonWithSteps)]

### Solving with quantities in any unit

`SolveQuantity(unknown, ("v", quantity), ...)` takes the known values as `Quantity` objects (see [Units](units.md)) in
any compatible unit. Each value is checked against the dimension of its variable, a mismatch raises a
`DimensionalAnalysisException`, and the value is converted exactly to SI, $x_\mathrm{SI} = \{x\}\,f_{[x]}$, before the
law is solved. The result is a `Quantity` in the coherent SI unit of the unknown; `In("km")` converts it back.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsVectorExamples.cs#SolveWithQuantities)]

The typed quantities of the Units module (`Length<T>`, `Speed<T>`, `Duration<T>`, ...) implement
`IQuantityConvertible` and can be passed directly, mixed with `Quantity` values. Their stored base-unit value is
converted to an exact rational (a `double` through its shortest round-trip decimal, so `0.1` becomes
$\tfrac1{10}$). `SolveQuantity<TResult>` returns the result as a typed quantity: before the law is solved it checks that
$\dim \texttt{TResult}$ equals the dimension of the unknown, and afterwards it converts the exact SI value to the number
type of `TResult`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsVectorExamples.cs#SolveWithTypedQuantities)]

### Physical constants

<xref:AxiomSharp.Physics.PhysicalConstants> lists the constants that the SI (2019) or international agreement
**defines exactly** as exact `Rational`s, so no rounding enters a computation:

| Constant | Value |
|---|---|
| `SpeedOfLight` $c$ | $299\,792\,458\ \mathrm{m/s}$ |
| `Planck` $h$ | $6.626\,070\,15\times10^{-34}\ \mathrm{J\,s}$ |
| `ElementaryCharge` $e$ | $1.602\,176\,634\times10^{-19}\ \mathrm{C}$ |
| `Boltzmann` $k_B$ | $1.380\,649\times10^{-23}\ \mathrm{J/K}$ |
| `Avogadro` $N_A$ | $6.022\,140\,76\times10^{23}\ \mathrm{mol^{-1}}$ |
| `GasConstant` $R = N_A k_B$ | $8.314\,462\,618\,153\,24\ \mathrm{J/(mol\,K)}$ |
| `StandardGravity` $g_n$ | $9.806\,65\ \mathrm{m/s^2}$ |
| `StandardAtmosphere` | $101\,325\ \mathrm{Pa}$ |

Formulas with a constant ($g$ in the weight, $R$ in the ideal gas law) use it as the default value of that variable; bind the
variable to override it. Measured constants such as the gravitational constant, and $k$, $\varepsilon_0$, $\mu_0$ (no longer
exact since 2019), are deliberately not included: they are parameters without default, so the caller chooses the value and
its accuracy.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#IdealGasExact)]

### Catalogue

`PhysicsFormulas.All` lists every formula; the groups are static nested classes. Each law is stated for one fixed
configuration: the scalar Lorentz force for a field perpendicular to the velocity, homogeneous fields, the ideal gas, the thin
lens and the paraxial mirror. The scalar catalogue is not vector-valued; the vector forms are in `VectorLaws` (below). `Snell`
takes its angles in radian, and since the sine of a rational angle is irrational its results are approximations (see
*Exact vs. approximate*).

| Group | Formula | Law | Solvable for |
|---|---|---|---|
| `Kinematics` | `UniformMotion` | $s = v\,t$ | $v, t$ |
| | `VelocityTime` | $v = v_0 + a\,t$ | $v_0, a, t$ |
| | `Displacement` | $s = v_0 t + \tfrac12 a t^2$ | $v_0, a$; $t$ (both roots) with `SolveAll` |
| | `VelocitySquared` | $v^2 = v_0^2 + 2 a s$ | $v, v_0$ (non-negative root; both with `SolveAll`), $a, s$ |
| | `CentripetalAcceleration` | $a = v^2 / r$ | $r, v$ |
| `Dynamics` | `NewtonSecondLaw` | $F = m a$ | $m, a$ |
| | `NewtonThirdLaw` | $F_{AB} = -F_{BA}$ | $F_{BA}$ |
| | `Momentum` | $p = m v$ | $m, v$ |
| | `Weight` | $F = m g$ | $m, g$ |
| | `Friction` | $F = \mu N$ | $\mu, N$ |
| `WorkEnergy` | `Work` | $W = F s$ | $F, s$ |
| | `KineticEnergy` | $E = \tfrac12 m v^2$ | $m, v$ |
| | `PotentialEnergy` | $E = m g h$ | $m, h, g$ |
| | `Power` | $P = W / t$ | $W, t$ |
| | `MechanicalPower` | $P = F v$ | $F, v$ |
| `Oscillations` | `Hooke` | $F = -k x$ | $k, x$ |
| | `SpringPeriod` | $T = 2\pi\sqrt{m/k}$ | $m, k$ |
| | `PendulumPeriod` | $T = 2\pi\sqrt{L/g}$ | $L, g$ |
| | `Frequency` | $f = 1/T$ | $T$ |
| `Thermodynamics` | `IdealGas` | $p V = n R T$ | $p, V, n, T$ |
| `Electricity` | `Ohm` | $U = R I$ | $R, I$ |
| | `ElectricPower` | $P = U I$ | $U, I$ |
| | `Charge` | $Q = I t$ | $I, t$ |
| | `KirchhoffCurrent` | $I = I_1 + I_2$ | $I_1, I_2$ |
| | `KirchhoffVoltage` | $U = U_1 + U_2$ | $U_1, U_2$ |
| | `SeriesResistance` | $R = R_1 + R_2$ | $R_1, R_2$ |
| | `ParallelResistance` | $R = \dfrac{R_1 R_2}{R_1 + R_2}$ | $R_1, R_2$ |
| `Optics` | `ThinLens` | $\dfrac1f = \dfrac1{d_o} + \dfrac1{d_i}$ | $f, d_o, d_i$ |
| | `Magnification` | $M = -d_i/d_o$ | $d_i, d_o$ |
| | `Snell` | $n_1\sin\theta_1 = n_2\sin\theta_2$ | $n_1, n_2, \theta_2$ (radian) |
| | `RefractiveIndex` | $n = c / v$ ($c$ exact default) | $v$ |
| | `LensPower` | $D = 1 / f$ | $f$ |
| | `MirrorFocalLength` | $f = R / 2$ | $R$ |
| | `PhotonEnergy` | $E = h f$ ($h$ exact default) | $f$ |
| | `MatterWavelength` | $\lambda = h / p$ | $p$ |
| | `Grating` | $d\sin\theta = m\lambda$ | $\lambda, d, \theta$ |
| `Rotation` | `AngularVelocity` | $v = \omega r$ | $\omega, r$ |
| | `AngularFrequency` | $\omega = 2\pi f$ | $f$ |
| | `PointMassInertia` | $I = m r^2$ | $m, r$ |
| | `ParallelAxis` | $I = I_S + m d^2$ | $I_S, m, d$ |
| | `RotationalEnergy` | $E = \tfrac12 I\omega^2$ | $I, \omega$ |
| | `AngularMomentum` | $L = I\omega$ | $I, \omega$ |
| | `SecondLaw` | $\tau = I\alpha$ | $I, \alpha$ |
| | `RotationalPower` | $P = \tau\omega$ | $\tau, \omega$ |
| `Waves` | `PhaseVelocity` | $c = \lambda f$ | $\lambda, f$ |
| | `WaveNumber` | $k = 2\pi / \lambda$ | $\lambda$ |
| | `StringWaveSpeed` | $c = \sqrt{F/\mu}$ | $F, \mu$ |
| | `DopplerMovingSource` | $f_r = f\,\dfrac{c}{c - v_s}$ | $f, v_s, c$ |
| | `DopplerMovingObserver` | $f_r = f\,\dfrac{c + v_o}{c}$ | $f, v_o, c$ |
| | `SphericalIntensity` | $I = \dfrac{P}{4\pi r^2}$ | $P, r$ |
| `Electrostatics` | `Coulomb` | $F = k\,\dfrac{q_1 q_2}{r^2}$ | $k, q_1, q_2, r$ |
| | `FieldStrength` | $E = F / q$ | $F, q$ |
| | `UniformField` | $E = U / d$ | $U, d$ |
| | `CapacitorCharge` | $Q = C U$ | $C, U$ |
| | `PlateCapacitor` | $C = \varepsilon_0\varepsilon_r A / d$ | $\varepsilon_0, \varepsilon_r, A, d$ |
| | `CapacitorEnergy` | $W = \tfrac12 C U^2$ | $C, U$ |
| | `ParallelCapacitance` | $C = C_1 + C_2$ | $C_1, C_2$ |
| | `SeriesCapacitance` | $C = \dfrac{C_1 C_2}{C_1 + C_2}$ | $C_1, C_2$ |
| `Magnetism` | `LorentzForce` | $F = q v B$ ($\vec v \perp \vec B$) | $q, v, B$ |
| | `ForceOnConductor` | $F = B I l$ | $B, I, l$ |
| | `MagneticFlux` | $\Phi = B A$ | $B, A$ |
| | `Induction` | $U = N\,\Delta\Phi / \Delta t$ | $N, \Delta\Phi, \Delta t$ |
| | `Solenoid` | $B = \mu_0 N I / l$ | $\mu_0, N, I, l$ |
| | `InductorEnergy` | $W = \tfrac12 L I^2$ | $L, I$ |
| `Thermodynamics` | `SensibleHeat` | $Q = m c\,\Delta T$ | $m, c, \Delta T$ |
| | `LinearExpansion` | $\Delta l = \alpha\,l_0\,\Delta T$ | $\alpha, l_0, \Delta T$ |
| | `FirstLaw` | $\Delta U = Q - W$ | $Q, W$ |
| | `CarnotEfficiency` | $\eta = 1 - T_c / T_h$ | $T_c, T_h$ |
| | `HeatConduction` | $P = \lambda A\,\Delta T / d$ | $\lambda, A, \Delta T, d$ |
| | `Isothermal` | $p_1 V_1 = p_2 V_2$ | $p_1, V_1, p_2, V_2$ |

Sign conventions: in the Doppler laws a positive $v_s$ or $v_o$ means approach; in the first law $W$ is the work done
*by* the system; the induction law gives the magnitude of the induced voltage (its sign follows Lenz's rule, the induced
current opposes the change of flux). The Coulomb constant $k = 1/(4\pi\varepsilon_0)$, the vacuum permittivity
$\varepsilon_0$ and the vacuum permeability $\mu_0$ are measured quantities since the 2019 SI revision and therefore have
no default; bind them with the accuracy you need ($k \approx 8.987\,551\,8\times10^{9}\ \mathrm{N\,m^2/C^2}$,
$\mu_0 \approx 1.256\,637\,06\times10^{-6}\ \mathrm{N/A^2}$).

Examples from the newer groups, all exact:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsVectorExamples.cs#FurtherFormulaAreas)]

Two examples: an optical image and a resistor network, both exact.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#ThinLensAndCircuits)]

### Vector quantities

Forces, velocities, momenta, torques and fields are vectors. A <xref:AxiomSharp.Physics.VectorQuantity> holds exact
`Rational` components in the coherent SI unit of one dimension, stored as a LinearAlgebra
<xref:AxiomSharp.LinearAlgebra.Vector>; `VectorQuantity.Of(PhysicalUnit.KilometerPerHour, 36, 72, 0)` converts the components exactly. Components may also be expressions (`Of("m", 3, Expression.Sqrt(3))`), and `VectorQuantity.Of(10.Newtons().ToQuantity(), 30.Degrees())` is the vector in the plane with that magnitude and angle; irrational components are rounded to 30 digits (`RationalMath.DefaultDigits`). Pure numbers scale a vector from either side (`2 * v`, `v * 2`, `v / 2`), and `var (x, y, z) = v` deconstructs a two- or three-component vector into its SI components.
Sums require equal dimensions; the scalar product $\vec a\cdot\vec b = \sum_i a_i b_i$, the vector product

$$
\vec a\times\vec b = \begin{pmatrix} a_2 b_3 - a_3 b_2 \\ a_3 b_1 - a_1 b_3 \\ a_1 b_2 - a_2 b_1 \end{pmatrix}
$$

and multiplication by a scalar `Quantity` multiply the dimensions. The magnitude $|\vec a| = \sqrt{\vec a\cdot\vec a}$
is exact when $\vec a\cdot\vec a$ is a rational square.

<xref:AxiomSharp.Physics.VectorLaws> applies the vector laws of mechanics and electromagnetism. Every method checks the
dimensions of its arguments (`DimensionalAnalysisException` otherwise) and records the law and the result through `Steps`:

| Method | Law |
|---|---|
| `Force(m, a)` | $\vec F = m\,\vec a$ |
| `Resultant(F_1, ..., F_n)` | $\vec F = \sum_k \vec F_k$ |
| `Momentum(m, v)` | $\vec p = m\,\vec v$ |
| `InelasticCollision(m1, v1, m2, v2)` | $\vec v = \dfrac{m_1\vec v_1 + m_2\vec v_2}{m_1 + m_2}$ |
| `Torque(r, F)` | $\vec\tau = \vec r\times\vec F$ |
| `AngularMomentum(r, p)` | $\vec L = \vec r\times\vec p$ |
| `Work(F, s)`, `Power(F, v)` | $W = \vec F\cdot\vec s$, $P = \vec F\cdot\vec v$ |
| `LorentzForce(q, E, v, B)` | $\vec F = q\,(\vec E + \vec v\times\vec B)$ |
| `ForceOnConductor(I, l, B)` | $\vec F = I\,\vec l\times\vec B$ |
| `CoulombForce(q1, q2, r, k)` | $\vec F = k\,\dfrac{q_1 q_2}{|\vec r|^3}\,\vec r$ (force on $q_2$ at $\vec r$, $q_1$ at the origin) |
| `PointChargeField(q, r, k)`, `FieldOfCharges(x, k, ctx, (q_k, r_k)...)` | $\vec E = k\,\dfrac{q}{|\vec r|^3}\,\vec r$, superposition $\vec E = \sum_k \vec E_k$ |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsVectorExamples.cs#TorqueAndLorentzForce)]

For the Coulomb laws the factor $1/|\vec r|^3$ is exact whenever $|\vec r|$ is rational (for instance $\vec r = (3, 4, 0)$),
otherwise accurate to `EvaluationContext.Digits` digits.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsVectorExamples.cs#CoulombField)]

### Dimensional analysis

`IsDimensionallyConsistent()` checks that both sides of the law have the same dimension and that every
rearrangement has the dimension of its unknown. `DimensionOf(expression)` computes the dimension of any expression
over the variables of the formula: sums require equal dimensions, products add exponents, constant powers
multiply them (a square root halves them, $\sqrt{\mathrm{L}} = \mathrm{L}^{1/2}$, since the exponents are exact rationals), and
transcendental functions need a dimensionless argument. It returns `null` for an inconsistent expression. The dimensions are those of
`AxiomSharp.Units.Core.Dimensions`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#DimensionCheck)]

Each `PhysicalVariable` also has a `Variable`: a variable of its own (not the shared one of its name) with the unit
declared on it, and the formula's expressions are built from these variables. So everything in AxiomSharp that respects
declared units applies to the formulas as well: values in other units are converted, and a value of the wrong
dimension is rejected.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#FormulaVariablesCarryUnits)]

A `PhysicalVariable` also stands in expressions of its own: whole, rational and decimal numbers multiply and divide it
in both orders, and the result is an expression over its variable, so the unit stays declared.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#NumbersTimesVariables)]

## Analytical mechanics

`Mechanics.Lagrangian` takes $L = T - V$ in generalised coordinates; `Mechanics.Particles` builds it from point masses whose
Cartesian positions are given in those coordinates. The coordinates are variables and the formulas use them directly. With one
coordinate the parameter of the Lagrangian is its velocity, `Mechanics.Lagrangian(y, v => v * v / 2 - g * y)`; with several it
gives the velocity of a coordinate, `v => (v[x] * v[x] + v[z] * v[z]) / 2 - g * z`. A time that occurs explicitly is a variable
too, passed as `time:`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#AnalyticalMechanics)]

* Everything is read by coordinate: `Velocity(a)`, `Acceleration(a)`, `Momentum(a)`, `EquationOfMotion(a)`, `Solve()[a]`,
  `run[a]`, `run[system.Velocity(a)]`, `mode.Amplitude(a)`. `Start` takes pairs, `.Start((a, 2.0), (b, 0.5))`: every coordinate
  needs a value, a velocity (momentum) that is not given is zero. `IsEquilibrium`, `Linearize` and `NormalModes` take pairs too.
* `EquationsOfMotion()` (with steps), `MassMatrix`, `Solve()` for the accelerations. `WithForce(x, v => -c * v[x])` adds a
  generalised force, `WithDissipation(v => c * v[x] * v[x] / 2)` a Rayleigh function $R$ (force $-\partial R/\partial\dot q$),
  `WithConstraint(x * x + y * y - 1)` a holonomic constraint with a multiplier $\lambda$. The accelerations come with the
  `Determinant` that must not be zero.
* `Hamiltonian()` is the Legendre transform for $L$ quadratic in the velocities; a `HamiltonianSystem` (also from
  `Mechanics.Hamiltonian(x, p => p * p / 2 + x * x / 2)`) has `Momentum(x)`, `CanonicalEquations`, `PoissonBracket`,
  `IsConserved`.
* `ConservedQuantities()` finds momenta of cyclic coordinates and the energy function; `IsConserved` tests any other quantity.
* `Equilibria()`, `IsEquilibrium`, `Linearize` ($M\ddot x + C\dot x + Kx = 0$) and `NormalModes` with exact $\omega^2$ (radicals
  or `RootOf`); a negative $\omega^2$ is an unstable direction.
* `FirstOrder()` hands $(q, \dot q)$ to `Solver.DifferentialSystem`: closed forms for linear systems, otherwise `ValueAt(t)`
  integrates with adaptive error control.
* `Simulate(step, ...)` compiles a fixed-step symplectic integrator (Störmer-Verlet where $T$ and $V$ separate, else the implicit
  midpoint rule) for `double`, `float` or `decimal`. `Step()` does not allocate; `EnergyDrift` and `ConstraintViolation` report
  the quality. Simulated values are approximations, unlike the symbolic results. The step is a duration,
  `Simulate(1.Milliseconds(), ...)`, or a number of seconds; `StepSize` gives it back, so a display can follow real time.
  `Method` names the integrator (<xref:AxiomSharp.Physics.SymplecticMethod>). `Fork()` gives a further unstarted simulator
  that shares the compiled functions, so several runs of one system do not compile again.

**Units.** Masses and the step take quantities (`new PointMass(200.Grams(), ...)`); a plain number is in the coherent SI unit
(kg, s, m, J, N). A generalised coordinate has no fixed unit: it is an angle, a length or anything else, as the formulas use it,
so coordinates, velocities, start values and the values of letters are plain numbers in coherent SI units (radians for angles).

**Names.** Coordinates may also be given by names (`Mechanics.Lagrangian("x", (x, v) => ...)`, velocity `dx`, acceleration
`d2x`, momentum `p_x`), for names that come from a file or from user input.

## Collisions and impulse

`MovingBody` is a mass with a velocity on a line. `Collision.Elastic`, `Inelastic` and `Between` (coefficient of restitution
$e \in [0,1]$) use conservation of momentum and Newton's law $v_2' - v_1' = e\,(v_1 - v_2)$:

$$v_1' = \frac{m_1 v_1 + m_2 v_2 - m_2 e\,(v_1 - v_2)}{m_1 + m_2}, \qquad
\Delta E = \frac{m_1 m_2}{2(m_1+m_2)}(1-e^2)(v_1-v_2)^2$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CollisionExamples.cs#CartCollision)]

Any letter of the data can be found from an observed velocity after the impact.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CollisionExamples.cs#UnknownMass)]

Discs, spheres, rings and shells (`ContactBody`) collide in two or three dimensions along the line of their centres. Smooth
bodies exchange only the normal components:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CollisionExamples.cs#SmoothDiscs)]

With a friction coefficient the contact point either sticks (the friction impulse stops the sliding and stays within
$\mu J_n$) or slips ($J_t = \mu J_n$). The decision is made without rounding and reported as `ContactRegime`; speeds that
involve a root stay exact expressions.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CollisionExamples.cs#RoughDiscs)]

`Impulse` gives $F\,\Delta t$, $\int F\,dt$, $\Delta p$, the average force and angular impulse. A ballistic pendulum is an
inelastic collision followed by energy conservation: `Impulse.Of(force, time, from, to)` integrates only where the force is known to be continuous:
a pole in the interval throws, and if continuity cannot be decided (letter bounds with a force that is not entire, further
letters) the result is the unevaluated integral. Numeric bounds in the wrong order throw.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CollisionExamples.cs#Impulse)]

## Lever and statics

`Lever` is a rigid horizontal lever with a pivot, loads, forces at angles and optionally its own weight. It balances forces
and positions, gives the bearing reaction and the mechanical advantage, and solves for letters.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LeverExamples.cs#Lever)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LeverExamples.cs#LeverOwnWeight)]

A blow on a pivoted rod gives $\omega = J\,(x-p)/I$; at the centre of percussion $x = p + I/(m d)$ the bearing feels nothing.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LeverExamples.cs#CentreOfPercussion)]

## Contacts in the simulator

A `Contact` is a gap $g(t,q) \ge 0$ with a restitution. `Simulate` locates each instant where a gap closes by bisection
inside the step, applies the impulse $\Delta p = \lambda \nabla g$ with $\dot g^+ = -e\,\dot g^-$, and continues. `Impacts`
lists time, approach speed, impulse and energy lost; `EnergyLostToImpacts` plus `Energy` equals `InitialEnergy` for otherwise
conservative systems. A gap that depends on time is a moving wall: a ball meeting a wall of speed $u$ elastically leaves
with $v' = 2u - v$, and both `EnergyLost` and `EnergyLostToImpacts` are negative when the wall gives energy. Contacts do not
change a run in which no gap closes.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ContactExamples.cs#BouncingBall)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ContactExamples.cs#BallsBetweenWalls)]

* **Simultaneous impacts** (Newton's cradle) are resolved as a sequence of single impacts, in the order in which the contacts
  were added, repeated until no closed contact is approaching. Other orders can give other results for unequal masses.
* **Infinitely many impacts** (a ball with $e<1$ comes to rest after finitely long time) end the run with an exception unless
  the contact has a `restSpeed`: a slower rebound makes it rest until forces open it again.
* **Resting contacts** are held together: their impulses are solved at once, only pushing, so stacks of unequal masses
  neither sink nor jitter. An elastic body without `restSpeed` on such a stack is a case of infinitely many impacts.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ContactExamples.cs#NewtonsCradle)]

## Decay chains

A `Nuclide` is an object with a half-life or a decay constant given as quantities; branches wire them by reference, and the
fractions of one parent may add up to at most 1. The amounts are the Bateman solution as exact expressions in the time, also
when decay constants coincide. `DecayChain` reports secular or transient equilibrium as `DecayEquilibrium` (secular when
the daughter decays at least 1000 times faster, a convention that can be changed) and dates from a remaining fraction or
from the ratio of a stable daughter to its parent. No nuclide data is shipped; the values below are examples.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#DecayChains)]

## Special relativity

`FourMomentum`, `LorentzTransformation`, `SpacetimeEvent` and `Worldline` use $c = 299792458$ m/s exactly. Composing boosts in
different directions leaves a rotation, which `Decompose` returns with the exact cosine of its angle. `Relativity` has
two-body decays, threshold energies and the proper time of a path of straight pieces.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#Relativistic)]

## Stress and strain

`StressTensor` has principal stresses with directions (closed trigonometric form for a cubic that does not split), Mohr's
circle, the largest shear stress and the comparison of von Mises and Tresca as `YieldVerdict`. `PlaneStrain` reads a
rosette, `IsotropicMaterial` is Hooke's law in both directions. Material values are the caller's.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#StressAndStrain)]

## Potential flow in the plane

`PotentialFlow` describes the flow of an ideal fluid by a complex potential $F = \varphi + i\psi$ with the velocity
$u - iv = F'(z)$. The elementary flows `Uniform`, `Source`, `Vortex`, `Doublet`, `Corner` and `Cylinder` add with `+`.
`Velocity`, `Potential`, `StreamFunction` and `PressureCoefficient` are exact expressions; `Stagnation()` solves $F'(z) = 0$
when at most a quadratic equation remains, and says `NotSolvedExactly` otherwise. A stream in a direction such as
$1/4$, whose cosine stays an expression, is solved in its own frame when all other elements share one centre. `LiftPerLength` is the lift of Kutta and
Joukowsky, $-\rho U\Gamma$. `ToSvg` draws the lines of flow (the picture alone is computed in floating point).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PotentialFlowExamples.cs#PotentialFlow)]

`JoukowskiAerofoil` maps the flow round a circle through $z = b$ by $w = z + b^2/z$. The circulation
$\Gamma = -4\pi U a \sin(\alpha + \beta)$ keeps the velocity at the trailing edge finite.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PotentialFlowExamples.cs#Aerofoil)]

## Statistical mechanics

`ThermalEnsemble` takes levels with degeneracies and gives the partition function (also as a polynomial in the Boltzmann
factor when the levels are multiples of a quantum), mean energy, heat capacity and entropy. `IsingLattice` counts all
states of a chain or rectangle by bond sum and magnetisation in integers; `Sample` is a seeded Metropolis run for larger
lattices, and its result is an estimate with an error. `QuantumGas` has the occupation numbers of the three statistics,
the condensation temperature and condensed fraction of the ideal Bose gas and the Fermi energy.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PotentialFlowExamples.cs#StatisticalMechanics)]

## Exact vs. approximate

Everything that is rational stays exact: kinematics, Newton's laws, work and energy, Ohm and Kirchhoff, the thin lens and
the ideal gas law with the exact $R$ return exact `Rational`s. The pendulum and spring periods contain $\pi$ and a
square root, Snell's law contains sine and arcsine; their results are approximated to `EvaluationContext.Digits`
decimal digits (default 30) and the last step is marked approximate. The same holds for the laws with $2\pi$
(angular frequency, wave number, spherical intensity), for roots (string wave speed, the distance in Coulomb's law, the
speed from a rotational or stored energy) and for the grating angle. The vector laws are exact except for
$|\vec r|$ in the Coulomb laws and `Magnitude` when the squared length is not a rational square.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PhysicsExamples.cs#OscillationApproximate)]

## Laws of your own by object

A `PhysicalFormula` of your own takes its rearrangements and its known values by variable object. The numbers are in the units of the variables, and the variables go into the Buckingham pi theorem as they are. A factor in front of a variable needs its expression: `2 * g.Variable`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ReferenceArgumentExamples.cs#OwnLaw)]

## Limitations and known issues

- Decay chains: no cycles; the time of the largest amount is exact only for a single parent at the head of the chain with
  nothing of the daughter at the start, otherwise enclosed numerically (`DecayMaximumStatus.Approximated`); the
  number of paths grows quickly in strongly branched chains.
- Relativity: flat spacetime, boosts of inertial frames only; worldlines are piecewise straight. The Minkowski diagram shows
  the $x$ direction.
- Stress: exact numbers only (no letters) and Pa; `MohrCircle` refers to the $x$-$y$ plane; linear isotropic elasticity only.

* **Collisions:** rigid impacts of two bodies only; friction needs numbers and applies to discs, spheres, rings and shells.
  `Lever` is horizontal and rigid; its impact treats it as a uniform rod of its own mass.
* **Contacts:** simulated in floating point or `decimal`; frictionless; not for Hamiltonian or constrained systems. A gap that
  closes and reopens within one step is missed, so keep the step below the shortest flight. Other analyses ignore contacts.
* **Mechanics:** the dimensions of formulas and of letter values are not checked; letters take plain numbers only. Two different
  variables of one name are refused (coordinates, `d...`, `p_...`, time and letters must differ). `FirstOrder()` needs a letter
  named `t` to be passed as `time:`. Constraints must be holonomic; `Hamiltonian`, `Equilibria`, `Linearize` and `NormalModes`
  refuse constrained systems, and there is no projection back onto the constraints during a simulation. `Hamiltonian` and
  unconstrained simulation need $L$ quadratic in the velocities. `Equilibria` is only as complete as the equation solver says in
  `Status`. `NormalModes` needs symmetric $M$, $K$ and no velocity terms; with letters only where the eigenvalues have closed
  forms. Large systems give long formulas. The midpoint iteration can fail for large steps (an exception, not a wrong value).

Design facts: symbolic isolation (`SolveFor` without a stored rearrangement) requires the unknown to
occur exactly once and returns the principal branch; `SolveAll` finds all real solutions of algebraic laws (polynomials,
quotients, radicals), while for an unknown inside a transcendental function it returns the principal solution only.
- Typed `SolveAll` handles equations of degree two or less in the unknown (all catalogue laws); higher degrees need the
  string form. With letters, an unknown under a root that would have two candidate roots is refused.
- With letters as values, a result holds where the law and its rearrangement are defined (principal branch of roots);
  conditions such as a non-negative radicand are not reported.
- Typed values are not checked for physical sign: a negative mass is computed with as given. The exception is a
  simulation of particles: a letter mass whose value is negative is refused by `Simulate`.
- Potential flow is the model of an ideal fluid: no friction, no boundary layer, no separation, no compressibility. The drag of
  a body is zero; only the lift has a meaning. Only one cylinder per flow, without image singularities for other terms.
- Stagnation points are found only when the equation reduces to degree two; flows with corners have them only at the corner.
  In a stream whose direction has no rational cosine and sine (such as $1/4$ or $\pi/4$) they are found only for one
  stream direction, without a cylinder, with sources, vortices and doublets at a single centre, and with doublet axes
  that differ from the stream by a multiple of $\pi/2$.
- The flows are drawn in floating point; the corner flow has its branch cut on the first wall.
- Ising states are counted up to 100 sites with a short side of at most 8 (6 with periodic edges). The Monte Carlo result is
  an estimate, slow to decorrelate near the critical temperature.
- The gas formulas are those of an ideal gas in three dimensions without a trap.

## See also

* <xref:AxiomSharp.Physics.PhysicsFormulas>, <xref:AxiomSharp.Physics.PhysicalFormula>, <xref:AxiomSharp.Physics.PhysicalConstants>,
  <xref:AxiomSharp.Physics.VectorQuantity>, <xref:AxiomSharp.Physics.VectorLaws>
* [Units](units.md) - physical quantities and unit conversion
* [Core](core.md) - `Rational`, `Expression`, evaluation and steps
* [Module overview](index.md)
