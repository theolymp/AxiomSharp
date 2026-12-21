# Control

`AxiomSharp.Control` is the module for linear time-invariant control systems in continuous time, computed exactly over $\mathbb{Q}$:
**transfer functions** with series, parallel and feedback algebra, the **Routh–Hurwitz stability test** (also with one symbolic gain),
**state-space models** with controllability and observability, and the exact **step and impulse responses**. Everything is built on the
exact polynomial, root, matrix and inverse-Laplace machinery of the other modules; results come with worked steps (`Steps.Capture`).

```csharp
using AxiomSharp.Control;
```

## Transfer functions

A transfer function is the Laplace transform of the output divided by that of the input for zero initial state:

$$
G(s) = \frac{N(s)}{D(s)} = \frac{b_m s^m + \dots + b_0}{s^n + a_{n-1}s^{n-1} + \dots + a_0}.
$$

`TransferFunction` stores $N$ and $D$ as `Polynomial<Rational>`. The constructor cancels common factors with Euclid's algorithm and
makes $D$ monic, so equal functions are equal objects. `TransferFunction.From(expression)` reads a rational expression in `s`;
`TransferFunction.Of([1, 1], [1, 3, 2])` takes coefficients in descending powers; `TransferFunction.Gain(k)` is a constant.

* `Poles` and `Zeros` are the roots of $D$ and $N$ with multiplicity: exact (rational, radical, complex) where the root machinery of
  `PolynomialRoots` has an exact form, otherwise approximations with an error bound.
* `DcGain` is $G(0) = N(0)/D(0)$, or `null` when $0$ is a pole. `Order`, `RelativeDegree`, `IsProper`, `IsStrictlyProper` describe the degrees.
* Series `g * h` multiplies, parallel `g + h` adds, `g - h`, `-g` and `g / h` work likewise, and `g.Feedback(h)` is the closed loop

$$
\frac{G}{1 + GH}\quad\text{(negative feedback, the default)},\qquad \frac{G}{1 - GH}\quad\text{(\texttt{positive: true})};
$$

  without argument `h` is $1$ (unity feedback).
* `ToLatex()`, `ToString()` and `ToExpression()` give the usual outputs.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#TransferFunction)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Feedback)]

## Routh–Hurwitz stability

All roots of $p(s) = a_n s^n + \dots + a_0$ lie in the open left half plane exactly when the first column of the Routh array has no
zero and no sign change. The first two rows hold $a_n, a_{n-2}, \dots$ and $a_{n-1}, a_{n-3}, \dots$; every further entry is

$$
r_{i,j} = \frac{r_{i-1,0}\,r_{i-2,j+1} - r_{i-2,0}\,r_{i-1,j+1}}{r_{i-1,0}} .
$$

The number of sign changes of the first column is the number of roots in the open right half plane. `Routh.Analyze(p)` returns a
`RouthResult` with the rows, the first column, `RightHalfPlaneRoots`, `ImaginaryAxisRoots`, `LeftHalfPlaneRoots` and `IsStable`; the
Routh array is exact (rational arithmetic). `TransferFunction.IsStable` applies the test to the denominator.

Two degenerate cases are handled exactly:

* **A zero pivot** in a row that is not zero is replaced by a symbol $\varepsilon \to 0^{+}$. All later entries are exact rational functions
  of $\varepsilon$ and their signs are read off the lowest-order terms. (Example: $s^5+2s^4+2s^3+4s^2+11s+10$ has two roots in the right
  half plane.)
* **An all-zero row** means roots symmetric about the origin. The auxiliary polynomial $A(s)$ is built from the row above, its derivative
  replaces the zero row, and the number of imaginary-axis roots is $\deg A - 2\,V_A$ where $V_A$ is the number of sign changes from the row
  of $A$ downwards. (Example: $s^3+s^2+4s+4 = (s+1)(s^2+4)$ has the two roots $\pm 2i$ on the axis; $s(s+1)(s+2)$ has one root at the origin.)

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Routh)]

### A symbolic gain

`Routh.StabilityRange(characteristic, s, K)` returns the set of gains $K$ (an `IntervalSet` with exact endpoints) for which a polynomial in $s$
whose coefficients are polynomials in $K$ is stable. The Routh array is built with rational functions of $K$ as entries. The products
$e_0 e_1 \cdots e_j$ of the first column are polynomials in $K$ (they equal the Hurwitz minors times $a_n$), and the polynomial is stable
only where all of them have the sign pattern of a stable array. Between two consecutive real roots of these products no sign changes, so one exact
Routh test at a rational sample gain per gap decides the gap; the critical gains themselves are never stable. For
$s^3+3s^2+2s+K$ the array is

$$
\begin{array}{c|cc} s^3 & 1 & 2\\ s^2 & 3 & K\\ s^1 & \tfrac{6-K}{3} & \\ s^0 & K & \end{array}
$$

so $K>0$ and $6-K>0$ give $0<K<6$. If a first-column entry is zero for every $K$ (or a coefficient is zero for every $K$) no gain stabilises
the polynomial and the result is the empty set. `TransferFunction.StableGainRange()` does the same for the unity negative feedback loop of
$K\,G(s)$, that is for $D(s)+K\,N(s)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#GainRange)]

## State-space models

`StateSpace(A, B, C, D)` holds the model $\dot x = Ax + Bu$, $y = Cx + Du$ with the `Matrix` type of the LinearAlgebra module (the matrices of
`ToTransferFunction` must be constant rational matrices; a constructor without $D$ means $D=0$).

* `ControllabilityMatrix` $=[B\ AB\ \cdots\ A^{n-1}B]$ and `ObservabilityMatrix` $=[C;\ CA;\ \cdots;\ CA^{n-1}]$, their ranks, and `IsControllable`,
  `IsObservable` (full rank $n$).
* `CharacteristicPolynomial` is $\det(sI-A)$, computed with the Faddeev–LeVerrier recursion; `Poles` are the eigenvalues of $A$ and `IsStable`
  applies the Routh test.
* `ToTransferFunction()` computes $C(sI-A)^{-1}B + D = \dfrac{C\,\operatorname{adj}(sI-A)\,B + D\det(sI-A)}{\det(sI-A)}$ exactly for single-input
  single-output models. Uncontrollable or unobservable modes cancel, so the transfer function can have lower order than the model.
* `StateSpace.FromTransferFunction(g)` (also an implicit conversion) gives the controllable canonical form of a proper $G$: with
  $D(s)=s^n+a_{n-1}s^{n-1}+\dots+a_0$, $A$ is the companion matrix with ones on the superdiagonal and last row $-a_0,\dots,-a_{n-1}$,
  $B=e_n$, $C=(b_0,\dots,b_{n-1})$ the coefficients of the remainder of $N$ modulo $D$, and $D_{\text{feed}}$ the quotient $\lim_{s\to\infty}G(s)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#StateSpace)]

## Step and impulse response

`StepResponse(t)` is $y(t)=\mathcal{L}^{-1}\{G(s)/s\}$ and `ImpulseResponse(t)` is $g(t)=\mathcal{L}^{-1}\{G(s)\}$ for $t\ge 0$;
`Response(U, t)` takes the Laplace transform $U(s)$ of any input. The inverse transform is the exact partial-fraction machinery of the Calculus
module (real poles give exponentials, complex pairs damped oscillations, multiple poles polynomial factors). For $G=1/(s+1)$:

$$
\frac{1}{s(s+1)} = \frac{1}{s} - \frac{1}{s+1}\quad\Longrightarrow\quad y(t) = 1 - e^{-t}.
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#StepResponse)]

## Frequency response

For $s = j\omega$ write $N(j\omega)=N_r+jN_i$ and $D(j\omega)=D_r+jD_i$ (real polynomials in $\omega$). Then

$$
G(j\omega)=\frac{N_rD_r+N_iD_i+j\,(N_iD_r-N_rD_i)}{D_r^2+D_i^2},\qquad |G(j\omega)|^2=\frac{N_r^2+N_i^2}{D_r^2+D_i^2},
$$

an exact rational function of $\omega^2$. `RealPart(w)`, `ImaginaryPart(w)`, `FrequencyResponse(w)` (with the symbol `i`),
`MagnitudeSquared(w)`, `Magnitude(w)`, `MagnitudeDb(w)` ($20\log_{10}|G|$) and `PhaseRadians(w)` / `PhaseDegrees(w)` return expressions in $\omega$.
The phase is a sum of one $\operatorname{atan}$ term per pole and zero (zeros add, poles subtract), continuous in $\omega$ and not reduced to
$(-\pi,\pi]$; for $1/(s+1)$ it is $-\operatorname{atan}\omega$ and $|G|=1/\sqrt{1+\omega^2}$. `MagnitudeAt`, `MagnitudeDbAt`, `PhaseRadiansAt`
give doubles, `Bode(from, to, points)` and `Nyquist(from, to, points)` return logarithmically spaced samples (2 to 100000 points) as arrays.
`CornerFrequencies()` lists $|p|$ of all nonzero poles and zeros (exact for rational roots and for complex pairs of a quadratic factor,
where $\omega_n=\sqrt{c/a}$); for $1/(s+1)$ the corner is $1$ rad/s with $-3.01$ dB.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Frequency)]

## Margins and the Nyquist criterion

`GainCrossovers()` solves $|G|^2=1$, i.e. $N_r^2+N_i^2-D_r^2-D_i^2=0$, a polynomial in $\omega^2$; `PhaseCrossovers()` solves $\operatorname{Im}G=0$
with $\operatorname{Re}G<0$, i.e. $(N_iD_r-N_rD_i)/\omega=0$. Both use the exact polynomial root solver, so the frequencies are surds where possible.
`GainMargin()` is $1/|G(j\omega_{pc})|=-(D_r^2+D_i^2)/(N_rD_r+N_iD_i)$ at the crossover (exact expression and decimal; `GainMarginDb()`), and
`PhaseMargin()` is $\pi+\arg G(j\omega_{gc})$ at the largest gain crossover, reduced to $(-\pi,\pi]$. Both return `null` when the crossover
does not exist and are meaningful for a stable open loop. For $10/(s(s+1))$: $\omega_{gc}^4+\omega_{gc}^2-100=0$, so
$\omega_{gc}^2=(\sqrt{401}-1)/2\approx 9.51$, $\omega_{gc}\approx 3.08$ and $\mathrm{PM}=90^\circ-\operatorname{atan}\omega_{gc}\approx 18^\circ$.
For $1/(s(s+1)(s+2))$ the phase is $-\pi$ at $\omega=\sqrt2$ where $|G|=1/6$, so the gain margin is $6$, matching the Routh range $0<K<6$.

For the argument principle, `OpenLoopRhpPoles(h)` counts the open-loop poles $P$ in the right half plane and `ClosedLoopRhpPoles(h)` the closed-loop
poles $Z$, both from Routh arrays over $\mathbb{Q}$ (the characteristic polynomial is $D_GD_H+N_GN_H$; `h` defaults to unity feedback).
`NyquistEncirclements(h)` returns $N=Z-P$, the net clockwise encirclements of $-1$; the loop is stable when $Z=0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Margins)]

## Root locus

`RootLocus()` returns a `RootLocusInfo` for $1+K\,G(s)=0$, $K>0$, with $n$ poles and $m$ zeros: the asymptote angles
$(2k+1)\cdot180^\circ/(n-m)$, the centroid $(\sum p_i-\sum z_j)/(n-m)$, the breakaway points (real roots of $D'N-DN'=0$ with $K=-D/N>0$) and the critical
gain, the upper end of the Routh stability range, together with the crossing frequency on the imaginary axis. For $1/(s(s+1)(s+2))$ the centroid is $-1$,
the angles are $\pm60^\circ$ and $180^\circ$, the breakaway point is $-1+1/\sqrt3\approx-0.4226$ (the other root of $3s^2+6s+2$ has $K<0$), and the locus
crosses the axis at $K=6$, $s=\pm j\sqrt2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#RootLocus)]

## Exact vs. approximate

Everything is exact over $\mathbb{Q}$: polynomial arithmetic, the Routh array, ranks, the transfer function of a state-space model. Poles
that have no exact form are approximations with an error bound (`PolynomialRoot.ErrorBound`); the step response of such a system stays a symbolic
`InverseLaplace` term.

## Limitations and known issues

* **Not in this slice:** LQR and pole placement, Kalman filters, MIMO models and discrete-time systems (z-domain Routh/Jury test) are not available.
* Phase expressions use rational roots as given (irrational roots carry the `PolynomialRoot` error bound); a pole or zero on the imaginary axis away from the
  origin makes `PhaseRadians` throw `NotSupportedException`. Margins assume a stable open loop and use the largest gain crossover and the smallest gain margin.
* Transfer functions have rational coefficients; a symbolic parameter is supported only through `Routh.StabilityRange` (one gain) and
  `StableGainRange`, not as a coefficient of `TransferFunction`.
* `StabilityRange` allows one symbol $K$ with polynomial dependence and rational coefficients; several symbols are not supported.
* `Routh.Analyze` throws `NotSupportedException` when a second zero pivot appears after the $\varepsilon$ rule was used, and when an all-zero row
  follows the $\varepsilon$ rule (the auxiliary polynomial would not have rational coefficients). Tests `PivotThatVanishesForEveryGainMeansNeverStable` and `ZeroPivotUsesEpsilon` cover the handled cases.
* `StateSpace.ToTransferFunction` needs single-input single-output models with constant rational matrices; MIMO models throw `NotSupportedException`
  (test `MimoModelsHaveNoScalarTransferFunction`). A static gain has no state-space realization, and improper transfer functions have none either.
* Time delays are not supported, and the step response of systems with poles that have no exact form stays symbolic.

## See also

<xref:AxiomSharp.Control.TransferFunction>, <xref:AxiomSharp.Control.Routh>, <xref:AxiomSharp.Control.RouthResult>, <xref:AxiomSharp.Control.StateSpace>.
Related modules: [Calculus](calculus.md) (Laplace transforms), [LinearAlgebra](linear-algebra.md) (matrices, eigenvalues), [Core](core.md) (polynomials and roots).
