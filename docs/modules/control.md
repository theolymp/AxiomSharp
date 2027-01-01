# Control

`AxiomSharp.Control` is the module for linear time-invariant control systems in continuous time, computed exactly over $\mathbb{Q}$:
**transfer functions** with series, parallel and feedback algebra and dead time, the **Routh–Hurwitz stability test** (also with one symbolic gain and, as inequalities, with several parameters),
**state-space models** with controllability and observability (several inputs and outputs through transfer matrices), the exact **step and impulse responses**, **discrete-time** systems with
Jury stability, **pole placement** by Ackermann's formula, **LQR** and a **Kalman filter**. Everything is built on the
exact polynomial, root, matrix and inverse-Laplace machinery of the other modules; results come with worked steps (`Steps.Capture`).

```csharp
using AxiomSharp.Control;
```

## Units

Sample times and dead times can be typed durations; frequencies say whether they are in Hz or rad/s.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Units)]

- Where a method takes $\omega$ as a `double`, it also takes `AngularFrequency<double>` and `Frequency<double>`
  ($\omega = 2\pi f$).
- The exact methods (rational $\omega$) take an angular frequency only: $2\pi f$ is not rational, so a frequency in Hz
  does not compile.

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

If the $\varepsilon$ rule is followed by a second zero pivot or an all-zero row, or is used while $p$ has roots in pairs $\pm r$, the array
cannot be trusted and the roots are counted exactly another way (`UsedCauchyIndex` is `true`; `Rows` ends where the array broke down, if it did).
(Example: $s(s^2+1)(s^3+1)$ has two roots in the right half plane, three on the axis and one in the left.) $g(s)=\gcd(p(s),p(-s))$ holds the roots that come in
pairs $\pm r$; the roots of $g$ on the axis are counted with Sturm chains, the others split evenly between the half planes. The quotient
$q=p/g$ has no root on the axis, so the argument of $q(i\omega)$ changes by $\pi(L-R)$ along the real line, where $L$ and $R$ are the numbers
of roots of $q$ in the left and right half plane; this change is a Cauchy index of the ratio of $\operatorname{Re}q(i\omega)$ and
$\operatorname{Im}q(i\omega)$, again a Sturm chain.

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

### Several parameters

`Routh.StabilityConditions(p, s)` returns the exact conditions for any number of parameters (every variable other than $s$) as inequalities.
For $p(s) = a_ns^n + \dots + a_0$ with $a_n>0$ all roots lie in the open left half plane exactly when the leading principal minors
$\Delta_1,\dots,\Delta_n$ of the Hurwitz matrix $H_{ij}=a_{n-2j+i}$ (entries outside $0\ldots n$ are zero) are positive. Since
$\Delta_n=a_0\Delta_{n-1}$, the conditions are

$$
\Delta_1>0,\;\dots,\;\Delta_{n-1}>0,\; a_0>0 .
$$

For $a_n<0$ they apply to $-p$, whose minors are $(-1)^i\Delta_i$; when the sign of $a_n$ depends on the parameters, the result's `Condition` joins
both cases. Values with $a_n=0$ lower the degree and do not satisfy it. `Inequalities` lists the conditions of one sign (positive constants are
left out, and `Condition.False` marks a polynomial that no parameters stabilise), `Minors` holds the determinants, and `Condition` can be evaluated
with `Holds`. The minors are not factorised or reduced: an inequality may be implied by the others.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#StabilityConditions)]

### Transfer functions with letters

`ParametricTransferFunction` is $N/D$ with coefficients that are polynomials in parameters. It cancels common factors, connects in series
(`*`, also with a gain expression), in parallel (`+`, `-`) and in a loop (`Feedback`), gives the `DcGain()` (valid where $D(0) \ne 0$)
and the inequalities of [several parameters](#several-parameters) for its denominator, and returns the numeric `TransferFunction` with
`At`. The conditions assume the full degree of $D$; values that lower it, or that give $N$ and $D$ a common root, need `At`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Parametric)]

## Dead time

A delay $e^{-sT}$ is not a rational function, so it is not a `TransferFunction`. Two things are offered.

`TransferFunction.PadeDelay(T, n)` is the rational **approximation** $R_{n,n}(sT)=Q(-sT)/Q(sT)$ of order $n\le 64$ with exact coefficients,

$$
Q(x)=\sum_{k=0}^{n}\frac{(2n-k)!\,n!}{(2n)!\,k!\,(n-k)!}\,x^k .
$$

It is a stable all-pass and agrees with $e^{-sT}$ up to the term $s^{2n}$; it is good for $|\omega T|$ well below $2n$ only.

`g.WithDelay(T)` keeps the **true delay**, $L(s)=G(s)e^{-sT}$. `FrequencyResponseAt(w, digits)` multiplies $G(j\omega)$ by
$\cos\omega T - j\sin\omega T$, the gain is that of $G$ and the phase is $\arg G(j\omega)-\omega T$. `PhaseCrossovers(maxOmega, digits)` lists the
frequencies where $L(j\omega)$ is negative real, and `PhaseMarginDegrees(digits)` belongs to the gain crossovers of $G$.

For the unity feedback loop, $D(s)+N(s)e^{-sT}=0$ has a root $j\omega$ only if $\Delta(\omega^2)=|D(j\omega)|^2-|N(j\omega)|^2=0$. These frequencies do not
depend on $T$, and the delays belonging to one are

$$
T_k=\frac{\theta+2\pi k}{\omega},\qquad \theta=(\arg G(j\omega)+\pi) \bmod 2\pi,\quad k=0,1,\dots
$$

A pair of roots crosses to the right at each $T_k$ where $\Delta$ increases at $\omega^2$ and to the left where it decreases, so `ClosedLoopRhpPoles()`
and `IsStable` are decided for any delay (which may also restore stability), and `DelayMargin(digits)` is the distance from $T$ to the next
critical delay. `g.DelayMargin(digits)` is the margin of the loop without delay; `null` means stable for every delay. The frequencies are roots of a
polynomial and the angles are computed to the requested precision.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#DeadTime)]

`GainMargin(digits)` is the smallest factor $1/|L(j\omega)|$ over **all** phase crossovers. A delay has infinitely many, but once one with the gain $m$
is known, only frequencies with $|G(j\omega)|\ge m$ can give a smaller factor, and those are bounded by the last root of a polynomial.

**Time responses.** `StepResponse`, `ImpulseResponse` and `Response(U, t)` are those of $G$ shifted by $T$, $y(t)=y_G(t-T)$ for $t\ge T$. The unity
feedback loop has no closed form for all times, but on a finite range it is an exact finite sum, one term per pass through the loop:

$$
\frac{L}{1+L}=\sum_{k\ge1}(-1)^{k-1}G(s)^k e^{-skT},\qquad\text{the $k$-th term starts at } t=kT .
$$

`ClosedLoopStepResponse(t, until)` and `ClosedLoopResponse(U, t, until)` return the terms with $kT \lt$ `until` (at most 64). The formula holds for
$0\le t \lt$ `until` only.

**Sampling.** `ZeroOrderHold(Ts, digits)` accepts any delay. With $T=dT_s+f$, $0\le f \lt T_s$, the held input switches inside a period,

$$
x_{k+1}=A_dx_k+\Gamma_1u_{k-d-1}+\Gamma_0u_{k-d},\qquad \Gamma_0=\int_0^{T_s-f}e^{A\tau}d\tau\,B,\quad \Gamma_1=B_d-\Gamma_0 ,
$$

so the previous input becomes a state and whole periods become $z^{-d}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#DeadTimeResponses)]

**Symbolic hold with a delay.** `ZeroOrderHoldSymbolic(Ts, delay)` of a `StateSpace` (or `ZeroOrderHoldSymbolic(Ts)` of a
`DelayedTransferFunction`) keeps the exponentials. With $T = dT_s + f$, $0 \le f < T_s$, the state gets one input sample per period of
delay and

$$
x_{k+1} = e^{AT_s}x_k + \Gamma_1u_{k-d-1} + \Gamma_0u_{k-d}, \quad \Gamma_0 = \int_0^{T_s-f}e^{A\tau}d\tau\,B, \quad
\Gamma_1 = \int_{T_s-f}^{T_s}e^{A\tau}d\tau\,B,
$$

and $y_k = Cx_k + Du(kT_s - T)$. The result holds $\Gamma_0$, $\Gamma_1$ and the augmented matrices; all inputs share the delay, at most
64 sample times.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#SymbolicDelayedHold)]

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
`PhaseMargin()` is $\pi+\arg G(j\omega_{gc})$ reduced to $(-\pi,\pi]$, taken at the gain crossover where its magnitude is smallest (there can be several around a
resonance). Both return `null` when the crossover
does not exist and are meaningful for a stable open loop. For $10/(s(s+1))$: $\omega_{gc}^4+\omega_{gc}^2-100=0$, so
$\omega_{gc}^2=(\sqrt{401}-1)/2\approx 9.51$, $\omega_{gc}\approx 3.08$ and $\mathrm{PM}=90^\circ-\operatorname{atan}\omega_{gc}\approx 18^\circ$.
For $1/(s(s+1)(s+2))$ the phase is $-\pi$ at $\omega=\sqrt2$ where $|G|=1/6$, so the gain margin is $6$, matching the Routh range $0<K<6$.

For the argument principle, `OpenLoopRhpPoles(h)` counts the open-loop poles $P$ in the right half plane and `ClosedLoopRhpPoles(h)` the closed-loop
poles $Z$, both from Routh arrays over $\mathbb{Q}$ (the characteristic polynomial is $D_GD_H+N_GN_H$; `h` defaults to unity feedback).
`NyquistEncirclements(h)` returns $N=Z-P$, the net clockwise encirclements of $-1$; the loop is stable when $Z=0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Margins)]

## Root locus

`RootLocus()` returns a `RootLocusInfo` for $1+K\,G(s)=0$, $K>0$, with $n$ poles and $m$ zeros: the asymptote angles
$(2k+1)\cdot180^\circ/(n-m)$, the centroid $(\sum p_i-\sum z_j)/(n-m)$, the breakaway points (real roots of $D'N-DN'=0$ with $K=-D/N>0$; the sign of $K$ is decided
exactly, also at an irrational root and however small $K$ is; `Gain` is its `double` value, $0$ below the range of `double`) and the critical
gain, the upper end of the Routh stability range, together with the crossing frequency on the imaginary axis. For $1/(s(s+1)(s+2))$ the centroid is $-1$,
the angles are $\pm60^\circ$ and $180^\circ$, the breakaway point is $-1+1/\sqrt3\approx-0.4226$ (the other root of $3s^2+6s+2$ has $K<0$), and the locus
crosses the axis at $K=6$, $s=\pm j\sqrt2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#RootLocus)]

## Discrete time

`DiscreteTransferFunction` is $H(z)=N(z)/D(z)$ over $\mathbb{Q}$ with a sample time $T_s$ (reduced like `TransferFunction`). `IsStable` and `Jury()` apply the
exact Jury test of the SignalProcessing module (all poles strictly inside the unit circle), `DcGain` is $H(1)$, and `StepResponse(n)`,
`ImpulseResponse(n)` and `Response(u)` run the difference equation $y_k=\sum_j b_{n-j}u_{k-j}-\sum_{j\ge1}a_{n-j}y_{k-j}$ in exact rationals.
`DiscreteStateSpace` is the model $x_{k+1}=Ax_k+Bu_k$ with `Simulate`, `StepResponse`, `ImpulseResponse`, `ToTransferFunction` and the same
rank tests.

With several inputs or outputs, `Simulate(x0, u)` takes one input vector per instant, `StepResponse(n, input: j)` and
`ImpulseResponse(n, input: j)` excite one input, and `ToTransferMatrix()` gives $H(z)=C(zI-A)^{-1}B+D$ as a `DiscreteTransferMatrix`
(1 to 32 states) with `Evaluate`, `IsStable`, `Poles`, `TransmissionZeros` and `Feedback`. `Feedback(K)` closes the loop $u=r-Ky$ and
`Feedback(h)` the loop with a dynamic path $H$ at the same sample time (`positive: true` for $u=r+\ldots$, no argument for unity feedback).
With $\sigma=\mp1$ (negative or positive feedback) and $D_H$ the feed-through of the path, the algebraic loop is solved through
$E=(I-\sigma DD_H)^{-1}$: $y=E(Cx+\sigma DC_Hx_H+Dr)$; a singular $I-\sigma DD_H$ throws `InvalidOperationException`. The closed-loop state
is $(x,x_H)$. All of it is exact over $\mathbb{Q}$ and also works for lifted models.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#DiscreteMimo)]

`Delay(d)` adds a pure delay of $d\ge 0$ sampling periods: $z^{-d}H(z)=N(z)/(z^dD(z))$, exact, so the output is the output of $H$ shifted by $d$ samples.

`FrequencyResponseAt(w)` gives $H(e^{j\omega T_s})$ in doubles; `FrequencyResponseAt(w, digits)` takes a rational $\omega$ and returns real and
imaginary part to `digits` decimal places, with $H(1)$ exactly at $\omega=0$. The working precision follows an error bound, so the digits also hold
next to a pole on the unit circle.

Two rates with an integer ratio $N$ are analysed at the slow rate $NT_s$, exactly. `Resample(N)` of a `DiscreteStateSpace` is the model
for an input held over $N$ fast periods, read every $N$-th sample: $A'=A^N$, $B'=\sum_{i<N}A^iB$, $C$ and $D$ unchanged; so a controller that
runs $N$ times slower than the plant closes its loop with `Resample(N).ToTransferFunction()`. `Lift(N)` is the model for an input that changes
every $T_s$: inputs and outputs of one slow period are stacked, $\bar B=[A^{N-1}B\ \cdots\ B]$, $\bar C=[C;\ CA;\ \cdots;\ CA^{N-1}]$, and
$\bar D$ is block lower triangular with $D$ on the diagonal and $CA^{i-l-1}B$ below it.

A loop of two blocks at different rates is assembled with `plant.LiftedFeedback(controller)`. When the sample time of the controller is $N$
times that of the plant, the convention for the instants: at the start $jN$ of a slow period the controller reads $y_{jN}$, and its output $v_j$ is
held over the $N$ fast periods, $u_{jN+i}=r_{jN+i}-v_j$. The result is the lifted closed loop with the $N$ references and outputs of one slow
period stacked, so the behaviour between the slow instants is seen. `LiftedFeedback(K, N)` does the same for a static gain.

The same call covers any positive rational ratio $T_s/T_H$ and either order of fast and slow. Each block reads its input at its own instants
and holds its output until the next one. The result is the closed loop lifted to the common period $T=\operatorname{lcm}(T_s,T_H)$: the input
stacks the references at the $T/T_s$ instants of the forward block, the output its outputs at those instants. Samplers need not start together:
`LiftedFeedback(controller, offset, controllerOffset)` puts the instants at $\tau+kT_s$ and $\tau_H+kT_H$ with exact rational offsets below the
sample times. A block with a positive offset holds its output across the period boundary, so that held value is an extra state: the order is
$(x,x_H)$, then the held output of the forward block, then that of the feedback block, each only when the offset is positive. Blocks that sample
at the same instant close an algebraic loop, which is solved exactly; a block that samples alone reads the value the other one holds.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#GeneralRates)]

Any series, parallel and feedback network of blocks with rational sample times and offsets is assembled with
`DiscreteStateSpace.LiftedNetwork`. With the stacked block inputs $u$ and outputs $y$, the external input $r$ and output $w$, the wiring is
$u = Ky + Er$, $w = Fy + Gr$; $r$ is sampled every $T_r$, $w$ read every $T_w$, and every signal is held in between. Blocks that sample at the
same instant are solved together, the others hold, and the result has the common period of all sample times:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#MultiRateNetwork)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#MultiRate)]

Two discretisations are available on `TransferFunction` and `StateSpace`:

* `Tustin(Ts)` substitutes $s=\frac{2}{T_s}\frac{z-1}{z+1}$ and is exact over $\mathbb{Q}$. For $1/(s+1)$ and $T_s=2$ it gives $(z+1)/(2z)$. For a state-space
  model with $h=T_s/2$, $Q=(I-hA)^{-1}$: $A_d=Q(I+hA)$, $B_d=T_sQ^2B$, $C_d=C$, $D_d=D+hCQB$.
* `ZeroOrderHold(Ts)` gives $A_d=e^{AT_s}$, $B_d=\int_0^{T_s}e^{A\tau}d\tau\,B$ ($=A^{-1}(A_d-I)B$ for invertible $A$) from the single exponential of
  $\begin{bmatrix}A&B\\0&0\end{bmatrix}T_s$. For a nilpotent $A$ (integrators) the series ends and the result is exact: $1/s$ becomes $T_s/(z-1)$.
  Otherwise the entries $e^{\lambda T_s}$ are irrational and the matrices are rational approximations (`IsExact` is `false`).
  `StateSpace.ZeroOrderHold(Ts, digits)` gives every entry correct to `digits` decimal places: the same block matrix, summed by the exact
  matrix series of the AlgebraicStructures module with a proven remainder bound. $A$ need not be invertible; the number of terms grows with
  the norm of $A T_s$ and $B T_s$ (at least twice the largest absolute row sum).
  `TransferFunction.ZeroOrderHold(Ts, digits)` gives every coefficient of $H(z)$ (monic denominator) correct to `digits` places: the
  state-space model is sampled with as many extra places as the error bound of its coefficients needs. A pole $z=1$ of an integrator stays exact.
  Without `digits` only a nilpotent $A$ is exact, and no other rational $A$ can be: an eigenvalue $\lambda\ne0$ of $A$ is algebraic, so
  $e^{\lambda T_s}$ is transcendental and $e^{AT_s}$ is not a rational matrix.
* `ZeroOrderHoldSymbolic(Ts)` is exact and returns `Expression`s as a `SymbolicZeroOrderHold`. For $A$ diagonalisable over $\mathbb{Q}$: $A_d=V\,\mathrm{diag}(e^{\lambda_iT_s})\,V^{-1}$ and
  $B_d=V\,\mathrm{diag}\big((e^{\lambda_iT_s}-1)/\lambda_i\big)\,V^{-1}B$ (the entry for $\lambda_i=0$ is $T_s$). Otherwise (defective $A$ such as a double
  integrator, complex or irrational eigenvalue pairs) the entries of $e^{At}=\mathcal{L}^{-1}\{(sI-A)^{-1}\}$ and
  $\mathcal{L}^{-1}\{(sI-A)^{-1}B/s\}$ are read at $t=T_s$. A factor $f$ of degree 3 or more over $\mathbb{Q}$ contributes a sum over its roots,
  $\sum_{f(\alpha)=0}q(\alpha)e^{\alpha T_s}$ with $q\in\mathbb{Q}[\alpha]/(f)$ (the residues of the partial fraction, also for repeated factors), as a
  `RootSumExpression`. It has no closed form in elementary functions and is evaluated to the digits of the `EvaluationContext`, for example
  `zoh.Ad[0, 0].Evaluate(EvaluationContext.Empty.WithDigits(40))`. Any number of inputs, at most 16 states.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#DiscreteTime)]
[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#SymbolicZeroOrderHold)]

`ToRecursion<T>()` compiles a proper `DiscreteTransferFunction` (transposed direct form II) or a `DiscreteStateSpace` (any number
of inputs and outputs, optional initial state) into a [`CompiledRecursion<T>`](../articles/compiled-functions.md#recursions) for
real-time use; the exact coefficients are rounded once to `T`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#ModelRecursion)]

## State feedback and observers

`Ackermann(poles)` places the poles of a single-input model exactly: $K=[0\ \cdots\ 0\ 1]\,W_c^{-1}\varphi(A)$ with $W_c$ the controllability matrix and
$\varphi(s)=\prod(s-p_i)$ (control law $u=-Kx$). Poles are rationals or conjugate pairs `DesiredPole.Pair(re, im)`; the closed-loop characteristic polynomial of
$A-BK$ is verified against $\varphi$, and a model that is not controllable throws `InvalidOperationException`. `PlaceObserver(poles)` applies the same formula
to $(A^T,C^T)$ and returns $L$ with $A-LC$ having the requested poles. For the double integrator and the poles $-1,-2$: $\varphi=s^2+3s+2$,
$\varphi(A)=\begin{bmatrix}2&3\\0&2\end{bmatrix}$, $K=[2,\ 3]$.

`PlacePoles(poles)` places the poles of a model with several inputs, for every controllable pair (up to 16 states and inputs). A column
$b=Bk_1\ne0$ is extended to a basis $x_1=b$, $x_{i+1}=Ax_i+Bu_i$ with each $u_i$ zero or a unit vector; such a choice always exists,
because otherwise the span of $x_1,\dots,x_i$ would be $A$-invariant and contain the image of $B$. The feedback $F_0$ with $F_0x_i=u_i$
($u_n=0$) makes $b$ a cyclic vector of $A+BF_0$, Ackermann's gain $K$ of $(A+BF_0,b)$ then gives $F=k_1K-F_0$ with
$A-BF=(A+BF_0)-bK$, and $\det(sI-A+BF)$ is verified against $\varphi$. A single input is not enough in general: for $A=I$, $B=I$ no
$(I,Bk)$ is controllable. `PlaceObserver` accepts several outputs through the same construction applied to $(A^T,C^T)$, and returns the
$n\times p$ gain.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#PolePlacement)]

With several inputs the gain is not unique, and `PlacePoles(poles, PlacementGain.SmallNorm)` (also `PlaceObserver`) uses the freedom to keep it
small. Every gain with $A-BF=X\Lambda X^{-1}$, where $\Lambda$ is a real matrix with the requested poles, is $F=F_1+GX^{-1}$ with
$(A-BF_1)X-X\Lambda=BG$ and a free $G$; $F_1=0$ unless a requested pole is already an eigenvalue of $A$. A repeated pole is tried semisimple and as
one Jordan chain. The search for $G$ is a numerical local search with fixed starting points, but each candidate is rounded to rationals, $F$ is
computed exactly and $\det(sI-A+BF)=\varphi(s)$ is verified, and the exact Frobenius norms are compared, the gain of `PlacePoles(poles)`
included. So the result is never larger in norm than the default, but it is not claimed to be the minimum. For $A=0$, $B=I$ and the poles
$-1,-2$ no gain has a squared norm below $1+4=5$, and the search reaches it to within rounding.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#SmallNormPlacement)]

## LQR and Kalman filter

`Lqr` minimises $\int(x^TQx+u^TRu)\,dt$. `Lqr.Scalar(a, b, q, r)` is exact: the Riccati equation $b^2p^2-2arp-qr=0$ has the positive root
$p=\frac{ar+\sqrt{a^2r^2+b^2qr}}{b^2}$, $K=bp/r$ and the closed-loop pole is $-\sqrt{a^2+b^2q/r}$ ($a=b=q=r=1$: $p=1+\sqrt2$, pole $-\sqrt2$).
`Lqr.DiscreteScalar(a, b, q, r)` is the exact discrete scalar problem $x_{k+1}=ax_k+bu_k$: multiplying the Riccati equation $p=a^2p+q-a^2b^2p^2/(r+b^2p)$
by $r+b^2p$ gives $b^2p^2+\bigl(r(1-a^2)-qb^2\bigr)p-qr=0$, whose nonnegative root is $p$; then $K=abp/(r+b^2p)$ and the closed-loop pole is $ar/(r+b^2p)$.
For $a=2$, $b=q=r=1$: $p=2+\sqrt5$.

`Lqr.TwoByTwo(system, Q, r)` solves single-input $2\times2$ problems in closed form: the Hamiltonian polynomial is $s^4+c_2s^2+c_0=\varphi(s)\varphi(-s)$ with
$\varphi=s^2+\alpha s+\beta$, so $\beta=\sqrt{c_0}$, $\alpha=\sqrt{2\beta-c_2}$ and $K$ follows from Ackermann (double integrator, $Q=I$, $R=1$: $K=[1,\sqrt3]$).
`RiccatiMatrix` holds the exact $P$, from the linear equations $B^TP=RK$ and $A^TP+PA=K^TRK-Q$ (same example:
$P=\begin{bmatrix}\sqrt3&1\\1&\sqrt3\end{bmatrix}$); its entries are exact but nested radicals are not denested.
`Lqr.Continuous(system, Q, r)` solves single-input problems with up to 8 states exactly. $\det(sI-H)=(-1)^n\varphi(s)\varphi(-s)$ is factored over
$\mathbb{Q}$, and the factors with their roots in the left half plane make up the closed-loop polynomial $\varphi$; this works when each factor is linear,
quadratic, of the form $s^4+c_2s^2+c_0$, or has all roots on one side of the imaginary axis, and throws `NotSupportedException` otherwise (four
integrators with $Q=\mathrm{diag}(1,0,0,0)$ give the irreducible $s^8+1$). Then $K=e_n^TW_c^{-1}\varphi(A)$ with the controllability matrix $W_c$, and
$P$ follows from the same linear equations as above (chain of three integrators, $Q=\mathrm{diag}(1,0,0)$: $\varphi=s^3+2s^2+2s+1$, $K=[1,2,2]$).
`Lqr.ContinuousRational(system, Q, R)` covers several inputs when $\varphi$ has rational coefficients: the stable subspace is the kernel of
$\varphi(H)$, so $\varphi(H)\begin{bmatrix}I\\P\end{bmatrix}=0$ gives a rational $P$; the Riccati equation and the Routh test of $A-BK$ are checked
exactly. It returns `null` when $\varphi$ is irrational. With `digits`, `Lqr.Continuous` and `Lqr.Discrete` return rational matrices of the requested
accuracy for up to 16 states after checking the Riccati residual and the stability of $A-BK$ (Routh or Jury).

`Lqr.Continuous` without `digits` (up to 16 states, `double`) finds the stable subspace of the Hamiltonian with the matrix sign function and returns $P$, $K$, the
closed-loop poles and `IsStable`; `Lqr.Discrete` solves the discrete equation by the doubling algorithm with a tolerance and an iteration cap and throws
`InvalidOperationException` when it does not converge (scalar $a=b=q=r=1$: $p^2-p-1=0$, $p=(1+\sqrt5)/2$).

`Lqr.Discrete(system, Q, r)` is the exact discrete solution for a controllable single-input model with up to 4 states. The closed-loop polynomial
$\varphi$ is the spectral factor of $F(z)=r\,a(z)a(z^{-1})+v(z^{-1})^TQ\,v(z)=\rho\,\varphi(z)\varphi(z^{-1})$, where $a(z)=\det(zI-A)$,
$v(z)=\operatorname{adj}(zI-A)\,b$ and $\rho=r+b^TPb$. $F$ is reciprocal, so it is a polynomial $G$ in $x=z+z^{-1}$; $G$ is factored over $\mathbb{Q}$
and each root $x$ gives the root of $z^2-xz+1$ inside the unit circle. Then $K=e_n^TW_c^{-1}\varphi(A)$ and $P$ solves the linear equations
$P-A^TPA=Q-\rho K^TK$, $b^TPA=\rho K$, $b^TPb=\rho-r$. Irreducible factors of $G$ of degree 1 or 2 give square roots (nested for complex
$x$); a factor of higher degree with only real roots is kept as `RootOfExpression`, one with complex roots throws `NotSupportedException`.
A root of $G$ with $x\in[-2,2]$ means a pole on the unit circle: there is no stabilising solution (`InvalidOperationException`).

`KalmanFilter.Continuous(system, Q, r)` (one output, up to 8 states) and `KalmanFilter.Discrete(system, Q, r)` (one output, up to 4 states) are
the exact steady-state filters by duality: the filter of $(A,C)$ is the regulator of $(A^T,C^T)$. In continuous time $L=PC^T/r$ with
$AP+PA^T-PC^Tr^{-1}CP+Q=0$ and error matrix $A-LC$. In discrete time `Covariance` is the prior covariance $P$, `Gain` is $M=PC^T/(CPC^T+r)$ of the
measurement update and `ErrorPolynomial` is the characteristic polynomial of $A-AMC$. `KalmanFilter.ContinuousRational(system, Q, R)` covers
several outputs when the solution is rational. The models must be observable.

`KalmanFilter` runs the discrete `Predict()` / `Update(z)` steps on `double` matrices. `KalmanFilter.SteadyState(F, H, Q, R)` solves the dual Riccati equation,
and `ScalarSteadyState` is exact: for $x'=x$, $y=x$, $Q=R=1$ the prior variance satisfies $p=p/(p+1)+1$, so $p=(1+\sqrt5)/2$ and the gain is
$K=p/(p+1)=(\sqrt5-1)/2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Lqr)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#ExactLqr)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Kalman)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#ExactSteadyState)]

## Lyapunov equations and H2 norms with letters

`Lyapunov.ContinuousSymbolic(A, Q)` solves $AX+XA^T+Q=0$ and `Lyapunov.DiscreteSymbolic(A, Q)` solves $AXA^T-X+Q=0$ for up to 4 states when the
entries are polynomials in letters. The linear system for the entries of $X$ is solved by fraction-free elimination; `Determinant` is its
determinant and `Uniqueness` the condition $\det\neq0$. A vanishing determinant for all values throws `InvalidOperationException`.

The cost grows fast with the number of independent letters. An elimination entry with more than 1000 terms throws
`NotSupportedException`. With 4 states and a fully filled $A$, four letters take some ten seconds and five about a minute; six or more are
rejected. Three states with nine letters take under a second. Sparse or companion forms stay cheap.

`H2NormSquaredSymbolic()` on `StateSpace` and `DiscreteStateSpace` returns $\operatorname{tr}(CPC^T)$ (discrete: plus $\operatorname{tr}(DD^T)$)
together with `Stability`: the Hurwitz condition of $\det(sI-A)$, or in discrete time the Jury condition, obtained from the Hurwitz condition of
$(1-s)^n\det\bigl(\tfrac{1+s}{1-s}I-A\bigr)$. The value is the norm only where the condition holds. A continuous model needs $D=0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#SymbolicNorm)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#ParametricNorm)]

`ParametricTransferFunction.H2NormSquared()` gives $\|G\|_2^2=\int_0^\infty g(t)^2\,dt$ of a strictly proper $G=N/D$ with letters (degree up to 8), with
the Hurwitz condition of $D$: the polynomial $B$ of lower degree with $D(s)B(-s)+D(-s)B(s)=N(s)N(-s)$ gives $\|G\|_2^2=b_{n-1}/d_n$. When $G$ is the
Laplace transform of an error signal this is the integral of the squared error (ISE). With one parameter `MinimizeH2Norm()` returns the exact
minimiser over the stabilising values: a stationary point, or a value at which the leading coefficient of $D$ vanishes (the degree drops and $G$
is judged with its lower degree), whose value is not larger than that of any other such point and of the limits at the ends of the stability
set. All these points are exact algebraic numbers. The condition of `H2NormSquared()` excludes the values with a degree drop; use `At` there.
It returns `null` when the infimum is not attained, the norm is constant or no value is stabilising. For the unit
step error of $1/(s^2+2zs+1)$, $E=(s+2z)/(s^2+2zs+1)$, the ISE is $z+1/(4z)$ and the minimum is at $z=1/2$.

## Stability region for two parameters

`Routh.StabilityRegion(p, s, k1, k2)` describes the set of $(k_1,k_2)$ for which $p(s;k_1,k_2)$ is stable. A root can leave the left half plane only
through $s=0$ (`RealRootBoundary`, $a_0=0$), through infinity (`InfiniteRootBoundary`, $a_n=0$) or through $\pm j\omega$ with $\omega>0$
(`RealPart` $=0$ and `ImaginaryPart` $=0$, where $p(j\omega)=\mathrm{Re}+j\omega\,\mathrm{Im}$). When $p$ is affine in the parameters and the
determinant of the two equations is not identically zero, `ComplexRootBoundary` gives $k_1(\omega)$ and $k_2(\omega)$ with the condition
determinant $\neq0$. `Contains(k1, k2)` decides a rational point exactly by the Routh table; a degree drop counts as not stable. For
$s^3+2s^2+k_1s+k_2$ the boundary is $(\omega^2, 2\omega^2)$, so the region is $k_2>0$, $2k_1>k_2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#StabilityRegion)]

## Multi-input multi-output models

`StateSpace` accepts several inputs and outputs: `ControllabilityRank` and `ObservabilityRank` use the stacked matrices, and `ToTransferMatrix()` returns the
$p\times m$ matrix $G(s)=C(sI-A)^{-1}B+D$ of `TransferFunction` entries in lowest terms.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#TransferMatrix)]

`SmithMcMillan()` reduces the matrix to the form $\operatorname{diag}(\varepsilon_i/\psi_i)$ with $\varepsilon_i \mid \varepsilon_{i+1}$ and $\psi_{i+1} \mid \psi_i$
by unimodular row and column operations over $\mathbb{Q}[s]$: the Smith form of $dG$ with the least common denominator $d$, divided by $d$. The pole
polynomial $\prod\psi_i$ gives the poles of the matrix and the McMillan degree (the order of a minimal realization), the zero polynomial
$\prod\varepsilon_i$ the transmission zeros. Both can differ from what the entries suggest: $\operatorname{diag}\left(\frac{1}{s+1}, \frac{s+1}{s+2}\right)$
has a pole and a zero at $-1$. `Left` and `Right` are the polynomial matrices of the operations, $\operatorname{diag}(\varepsilon_i/\psi_i) = U G V$;
their determinants are nonzero numbers. The form does not show what happens for $s\to\infty$: `OrdersAtInfinity` has one order $k_i$ per unit of rank,
with which $G$ behaves like $\operatorname{diag}(s^{-k_i})$ there, and `ZerosAtInfinity` and `PolesAtInfinity` count them. A square matrix of full
rank has as many zeros as poles when both are counted with those at infinity. Up to 16 inputs and outputs.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#SmithMcMillan)]

`KalmanDecomposition()` splits the states exactly: the new basis $x=T\hat x$ starts with the controllable and observable states, followed by the
controllable unobservable, the uncontrollable observable and the remaining ones, with the size of each group. `MinimalRealization()` keeps the first
group: the same transfer matrix with the fewest states. A mode that it drops can still be unstable inside the full model. In the other direction
`g.ToStateSpace()` realizes a proper transfer matrix with as many states as its McMillan degree. `DiscreteStateSpace` has both state methods
and `DiscreteTransferMatrix.ToStateSpace()` the realization.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Realization)]

### Connections, Gramians and norms

`StateSpace` and `DiscreteStateSpace` are connected like transfer functions: `g + h` and `g - h` in parallel, `g * h` in series ($H$ acts first) and
`g.Feedback(h)` or `g.Feedback(k)` with a gain matrix. The state of the result is $(x_G, x_H)$. Nothing is cancelled, so `IsStable` of the loop also sees an
unstable mode that the transfer function has lost: with $G=\frac{s-1}{s+1}\cdot\frac{1}{s-1}$ the closed loop looks stable as a transfer function and is not.
Discrete blocks must have the same sample time.

`Lyapunov.Continuous(a, q)` solves $AX + XA^{T} + Q = 0$ and `Lyapunov.Discrete(a, q)` solves $AXA^{T} - X + Q = 0$ exactly for symmetric $Q$. The equation
has a unique solution unless two eigenvalues add up to 0 (continuous) or multiply to 1 (discrete); then both throw. For a stable model they give

* the Gramians $W_c = \int_0^\infty e^{At}BB^{T}e^{A^{T}t}\,dt$ (`ControllabilityGramian`) and $W_o = \int_0^\infty e^{A^{T}t}C^{T}Ce^{At}\,dt$
  (`ObservabilityGramian`), in discrete time the corresponding sums,
* the $H_2$ norm $\|G\|_2^2 = \operatorname{tr}(CW_cC^{T})$, a rational number (`H2NormSquared`), infinite for a continuous model with $D\neq0$; a discrete model adds
  $\operatorname{tr}(DD^{T})$,
* the Hankel singular values $\sqrt{\lambda_i(W_cW_o)}$, which do not depend on the choice of the state and show which states hardly matter.

`TransferFunction.PeakGain(digits)` returns the $H_\infty$ norm $\sup_\omega|G(j\omega)|$ with its frequency (`null` if the value is only approached for
$\omega\to\infty$). In $u=\omega^2$ the squared gain is $P(u)/Q(u)$, so only $u=0$, $u\to\infty$ and the positive roots of $P'Q-PQ'$ matter. A Sturm sequence for
$\gamma^2Q-P$ then proves that no frequency exceeds the result.

With several inputs or outputs the gain is the largest singular value, $\|G\|_\infty = \sup_\omega\sigma_{\max}(G(j\omega))$. `PeakGain(digits)` and
`HInfinityNorm(digits)` of a `TransferMatrix` or `StateSpace` raise a level $\gamma$ until $\det(\gamma^2I - G^{*}G)$, a rational function of $u$, has no positive
zero; a Sturm sequence counts them exactly. The discrete models have the same methods: $z = \frac{1+s}{1-s}$ maps the unit circle to the imaginary axis.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Norms)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#MatrixNorm)]

Transfer matrices connect like scalar blocks. `TransferMatrix.Of` builds one from its entries, `g + h` is the parallel connection,
`g * h` the series connection in which $H$ acts first (the order matters), and `g.Feedback(h)` the closed loop

$$
T = (I + GH)^{-1}G \quad(\text{negative feedback}), \qquad T = (I - GH)^{-1}G \quad(\text{positive feedback}),
$$

solved exactly by elimination over $\mathbb{Q}(s)$; without `h` the feedback is the identity. `Poles` and `TransmissionZeros` are the roots of the
Smith–McMillan pole and zero polynomials of the result. A connection is reduced like any transfer matrix, so modes that cancel between the
blocks disappear from it: stability of a loop with such a cancellation cannot be judged from $T$ alone. A loop with
$\det(I \pm GH) \equiv 0$ has no solution and throws `InvalidOperationException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#MimoConnections)]

Frequency tools for the transfer matrix work in doubles. `SingularValuesAt(w)` returns $\sigma_1\ge\dots\ge\sigma_{\min(p,m)}$ of $G(j\omega)$, the gains
in the strongest and weakest directions. They come from one-sided Jacobi rotations on the real embedding
$\begin{bmatrix}\operatorname{Re}G&-\operatorname{Im}G\\\operatorname{Im}G&\operatorname{Re}G\end{bmatrix}$, whose singular values are those of $G$ listed twice.
`SingularValueResponse(from, to, points)` gives the largest and smallest singular values on a logarithmic grid; the grid maximum approximates the
$\mathcal{H}_\infty$ norm from below. Up to 16 inputs and outputs. An entry with a pole at $\omega$ throws `NotSupportedException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#MimoDesign)]

### Model reduction

A model of high order is replaced by one with $r$ poles that behaves the same for slow signals. The measure is the moments, the Taylor
coefficients $G(s) = \sum_k m_k s^k$ (`Moments(count)`), of which $m_0$ is the DC gain. Both methods are exact and keep $G(\infty)$:

* `ReduceOrder(r)`, the Routh approximation, keeps $r$ moments, and the result of a stable model is always stable. The even part $E$ and the odd
  part $O$ of the denominator have the continued fraction
  $\frac{E}{O} = \frac{\alpha_1}{s} + \cfrac{1}{\frac{\alpha_2}{s} + \cdots}$ with positive $\alpha_i$ for a stable model; the new denominator uses the first $r$ of them.
* `MatchMoments(r)`, the Padé approximation, keeps $2r$ moments, also around another point $s_0$ (`MatchMoments(r, at)`). It is usually closer, but it can be
  unstable: $\frac{4s+1}{(s+1)^3}$ becomes $\frac{1}{1-s}$.

The $H_\infty$ norm of the difference is the largest error over all frequencies.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#Reduction)]

`DiscreteTransferFunction` has the same methods with moments at $z=1$; `ReduceOrder` also keeps the gain $H(-1)$ at the Nyquist frequency instead of $H(\infty)$.

**Integrators and unstable poles.** `AdditiveDecomposition()` splits $G = G_s + G_r$ exactly, where $G_s$ has all poles in the open left
half-plane (inside the unit circle in discrete time) and keeps $G(\infty)$, and $G_r$ holds the rest. The denominator is factored over
$\mathbb{Q}$; an irreducible factor with any root that is not stable goes to $G_r$ as a whole. `ReduceOrder` reduces only $G_s$ and adds $G_r$
back unchanged, so the order asked for must be larger than the order of $G_r$. `MatchMoments` does the same when there is a pole at the
expansion point, where $G$ itself has no moments. Both parts are reported as steps.

**Several inputs and outputs.** `TransferMatrix.ReduceOrder(r)` replaces the common denominator of the stable part by its Routh approximation
of degree $r$ minus the degree of the kept part, and keeps the first moments and $G(\infty)$ of every entry. The McMillan degree of the result
can exceed $r$. `StateSpace.MatchMoments(r)` returns a model with $r$ states by an exact two-sided Krylov projection, which matches the first
$\lfloor r/m\rfloor + \lfloor r/p\rfloor$ block moments $C(s_0I-A)^{-k}B$ for $m$ inputs and $p$ outputs (stability not guaranteed);
`TransferMatrix.MatchMoments` applies it to the minimal realization. `DiscreteTransferMatrix` and `DiscreteStateSpace` have the same methods.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#SplitReduction)]

### Balanced truncation

`StateSpace` and `DiscreteStateSpace` models, also with several inputs and outputs, are reduced by their states. `Balance(digits)` changes the
coordinates so that both Gramians become the same diagonal matrix $\operatorname{diag}(\sigma_1,\dots,\sigma_r)$ of the Hankel singular values, largest
first; states that cannot be reached or observed are removed before. `BalancedTruncation(order, digits)` keeps the first `order` of these states and
returns the reduced `Model`, all `HankelSingularValues` and the `ErrorBound`

$$
\|G - G_r\|_\infty \le 2\sum\sigma_i \quad(\text{sum over the distinct discarded values}),
$$

rounded upwards. The reduced model of a stable one is stable (checked exactly with the Routh or Jury test), but unlike `ReduceOrder` it does not keep
the DC gain. With $\sigma_r = \sigma_{r+1}$ the states to keep are not determined and an `ArgumentException` is thrown.

The Gramians are exact. Square roots and eigenvectors are irrational, so they are computed with rational arithmetic well beyond `digits` decimal places
(30 by default) and the matrices are rounded to `digits + 10` places. The bound is that of the exact truncation; it holds for the returned model up to this
rounding. In discrete time the reduced model is not exactly balanced.

A model that is not stable is split first: the states of the stable part are truncated, the other part is kept exactly and counts towards
`order`, and the singular values and the bound belong to the stable part. `Balance` still needs a stable model, and so does a model whose
part that is not stable has uncontrollable or unobservable states.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ControlExamples.cs#BalancedTruncation)]

## Exact vs. approximate

Everything is exact over $\mathbb{Q}$: polynomial arithmetic, the Routh array, ranks, the transfer function of a state-space model. Poles
that have no exact form are approximations with an error bound (`PolynomialRoot.ErrorBound`); the step response of such a system stays a symbolic
`InverseLaplace` term.

**Exact overloads with `digits`.** Frequency and design quantities have rational counterparts of the `double` methods:
`FrequencyResponseAt(omega)` is exact; `MagnitudeAt`, `MagnitudeDbAt`, `PhaseRadiansAt`, `GainMarginDb`, `PhaseMarginDegrees`,
`Bode`, `Nyquist` and `TransferMatrix.SingularValuesAt`/`SingularValueResponse` take `digits`. `RationalKalmanFilter` runs
predict and update in exact arithmetic and offers `SteadyState`; `Lqr.Discrete(system, q, r, digits)` solves the discrete
matrix Riccati equation to `digits` places, and `Lqr.Continuous(system, q, r, digits)` the continuous one (matrix sign
function in rational arithmetic, rounded to $2\,\text{digits}+20$ places per operation). The continuous result is returned
only if the Riccati residual is small and $A-BK$ passes the Routh test. Up to 16 states; at 20 digits a 16-state chain takes
about two seconds, and ill-conditioned models may need more digits than the accuracy wanted.

The unwrapped phase of `PhaseRadiansAt(omega, digits)` is the argument of the exact response plus a whole number of turns. That
number is decided exactly from the coefficients, without roots: $\gcd(p(s), p(-s))$ separates the roots on the imaginary axis, which
are counted with Sturm chains, and the rest follows from a Cauchy index on $[0, \omega]$. So it is also right for a frequency right
next to a zero or pole on (or very close to) the axis, where a `double` cannot tell on which side it lies.

## Limitations and known issues

* Pole placement handles at most 16 states and 16 inputs. With several inputs the gain is not unique; `PlacePoles(poles)` does not choose it for a
  small norm and it can have large entries. `PlacementGain.SmallNorm` searches for a small Frobenius norm locally, with no optimality claim, and does
  not aim at a robust eigenstructure. Ackermann's formula itself is single-input only.
* `ZeroOrderHold` returns rational matrices and coefficients, so it is exact only for nilpotent $A$. Without `digits` the other results are
  `double` approximations (about 15 digits), and the discrete transfer function carries no flag saying so. The sums over roots of `ZeroOrderHoldSymbolic` (factors of $\det(sI-A)$ of degree 3 or more) are not reduced to radicals.
* Without `digits`, `Lqr.Continuous`/`Lqr.Discrete` and `KalmanFilter.SteadyState` are numeric (`double`, at most 16 states). Exact closed forms exist for the
  scalar problems, for single-input continuous models with up to 8 states whose stable Hamiltonian polynomial needs only the square roots listed under
  [LQR and Kalman filter](#lqr-and-kalman-filter) (test `ExactLqrRejectsWhatItCannotSolve`), for single-input discrete models with up to 4 states
  under the condition stated there, for the Kalman filters with one output that are dual to these, and, with any number of inputs or outputs, for
  continuous models whose polynomial is rational (`ContinuousRational`). Irrational solutions with several inputs or outputs and discrete problems
  with several inputs have $P$ only to a requested number of digits.
* Multi-rate support is `Resample`, `Lift`, `LiftedFeedback` and `LiftedNetwork`. All signals are held between their samples (no
  interpolation or computation delay), times are rational numbers, the common period may hold at most 1000 base steps, and `Resample` does
  not show the behaviour between the slow instants. `Lift`, `LiftedFeedback` and `LiftedNetwork` are limited to 16 stacked inputs and outputs.
* Phase expressions use rational roots as given (irrational roots carry the `PolynomialRoot` error bound). A pole or zero $jb$ on the imaginary axis away
  from the origin appears as a `heaviside` jump of $\pi$ at $\omega=b$. Margins assume a stable open loop; the gain margin is the smallest factor over all
  phase crossovers, also when it is below 1 (conditionally stable loops).
* `TransferFunction` has rational coefficients. Parameters are supported by `ParametricTransferFunction` (connections, DC gain, stability
  conditions; no poles, time or frequency responses or discretisation before `At`), by polynomial dependence only, and by `Routh.StabilityRange`,
  `StableGainRange` and `Routh.StabilityConditions`.
* `StabilityRange` solves for the set of one symbol $K$. Several symbols get the inequalities of `StabilityConditions` (degree at most 12,
  polynomial dependence, rational coefficients): the region is not solved for, reduced or tested for being empty. For two parameters `StabilityRegion` gives the boundary curves and a point
  test; it does not list the stable cells, and lines of the complex root boundary at single frequencies (vanishing determinant) are only given
  implicitly.
* Lyapunov equations, Gramians, $H_2$ norms and Hankel singular values are limited to 16 states; with letters, Lyapunov equations and $H_2$ norms are limited to 4 states and
  polynomial entries, an elimination with letters stops with `NotSupportedException` above 1000 terms in one entry, and Gramians and Hankel
  singular values need numbers.
* `MinimizeH2Norm` takes one parameter; with several the norm and its conditions are returned but not minimised. The $H_\infty$ norm of a
  transfer matrix needs at most 8 inputs or at most 8 outputs; its frequency is one at which the gain agrees with the norm to the digits asked for, so it has fewer correct
  digits itself.
* The split into a stable and a kept part is over $\mathbb{Q}$: a factor that is irreducible there and has both stable and other roots is kept
  whole, including its stable roots. `TransferMatrix.ReduceOrder` bounds the degree of the common denominator, not the McMillan degree.
  State-space moment matching removes uncontrollable and unobservable modes, stable or not, and allows 32 states.
  Balanced truncation allows minimal realizations of up to 16 states (tridiagonal examples: 10 states below a second, 16 states several seconds) and
  returns rounded matrices.
* In the cases counted without the array (`UsedCauchyIndex`), the returned rows may stop early and do not show the sign changes.
* `StateSpace.ToTransferFunction` is for single-input single-output models with constant rational matrices; a MIMO model throws
  `NotSupportedException` there and uses `ToTransferMatrix()` (test `MimoModelsHaveNoScalarTransferFunction`). Realizations and transfer
  matrices are limited to 32 states, poles and zeros of a transfer matrix to 16 inputs and outputs. A static gain has no state-space
  realization, and improper transfer functions have none either.
* A continuous-time delay is not a `TransferFunction`: `DelayedTransferFunction` has frequency response, crossovers, phase and delay margin and
  right-half-plane counting for unity negative feedback, gain margin, time responses and sampling, but no connections with other blocks (connect the
  rational parts first). The closed-loop response is a formula for a finite range of at most 64 delays. It needs $|G(\infty)|<1$ for closed-loop questions, `PhaseCrossovers` and `GainMargin` need a $G$ without zeros or poles on the imaginary
  axis other than at the origin, `PhaseCrossovers` finds crossovers up to the given frequency only, and factors cancelled in $G$ are not seen.
* The step response of systems with poles that have no exact form stays symbolic.
* A recursion from `ToRecursion<T>()` computes in `T`: only the coefficients are exact. A transfer function or model of high order is not split into sections and is sensitive to that rounding when its poles cluster.

## See also

<xref:AxiomSharp.Control.TransferFunction>, <xref:AxiomSharp.Control.Routh>, <xref:AxiomSharp.Control.RouthResult>, <xref:AxiomSharp.Control.StateSpace>, <xref:AxiomSharp.Control.DiscreteTransferFunction>, <xref:AxiomSharp.Control.Lqr>, <xref:AxiomSharp.Control.KalmanFilter>.
Related modules: [Calculus](calculus.md) (Laplace transforms), [LinearAlgebra](linear-algebra.md) (matrices, eigenvalues), [Core](core.md) (polynomials and roots).
