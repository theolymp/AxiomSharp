# NumericalAnalysis

`AxiomSharp.NumericalAnalysis` provides classical numerical algorithms: root finding for scalar equations,
polynomial, spline, Chebyshev and rational interpolation, numerical quadrature, finite-difference derivatives,
small nonlinear systems and one-dimensional/simplex minimisation. The module goes beyond the symbolic core: its
theory comes from equations, series and integral calculus, and the formulas below use standard notation.

Every algorithm runs on exact <xref:AxiomSharp.Core.NumberSystems.Rational> numbers: there is no round-off.
Where a method needs an irrational number (a square root in Müller's method, the nodes of a Gauss rule, a cosine
for Chebyshev nodes) it is computed with <xref:AxiomSharp.Core.NumberSystems.RationalMath> to the accuracy of the
<xref:AxiomSharp.Core.Expressions.EvaluationContext> (default 30 decimal digits). Iterates whose denominators
grow beyond that accuracy are rounded to it, so long runs stay cheap, while short runs stay exact fractions.

## Conventions

* **Expressions in.** Every method that takes a function exists with a delegate `Func<Rational, Rational>` and
  with a symbolic <xref:AxiomSharp.Core.Expressions.Expression> plus its variable. The expression is compiled
  once and evaluated positionally; an optional `EvaluationContext` binds constants, user functions and the
  accuracy. `RootFinding.NewtonRaphson(f, x, x0)` derives $f'$ symbolically with the
  [Calculus](calculus.md) module.
* **Steps.** Every algorithm reports its work through <xref:AxiomSharp.Core.Expressions.Steps>: one section
  per iteration with the iterate, the function value and the stopping criterion; one step per pivot, per spline
  piece, per divided-difference order. Wrap a call in `Steps.Capture(() => ...)` to see it (free when no capture
  is active).
* **Exact first.** Results that are mathematically rational are returned exactly (Newton on $x^2-2$ gives the
  convergents $\tfrac32,\tfrac{17}{12},\tfrac{577}{408}$; a spline through rational data has rational coefficients).

## Namespaces

```csharp
using AxiomSharp.Core.NumberSystems;      // Rational
using AxiomSharp.Core.Expressions;        // Expression, EvaluationContext, Steps
using AxiomSharp.NumericalAnalysis;       // RootFinding, Interpolation, NumericalIntegration, AdvancedNumericalMethods
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.NumericalAnalysis.RootFinding> | bisection, Newton, secant, regula falsi, fixed point, Müller (real and complex), Brent, Ridders, scan for all roots |
| <xref:AxiomSharp.NumericalAnalysis.Interpolation> | Lagrange, Newton, Hermite, natural/clamped/linear splines, barycentric, Chebyshev, Padé, rational, best (minimax) approximation |
| <xref:AxiomSharp.NumericalAnalysis.NumericalIntegration> | trapezoid, midpoint, Simpson, Simpson 3/8, Romberg, Gauss-Legendre, Gauss-Kronrod, Clenshaw-Curtis, double-exponential, adaptive Simpson, Monte Carlo |
| <xref:AxiomSharp.NumericalAnalysis.AdvancedNumericalMethods> | finite differences, nonlinear systems, golden section, Nelder-Mead |
| <xref:AxiomSharp.NumericalAnalysis.ParabolicEquations> | finite differences with the Crank-Nicolson step for $u_t = a\,u_{xx} + b\,u_x + c\,u + f$ |
| <xref:AxiomSharp.NumericalAnalysis.EllipticEquations> | five-point stencil and conjugate gradients for $-\nabla\cdot(a\,\nabla u) + c\,u = f$ on a rectangle |
| <xref:AxiomSharp.NumericalAnalysis.WaveEquations> | finite differences with an energy-preserving implicit step for $u_{tt} = a\,u_{xx} + b\,u_x + c\,u + f$ |

## Root finding

Solve $f(\xi) = 0$. All methods return a <xref:AxiomSharp.NumericalAnalysis.RootFinding.RootResult> with
the root estimate, $f$ at that point, the iteration count and a `Converged` flag. The default tolerance is
$10^{-6}$.

| Method | Iteration | Order | Needs |
|---|---|---|---|
| `Bisection` | halve $[a,b]$ keeping the sign change | linear, $\lvert x_n-\xi\rvert \le \frac{b-a}{2^n}$ | $f(a)f(b) \le 0$ |
| `RegulaFalsi` | $c = \frac{af(b)-bf(a)}{f(b)-f(a)}$ on a bracket | linear | $f(a)f(b) \le 0$ |
| `SecantMethod` | $x_{k+1}=x_k-f(x_k)\frac{x_k-x_{k-1}}{f(x_k)-f(x_{k-1})}$ | $\frac{1+\sqrt5}{2}\approx1.618$ | two starting values |
| `NewtonRaphson` | $x_{k+1}=x_k-\frac{f(x_k)}{f'(x_k)}$ | quadratic | $f'$ (symbolic for expressions), $f'(\xi)\ne0$ |
| `FixedPointIteration` | $x_{k+1}=g(x_k)$ | linear, factor $q=\max\lvert g'\rvert$ | $\lvert g'\rvert\le q\lt1$ |
| `MullerMethod` | zero of the parabola through the last three iterates | $\approx1.84$ | three starting values |
| `BrentMethod` | bisection + secant + inverse quadratic interpolation with a guaranteed bracket | superlinear, never worse than bisection | $f(a)f(b) \le 0$ |
| `Ridders` | exponential-corrected secant step from the midpoint | quadratic per step (two evaluations) | $f(a)f(b) \le 0$ |
| `FindAllRootsInInterval` | symbolic $f$: interval Newton with proof; delegates: scan $[a,b]$ for sign changes, refine each with Brent | | |

For Newton's method near a simple root,
$|x_{k+1}-\xi| \approx \frac{|f''(\xi)|}{2|f'(\xi)|}\,|x_k-\xi|^2$: the number of correct digits roughly
doubles per step. For fixed-point iteration the Banach fixed-point theorem gives the a-priori bound
$|x_k-\xi| \le \frac{q^k}{1-q}\,|x_1-x_0|$.

**Müller's method.** With $h_1=x_1-x_0$, $h_2=x_2-x_1$, divided differences
$d_1=\frac{f_1-f_0}{h_1}$, $d_2=\frac{f_2-f_1}{h_2}$ and $d=\frac{d_2-d_1}{h_2+h_1}$ the parabola through the three
points has the zero nearest to $x_2$ at

$$
x_3 = x_2 - \frac{2f_2}{b \pm \sqrt{b^2-4f_2d}},\qquad b = d_2+h_2d,
$$

the sign chosen to maximise the denominator. For a quadratic $f$ the parabola is $f$ itself, so one step is
exact. A negative discriminant means the parabola has only complex zeros: `MullerMethod` (real arithmetic) then stops with
`Converged = false`, while `MullerComplex` runs the same iteration in complex arithmetic (`ComplexOf<Rational>`, rational parts) and
continues with the principal square root

$$
\sqrt{w} = \sqrt{\frac{|w| + \operatorname{Re} w}{2}} + i\,\operatorname{sgn}(\operatorname{Im} w)\sqrt{\frac{|w| - \operatorname{Re} w}{2}},
$$

so real starting values can lead to a complex root. It takes a delegate `Func<ComplexOf<Rational>, ComplexOf<Rational>>` or an expression and stops when
$|z_{k+1} - z_k|$ is below the tolerance. Polynomials with rational coefficients are evaluated by Horner's scheme; other
expressions are evaluated in complex arithmetic from $+, -, \cdot, /$, powers, $\exp$, $\ln$, $\log_{10}$, $\log_2$, $\sqrt{\;}$, the
trigonometric and hyperbolic functions with their reciprocals and inverses, $\psi$ and its derivatives, with principal
branches ($\ln(-1) = i\pi$, $\sqrt{-4} = 2i$, $\arcsin 2 = \frac\pi2 - i\ln(2+\sqrt3)$). The inverses are

$$
\arcsin z = -i\ln\left(iz+\sqrt{1-z^2}\right),\quad \arccos z = -i\ln\left(z+i\sqrt{1-z^2}\right),\quad
\arctan z = \tfrac{i}{2}\left(\ln(1-iz)-\ln(1+iz)\right),
$$

$$
\operatorname{arsinh} z = \ln\left(z+\sqrt{z^2+1}\right),\quad
\operatorname{arcosh} z = \ln\left(z+\sqrt{z+1}\sqrt{z-1}\right),\quad
\operatorname{artanh} z = \tfrac12\left(\ln(1+z)-\ln(1-z)\right),
$$

and $\operatorname{arccot} z = \frac\pi2 - \arctan z$. Any other function works for real iterates only and throws `NotSupportedException` at a non-real one.
The method assumes a smooth function: for a root on or next to a branch cut the iteration converges badly, and the small
last step is then no measure of the error (check `FunctionValue`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalComplexExamples.cs#MullerComplex)]

**Brent's method.** It keeps a bracket $[b,c]$ with $f(b)f(c)\le0$, proposes an inverse quadratic (or secant)
step, and accepts it only if it falls well inside the bracket and shrinks fast enough; otherwise it bisects.
Each iteration reports which kind of step was taken.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#Bisection)]

Because the arithmetic is exact, Newton's method on $f(x)=x^2-2$ produces the continued-fraction
convergents of $\sqrt2$ and one can stop after any number of steps:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NewtonExact)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#SecantFixedPoint)]

`Bisection`, `NewtonRaphson`, `SecantMethod`, `RegulaFalsi` (Illinois variant), `Ridders` and `BrentMethod` also take functions of any number type with roots
(`T : INumber<T>, IRootFunctions<T>`: `double`, `float`, `Half`, <xref:AxiomSharp.Core.NumberSystems.Real>) and return a
`RootResult<T>`; they record no steps, and the default tolerance is $10^{-12}$. Integer arguments bind to the exact
`Rational` overloads.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#RootFindingApproximate)]

With expressions the derivative is computed symbolically and constants come from the context:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NewtonExpression)]

Every iteration can be inspected; the section of an iteration contains the iterate $x_k$, $f(x_k)$ and the
stopping criterion:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NewtonSteps)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#BrentMuller)]

## Interpolation

Given nodes $(x_i,y_i)$, $i=0,\dots,n-1$ with distinct $x_i$, the interpolation polynomial of degree
$\le n-1$ is unique. It is returned as a symbolic <xref:AxiomSharp.Core.Expressions.Expression> in the
variable `x` inside an <xref:AxiomSharp.NumericalAnalysis.Interpolation.InterpolationResult>; `Coefficients`
holds the monomial coefficients $a_0,a_1,\dots$ (Lagrange, Hermite, Chebyshev), the divided differences
(Newton) or $p_0..p_m,q_0..q_n$ (rational interpolation).

**Lagrange form**

$$
P(x) = \sum_{i=0}^{n-1} y_i \prod_{j\ne i}\frac{x-x_j}{x_i-x_j}
$$

**Newton form** with divided differences $f[x_i]=y_i$,
$f[x_i,\dots,x_{i+k}]=\dfrac{f[x_{i+1},\dots,x_{i+k}]-f[x_i,\dots,x_{i+k-1}]}{x_{i+k}-x_i}$:

$$
P(x) = \sum_{k=0}^{n-1} f[x_0,\dots,x_k]\prod_{j=0}^{k-1}(x-x_j)
$$

The error for $y_i=f(x_i)$ is $f(x)-P(x) = \dfrac{f^{(n)}(\xi)}{n!}\prod_{j=0}^{n-1}(x-x_j)$. **Hermite
interpolation** additionally matches the derivatives $y_i'$ (degree $\le 2n-1$, error factor
$\prod (x-x_j)^2$); it is computed as Newton interpolation on the doubled nodes $x_0,x_0,x_1,x_1,\dots$ with
$f[x_i,x_i]=y_i'$.

**Barycentric form.** With weights $w_j=\prod_{k\ne j}(x_j-x_k)^{-1}$ the same polynomial is

$$
P(x)=\frac{\sum_j \frac{w_j}{x-x_j}\,y_j}{\sum_j \frac{w_j}{x-x_j}},
$$

evaluated in $O(n)$ operations (`BarycentricInterpolation`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#PolynomialInterpolation)]

**Cubic splines.** On each $[x_i,x_{i+1}]$ with $h_i=x_{i+1}-x_i$ the spline is
$S_i(x)=a_i+b_i(x-x_i)+c_i(x-x_i)^2+d_i(x-x_i)^3$, twice continuously differentiable. With $a_i=y_i$ the coefficients $c_i$
solve a tridiagonal system (solved exactly by the Thomas algorithm)

$$
h_{i-1}c_{i-1} + 2(h_{i-1}+h_i)c_i + h_i c_{i+1} = 3\left(\frac{y_{i+1}-y_i}{h_i}-\frac{y_i-y_{i-1}}{h_{i-1}}\right),
$$

and $b_i = \dfrac{y_{i+1}-y_i}{h_i}-\dfrac{h_i(2c_i+c_{i+1})}{3}$, $d_i=\dfrac{c_{i+1}-c_i}{3h_i}$. Two more
equations are needed at the ends:

* **natural**: $S''(x_0)=S''(x_n)=0$, i.e. $c_0=c_n=0$ (`NaturalSpline`);
* **clamped**: prescribed slopes $s_0,s_n$: $2h_0c_0+h_0c_1=3\left(\frac{y_1-y_0}{h_0}-s_0\right)$ and
  $h_{n-1}c_{n-1}+2h_{n-1}c_n=3\left(s_n-\frac{y_n-y_{n-1}}{h_{n-1}}\right)$ (`ClampedSpline`). A cubic is reproduced
  exactly if the slopes are its own.

`Evaluate` continues the spline outside its range by the tangent line at the nearest end node (continuous with
continuous slope); `EvaluateDerivative` and `Integrate` give $S'$, $S''$ and $\int S$ exactly.
`LinearSplineInterpolation` is the piecewise linear interpolant ($c_i=d_i=0$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NaturalSpline)]

**Chebyshev nodes.** Equidistant nodes make high-degree interpolation oscillate near the ends (Runge phenomenon).
The nodes

$$
x_i=\frac{a+b}{2}+\frac{b-a}{2}\cos\frac{(2i+1)\pi}{2(n+1)},\qquad i=0,\dots,n,
$$

minimise the largest value of the error factor $\prod(x-x_i)$, which is $2\left(\frac{b-a}{4}\right)^{n+1}$. The
cosines are computed to context accuracy, so the polynomial interpolates exactly at these rational approximations.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#SplineChebyshev)]

`BarycentricInterpolation` and `CubicSpline.NaturalSpline` also take nodes of any number type with roots (`double`,
`float`, `Half`, <xref:AxiomSharp.Core.NumberSystems.Real>) and return a `BarycentricInterpolant<T>` or a
`SplineResult<T>` that evaluates in that type.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#InterpolationApproximate)]

**Padé approximation.** For a power series $\sum c_kx^k$ the $[m/n]$ approximant is $p_m(x)/q_n(x)$ with
$q_0=1$ whose series agrees with the given one up to $x^{m+n}$. The denominator solves the linear system
$\sum_{j=1}^{n} q_jc_{k-j}=-c_k$ for $k=m+1,\dots,m+n$ (with $c_k=0$ for $k\lt0$) and the numerator is
$p_k=\sum_{j=0}^{\min(k,n)}q_jc_{k-j}$. The system is solved exactly; `InvalidOperationException` is thrown if it is
singular (the approximant of this type does not exist). **Rational interpolation** (`RationalInterpolation`) finds
$p/q$ with $\deg p\le m$, $\deg q\le n$ through $m+n+1$ points from the homogeneous conditions
$p(x_i)-y_iq(x_i)=0$; poles are allowed.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#Pade)]

**Best approximation.** `MinimaxPolynomial` finds the polynomial $p$ of degree $\le n$ with the smallest maximal error. It is characterised by $n+2$
points at which the error has its largest size $E$ with alternating signs. The exchange algorithm solves $p(x_i)+(-1)^ih=f(x_i)$ on $n+2$ points
and then moves to points with a larger error. For given points and values the result is exact. For a function on $[a,b]$ (Remez algorithm) the extrema of
the error are located to the digits of the context: `LowerBound` $=|h|$ is a bound that no polynomial of degree $n$ can beat, `Error` is the largest error
found, and the two agree to half of the digits.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#Minimax)]

`Error` comes from a search. `ProveError` of a result for an `Expression` returns a proved upper bound of $\max_{[a,b]}|f-p|$ (or of $|f-p/q|$), as an
exact rational. `ProveLowerBound` of a minimax polynomial encloses $f-p$ at the alternation points and returns a proved lower bound of the
best error (de la Vallee Poussin), so that both together enclose it; `LowerBound` itself comes from sampled values.
For $p/q$ from `MinimaxRational` the theorem needs $m+n+2-d$ points of alternating sign, where $d=\min(m-\deg p,\,n-\deg q)$ is the defect of
the reduced function ($d=n$ for $p=0$), and $q\ne0$ on $[a,b]$; the bound then holds for all $u/v$ of the degrees without a pole on $[a,b]$. The upper proof halves $[a,b]$ and encloses $e=f-p$ on each piece $X$ with midpoint $m$ by the Taylor form

$$
e(x)\in\sum_{j<k}\frac{e^{(j)}(m)}{j!}(x-m)^j+\frac{e^{(k)}(X)}{k!}(x-m)^k,\qquad k\le 4\ (\text{or } 12),
$$

with the outward-rounded interval arithmetic of the [certified root finder](core.md#certified-real-roots) for $f$ and the exact values of $p$ at $m$.
It stops when the bound is within $10^{-d}$ (`digits`, default 3) of an error that is proved to occur. The result is `null` if nothing can be proved:
the approximation was made from a delegate or from data, $f$ contains a function without an interval enclosure, $f$ is not proved continuous and
bounded on $[a,b]$, or $q$ has a zero there (checked with a Sturm sequence).

If the error is below about $10^{-11}|f|$ and these enclosures are not sharp, the subdivision is repeated with the coefficients of $f$ at $m$ in
rational interval arithmetic (60 digits) and $k\le 12$, so that an error of $10^{-18}$ is proved as sharply as one of $10^{-5}$.

`MinimaxRational` does the same with rational functions $p/q$, $\deg p\le m$, $\deg q\le n$, $q>0$. A level $E$ can be undercut exactly if there are
$p,q$ with $|y_iq(x_i)-p(x_i)|<E\,q(x_i)$, a linear condition; differential correction solves a sequence of exact linear programs. The optimum is in
general irrational, so the result is a proved bracket: `LowerBound` cannot be beaten, `Error` is the exactly computed error of the returned function,
and the two agree to half of the digits. A best approximation need not exist (the infimum is then approached with $q(x_i)\to0$). For a function on
$[a,b]$ the points are refined as in the Remez algorithm and $q$ is proved to have no zero on the interval; for given points `PoleFree` tells whether
this also holds between them.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#MinimaxRational)]

## Numerical integration

Closed Newton-Cotes rules for $\int_a^b f(x)\,dx$ with $n$ subintervals of width $h=\frac{b-a}{n}$:

$$
T_n = h\left[\tfrac12 f_0 + f_1+\dots+f_{n-1}+\tfrac12 f_n\right], \qquad
\int_a^b f\,dx - T_n = -\frac{(b-a)h^2}{12}f''(\xi)
$$

$$
S_n = \frac{h}{3}\left[f_0+4f_1+2f_2+\dots+4f_{n-1}+f_n\right]\;(n\text{ even}), \qquad
\int_a^b f\,dx - S_n = -\frac{(b-a)h^4}{180}f^{(4)}(\xi)
$$

The midpoint rule $M_n=h\sum f\left(a+(i+\tfrac12)h\right)$ has error $\frac{(b-a)h^2}{24}f''(\xi)$.
Simpson's $3/8$ rule ($n$ divisible by $3$) is $\frac{3h}{8}\left[f_0+3f_1+3f_2+2f_3+\dots+f_n\right]$ with
error $-\frac{(b-a)h^4}{80}f^{(4)}(\xi)$. Simpson's rules are exact up to degree $3$.
**Romberg** extrapolates trapezoid sums: $R_{i,0}=T_{2^i}$ and

$$
R_{i,j} = \frac{4^j R_{i,j-1} - R_{i-1,j-1}}{4^j-1}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#TrapezoidSimpson)]

`TrapezoidalRule`, `SimpsonsRule`, `RombergIntegration` and `GaussianQuadrature.GaussLegendre` (nodes refined by Newton in `T`) also integrate functions of any number type with roots (`double`, `float`, `Half`,
<xref:AxiomSharp.Core.NumberSystems.Real>) and return an `IntegrationResult<T>` with the same kind of error estimate.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#QuadratureApproximate)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#Romberg)]

The `Error` property of <xref:AxiomSharp.NumericalAnalysis.NumericalIntegration.IntegrationResult> for the fixed
rules is the Richardson estimate of the error: the value $Q_h$ is compared with the same rule on a coarser grid if the
nodes allow it (no further evaluations), else on a finer one, and `FunctionEvaluations` counts them all.

| Rule | order $p$ | reused nodes | otherwise |
|---|---|---|---|
| trapezoid | $2$ | $n$ even: $\frac13\lvert T_n-T_{n/2}\rvert$ | $\frac43\lvert T_n-T_{2n}\rvert$ |
| midpoint | $2$ | $3\mid n$: $\frac18\lvert M_n-M_{n/3}\rvert$ | $\frac98\lvert M_n-M_{3n}\rvert$ |
| Simpson | $4$ | $4\mid n$: $\frac1{15}\lvert S_n-S_{n/2}\rvert$ | $\frac{16}{15}\lvert S_n-S_{2n}\rvert$ |
| Simpson $3/8$ | $4$ | $6\mid n$: $\frac1{15}\lvert S_n-S_{n/2}\rvert$ | $\frac{16}{15}\lvert S_n-S_{2n}\rvert$ |

The estimate equals the true error for polynomials of degree $\le p+1$ and approaches it for smooth $f$; it is not a
bound (for an oscillating or non-smooth integrand both grids can miss the same feature). All other rules report an
a-posteriori estimate too (see below).

**Gauss-Legendre.** The $n$-point rule

$$
\int_a^b f\,dx\approx\frac{b-a}{2}\sum_{i=1}^{n} w_i\,f\!\left(\frac{b-a}{2}t_i+\frac{a+b}{2}\right)
$$

has as nodes $t_i$ the roots of the Legendre polynomial $P_n$ (computed by Newton's iteration on the recurrence
$(k+1)P_{k+1}=(2k+1)xP_k-kP_{k-1}$) and weights $w_i=\frac{2}{(1-t_i^2)\,P_n'(t_i)^2}$. It is exact for polynomials
up to degree $2n-1$ (for $n=2$: $t=\pm\frac1{\sqrt3}$, $w=1$; for $n=3$: $t=\pm\sqrt{3/5},0$,
$w=\frac59,\frac89,\frac59$). `Error` is $|G_n-G_{n+1}|$.

**Gauss-Kronrod.** The $(2n+1)$-point Kronrod rule contains the $n$ Gauss nodes and adds the $n+1$ roots of the
Stieltjes polynomial $E_{n+1}$, which is orthogonal to all polynomials of degree $\le n$ with respect to the
weight $P_n$; its weights follow from exactness for $x^{2k}$. It is exact up to degree $3n+1$ (G7/K15: degree 22),
and $|K_{2n+1}-G_n|$ is an error estimate.

**Clenshaw-Curtis** integrates the interpolant at the Chebyshev points $\cos\frac{k\pi}{N}$ exactly; it has nested
nodes and degree of exactness $N$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#GaussLegendre)]

**Double-exponential quadrature.** The substitutions $x=\frac{a+b}{2}+\frac{b-a}{2}\tanh\left(\frac\pi2\sinh t\right)$ (finite
interval, *tanh-sinh*), $x=a+\exp\left(\frac\pi2\sinh t\right)$ (half line, *exp-sinh*) and
$x=\sinh\left(\frac\pi2\sinh t\right)$ (whole line, *sinh-sinh*) turn the integral into
$\int_{-\infty}^\infty f(x(t))\,x'(t)\,dt$ with a double-exponentially decaying integrand, so the trapezoid sum with
step $h=2^{-k}$ converges extremely fast, and integrable end-point singularities are no problem because the end points
themselves are never evaluated. The step is halved until two successive sums differ by less than the tolerance
(default $10^{-10}$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#DoubleExponential)]

`DoubleExponentialQuadrature` and `DoubleExponentialRealLine` also run in any number type with hyperbolic functions
(`double`, `float`, `Half`, <xref:AxiomSharp.Core.NumberSystems.Real>), default tolerance $10^{-12}$. Without a typed argument
(as in `DoubleExponentialRealLine`) the lambda parameter needs its type, e.g. `(double x) => 1 / (1 + x * x)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#DoubleExponentialApproximate)]

**Adaptive Simpson.** On $[a,b]$ compare $S_1=S(a,b)$ with $S_2=S(a,m)+S(m,b)$; with $\delta=S_2-S_1$ the interval is
accepted if $|\delta|\le15\,\text{tol}$ and then contributes $S_2+\frac{\delta}{15}$ (Richardson correction); otherwise it
is split and the tolerance halved. `Error` is the sum of $|\delta|/15$ over the accepted intervals.

**Monte Carlo** is inherently floating-point: $(b-a)\frac1N\sum f(x_i)$ with pseudo-random points; `Error` is the
standard error $(b-a)\sigma/\sqrt N$. Pass `seed` for reproducible runs.

Over a box $\prod_k[l_k,u_k]$ of volume $V$, `MonteCarloIntegration` takes a `Func<Rational[], Rational>`, or an
expression with its variables, and estimates $I\approx \frac VN\sum f(x_i)$ with standard error $V\sigma/\sqrt N$; the
rate does not depend on the dimension.

**Quasi-Monte Carlo.** `QuasiMonteCarloIntegration` replaces the random points by Halton points, which fill the box
evenly: coordinate $k$ of point $i$ is the radical inverse $\phi_b(i)=\sum_j d_jb^{-j-1}$ of $i=\sum_j d_jb^j$ in the
$k$-th prime $b$ (base 2: $\frac12,\frac14,\frac34,\dots$). For integrands of bounded variation the error is
$O((\ln N)^d/N)$. A deterministic point set has no standard error, so the set is randomised $R$ times (default $8$): a
random permutation replaces the digits $d_j$ at every place, which keeps coordinates with large bases from being correlated,
and a random vector $\delta_r$ shifts the points modulo $1$,

$$
Q_r=\frac VN\sum_{i=1}^N f\bigl(l+(u-l)\{\phi(i)+\delta_r\}\bigr),\qquad \bar Q=\frac1R\sum_{r=1}^R Q_r,\qquad
\varepsilon=\sqrt{\frac{\sum_r(Q_r-\bar Q)^2}{R(R-1)}},
$$

where each $Q_r$ is an unbiased estimate of $I$. `Value` is $\bar Q$, `Error` is $\varepsilon$, and the integrand is
evaluated $NR$ times. The default seed is fixed, so runs are reproducible.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalComplexExamples.cs#QuasiMonteCarlo)]

## Finite differences

`AdvancedNumericalMethods.NumericalDifferentiation` approximates derivatives from function values with step
$h$:

$$
f'(x)\approx\frac{f(x+h)-f(x)}{h}\;(O(h)), \qquad
f'(x)\approx\frac{f(x+h)-f(x-h)}{2h}\;(O(h^2))
$$

$$
f'(x)\approx\frac{-f(x+2h)+8f(x+h)-8f(x-h)+f(x-2h)}{12h}\;(O(h^4)), \qquad
f''(x)\approx\frac{f(x+h)-2f(x)+f(x-h)}{h^2}
$$

`RichardsonExtrapolation` improves a central difference of error order $p$ from $D(h)$ and $D(h/2)$ via
$D = D(h/2) + \frac{D(h/2)-D(h)}{2^p-1}$.

All five formulas also run in any number type with roots (`double`, `float`, `Half`, <xref:AxiomSharp.Core.NumberSystems.Real>);
there `CentralDifference`, `FivePointStencil` and `SecondDerivative` choose the step themselves when it is omitted
($10^{-5}(1+|x|)$, $10^{-3}(1+|x|)$ and $10^{-4}(1+|x|)$, close to the optimum for `double`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#FiniteDifferences)]

## Nonlinear systems and minimisation

`NonlinearSystems.NewtonRaphsonSystem` iterates $\mathbf{x}_{k+1}=\mathbf{x}_k-J(\mathbf{x}_k)^{-1}\mathbf{f}(\mathbf{x}_k)$,
with a user-supplied Jacobian or, for symbolic equations, the Jacobian derived symbolically; the linear system is solved
exactly. `BroydenMethod` starts from a forward-difference Jacobian and then uses rank-one secant updates
$B_{k+1}=B_k+\frac{(\Delta\mathbf f-B_k\Delta\mathbf x)\Delta\mathbf x^{\top}}{\Delta\mathbf x^{\top}\Delta\mathbf x}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NonlinearSystem)]

`OptimizationAlgorithms.GoldenSectionSearch` shrinks $[a,b]$ by $\frac{\sqrt5-1}{2}\approx0.618$ per step
for unimodal $f$ ($\sqrt5$ to context accuracy) and `NelderMead` is a derivative-free simplex search; it takes a start
point (simplex edge `step`) or an explicit simplex of $n+1$ vertices, and uses reflection, expansion, outside and
inside contraction and shrink. The [Optimization](optimization.md) module offers many more methods.

Both also take functions of any number type with roots (`double`, `float`, `Half`,
<xref:AxiomSharp.Core.NumberSystems.Real>; default tolerance $10^{-12}$). Near a minimum $f$ is flat to second order, so
the golden section search locates it only to about the square root of the working precision.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#MinimisationApproximate)]

## Partial differential equations by finite differences

`ParabolicEquations.Solve` treats $u_t = a\,u_{xx} + b\,u_x + c\,u + f$ on an interval, where $a \gt 0$, $b$, $c$ and $f$ may depend on $x$ and $t$
(the exact series solutions of [Calculus](calculus.md#partial-differential-equations) need constant coefficients). Central differences on $N$ cells of width $h$
turn the equation into $\dot u = L(t)\,u + f(t)$, and each time step solves the tridiagonal system of the Crank-Nicolson rule
$$\left(I - \tfrac{\tau}{2} L^{k+1}\right) u^{k+1} = \left(I + \tfrac{\tau}{2} L^{k}\right) u^k + \tfrac{\tau}{2}\left(f^k + f^{k+1}\right).$$
The rule is implicit and of order 2 in $h$ and $\tau$; it is stable for every step, while the explicit rule needs $\tau \le h^2/(2a)$. Four backward Euler
quarter steps replace the first step, because Crank-Nicolson alone keeps the high frequencies of a non-smooth initial value as oscillations. A Neumann end
$u_x = g$ uses the mirror node $u_{-1} = u_1 - 2h\,g$. The values at the ends may depend on $t$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#ParabolicFiniteDifferences)]

The source may also depend on $u$ itself, as in reaction and diffusion $u_t = u_{xx} + u(1 - u)$: name the variable that stands for $u$ with `unknown:`.
Each implicit step is then a nonlinear system $v - \theta\tau\,(Lv + f(v)) = r$, solved by Newton's method from the previous time level; every iterate
solves one tridiagonal system with $f_u$ added to the diagonal. The order stays 2.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#ReactionDiffusion)]

When the diffusion coefficient contains the `unknown`, the term becomes $(a(x, t, u)\,u_x)_x$ and is differenced in flux form,
$\big(a_{i+1/2}(u_{i+1} - u_i) - a_{i-1/2}(u_i - u_{i-1})\big)/h^2$ with $a$ at the mean of the two neighbours, so that an insulated rod keeps its
heat exactly. Each step repeats the linear solve with $a$ from the last iterate until it settles; the order stays 2.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NonlinearDiffusion)]

In the plane, `ParabolicEquations.Solve(x, y, t, …)` treats $u_t = \nabla\cdot(a\,\nabla u) + f$ on a rectangle with $u = g(x, y, t)$ on the boundary, by the
alternating directions of Peaceman and Rachford: with $A_x$, $A_y$ the flux differences in each direction,
$\left(I - \tfrac{\tau}{2}A_x\right)u^{*} = \left(I + \tfrac{\tau}{2}A_y\right)u^k + \tfrac{\tau}{2}f^{k+1/2}$ and
$\left(I - \tfrac{\tau}{2}A_y\right)u^{k+1} = \left(I + \tfrac{\tau}{2}A_x\right)u^{*} + \tfrac{\tau}{2}f^{k+1/2}$. Each half step solves one tridiagonal system
per grid line; for $a = a(x, y) \gt 0$ the rule is stable for every $\tau$ and of order 2.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#PlaneHeatFiniteDifferences)]

Here too `unknown:` lets the source depend on $u$. The alternating directions need a linear step, so $f$ is taken at the middle of the step with
$u^{k+1/2} \approx \tfrac32 u^k - \tfrac12 u^{k-1}$: the order stays 2, but the source is explicit, so a steep $f_u$ needs a small $\tau f_u$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#PlaneReactionDiffusion)]

The diffusion coefficient may depend on $u$ as well, as in $u_t = \nabla\cdot(u^2\,\nabla u)$ for a porous medium: with `unknown:` and $a = a(x, y, t, u)$,
each step freezes $a$ at $t^{k+1/2}$ and at the same extrapolated $u^{k+1/2}$ (the mean of the two values beside each face). The step stays linear, so the
alternating directions apply unchanged, and the order stays 2.

The result holds all grid values (`Values`, `X`, `T`) and interpolates linearly between them (`At`).

`WaveEquations.Solve` treats $u_{tt} = a\,u_{xx} + b\,u_x + c\,u + f$ with $u(x, 0)$ and $u_t(x, 0)$ given. The same differences give $\ddot u = L(t)\,u + f(t)$,
and the step averages the right side over three time levels with the weights $\tfrac14, \tfrac12, \tfrac14$:
$$u^{k+1} - 2u^k + u^{k-1} = \tau^2\left(\tfrac14 (Lu + f)^{k+1} + \tfrac12 (Lu + f)^{k} + \tfrac14 (Lu + f)^{k-1}\right).$$
For constant coefficients this keeps a discrete energy: the waves are neither damped nor amplified for any $\tau$ (only their phase drifts when $\tau$ is
large), while the explicit rule needs $\tau \le h/\sqrt a$. The first level comes from the Taylor polynomial $u^1 = u^0 + \tau\,u_t + \tfrac{\tau^2}{2}(Lu^0 + f)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#WaveFiniteDifferences)]

A source that depends on $u$, as in $u_{tt} = u_{xx} - \sin u$, works as for the heat equation: with `unknown:` each step solves
$v - \tfrac{\tau^2}{4}(Lv + f(v)) = r$ by Newton's method.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#NonlinearWave)]

In the plane, `WaveEquations.Solve(x, y, t, …)` treats $u_{tt} = \nabla\cdot(a\,\nabla u) + f$ on a rectangle with $u = g$ on the boundary. With $w = u^{k+1} - 2u^k + u^{k-1}$
the same weights give $\left(I - \tfrac{\tau^2}{4}A\right)w = \tau^2(Au^k + f^k)$, $A = A_x + A_y$; the factor is replaced by
$\left(I - \tfrac{\tau^2}{4}A_x\right)\left(I - \tfrac{\tau^2}{4}A_y\right)$, which differs by $O(\tau^4)$, so each step solves one tridiagonal system per grid
line and direction. For $a = a(x, y) \gt 0$ the rule stays bounded for every $\tau$ and is of order 2. A source that depends on $u$, as in
$u_{tt} = \Delta u - \sin u$ or $u_{tt} = \Delta u - u^3$, is named with `unknown:` and taken at the current level, $f^k = f(x, y, t_k, u^k)$; this is the
centred choice and keeps order 2, but it is explicit in $f$, so $\tau^2 |f_u|$ should stay small.

On rectangles the source and the boundary values are evaluated in exact arithmetic at every grid point of every step. The built-in functions in them
remember their last values by argument (up to 4096), so a factor such as $\sin \pi x$ or $e^{-t}$ is computed once per grid line or time level.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#PlaneWaveFiniteDifferences)]

`EllipticEquations.Solve` treats $-\nabla\cdot(a\,\nabla u) + c\,u = f$ on a rectangle with $u = g$ on the boundary. The flux between two neighbouring nodes uses
$a$ at their midpoint, $\frac{1}{h^2}\left(a_{i+1/2}(u_{i+1} - u_i) - a_{i-1/2}(u_i - u_{i-1})\right)$, and the same in $y$; for $a = 1$ this is the five-point stencil.
For $a \gt 0$ and $c \ge 0$ the system is symmetric and positive definite, and conjugate gradients solve it without storing a matrix. The error is of order 2.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#EllipticFiniteDifferences)]

## Exact vs. approximate

* **Exact:** Lagrange/Newton/Hermite polynomials and spline coefficients, Padé and rational interpolants,
  trapezoid/midpoint/Simpson/Romberg sums, finite differences, Newton and secant iterates (as fractions). An integral
  of a polynomial of low enough degree is reproduced exactly (see the samples).
* **Approximate by design:** iterative methods stop at the tolerance; roots such as $\sqrt2$ are never exact.
  Gauss, Kronrod and Clenshaw-Curtis nodes and Chebyshev nodes are rational approximations accurate to the context
  digits (default 30), so polynomials are integrated exactly only up to that accuracy. Monte Carlo is stochastic.
* **Cost:** the digit count of exact iterates grows with every step (Newton roughly doubles it); the Expression
  overloads, Müller, Brent and Ridders round iterates to the context accuracy so long runs stay cheap.

**Rational grid solvers.** Passing `digits` to `ParabolicEquations.Solve`, `WaveEquations.Solve` (both on an interval and on a rectangle)
or `EllipticEquations.Solve` selects the rational overload; without `digits` the call returns the `double` grid. The parameters are
the same, `digits` comes last and is best named (`digits: 30`). The default grids differ: the rational overloads use 20 cells
(and 20 steps), the `double` ones 100 and 100 on an interval, 50 and 50 on a rectangle and 50 cells for elliptic problems.
These overloads run the difference schemes of the `double` solvers, including nonlinear sources and
$a(u)$, in rational arithmetic. Every operation is rounded to `digits` plus ten guard places (without it the number of
digits would double with every step) and the values are returned with `digits` places. The discretisation error of the
grid remains. A nonlinear step on an interval is iterated until the change is below $10^{-(\text{digits}+3)}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumericalAnalysisExamples.cs#ExactWave)]

The price is speed: the cost grows with cells × steps on an interval and cells² × steps on a rectangle, and each
operation is a big-integer operation. At 20 digits, $100\times100$ on an interval or $20\times20$ cells with 20 steps on a
rectangle take well under a second; keep grids to some hundred cells and steps on an interval and about 50 per direction
on a rectangle.

## Limitations and known issues

| # | Where | Limitation |
|---|---|---|
| 1 | `MullerComplex` | the expression overload evaluates only the functions listed [above](#root-finding) at non-real points (test `A_function_without_complex_evaluation_is_rejected_at_a_non_real_point`; other functions: pass a `Func<ComplexOf<Rational>, ComplexOf<Rational>>`); `MullerMethod` itself stays real |
| 2 | `FindAllRootsInInterval` | complete for symbolic functions whose roots [are proved](core.md#certified-real-roots); for delegates, roots without a sign change and several roots inside one subinterval are missed |
| 3 | `ChebyshevInterpolation` | nodes are rational approximations of the cosines; the polynomial interpolates exactly at them |
| 4 | `MinimaxPolynomial`, `MinimaxRational` | for a function on an interval, `Error` is the largest error at the sample points and the extrema found from them, not a proved bound; `ProveError` proves one for an `Expression` only; for errors near $10^{-15}\|f\|$ and below it is sharp only for $f$ built from $+,-,\cdot,/$, powers, roots, exp, ln, sin, cos, tan, the hyperbolic functions and atan; it gives `null` where $f$ is only proved continuous on a slightly larger interval (for example $\sqrt{x-1/3}$ from $1/3$) or has odd roots of negative numbers; a proved lower bound is `null` where $q$ has a zero on $[a,b]$ or the error does not alternate at enough of the returned points; `MinimaxRational` is meant for small degrees: the exact linear programs take seconds to minutes from degrees (4, 4) on |
| 5 | `MonteCarloIntegration`, `QuasiMonteCarloIntegration` | `Error` is a statistical estimate, not a bound; pseudo-random points and shifts lie on a grid of $10^{-6}$ |
| 6 | ODE solvers | not part of this module; see [Calculus](calculus.md) (`OrdinaryDifferentialEquations`) |
| 7 | `ParabolicEquations`, `WaveEquations`, `EllipticEquations` | nonlinear through a source $f(u)$ (in the plane explicit in $f$) and, for heat, a diffusion coefficient $a(u)$; heat, wave and elliptic equations also on rectangles with Dirichlet conditions (in the plane: $a$ independent of $t$) (exact series solutions: [Calculus](calculus.md#partial-differential-equations)) |

The skipped tests and pinning tests of earlier versions (wrong Gauss-Legendre nodes, Müller without the square
root, Brent returning NaN, equidistant "Chebyshev" nodes, a spline with $c_i=0$, Padé without the denominator,
Gauss-Kronrod and adaptive-quadrature errors, the Monte Carlo error formula, missing Ridders, midpoint,
Clenshaw-Curtis, double-exponential, linear/barycentric/rational interpolation, `FindAllRootsInInterval`) are
now regular tests in `tests/AxiomSharp.NumericalAnalysis.Tests`.

## See also

* <xref:AxiomSharp.NumericalAnalysis.RootFinding>, <xref:AxiomSharp.NumericalAnalysis.Interpolation>,
  <xref:AxiomSharp.NumericalAnalysis.NumericalIntegration>, <xref:AxiomSharp.NumericalAnalysis.AdvancedNumericalMethods>
* [Core](core.md): `Rational`, `RationalMath`, expressions, `EvaluationContext`, `Steps`
* [Calculus](calculus.md): symbolic differentiation and integration (exact counterparts of the finite-difference and quadrature rules)
* [Optimization](optimization.md): minimisation and linear programming
* [LinearAlgebra](linear-algebra.md): linear systems used by Newton's method for systems
