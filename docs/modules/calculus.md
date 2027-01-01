# Calculus

`AxiomSharp.Calculus` is the analysis module of the library. It differentiates and integrates symbolic
`Expression` trees, solves differential equations, analyses sequences, series and curves, and offers
multivariable, vector and complex calculus. Most results are **symbolic expressions** or **exact
`Rational` numbers**; where a closed form is impossible the module either returns an unevaluated
integral/derivative or a numerical approximation, and says so in the result type.

It covers the calculus part of engineering mathematics: limits and complex functions, differential calculus
(derivatives, extrema, curves), integral calculus (antiderivatives, definite and multiple integrals), vector
analysis (gradient, divergence, curl and the integral theorems), differential equations, series, Fourier and
Laplace transforms, and tables of standard integrals.

> [!WARNING]
> Large parts of this module are heuristic or only cover special cases (see
> [Limitations and known issues](#limitations-and-known-issues)). Prefer the exact paths shown in the
> samples below and always check results that are returned as unevaluated expressions.

## Installation / namespaces

```csharp
using AxiomSharp.Calculus;                 // everything described on this page
using AxiomSharp.Core.Expressions;         // Expression, VariableExpression, ...
using AxiomSharp.Core.NumberSystems;       // Rational
```

The samples evaluate expressions with bindings, short form first (`x.Is(2)` or `("x", 2)`), explicit form a dictionary:

```csharp
Rational value = expression.Evaluate(x.Is(2));                                       // short
Rational same  = expression.Evaluate(new Dictionary<string, Rational> { ["x"] = 2 }); // explicit
```

The fluent calculus members (`Differentiate`, `Integrate`, `Gradient`, `Hessian`, `Laplacian`, `Taylor`) are
extension methods of this namespace and take the variable as symbol (`f.Differentiate(x, 2)`) or, for the older
overloads, as name (`f.Differentiate("x")`). Call sites that import `AxiomSharp.Formulas.Calculus` as well stay
unambiguous: its strict variants are named `DifferentiateStrict` and `IntegrateStrict`.

> [!NOTE]
> `Expression.Evaluate` uses Core's function registry. Elementary functions (`sqrt`, `abs`, `arctan`, `sinh`, ...)
> evaluate to 30 digits by default (`EvaluationContext.WithDigits`). Loading the Calculus module also registers the
> special functions of [AdvancedFunctions](advanced-functions.md) (`gamma`, `lngamma`, `digamma`, `erf`, `erfc`,
> `zeta`, `elliptick`, `elliptice`, `besselj0` … `besselk20`), so derivatives and antiderivatives that contain them
> can be evaluated too. The constant `pi` is exact symbolically and evaluated to the context precision.

## Concepts

### Core compatibility layer

Core's expression tree is binary (`AddExpression` has `Left`/`Right`) and
`FunctionExpression` has exactly one argument. The Calculus algorithms are written against a richer,
n-ary view. The static class <xref:AxiomSharp.Calculus.CoreCompat> adds the missing API using
C# 14 *extension members* (`extension(AddExpression e) { ... }`), so that no change to Core is needed:

| Addition | Meaning |
|---|---|
| `AddExpression.Operands`, `.Terms`, `MultiplyExpression.Operands`, `.Terms` | flattened n-ary operand list (<xref:AxiomSharp.Calculus.OperandList>) |
| `FunctionExpression.Name`, `.Arguments` | alias of `FunctionName`; all arguments |
| `DivideExpression.Dividend`, `.Divisor`, `NegateExpression.Expression` | readable aliases of `Left`, `Right`, `Operand` |
| `Expression.DependsOn(name)`, `.ContainsVariable(name)`, `.Substitute(name, e)` | variable queries and substitution |
| `Expression.Ln`, `Sinh`, `Cosh`, `Tanh`, `Sec`, `Csc`, `Cot`, `Asin`, `Acos`, `Atan`, `Gamma`, `Digamma`, `Power`, `Symbol`, `Max`, `Min` | factories for function expressions |
| `Expression.Function(name, a, b, ...)`, `Expression.Integral(f, x)` | multi-argument functions via <xref:AxiomSharp.Core.Expressions.MultiArgFunctionExpression> |
| `Rational.Min`, `Rational.Max`, `Rational.Sqrt` | helpers on exact numbers |

Two consequences are worth knowing. Inverse trigonometric factories create the names `arcsin`, `arccos`,
`arctan` (not `asin`, ...); the differentiation code accepts both spellings, some older code paths only
`asin`. And a `MultiArgFunctionExpression` such as `integral(f, x)` is an **unevaluated marker**: it can be
printed and substituted into, but not evaluated.

### Trigonometric identities

Three rewrites work on expressions with $\sin$ and $\cos$ (and $\tan$, $\cot$, $\sec$, $\csc$, which become quotients of them):

* `TrigExpand()` writes functions of sums and integer multiples of angles in the single angles, with
  $\sin(a+b) = \sin a\cos b + \cos a\sin b$ and $\cos(a+b) = \cos a\cos b - \sin a\sin b$; $n\,u$ counts as
  $u + \dots + u$ for $|n| \le 12$.
* `TrigReduce()` goes the other way: products and powers become sums of single $\sin$ and $\cos$, through
  $\sin a\sin b = \tfrac12(\cos(a-b) - \cos(a+b))$, $\cos a\cos b = \tfrac12(\cos(a-b) + \cos(a+b))$ and
  $\sin a\cos b = \tfrac12(\sin(a+b) + \sin(a-b))$.
* `TrigSimplify()` compares the expression, its expanded and reduced forms and the normal form modulo
  $\sin^2u + \cos^2u = 1$, and returns the shortest. A sum of $\sin(k u)$ and $\cos(k u)$ is unique, so an identity
  comes out as $0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#TrigonometricIdentities)]

Angles are only combined when one is an integer multiple of another or a sum of such parts: $\sin(x/2)$ and $\sin x$
stay independent.

### Differentiation

The workhorse is the extension method `f.Differentiate(x)` (also `f.Differentiate(x, order)` and the variable name
instead of the symbol) of <xref:AxiomSharp.Calculus.SymbolicDifferentiation> and
<xref:AxiomSharp.Calculus.FluentCalculus>.
It applies, structurally on the tree:

$$
(f+g)' = f' + g', \qquad (fg)' = f'g + fg', \qquad \left(\frac{f}{g}\right)' = \frac{f'g - fg'}{g^{2}}
$$

$$
\bigl(f(g(x))\bigr)' = f'(g(x))\,g'(x), \qquad (f^{n})' = n f^{n-1} f' \quad (n \text{ constant}),
$$

$$
(f^{g})' = f^{g}\left(g'\ln f + \frac{g\,f'}{f}\right), \qquad (a^{g})' = a^{g}\ln a\; g'
$$

together with the table of elementary derivatives, for example
$(\sin x)' = \cos x$, $(\tan x)' = 1/\cos^{2}x$, $(\arcsin x)' = 1/\sqrt{1-x^{2}}$,
$(\operatorname{artanh} x)' = 1/(1-x^{2})$, $(\operatorname{erf} x)' = \tfrac{2}{\sqrt{\pi}}e^{-x^{2}}$
and $\Gamma' = \Gamma\,\psi$. Unknown functions $h$ yield a function named `h'`.
The result is **not simplified** (it contains terms such as `0 * x`), so the samples evaluate it at a point.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#DifferentiationRules)]

Higher derivatives are computed by repeated differentiation, and Leibniz' rule gives the $n$-th derivative of a
product:

$$
(fg)^{(n)} = \sum_{k=0}^{n} \binom{n}{k} f^{(k)}\,g^{(n-k)}
$$

<xref:AxiomSharp.Calculus.HigherDerivatives> also has closed forms for $e^{x}$, $\sin$, $\cos$ and powers:
$\frac{d^{n}}{dx^{n}}\sin x = \sin(x + n\pi/2)$ and
$\frac{d^{n}}{dx^{n}}x^{m} = m(m-1)\cdots(m-n+1)\,x^{m-n}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#HigherDerivativesAndLeibniz)]

The older API in <xref:AxiomSharp.Calculus.DifferentialCalculus> (static class, formerly `Calculus`, renamed because it
clashed with the namespace `AxiomSharp.Calculus`: `Differentiate`, `Gradient`,
`Jacobian`, `Hessian`, `ArcLength`, `Curvature`, ...) works with typed `VariableExpression` arguments and an
unevaluated <xref:AxiomSharp.Calculus.DerivativeExpression>. It covers fewer functions than
`SymbolicDifferentiation`; use the latter for new code.

### Taylor and Maclaurin series

$$
f(x) = \sum_{k=0}^{n} \frac{f^{(k)}(x_0)}{k!}(x-x_0)^{k} + R_n(x)
$$

<xref:AxiomSharp.Calculus.TaylorSeries>`.MaclaurinSeries` produces the exact rational partial sums of the
standard series

$$
e^{x} = \sum_{k\ge 0}\frac{x^{k}}{k!}, \quad
\sin x = \sum_{k\ge 0}\frac{(-1)^{k}x^{2k+1}}{(2k+1)!}, \quad
\ln(1+x) = \sum_{k\ge 1}\frac{(-1)^{k+1}x^{k}}{k}, \quad
(1+x)^{\alpha} = \sum_{k\ge 0}\binom{\alpha}{k}x^{k}
$$

`TaylorSeries.Expand(f, x, x0, n)` evaluates $f^{(k)}(x_0)$ symbolically and returns the Taylor polynomial;
`TaylorSeries.Coefficients(f, x, x0, n)` returns the coefficients $f^{(k)}(x_0)/k!$ as `Rational` values.
The fluent form is `f.Taylor(x, at: 0, order: 5)`; `DifferentialCalculus.TaylorSeries` (older API) gives the same polynomial.
For a quotient whose denominator vanishes at $x_0$ (to an order of at most $8$), such as $\sin x / x$ or $x/(e^x-1)$,
`Taylor` divides the two power series; a pole throws `ArgumentException`.

### Extrema and curve discussion

<xref:AxiomSharp.Calculus.CurveAnalysis>`.AnalyzeFunction(f, x)` carries out a complete curve discussion of a function
$y = f(x)$ and reports every step (`Steps.Capture`). The parts and the mathematics behind them:

* **Domain** $D$. Each operation contributes a condition: a denominator must not vanish, the radicand of an even root
  must be $\ge 0$, the argument of a logarithm $\gt 0$, the argument of $\arcsin$ and $\arccos$ must lie in $[-1, 1]$,
  and $\tan u$ needs $\cos u \ne 0$. The conditions are solved with the
  [inequality solver](core.md) and intersected; conditions with transcendental functions are solved by a sign chart
  over their zeros.
* **Symmetry.** $f$ is even if $f(-x) = f(x)$ (symmetric to the $y$-axis) and odd if $f(-x) = -f(x)$ (symmetric to the
  origin). A function built from $\sin$, $\cos$, $\tan$ of linear arguments $ax + b$ is periodic; the smallest period
  is found among the divisors of the least common multiple of the periods $2\pi/|a|$ ($\pi/|a|$ for $\tan$). Symmetry
  to a vertical line $x = a$ ($f(a + h) = f(a - h)$) and to a point $(a, b)$ ($f(a + h) + f(a - h) = 2b$) is tested at
  the extrema, inflection points and poles. Periodic functions are discussed on one period $[0, T]$.
* **Zeros.** For a rational function $P/Q$ (in lowest terms) the zeros are the real roots of $P$; their multiplicity
  decides whether $f$ changes sign (odd) or touches the axis (even). Roots are exact: rational, surds such as $\sqrt 3$,
  or the closed forms of the cubic and quartic formulas. Products are split into their factors, common factors are
  taken out of sums, and equations $h(x) = c$ are solved by inverting $h$ ($\ln u = c \iff u = e^{c}$,
  $e^{u} = c \iff u = \ln c$, $\sin u = 0 \iff u = k\pi$, …).
* **Poles, gaps and vertical asymptotes.** At every point $a$ missing from $D$ the one-sided limits
  $\lim_{x\to a^\pm} f(x)$ are computed. An infinite limit gives a vertical asymptote $x = a$ (a pole; for rational
  functions with its order, a sign change for odd order); a finite common limit gives a removable gap.
* **Behaviour at infinity.** A finite limit $c = \lim_{x\to\pm\infty} f(x)$ gives the horizontal asymptote $y = c$.
  Otherwise the line $y = mx + n$ with
  $$
  m = \lim_{x\to\pm\infty}\frac{f(x)}{x} \ne 0, \qquad n = \lim_{x\to\pm\infty}\bigl(f(x) - mx\bigr)
  $$
  is an oblique asymptote if both limits are finite.
* **Monotonicity and extrema.** Between two consecutive critical points (zeros of $f'$ and points where $f'$ does not
  exist) $f'$ has constant sign, so one sample point per interval decides whether $f$ increases ($f' \gt 0$) or
  decreases ($f' \lt 0$). A stationary point $x_0$ ($f'(x_0) = 0$) is classified by the **higher-derivative test**: let
  $f^{(k)}(x_0)$, $k \ge 2$, be the first derivative that does not vanish. For even $k$, $x_0$ is a local minimum if
  $f^{(k)}(x_0) \gt 0$ and a local maximum if $f^{(k)}(x_0) \lt 0$; for odd $k$ it is a saddle point (no extremum).
  A point without derivative (for example the corners of $|x^{2} - 1|$) is classified by the sign change of $f'$.
* **Concavity and inflection points.** $f$ is convex (curved upwards) where $f'' \gt 0$ and concave where $f'' \lt 0$;
  an inflection point is a point where $f''$ changes sign. With $f'(x_0) = 0$ it is a saddle point.

Points are <xref:AxiomSharp.Calculus.RealValue>s: an exact expression together with a 40-digit approximation
(`IsExact` is `false` only for roots that had to be isolated numerically). Zeros that no algebraic rule finds are
proved by the [interval Newton method](core.md#certified-real-roots), on the whole line if possible, otherwise on a window ($[-10, 10]$ or one period,
see `SearchInterval`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#CurveDiscussion)]

For $f(x) = \frac{\ln x}{x}$: $D = (0, \infty)$, $f'(x) = \frac{1 - \ln x}{x^{2}}$ vanishes at $x = e$ with
$f''(e) = -e^{-3} \lt 0$ (maximum $f(e) = 1/e$), $f''(x) = \frac{2\ln x - 3}{x^{3}}$ changes sign at $x = e^{3/2}$,
$\lim_{x\to 0^+} f = -\infty$ and $\lim_{x\to\infty} f = 0$ (L'Hôpital's rule).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#CurveDiscussionTranscendental)]

**Tangent, normal, curvature.** At $x_0$ the tangent is $y = f(x_0) + f'(x_0)(x - x_0)$ and the normal
$y = f(x_0) - \frac{1}{f'(x_0)}(x - x_0)$ (vertical if $f'(x_0) = 0$). The signed curvature of a graph and of a
parametric curve $(x(t), y(t))$ is

$$
\kappa = \frac{f''}{\bigl(1 + f'^{2}\bigr)^{3/2}}, \qquad
\kappa = \frac{\dot x\,\ddot y - \dot y\,\ddot x}{\bigl(\dot x^{2} + \dot y^{2}\bigr)^{3/2}}, \qquad \rho = \frac{1}{|\kappa|}
$$

The osculating circle has radius $\rho$ and centre
$\xi = x_0 - \frac{f'(1 + f'^{2})}{f''}$, $\eta = f(x_0) + \frac{1 + f'^{2}}{f''}$. The arc length is

$$
s = \int_a^b \sqrt{1 + f'(x)^{2}}\,dx, \qquad s = \int_{t_1}^{t_2} \sqrt{\dot x^{2} + \dot y^{2}}\,dt
$$

computed by the fundamental theorem when an antiderivative exists (a radicand that is the square of a rational
function is simplified first), otherwise by the adaptive Simpson rule.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#CurvatureAndArcLength)]

`ExtremaFinder.FindCriticalPoints(f, x)` and `ClassifyExtrema` remain as the lightweight search on an interval;
`DifferentialCalculus.ClassifyExtremum` applies the second-derivative test at a given point.
<xref:AxiomSharp.Calculus.NumericalMethods> offers Newton's and the secant method on `double`.

### Integration

The fundamental theorem

$$
\int_a^b f(x)\,dx = F(b)-F(a), \qquad F' = f
$$

is implemented by <xref:AxiomSharp.Calculus.DefiniteIntegral> (`Compute`) and the facade
<xref:AxiomSharp.Calculus.Integration> (`Antiderivative`, `Integrate`). It needs $f$ continuous on $[a, b]$: with numeric ends
`CertifiedRoots.IsContinuousOn` checks this with interval arithmetic first, and a point where $f$ is not defined
($1/x$ on $[-1, 1]$, $\tan x$ on $[1, 2]$) raises an `ArgumentException` instead of the wrong value $F(b) - F(a)$
(such integrals are improper, see `ImproperIntegrals`). The antiderivative rules
are the power rule

$$
\int x^{n}\,dx = \frac{x^{n+1}}{n+1}\ (n\ne -1), \qquad \int x^{-1}\,dx = \ln|x|,
$$

linearity $\int (af+bg) = a\int f + b\int g$ (a factor that does not contain the variable is pulled out)
and the basic integrals such as $\int\sin x\,dx = -\cos x$, $\int e^{x}dx = e^{x}$,
$\int\ln x\,dx = x\ln x - x$. All entry points use the rule engine
<xref:AxiomSharp.Calculus.Antiderivatives> (`TryIntegrate`), which tries in order: constants and polynomials,
linearity, rational functions by **partial fractions** (exact linear system over the rational and quadratic factors
of the denominator), table entries with a linear argument ($\int\sin(ax+b)\,dx = -\cos(ax+b)/a$), roots of
quadratics, **substitution** $u = g(x)$ when $f = h(g)\,g'$ up to a constant factor, products of trigonometric
functions, $e^{ax}\sin bx$, and **integration by parts** (LIATE order). Every result is verified by differentiating
it at probe points; if no rule applies, the substitutions and the Risch algorithm below are tried, and if that fails too the integral stays an
unevaluated <xref:AxiomSharp.Calculus.IndefiniteIntegral> (or `null` from `TryIntegrate`). The integration constant is
**not** added. A definite integral without a closed antiderivative stays unevaluated as well (`Evaluate` throws
`NotSupportedException`); `IteratedIntegrals` or `NumericalIntegration` give its numerical value.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#AntiderivativeAndDefiniteIntegral)]

The fundamental theorem needs a continuous integrand. A point between the limits where the integrand is not defined throws
(`k/t^2` from $-1$ to $1$). Where the point depends on a letter, as for $\int_0^1\frac{dt}{t-a}$, `Compute` gives
$F(b) - F(a)$ and records the condition as a step; `Continuity()` returns it as typed requirements. Conditions that the
assumptions on a variable already decide are left out, and an assumption that puts the point inside the interval throws.
A removable gap, as in $\frac{t^2 - k^2}{t - k}$, needs no condition.
The message of the exception names the point: exactly where the root is known (`t = sqrt(2)`, `t = pi/2`), otherwise
approximately (`t ≈ 1.133`). A pole also stays one under a constant factor and beside a continuous term
($3\tan t$, $\tan t + t$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#DefiniteIntegralContinuity)]

The formula $F(b) - F(a)$ can also need something that the integral does not: $\int_0^T e^{-kt}\,dt = \frac1k - \frac{e^{-kT}}{k}$
divides by $k$. `FormulaRequirements()` returns such conditions ($k \ne 0$), and `Compute` records them as steps. At $k = 0$
integrate the integrand with $k = 0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#DefiniteIntegralFormulaConditions)]

#### Trigonometric functions and roots

As a last tidy step two logarithms with the same coefficient are combined, $c\ln|u| - c\ln|v| = c\ln\left|\frac uv\right|$ (constant factors
in front of sums are distributed first); the combined form is checked by differentiation once more. So
$\int\frac{dx}{x\sqrt{x^3+1}} = \frac13\ln\left|\frac{\sqrt{x^3+1} - 1}{\sqrt{x^3+1} + 1}\right|$ with one logarithm.

Integrands that no rule covers are made rational or simpler by a substitution:

* Rational functions of $\sin g$ and $\cos g$ with $g = ax + b$ (also $\tan$, $\cot$, $\sec$, $\csc$ and multiples of the angle): $u = \cos g$ if the integrand is odd in the sine,
  $u = \sin g$ if it is odd in the cosine, $u = \tan g$ if it does not change when both change their sign, otherwise $u = \tan\frac g2$. Arctangents of the tangent are rewritten in a
  continuous form, so $F(b) - F(a)$ is also right across the poles of the tangent.
* Roots of $\frac{ax + b}{cx + d}$ with a common index: $t^n = \frac{ax + b}{cx + d}$. The rest may contain logarithms, exponentials and other functions: $\int e^{\sqrt x}\,dx$.
* $f(x) = x^{k-1}g(x^k)$: $u = x^k$. Roots with $e^{cx}$: $u = e^{cx}$. Trigonometric functions of $\ln x$: $x = e^u$.
* $R(x, y)$ with $y = \sqrt{q}$, $q = ax^2 + bx + c$: an exact linear system gives
  $\int\frac{G}{y}\,dx = \frac PH\,y + \lambda\int\frac{dx}{y} + \sum_i c_i\int\frac{dx}{(x - r_i)\,y}$, and the remaining integrals are logarithms, an arcsine or arctangents.
  For a square-free $P$ of degree 3 or 4 instead of $q$, subtracting derivatives $(x^m\sqrt P)'$ lowers $\frac{A}{\sqrt P}$ to $\frac{R}{\sqrt P}$ with $\deg R \le \deg P - 2$; for degree 3
  $\frac{dx}{\sqrt P}$ and $\frac{x\,dx}{\sqrt P}$ have no residues and are independent modulo derivatives, so $R \ne 0$ proves that the elliptic integral is not elementary.
  Poles at rational $a_i$ ($\int\frac{A}{B\sqrt P}$, third kind) bring residues $\pm\frac{c_i}{\sqrt{P(a_i)}}$ at $(a_i, \pm\sqrt{P(a_i)})$; a multiple of this divisor is the divisor of a
  function only if $\sum_i m_i Q_i$ is a point of finite order on $d\,Y^2 = P(x)$, and over $\mathbb Q$ such an order is at most 12, so an infinite order proves the integral not elementary.
  Poles at the conjugate roots $\alpha, \bar\alpha$ of a quadratic factor count through their sum $Q_\alpha + Q_{\bar\alpha}$ when $P(\alpha) = d\,t^2$ with $t \in \mathbb Q(\alpha)$ and the
  weight $\frac{c(\alpha)}{t(\alpha)}$ is rational: the chord through the two points has a rational slope, so the sum is a rational point
  ($\frac{2x + 3}{(x^2 + 3x + 9)\sqrt{x^3 - 2}}$ gives $(3, -5)$ of infinite order: not elementary); if all orders are finite, the case stays open.
  When every class has a finite order $N$ (pseudo-elliptic integrals) the function is constructed: $v = A_1(x) + B_1(x)Y$ with $2\deg A_1 \le M$,
  $2\deg B_1 + 3 \le M$, $M = N\sum_i m_i$, that vanishes to order $N m_i$ at each $Q_i$ is a kernel vector of a linear system (series of $Y$ in $x - a_i$).
  $\frac{1}{N\ell\sqrt d}\ln\left|\frac{\sqrt d A_1 + B_1\sqrt P}{\sqrt d A_1 - B_1\sqrt P}\right|$ then carries all residues, and the rest $\frac{A_2(x)}{\sqrt P}$
  is reduced like the first and second kind: $\int\frac{dx}{x\sqrt{x^3 + 1}} = \frac13\ln\left|\frac{\sqrt{x^3 + 1} - 1}{\sqrt{x^3 + 1} + 1}\right|$ (order 3) and
  $\int\frac{x + 1}{(x - 2)\sqrt{x^3 + 1}}\,dx$ (order 6) are elementary, $\int\frac{dx}{(x - 2)\sqrt{x^3 + 1}}$ is not (a rest $-\frac{1}{3\sqrt P}$ of the first kind).
  Poles that are not rational (complex pairs such as $x^2 + 1$) go another way: with $v = x + \frac{b}{2a}$ the integrand is $\frac{E(v^2) + v\,O(v^2)}{\sqrt{a(v^2 \pm q)}}$,
  the even part becomes rational by $u = \frac{v}{\sqrt{v^2 \pm q}}$ and the odd part by $w = \sqrt{v^2 \pm q}$, so
  $\int\frac{dx}{(x^2 + 1)\sqrt{x^2 + 2}} = \arctan\frac{x}{\sqrt{x^2 + 2}}$; other poles can leave root sums.

Mixtures such as $x e^x\cos 2x$ or $x\arcsin x$ go to the *parallel Risch method*: all functions are variables of one polynomial ring with their derivatives and relations, and the constants in

$$
\int f\,dx = \frac{\sum_k a_k m_k}{W} + \sum_j b_j\ln p_j
$$

solve a linear system. For $\sum_k R_k(x)\,e^{ik\theta(x)}$ with a polynomial $\theta$ and rational $R_k$ this form is complete (Liouville's theorem), so $\int\frac{\sin x}{x}\,dx$ and
$\int\sin x^2\,dx$ are proven not to be elementary.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#TrigonometricAndRootIntegrals)]

#### Risch algorithm (fallback)

When no rule applies, `TryIntegrate` hands the integrand to <xref:AxiomSharp.Calculus.RischIntegration>, the Risch
algorithm for **transcendental elementary functions**. It either returns an antiderivative, proves that none exists in
terms of elementary functions (`RischOutcome.NotElementary`), or reports `Undecided` when the input is outside its scope.

*Tower.* The integrand is written in a differential field $K = \mathbb{Q}(x, t_2, \dots, t_n)$ with $D = d/dx$, where each
generator is a logarithm $t_i = \ln u_i$ ($Dt_i = Du_i/u_i$) or an exponential $t_i = e^{\theta_i}$
($Dt_i = D\theta_i\,t_i$) with $u_i, \theta_i$ in the field below. Hyperbolic functions and $u^{v} = e^{v\ln u}$ are rewritten
through $\exp$ and $\ln$. A new generator is added only if it is transcendental: by the structure theorem $\ln u$ (or
$e^{\theta}$) is algebraic over $K$ exactly when $Du/u$ (or $D\theta$) is a rational linear combination of the $Du_k/u_k$ and
$D\theta_j$ already present. The coefficients come from exact linear algebra, and dependent functions are rewritten:
$\ln x^{2} = 2\ln x$, $e^{2x} = (e^{x})^{2}$, and $e^{x/2}$, $e^{x}$ share the generator $e^{x/2}$.

*Hermite reduction.* Let $f = a/d$ in the top generator $t$. A polynomial is *normal* if it is coprime to its derivative
$Dd$ (every polynomial in the logarithmic case, every polynomial not divisible by $t$ in the exponential case). For the
square-free decomposition $d = \prod v_i^{\,i}$ of the normal part one step

$$
\frac{a}{u\,v^{j+1}} = D\!\left(\frac{b}{v^{j}}\right) + \frac{-j c - u\,Db}{u\,v^{j}}, \qquad b\,u\,Dv + c\,v = -\frac{a}{j},
$$

lowers the multiplicity of $v$; repeating it leaves a rational part $g$ and a remainder $h = a/d$ with square-free normal $d$.

*Sums over roots.* If the residues of a rational function $\frac ad$ have no simple closed form, the logarithmic part is written over the roots of the
irreducible factors $p$ of $d$ as an exact <xref:AxiomSharp.Core.Solving.RootSumExpression>:

$$
\int \frac{dx}{x^{4} + x + 1} = \sum_{\alpha^{4} + \alpha + 1 = 0} \frac{\ln(x - \alpha)}{4\alpha^{3} + 1}
$$

It can be evaluated to any number of digits, differentiated and printed like every other expression. The inverse Laplace and Z-transforms use the same form,
$\sum_{q(\rho) = 0} \frac{N(\rho)}{q'(\rho)}\,e^{\rho t}$ and $\sum_{q(\rho) = 0} \frac{N(\rho)}{q'(\rho)}\,\rho^{n}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#RootSums)]

*Logarithmic part (Rothstein–Trager).* With

$$
R(z) = \operatorname{res}_t\bigl(d,\ a - z\,Dd\bigr)
$$

$\int h$ is elementary only if the monic $R$ has constant coefficients (*residue criterion*); then

$$
\int h = \sum_{R(c) = 0} c \ln \gcd\bigl(d,\ a - c\,Dd\bigr) + \int (\text{a polynomial or Laurent polynomial in } t).
$$

Rational residues give $c\ln|S_c|$. For an irreducible quadratic factor $z^{2} + pz + q$ of $R$ the gcd is computed over
$K(\alpha)$, $S = S_0 + \alpha S_1$, and the conjugate pair is written in real form: for real roots $u \pm w$ as
$\sum_{\pm}(u \pm w)\ln|S_0 + (u \pm w)S_1|$, for complex roots $u \pm iv$ as

$$
u \ln\bigl(A^{2} + B^{2}\bigr) - 2v \arg(A + iB), \qquad A = S_0 + uS_1,\ B = vS_1,
$$

where the argument is converted into a sum of arctangents of **polynomials** (Rioboo's algorithm: if $B \mid A$ it is
$\arctan(A/B)$ up to a constant, otherwise $BD - AC = \gcd(A, B)$ splits off $\arctan\frac{AD + BC}{\gcd(A, B)}$), so the
antiderivative has no jumps on the real line. Example:
$\int \frac{x^4 - 3x^2 + 6}{x^6 - 5x^4 + 5x^2 + 4}\,dx = \arctan\frac{x^5 - 3x^3 + x}{2} + \arctan x^{3} + \arctan x$.
An irreducible quartic factor of $R$ whose roots lie in $\mathbb{Q}(\sqrt d, i)$ is handled the same way one level up: the
gcds are computed over $K(\sqrt d)$ (real roots $c$) or over $K(\sqrt d)(\alpha)$ with $\alpha^{2} - 2u\alpha + u^{2} + v^{2} = 0$
(pairs $u \pm iv$, $u, v \in \mathbb{Q}(\sqrt d)$), and the sum of the logarithmic derivatives is checked to lie in $K$. For
$\int\frac{dx}{x^4 + 1}$, $R = 256z^{4} + 1$ with roots $\frac{\sqrt2}{8}(\pm1 \pm i)$, the result equals
$\frac{\sqrt2}{8}\ln\frac{x^2 + \sqrt2 x + 1}{x^2 - \sqrt2 x + 1} + \frac{\sqrt2}{4}\bigl(\arctan(\sqrt2 x + 1) + \arctan(\sqrt2 x - 1)\bigr)$.

*Polynomial part.* For $t = \ln u$ and $p = \sum_{i \le m} a_i t^{i}$ the leading coefficient must satisfy
$a_m = Db + c\,Dt$ with $b$ in the field below and a constant $c$ (found by integrating $a_m$ recursively); then
$p - D\bigl(\tfrac{c}{m+1}t^{m+1} + b\,t^{m}\bigr)$ has lower degree. For $t = e^{\theta}$ and a Laurent polynomial
$\sum a_i t^{i}$, $\int a_i t^{i} = y_i t^{i}$ for $i \ne 0$ where $y_i$ solves the **Risch differential equation**

$$
Dy + i\,D\theta\; y = a_i ,
$$

and $a_0$ is integrated in the field below. If one of these equations has no solution, the integral is not elementary.

*Risch differential equation.* Over $\mathbb{Q}(x)$ a pole of order $m$ of $y$ at a root of an irreducible $p$ gives a pole
of order $m + 1$ of $Dy$; unless $f$ has a simple pole there with residue $m$, the denominator of $y$ therefore divides
$\gcd(e, e')$ ($e$ = denominator of the right-hand side). With $y = z/h$ the equation becomes $B z' + A z = C$ for a
polynomial $z$ whose degree is bounded by comparing leading terms ($\deg C - \deg A$, $\deg C - \deg B + 1$, or
$-\operatorname{lc}A/\operatorname{lc}B$ when that is a larger integer); its coefficients solve a linear system. Over a
logarithmic or exponential extension the coefficients of $z$ are determined from the highest power down, each by an
equation of the same kind one level lower.

Classical consequences: $\int e^{x^{2}}dx$ is not elementary because $Dy + 2xy = 1$ has no rational solution (the degree
bound is $-1$); $\int e^{x}/x\,dx$ because $Dy + y = 1/x$ has none; $\int dx/\ln x$ because
$R(z) = \operatorname{res}_t(t, 1 - z/x) = 1 - z/x$ is not constant; and $\int \frac{\ln x}{x + 1}dx$ because
$\int\frac{dx}{x+1} = \ln(x + 1)$ is not a constant multiple of $\ln x$.

*Tangent.* $\tan u$ with a polynomial $u$ in $x$ is a nonlinear monomial $t$ with $Dt = u'(1 + t^2)$ over $K = \mathbb{Q}(a, \dots)(x)$, or over $K = \mathbb{Q}(x)(\theta)$ with one exponential or logarithm $\theta$ below it (letters are constants, so $\tan(ax)$ has $Dt = a(1 + t^2)$ and $\int\tan(ax)\,dx = -\frac{\ln\cos ax}{a}$, $\int\tan^2(ax)\,dx = \frac{\tan ax}{a} - x$, while $\int x\tan(ax)\,dx$ and $\int\frac{\tan ax}{x}\,dx$ are proven not elementary for a letter $a \ne 0$);
$s = 1 + t^2$ is special because $Ds = 2u't\,s$. The part of the integrand whose denominator is coprime to $s$ goes through Hermite reduction and the residue test as above.
A pole of order $m$ at $s$ with numerator $a_0 + a_1 t$ can only come from $D(b/s^m)$ with $b = b_0 + b_1 t$ (a logarithm has no pole at $s$), and modulo $s$ this means
that $c = b_0 + i b_1$ solves $c' - 2mi\,u'c = a_0 + i a_1$ in $\mathbb{Q}(i)(x)$. The denominator of $c$ divides $\gcd(e, e')$ ($e$ = denominator of the right-hand side) and the degree of the numerator is
fixed by the leading term, so a linear system decides it; no solution proves non-elementarity ($\int\frac{dx}{x(1 + \tan^2 x)} = \int\frac{\cos^2 x}{x}dx$). Powers $t^n$ with $n \ge 2$ are lowered by
subtracting $D\big(\frac{p_n}{(n-1)u'}t^{n-1}\big)$; what is left is $p_0 + p_1 t$, where $p_1 t$ is a logarithm exactly when $p_1/(2u')$ is a constant $c$ (then $c\ln(1 + \tan^2 u) = -2c\ln\cos u$), and
$p_0$ must be integrable over $K$. So $\int\tan x\,dx = -\ln\cos x$, $\int\tan^2 x\,dx = \tan x - x$, $\int x(1 + \tan^2 x)dx = x\tan x + \ln\cos x$, and $\int x\tan x\,dx$, $\int\frac{\tan x}{x}dx$ are not elementary.
Over $K = \mathbb{Q}(x)(\theta)$ the equation for the special poles splits by powers of $\theta$: for $\theta = e^g$ the coefficient of $\theta^k$ solves $c_k' + (kg' - 2mi\,u')c_k = a_k$ in $\mathbb{Q}(i)(x)$ (a Laurent solution is forced, since a denominator of $c$ would
give $c' - 2mi\,u'c$ a pole one order higher than that of $c$), for $\theta = \ln g$ the coefficients are found from the top down with $c_k' - 2mi\,u'c_k = a_k - (k+1)c_{k+1}\theta'$. So $\int e^x(1 + \tan^2 x)\,dx + \int e^x\tan x\,dx = e^x\tan x$ and
$\int\big(\ln x\,(1 + \tan^2 x) + \frac{\tan x}{x}\big)dx = \ln x\tan x$ are elementary, $\int e^x\cos^2 x\,dx$ is elementary, while $\int e^x\tan x\,dx$, $\int\ln x\tan x\,dx$, $\int\ln x\,(1 + \tan^2 x)\,dx$ and $\int\frac{\ln x}{1 + \tan^2 x}dx$ are not.
The tangent must be the last extension and stand above at most one exponential or logarithm; with two or more such monomials the result stays `Undecided`.

*Symbolic parameters.* Letters other than the integration variable ($a$, $b$, $k$, ...) belong to the constant field, which is then
$\mathbb{Q}(a, b, \dots)$ instead of $\mathbb{Q}$: $K = \mathbb{Q}(a, b, \dots)(x, t_2, \dots, t_n)$ with $Da = 0$. Constants are exact reduced fractions of
multivariate polynomials (the gcd is cancelled, the denominator is monic), so every test for zero, for a constant coefficient and for a
solvable linear system is exact. The residue polynomial $R(z)$ may then have coefficients in $\mathbb{Q}(a, \dots)$; its roots are used when it has
degree 1 or a degree 2 with a square discriminant, as in $\int\frac{dx}{x^2 - a^2} = \frac{1}{2a}\ln|x - a| - \frac{1}{2a}\ln|x + a|$.
The answer is the **generic** one: it holds for all parameter values off a finite set of exceptional values (such as $a = 0$ in $\int x e^{ax}dx$, which are not distinguished). A parameter is assumed to be algebraically independent of $x$ and
of the generators; $\int e^{ax^2}dx$ is non-elementary for $a \ne 0$. A quadratic residue polynomial whose discriminant is
minus a perfect square in $\mathbb{Q}(a, \dots)$ gives conjugate residues $u \pm iv$ and the real arctangent form, as in $\int\frac{dx}{x^2 + a^2} = \frac{1}{a}\arctan\frac{x}{a}$
(valid for either sign of $a$), also for $\int\frac{e^x\,dx}{e^{2x} + a^2}$. A parameter whose sign is declared with `Assumptions.That(a > 0)` (or `a < 0`) is replaced by $\pm q^2$ with
$q = \sqrt{\pm a}$, so $\int\frac{dx}{x^2 + a}$ gives $\frac{1}{\sqrt a}\arctan\frac{x}{\sqrt a}$ for $a > 0$ and logarithms with $\sqrt{-a}$ for $a < 0$. Residues that need a square root of a parameter expression of undecided sign (no declared sign) (see the next paragraph for residue polynomials of degree $\ge 3$) stay `Undecided`, as do powers $x^a$ with a letter exponent (the exponent $-1$ gives a logarithm).
A residue polynomial of degree $\ge 3$ over $\mathbb{Q}(a, \dots)$ for a rational function of $x$ gives a sum over the roots of the square-free denominator $d$ (checked by $\gcd(d, d') = 1$ over $\mathbb{Q}(a, \dots)$): $\int\frac{dx}{x^3 + a} = \sum_{\alpha^3 + a = 0}\frac{\ln(x - \alpha)}{3\alpha^2}$ and $\int\frac{x\,dx}{x^3 + x + a} = \sum_{\alpha^3 + \alpha + a = 0}\frac{\alpha\ln(x - \alpha)}{3\alpha^2 + 1}$, a `RootSumExpression` whose polynomial has letter coefficients (numerical values substitute the letters, then find the roots).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#RischAlgorithm)]

Four more engines exist; they differ in coverage and in what they return when no rule applies:

| Type | Idea | No rule applies |
|---|---|---|
| <xref:AxiomSharp.Calculus.SymbolicIntegration> (`Integrate(this Expression, string)`) | the rule engine above | `integral(f, x)` marker |
| <xref:AxiomSharp.Calculus.IntegralRules> | pattern rules for products, rational, root and exp-trig integrals | `null` |
| <xref:AxiomSharp.Calculus.IntegralTables> (`LookupIntegral`) | prioritised pattern list modelled on classical integral tables | `IntegralResult` with `Integral == null`, `IsExact == false` |
| <xref:AxiomSharp.Calculus.TransformationRules> | new integrand and substitution for the trigonometric, hyperbolic, Weierstrass and Euler substitutions; completing the square | n/a |

`IntegralTables` implements, among others, the linear-argument formula

$$
\int \sin(ax)\,dx = -\frac{\cos(ax)}{a}, \qquad \int e^{ax}dx = \frac{e^{ax}}{a},
$$

the product-to-sum cases $\int\sin(ax)\cos(bx)\,dx$, and the product forms handled by `IntegralRules`:

$$
\int x\,e^{x}dx = (x-1)e^{x}, \qquad
\int x\sin x\,dx = \sin x - x\cos x, \qquad
\int \frac{dx}{x^{2}+a^{2}} = \frac{1}{a}\arctan\frac{x}{a}.
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#IntegralTableLookup)]

Integration by parts and substitution are available as `Integration.IntegrateByParts`
and `IntegrateBySubstitution`:

$$
\int u\,dv = uv - \int v\,du, \qquad \int f(g(x))\,g'(x)\,dx = \int f(u)\,du
$$

Both evaluate the remaining integral with the engine where possible. `SpecialFunctionIntegrals` collects integrals that lead to
special functions (error function, Fresnel integrals, elliptic integrals, Gaussian and Bessel moments).
Its table of definite integrals gives exact values:

$$
\Gamma(s) = \int_0^\infty x^{s-1}e^{-x}\,dx, \quad \Gamma(n + \tfrac12) = \frac{(2n)!}{4^n n!}\sqrt\pi, \qquad
B(a, b) = \int_0^1 x^{a-1}(1-x)^{b-1}\,dx = \frac{\Gamma(a)\Gamma(b)}{\Gamma(a+b)},
$$

$$
\int_0^\infty x^{n}e^{-ax^2}\,dx = \frac{\Gamma(\frac{n+1}{2})}{2a^{(n+1)/2}}, \qquad
\int_0^{\pi/2}\sin^m x\,dx = \frac{(m-1)!!}{m!!}\cdot\begin{cases}\frac\pi2 & m \text{ even}\\ 1 & m \text{ odd}\end{cases},
$$

the Dirichlet integral $\int_0^\infty \frac{\sin ax}{x}\,dx = \frac\pi2\operatorname{sgn}a$, the complete Fresnel integrals
$\sqrt{\pi/8}$, and the Bessel antiderivatives $\int x^n J_{n-1}\,dx = x^n J_n$, $\int x^{-n}J_{n+1}\,dx = -x^{-n}J_n$
(from $(x^nJ_n)' = x^nJ_{n-1}$). The tests check every entry against quadrature, exact integration or differentiation.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#SpecialFunctionIntegralTable)]

#### Algebraic integrands of genus 0

$R(x, \sqrt{ax^2+bx+c})$ and $R\bigl(x, \sqrt[n]{\tfrac{ax+b}{cx+d}}\bigr)$ with a rational $R$ live on rational curves, so the integral is always elementary.
`RischIntegration.Integrate` tries, before it gives up on an integrand with roots: the substitutions and the exact reduction over the square root of the quadratic, with the Risch
algorithm solving the transformed rational integral; then the Euler substitution through a rational point of the conic ($y = t - \alpha x$ for $a = \alpha^2$, $y = tx + \gamma$ for $c = \gamma^2$,
$y = t(x - r)$ for a rational root $r$; $b$ and $c$ may be letters in the first case); then the rule engine. Every result is checked by differentiation at three or more rational points of the
real domain. Examples decided this way: $\int\frac{dx}{x\sqrt{x^2+1}}$, $\int\sqrt{x^2+2x+3}\,dx$, $\int\frac{dx}{x+\sqrt{x^2+1}}$, $\int\frac{x\,dx}{x+\sqrt{1-x^2}}$ (the logarithm needs $\sqrt2$),
$\int\sqrt{\frac{x+1}{x-1}}\,dx$, $\int\sqrt[3]{\frac{x+1}{x-1}}\,dx$, $\int\frac{\sqrt x}{1+\sqrt[3]x}\,dx$ and, with $a > 0$ declared, $\int\frac{dx}{x\sqrt{x^2+a}}$. The method for
curves of genus 1 and higher is described in [Integrating algebraic functions](../articles/algebraic-integration.md).

#### Hyperelliptic integrands of genus 2

$\frac{A(x) + B(x)\,y}{D(x)}$ on $y^2 = P(x)$ with a square-free $P$ of degree 5 or 6 is reduced on the curve: the rational part goes to the transcendental algorithm, poles at branch points and higher-order poles are removed by derivatives of $S\,y/G^k$ (Hermite reduction), and the polynomial part is lowered to degree $\le \deg P - 2$ by $\frac{d}{dx}(x^m y)$. The result is
exact (the antiderivative, checked by differentiation) when nothing is left. A non-zero remainder $N\,dx/y$ without finite poles and without residue at infinity (always for odd degree, and for even degree when the series coefficient vanishes) is a differential of the first or second kind that is not exact, so the integral is not elementary: $\int\frac{dx}{\sqrt{x^5+1}}$, $\int\frac{x^3\,dx}{\sqrt{x^6+1}}$, $\int\sqrt{x^5+1}\,dx$. $\int\frac{5x^4\,dx}{2\sqrt{x^5+1}} = \sqrt{x^5+1}$ is exact. Simple poles at rational points $(x_0, \pm y_0)$ (third kind) and non-zero residues at the two points at infinity of a sextic with square leading coefficient are decided by the torsion criterion: the integral is elementary exactly when a multiple $mD$ of the residue divisor is the divisor of a function $u$ and the remainder equals $\frac{c}{m}\frac{du}{u}$. The order of the class is bounded by the gcd of the orders of the Jacobian over up to 12 finite fields (point counts over $\mathbb F_p$ and $\mathbb F_{p^2}$), and $u = \frac{a + b\,y}{Q}$ is found by linear algebra (Riemann-Roch). $\int\frac{dx}{x\sqrt{x^5+1}} = \frac15\ln\left|\frac{y-1}{y+1}\right|$ (order 5), $\int\frac{(3x^2+1)\,dx}{\sqrt{x^6+2x^4+x^2-1}} = \ln\left|x^3 + x + y\right|$ (Pell unit) are elementary; $\int\frac{dx}{x\sqrt{x^5+x+1}}$ and $\int\frac{x^2\,dx}{\sqrt{x^6+x+1}}$ are not (no torsion). Poles over irrational points (such as $\int\frac{dx}{(x-2)\sqrt{x^5+1}}$, $P(2) = 33$), a non-square leading coefficient with residue at infinity and searches beyond 60 unknowns stay `Undecided`. The proof and the limits are in the XML comment of `HyperellipticReduction`; the method in [Integrating algebraic functions](../articles/algebraic-integration.md).

#### Elliptic integrals in Legendre form

Integrands that the Risch algorithm proves non-elementary (or cannot decide) are tried against the standard elliptic forms. With the incomplete integrals

$$
F(\varphi, k) = \int_0^{\varphi}\frac{d\theta}{\sqrt{1 - k^2\sin^2\theta}}, \qquad
E(\varphi, k) = \int_0^{\varphi}\sqrt{1 - k^2\sin^2\theta}\,d\theta
$$

(modulus $k$ as in `elliptick`, not the parameter $m = k^2$) the antiderivatives are

$$
\int\frac{dg}{\sqrt{1 - k^2\sin^2 g}} = F(g, k), \qquad
\int\frac{dx}{\sqrt{(1 - x^2)(1 - k^2x^2)}} = F(\arcsin x, k), \qquad
\int\frac{\sqrt{1 - k^2x^2}}{\sqrt{1 - x^2}}\,dx = E(\arcsin x, k)
$$

for a linear $g$ and a rational or letter $k$. A quartic $c_4x^4 + c_2x^2 + c_0$ with rational roots in $x^2$ is scaled to the first by $x = pt$
($\int\frac{dx}{\sqrt{(4 - x^2)(9 - x^2)}} = \frac13F(\arcsin\frac x2, \frac23)$); a negative $K = -m$ in $(1 - t^2)(1 - Kt^2)$ goes through the imaginary-modulus
transformation, so $\int\frac{dx}{\sqrt{1 - x^4}} = \frac{1}{\sqrt2}F\left(\arcsin\frac{\sqrt2\,x}{\sqrt{1 + x^2}}, \frac{1}{\sqrt2}\right)$.
A cosine amplitude goes through $\cos g = \sin(\frac\pi2 - g)$, so $\int\frac{dx}{\sqrt{1 - k^2\cos^2 x}} = -F(\frac\pi2 - x, k)$; a constant term may be a positive letter,
$\int\frac{dx}{\sqrt{a - b\sin^2x}} = \frac{1}{\sqrt a}F\left(x, \sqrt{b/a}\right)$. A scaled quartic with letters is recognized as a product of two factors, e.g.
$\int\frac{dx}{\sqrt{(a^2 - x^2)(b^2 - x^2)}} = \frac1aF\left(\arcsin\frac xb, \frac ba\right)$ for $0 \lt b \lt a$ (decided by an ambient assumption such as `a > b`;
without one, the letter that sorts later is taken as the smaller). Letters are positive and are verified with sample values inside the domain ($\frac13$, $\frac14$, ...), not outside $|k| \lt 1$.
All arguments are typeset in LaTeX, Typst, MathML and `ToString`: `EllipticF(x, k)` prints as $F(x, k)$, `EllipticE` as $E(x, k)$ (one argument: $E(k)$), `EllipticK(k)` as $K(k)$ and `EllipticPi(n, x, k)` as $\Pi(n; x, k)$ with a semicolon after the characteristic; any other multi-argument function prints as `\operatorname{name}(a, b, c)`.

`EllipticF` and `EllipticE` differentiate in the amplitude to the integrand, in the modulus to $F_k = \frac{E}{k(1-k^2)} - \frac{F}{k} - \frac{k\sin\varphi\cos\varphi}{(1-k^2)\sqrt{1-k^2\sin^2\varphi}}$ and $E_k = (E - F)/k$ (the complete $K$, $E$ likewise: $K' = \frac{E}{k(1-k^2)} - \frac Kk$, $E' = (E - K)/k$), and evaluate numerically (Carlson's duplication, periodic in $\varphi$).

The third kind is written $\Pi(n; \varphi, k)$, argument order `EllipticPi(n, phi, k)`, with the characteristic $n$ entering as $-n\sin^2\theta$ in the denominator (the same sign convention as $-k^2\sin^2\theta$ in $F$ and $E$):

$$
\Pi(n; \varphi, k) = \int_0^{\varphi}\frac{d\theta}{(1 - n\sin^2\theta)\sqrt{1 - k^2\sin^2\theta}}, \qquad \Pi(0; \varphi, k) = F(\varphi, k).
$$

A factor $1/(1 - n\sin^2 g)$ in the Legendre integrand, or $1/(1 - nx^2)$ in the algebraic form, gives
$\int\frac{dg}{(1 - n\sin^2 g)\sqrt{1 - k^2\sin^2 g}} = \Pi(n; g, k)$ and
$\int\frac{dx}{(1 - nx^2)\sqrt{(1 - x^2)(1 - k^2x^2)}} = \Pi(n; \arcsin x, k)$ (also for the scaled and letter quartics of the first kind with a positive $K$).
A pole that is linear in the sine or cosine, $\int\frac{dx}{(a + bT)\sqrt{1 - m\sin^2x}}$ with $T = \sin x$ or $\cos x$, rational
$a^2 \gt b^2$ and $0 \le m \lt 1$, is split by $\frac{1}{a + bT} = \frac{a - bT}{a^2 - b^2T^2}$ into a third-kind integral
($n = b^2/a^2$ for the sine, $-b^2/(a^2 - b^2)$ for the cosine) and an elementary arctangent or logarithm in
$\cos x$ or $\sin x$ divided by $\sqrt{1 - m\sin^2x}$. The result holds on the whole real line.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#EllipticSinePole)]

`EllipticPi` evaluates through Carlson's $R_F$ and $R_J$ and differentiates in all three arguments (amplitude, $n$ and $k$, in terms of $F$, $E$ and $\Pi$; the chain rule applies to every argument). The integrand must stay finite on the path ($n\sin^2\theta \lt 1$; principal values are not computed), and beyond one half period $n \lt 1$ and $|k| \lt 1$ are required.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#EllipticIntegrals)]

##### Cubics and quartics at their roots

$\int R(x)\,P^{h/2}\,dx$ with a squarefree cubic or quartic $P$ with rational coefficients, odd $|h| \le 5$ (such as $R/\sqrt P$, $R\sqrt P$ or $R/P^{3/2}$) and a rational function
$R$ whose denominator splits into linear factors over $\mathbb{Q}$ is brought to Legendre form. A reduction modulo derivatives leaves a polynomial of low degree and simple poles:
$(x^m\sqrt P)'$ lowers the degree, and with $P = \sum_j b_j(x - p)^j$ the derivative $\bigl(\sqrt P\,(x - p)^{-m}\bigr)' = \sum_j b_j\bigl(\tfrac j2 - m\bigr)(x - p)^{j - m - 1}/\sqrt P$
lowers the order of a pole (at a root of $P$ even a simple pole disappears). What remains is integrated by a substitution that sends roots of $P$ to
the ends of the amplitude. The formulas below are for $(A + Bx)/\sqrt P$; the other numerators and the poles give $F$, $E$, $\Pi$, logarithms, arctangents and $\sqrt P$ times a rational function. Write $\sigma$ for the sign of the leading coefficient $a$.

**Three rational roots.** Order them as $e_1, e_2, e_3$, descending for $a \gt 0$ and ascending for $a \lt 0$, and set $h = a(e_1 - e_3) \gt 0$, $k^2 = \frac{e_2 - e_3}{e_1 - e_3}$.

* Unbounded interval, beyond $e_1$: $\sin^2\varphi = \frac{e_1 - e_3}{x - e_3}$ and
  $\int\frac{A + Bx}{\sqrt P}\,dx = -\frac{2\sigma}{\sqrt h}\bigl[(A + Be_1)F(\varphi, k) - B(e_1 - e_3)E(\varphi, k)\bigr] + \frac{2B\sqrt P}{a(x - e_3)}$.
* Bounded interval, between $e_3$ and $e_2$: $\sin^2\varphi = \frac{x - e_3}{e_2 - e_3}$ and
  $\int\frac{A + Bx}{\sqrt P}\,dx = \frac{2\sigma}{\sqrt h}\bigl[(A + Be_1)F(\varphi, k) - B(e_1 - e_3)E(\varphi, k)\bigr]$.

**Four rational roots.** First $B = 0$. For a cyclic order $(e_1, e_2, e_3, e_4)$ of the roots, $\sin^2\varphi = \frac{(e_2 - e_4)(x - e_1)}{(e_1 - e_4)(x - e_2)}$,
$k^2 = \frac{(e_2 - e_3)(e_1 - e_4)}{(e_1 - e_3)(e_2 - e_4)}$ and $\int\frac{A}{\sqrt P}\,dx = \frac{2A}{\sqrt{a(e_1 - e_3)(e_2 - e_4)}}F(\varphi, k)$.
With the roots $r_1 \gt r_2 \gt r_3 \gt r_4$:

| $a$ | interval | $(e_1, e_2, e_3, e_4)$ |
| --- | --- | --- |
| $\gt 0$ | $x \gt r_1$ or $x \lt r_4$ (default) | $(r_1, r_2, r_3, r_4)$ |
| $\gt 0$ | $(r_3, r_2)$ | $(r_3, r_4, r_1, r_2)$ |
| $\lt 0$ | $(r_2, r_1)$ (default) | $(r_2, r_3, r_4, r_1)$ |
| $\lt 0$ | $(r_4, r_3)$ | $(r_4, r_1, r_2, r_3)$ |

**Third kind: $B \ne 0$ or a pole, four rational roots** (with three rational roots a pole gives $\Pi$ in the same way). With the same substitution $x = e_2 + \frac{e_1 - e_2}{1 - n\sin^2\varphi}$, $n = \frac{e_1 - e_4}{e_2 - e_4}$, so with
$c = \frac{2}{\sqrt{a(e_1 - e_3)(e_2 - e_4)}}$

$$\int\frac{A + Bx}{\sqrt P}\,dx = c\bigl[(A + Be_2)F(\varphi, k) + B(e_1 - e_2)\,\Pi(n; \varphi, k)\bigr].$$

For a rational $p$ with $P(p) \ne 0$ write $N = A + Bp$ and $m = n\frac{e_2 - p}{e_1 - p}$; then

$$\int\frac{A + Bx}{(x - p)\sqrt P}\,dx = c\Bigl[\Bigl(B + \frac{N}{e_2 - p}\Bigr)F(\varphi, k) - \frac{N(e_1 - e_2)}{(e_1 - p)(e_2 - p)}\,\Pi(m; \varphi, k)\Bigr].$$

$\Pi$ is used only where its characteristic times $\sin^2\varphi$ is below $1$. Where one formula would pass such a point (infinity for $B \ne 0$ and $a \gt 0$, or the pole $p$),
the other side has its own form, built from the far end with the roots in reverse order $(e_4, e_3, e_2, e_1)$ and $-c$; $k$ is the same.

* $B \ne 0$, no pole: the integrand behaves like $1/x$ at infinity, so integrals up to $\pm\infty$ are reported as divergent.
* A pole in the range of integration (or at one of its ends): divergent; no principal value is taken.
* A pole elsewhere: the integral up to infinity converges and is evaluated.
* If the integrand has an elementary antiderivative (such as $x/\sqrt P$ for an even $P$, or a pseudo-elliptic integrand), that one is returned instead (for definite integrals only tried
  for cubics and for quartics with four rational roots, with simple poles).

**One rational root $r$ and a complex pair**, $P = a(x - r)(x^2 + bx + c)$ (formula for $B = 0$): with $s = \sqrt{r^2 + br + c}$, $d = \sigma(x - r)$, $\cos\varphi = \frac{s - d}{s + d}$ and
$k^2 = \frac12 - \frac{\sigma(2r + b)}{4s}$, one has $\int\frac{A}{\sqrt P}\,dx = \frac{\sigma A}{\sqrt{|a|s}}F(\varphi, k)$ for all $d \gt 0$.

**Two rational roots and a complex pair** (formula for $B = 0$), $P = a(x - r_1)(x - r_2)q(x)$ with $r_1 \gt r_2$ and $q = x^2 + bx + c$: put $\alpha = \sqrt{q(r_1)}$, $\beta = \sqrt{q(r_2)}$,
$M = r_1r_2 + \frac b2(r_1 + r_2) + c$ and
$\cos\varphi = \frac{\alpha(x - r_2) - \sigma\beta(x - r_1)}{\alpha(x - r_2) + \sigma\beta(x - r_1)}$. Then $\int\frac{A}{\sqrt P}\,dx = \frac{\sigma A}{\sqrt{|a|\alpha\beta}}F(\varphi, k)$ with
$k^2 = \frac12 + \frac{\sigma M}{2\alpha\beta}$, one formula for all of $P \gt 0$ (for $a \gt 0$ both outer pieces, with the same value at $\pm\infty$).

**Two complex pairs** (formulas for $B = 0$; $a \gt 0$, so $P \gt 0$ on the whole line). Each form is continuous for every real $x$, so definite integrals need no splitting.

* $P = a(x^4 + ex^2 + r^2)$ with $|e| \lt 2r$: $x = \sqrt r\tan\frac\varphi2$ gives $\int\frac{A}{\sqrt P}\,dx = \frac{A}{2\sqrt{ar}}F\bigl(2\arctan\tfrac{x}{\sqrt r}, k\bigr)$,
  $k^2 = \frac12 - \frac{e}{4r}$. For example $\int_0^\infty\frac{dx}{\sqrt{x^4 + 1}} = K\bigl(\tfrac{1}{\sqrt2}\bigr)$.
* $P = a(x^2 + b_1x + c_1)(x^2 + b_2x + c_2)$ with rational factors (or $P = a(x^2 + s_1)(x^2 + s_2)$ with irrational $s_i \gt 0$) and $b_1 = b_2 = b$: with $t = x + \frac b2$ the factors are
  $t^2 + q^2$ and $t^2 + p^2$, $q \lt p$, and $\int\frac{A}{\sqrt P}\,dx = \frac{A}{p\sqrt a}F\bigl(\arctan\tfrac tq, k\bigr)$, $k^2 = 1 - \frac{q^2}{p^2}$.
* $b_1 \gt b_2$: take the real roots $\alpha \lt \beta$ of $(b_1 - b_2)z^2 + 2(c_1 - c_2)z + b_2c_1 - b_1c_2$. The substitution $x = \frac{\alpha + \beta t}{1 + t}$ turns the factors into
  $q_i(\beta)(t^2 + \mu_i)$, $\mu_i = \frac{q_i(\alpha)}{q_i(\beta)}$, $\mu_1 \lt \mu_2$. With $q = \sqrt{\mu_1}$ the amplitude
  $\varphi = \arctan q + \arctan\frac{x(1 + q^2) - \alpha - q^2\beta}{q(\beta - \alpha)}$ is continuous in $x$ (it has no jump at $x = \beta$, where $t$ has its pole), and
  $\int\frac{A}{\sqrt P}\,dx = \frac{A(\beta - \alpha)}{\sqrt{\mu_2\,a\,q_1(\beta)q_2(\beta)}}F(\varphi, k)$, $k^2 = 1 - \frac{\mu_1}{\mu_2}$. Over the whole line the integral is this factor times $2K(k)$.

**Numerators and poles with complex roots.** With one or two rational roots, $x$ and $1/(x - p)$ are Möbius functions of $\cos\varphi$, so they give $F$, $E$ or $\Pi$ plus a logarithm or an
arctangent. With two complex pairs the substitution $t = q\tan\varphi$ does the same, and every form stays continuous on each interval between the poles. For $a(x^4 + ex^2 + r^2)$ with
$|e| \lt 2r$ only polynomial numerators are reduced, not poles.

**Validity.** $P \gt 0$ on up to two intervals (up to three pieces for a quartic), and one formula does not serve all of them. `Integrate` returns the form of the unbounded
interval (for a cubic beyond $e_1$; for a quartic with $a \lt 0$ the interval $(r_2, r_1)$), names the interval in the worked steps, and its amplitude is not real on the
other bounded interval, so evaluating there fails instead of giving a wrong number. With a third kind the returned form may hold on a part of that interval only (for $B \ne 0$
and $a \gt 0$ beyond $r_1$; with a pole up to the pole), and beyond that part evaluating fails too. The forms with complex roots cover every point where $P \gt 0$. Definite integrals (`DefiniteIntegral`, `ImproperIntegrals.Evaluate`) with rational or
infinite bounds take the form of the interval that contains the bounds; the ends may be roots of $P$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#EllipticIntegralsAtRoots)]

### Numerical integration

<xref:AxiomSharp.Calculus.NumericalIntegration> works on `Rational` bounds and returns a
<xref:AxiomSharp.Calculus.CalculusIntegrationResult> (value, error estimate, evaluations, method name,
convergence flag). With $h=(b-a)/n$:

$$
T_n = h\Bigl(\tfrac12 f_0 + f_1 + \dots + f_{n-1} + \tfrac12 f_n\Bigr), \qquad
S_n = \frac{h}{3}\bigl(f_0 + 4f_1 + 2f_2 + \dots + 4f_{n-1} + f_n\bigr)
$$

The trapezoidal error is $-\frac{(b-a)h^{2}}{12}f''(\xi)$, Simpson's rule is exact for polynomials up to
degree three. Further methods: adaptive trapezoid and Simpson, Gauss-Legendre with any number $n$ of nodes (roots of $P_n$ by Newton's method, weights $\frac{2}{(1-t_i^2)P_n'(t_i)^2}$, error estimate $|G_{n+1}-G_n|$)
(`GaussianQuadrature`), Romberg extrapolation, Monte Carlo with a fixed seed and improper integrals
(<xref:AxiomSharp.Calculus.ImproperIntegrals>: infinite limits and endpoint singularities).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#NumericalQuadrature)]

<xref:AxiomSharp.Calculus.IntegralApplications> builds on these rules for areas, volumes of revolution
($V=\pi\int f^{2}dx$), arc lengths $s=\int\sqrt{1+f'^{2}}\,dx$, surface areas, centroids, moments of inertia,
work and economic surpluses.

### Improper integrals

<xref:AxiomSharp.Calculus.ImproperIntegrals>`.Evaluate` decides convergence rigorously. The interval is split at the
points where the integrand is undefined; at every critical end point (an infinite bound or a singularity) the
antiderivative $F$ is used if the engine finds one,

$$
\int_a^\infty f\,dx = \lim_{b\to\infty} F(b) - F(a), \qquad \int_a^b f\,dx = F(b) - \lim_{\varepsilon\to 0^+} F(a + \varepsilon),
$$

with the limits from the algebra of limits (an infinite or oscillating limit means divergence). Without an antiderivative
the integrand is compared with $p$-integrals: with $s \to \infty$ standing for $x \to \infty$ or for $x = a + 1/s$,

$$
|f| \sim c\,x^{-p}: \int^\infty \text{ converges} \iff p \gt 1, \qquad |f| \sim c\,(x-a)^{-p}: \int_a \text{ converges} \iff p \lt 1,
$$

or $s^{p}|f| \to L \lt \infty$ for some $p \gt 1$ (comparison test), and $s f \not\to 0$ proves divergence. Logarithmic
factors count as well: $|f| \sim c\,s^{-p}(\ln s)^k$ converges for $p \gt 1$, and for $p = 1$ exactly when $k \lt -1$. The value of
such a convergent piece is computed to about 15 digits by the double-exponential rules of `Quadrature` (below); the result
then has `IsExact = false`. If the step sizes do not agree, or cancellation between the pieces leaves too few digits, the
result is `Convergent` with `Value = null`: no unverified number is reported (a narrow peak far out, as in
$\frac{\ln(2+x)}{(x-1000)^2+1}$). Terms that cancel down to the noise of 40 digits, as for an odd integrand, give $0$. `TestConvergence` uses this decision. Over $(0, \infty)$ an integrand with
$f(1/x)\,x^{-2} = -f(x)$ gives exactly $0$, since $x = 1/u$ turns the integral into its own negative.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#ImproperIntegrals)]

**More digits.** The overload `Evaluate(f, x, a, b, digits)` returns the value with `digits` digits (up to 500): an exact result is
evaluated, a convergent integral without closed form is computed by `ImproperIntegrals.Quadrature`, which is also available on its
own (it splits at the rational singular points but proves no convergence). It uses double-exponential quadrature in `Rational`
arithmetic: with $u = \frac\pi2\sinh t$, $x = a + \frac{b-a}{1+e^{-2u}}$ on a finite interval (tanh-sinh), $x = a + e^{u}$ or
$x = b - e^{u}$ with one infinite end (exp-sinh) and $x = \sinh u$ on the whole line (sinh-sinh). The step in $t$ is halved until
two successive sums agree. This agreement is an **estimate, not a proof**: a narrow peak or a feature far from the origin can be
missed by all levels. The method throws `ArithmeticException` instead of returning a number when the terms do not die out towards
an end (divergence, or a slowly decaying tail or oscillation of another form), when the levels do not agree or when all samples vanish.
The digits are decimal places, relative to the size of values below about $10^{-5}$.

**Slowly decaying oscillations.** An infinite piece $h(x)\sin(ax+b)$ or $h(x)\cos(ax+b)$ with rational $a, b$ is computed separately
when the [Dirichlet test](#improper-integrals) applies, that is $h$ is eventually monotone and tends to $0$; so $\sin x$ or
$\frac{x\sin x}{x+1}$ are still refused. Tanh-sinh quadrature over half periods reaches a zero $Z$ of the oscillating factor beyond
all roots of the polynomials in $h$ (features far out, as in $\frac{\sin x}{(x-1000)^2+1}$, are resolved this way; at most
$\min(2048, 50\,000/\max(25, d))$ half periods for $d$ digits, but always 64), and the Ooura-Mori formula computes the rest, $\int_0^\infty h(Z+y)\sin(ay)\,dy$: with
$M = \pi/\tau$ and the step $\tau$,

$$
ay = M\phi(t), \qquad \phi(t) = \frac{t}{1-e^{-u}}, \qquad u = 2t + \alpha(1-e^{-t}) + \beta(e^{t}-1),
$$

so that the sample points approach the zeros $n\pi$ double exponentially.

The roots are bounded by Fujiwara's bound; where that exceeds 100 it is sharpened by applying it to the polynomial whose roots
are the eighth powers (Graeffe's root squaring). The nodes of the double-exponential rules do not depend on the interval and
are shared by the half periods, and a half period is only computed to the accuracy that counts in the sum of those before it,
so that a thousand half periods take some seconds. The values $\int_0^\infty\frac{\sin x}{x}\,dx = \frac\pi2$,
$\int_0^\infty\frac{\cos x}{x^2+1}\,dx = \frac{\pi}{2e}$ and $\int_0^\infty\frac{\sin x}{\sqrt x}\,dx = \sqrt{\pi/2}$ are obtained
this way to the requested digits. A phase $ax^n + b$ is made linear first: beyond $x = 1$ (or the lower bound, if larger)
$u = x^n$ turns $h(x)\sin(ax^n+b)\,dx$ into $h(u^{1/n})\frac{u^{1/n-1}}{n}\sin(au+b)\,du$, so that for example
$\int_0^\infty\sin x^2\,dx = \sqrt{\pi/8}$. A quadratic phase with a linear term is brought to this form by completing the
square,

$$
ax^2+bx+c = a\,t^2 + c - \frac{b^2}{4a}, \qquad t = x + \frac{b}{2a},
$$

so that $\sin(x^2+x)$ and $\cos(x^2-3x+1)$ are computed, too. It is refused when the shift leaves more than about 64 half
periods of $at^2$ to the left of $0$.

A phase $p$ of degree three or more with further terms is inverted beyond a point $c$ (or the lower bound, if larger) that lies
above the moduli of all roots of $p'$, so that $p$ is increasing and convex there (for a falling $p$, apply this to $-p$). With
$q(x) = p(x) - p(0)$ and $u = q(x)$,

$$
\int_c^\infty g(x)\sin p(x)\,dx = \int_{q(c)}^\infty \frac{g(x(u))}{p'(x(u))}\sin\bigl(u + p(0)\bigr)\,du,
$$

where $x(u)$ is computed to the working precision by Newton's method; the part before $c$ goes to the finite rule. This gives
$\int_0^\infty\sin(x^3+x)\,dx$. It is refused when the phase runs through more than about 32 periods before $c$, and features of
$g$ far out are reached only while their image under $q$ stays within the limit on half periods.

**Sums, products and powers of sines and cosines.** Several oscillating factors or terms with polynomial phases, such as
$\sin x\sin 2x$, $\sin^3 x$, $\sin x\cos x^2$ or $(1-\cos x)/x^2$, are rewritten into single oscillations plus a part $g_0$ without oscillation:

$$
\sin p\,\sin q = \tfrac{\cos(p-q) - \cos(p+q)}{2}, \quad \cos p\,\cos q = \tfrac{\cos(p-q) + \cos(p+q)}{2}, \quad
\sin p\,\cos q = \tfrac{\sin(p+q) + \sin(p-q)}{2}.
$$

Natural powers up to $16$ and at most $32$ terms are accepted, and terms with the same phase are combined. The integrand is
integrated as a whole from the finite end up to a point $c$ beyond the singular points of all terms (so that
$\frac{\sin^2 x}{x^2}$ is not split at $0$), and beyond $c$ term by term. That is only done when **every** term converges
on $[c, \infty)$ on its own: an oscillating one by the Dirichlet test or a comparison, $g_0$ by a comparison. So
$\int_0^\infty\frac{\sin^2 x}{1+x^2}\,dx = \frac\pi4(1 - e^{-2})$ and $\int_0^\infty\frac{\sin^3 x}{x}\,dx = \frac\pi4$ are computed, while
$\frac{\sin^2 x}{x}$ is refused, since $\frac1{2x}$ diverges. If exactly one term diverges and all others converge, `Evaluate`
reports divergence ($\frac{\sin^2 x}{x}$, $\frac{1+\sin x}{x}$); several divergent terms could cancel, so then nothing is
concluded. Cancellation between the terms is compensated by further places.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#ImproperIntegralQuadrature)]

**Bounds with letters.** `EvaluateBetween` takes the bounds as expressions (`null` for $\mp\infty$). The interval must be proven
non-empty ($b - a \gt 0$ from domains or assumptions), the integrand and an antiderivative $F$ continuous inside it; at a bound $c$ with
letters the one-sided limit is $\lim_{t \to 0^+} F(c \pm t)$. A bound of unknown sign leaves $\int_c^\infty x^{-2}\,dx$ undecided,
since the pole at $0$ may lie inside.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#ImproperIntegralsWithLetterBounds)]

**Oscillating integrands (Dirichlet test).** When no comparison decides at an infinite end, the integrand is written as
$g_0(x)\sin p(x)$ or $g_0(x)\cos p(x)$ with a polynomial phase $p$ (rational coefficients, degree $\ge 1$). Beyond the largest
root of $p'$ the substitution $u = p(x)$ is monotone and gives $\int g_0\sin p\,dx = \int h\,\sin u\,du$ with $h = g_0/p'$. $h$ is
eventually monotone when its derivative has a non-vanishing leading term or is built from factors of known eventual sign
(polynomials, $\ln$ of a growing argument, $e^{(\cdot)}$, roots). In a sum of powers and logarithms with different signs the
term $s^{p}(\ln s)^{q}$ with the lexicographically largest $(p, q)$ decides, as in $(1-\ln s)/s^{2}$, the derivative for
$\int_1^\infty\frac{\ln x\,\sin x}{x}\,dx$; if the leading terms cancel, nothing is concluded. Since $\bigl|\int_{u_0}^{U}\sin u\,du\bigr| \le 2$,

$$
h = \frac{g_0}{p'} \searrow 0 \;\Rightarrow\; \int^\infty g_0(x)\sin p(x)\,dx \text{ converges (Dirichlet test)},
$$

for example $\int^\infty\sin x^{2}\,dx$ ($h = \frac{1}{2x}$) and $\int^\infty\frac{\sin x}{\ln x}\,dx$ ($h' = -\frac{1}{x\ln^2 x} \lt 0$),
while $h \to L \ne 0$ or $|h| \to \infty$ proves divergence: between two consecutive zeros of the oscillating factor the integral
has modulus at least $2\min|h|$, which does not tend to $0$ (Cauchy criterion). The value of a convergent piece comes from the rules for slowly decaying oscillations above;
where they do not apply, `Value` is `null`; `IsExact` is `false`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#DirichletIntegral)]

### Sequences and infinite series

<xref:AxiomSharp.Calculus.Sequences> models $(a_n)$ as a function $n\mapsto a_n$ over `Rational` with factories for
arithmetic, geometric, harmonic, factorial and Fibonacci sequences, limit estimation and the ratio/root
criteria. <xref:AxiomSharp.Calculus.InfiniteSeries> defines $\sum a_n$ with the criteria

$$
\text{ratio: } \lim \left|\frac{a_{n+1}}{a_n}\right| \lt 1, \qquad
\text{root: } \lim \sqrt[n]{|a_n|} \lt 1, \qquad
\text{Leibniz: } a_n \downarrow 0 \Rightarrow \sum (-1)^{n}a_n \text{ converges}
$$

plus the integral, comparison and limit-comparison tests, Aitken/Shanks/Euler acceleration, and the exact
geometric sum

$$
\sum_{n\ge 1} a\,r^{n-1} = \frac{a}{1-r}\quad (|r|\lt 1).
$$

The criteria work on the first terms with Richardson extrapolation of the limits. When the ratio test gives
$\lim |a_{n+1}/a_n| = 1$, the Gauss (Raabe) test decides with
$R = \lim n\bigl(|a_n/a_{n+1}| - 1\bigr)$: the series converges for $R \gt 1$ and diverges for $R \lt 1$. This is
why the harmonic series $\sum 1/n$ ($R = 1$) is reported as divergent and $\sum 1/n^{2}$ ($R = 2$) as convergent.
These tests are numerical estimates, not proofs; borderline cases are reported as inconclusive.

For terms with factorials or $\Gamma$, the growth test uses the Stirling growth form
$a_n \sim K\,e^{A n \ln n + B n}\,n^{C}$ ($K > 0$, so the terms are eventually positive). The series converges
for $A < 0$, and for $A = 0$, $B < 0$; it diverges for $A > 0$, and for $A = 0$, $B > 0$. If $A = B = 0$, the comparison
with the $p$-series $\sum n^{C}$ decides: convergence for $C < -1$, divergence for $C \ge -1$. For example
$\sum \frac{(2n)!}{n^{2n}}$ has $A = 0$ and $B = 2\ln 2 - 2 < 0$ and converges, and $\sum \frac{4^n (n!)^2}{(2n)!}
\sim \sum \sqrt{\pi n}$ ($A = B = 0$, $C = \frac12$) diverges. The ratio test is tried first.

Terms whose parts diverge or nearly cancel are expanded together with exact rational coefficients, for example
$\sqrt{n+1} - \sqrt{n} - \frac{1}{2\sqrt n} = -\frac18 n^{-3/2} + \dots$ (absolutely convergent) and
$\sqrt{n+1} - \sqrt n = \frac12 n^{-1/2} + \dots$ (divergent). The step records the expansion.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#SeriesExpansion)]

<xref:AxiomSharp.Calculus.SeriesAnalysis> works with the formula for $a_n$ instead and every decision is a proof.
`Test` applies in turn the term test ($a_n \not\to 0$), the limit comparison with $p$-series
($|a_n| \sim c\,n^{-p}$ converges exactly for $p \gt 1$), the ratio and root tests, Leibniz's test and the integral test
($\sum f(n)$ and $\int^\infty f\,dx$ converge together for positive decreasing $f$, decided by the improper integrals
above). The deciding test is `Test` (`ConvergenceTest`), its readable text `Description`. Limits are taken with the algebra of limits; $(n+1)! = (n+1)\,n!$ and $c^{n+1} = c\cdot c^n$ are shifted
exactly before $a_{n+1}/a_n$ is simplified. `Sum` knows the geometric series, the arithmetic-geometric series
$\sum P(n)\,r^n$ (polynomial $P$, rational $|r| \lt 1$), $\sum r^n/n = -\ln(1 - r)$, geometric terms over linear factors (below), telescoping rational series (partial
fractions $\sum_j \frac{c_j}{n + a_j}$ with $\sum_j c_j = 0$ and integer differences $a_i - a_j$), and

$$
\sum_{n\ge0}\frac{c^{n}}{n!} = e^{c}, \qquad \sum_{n\ge1}\frac{1}{n^{2}} = \frac{\pi^{2}}{6},\ \sum_{n\ge1}\frac{1}{n^{4}} = \frac{\pi^{4}}{90}, \dots, \qquad
\sum_{n\ge1}\frac{(-1)^{n+1}}{n} = \ln 2, \qquad \sum_{n\ge0}\frac{(-1)^{n}}{2n+1} = \frac{\pi}{4},
$$

$$
\sum_{n\ge0} n^k r^n = \Bigl(r\,\frac{d}{dr}\Bigr)^{k}\frac{1}{1 - r}, \qquad
\sum_{n\ge1}\frac{(-1)^{n+1}}{n^{2l}} = \bigl(1 - 2^{1-2l}\bigr)\,\zeta(2l) \quad (l \le 4).
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#ClosedFormSeriesAndLimits)]

A limit whose `Value` is only a rounding says so: `IsExact` is `false`, and `ToExpression()` returns the exact term, or a
number marked with `≈` where there is none.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#ApproximateLimit)]

**Rational series via digamma and zeta.** Any other $\sum_{n\ge k} P(n)/Q(n)$ with $\deg Q \ge \deg P + 2$ whose denominator splits
into rational linear factors (multiple roots allowed) is summed through partial fractions
$\frac PQ = \sum_j\sum_{m=1}^{M_j} \frac{c_{j,m}}{(n - r_j)^m}$ and, with $a_j = k - r_j$,

$$
\sum_{n\ge k}\frac{1}{(n - r_j)^m} = \zeta(m, a_j)\ (m \ge 2), \qquad \sum_{n\ge k}\sum_j \frac{c_{j,1}}{n - r_j} = -\sum_j c_{j,1}\,\psi(a_j)
\quad\Bigl(\sum_j c_{j,1} = 0\Bigr),
$$

with the Hurwitz zeta function $\zeta(m, a) = \sum_{i\ge0}(a+i)^{-m}$ and the digamma function $\psi = \Gamma'/\Gamma$. The arguments are
moved into $(0, 1]$ with $\psi(x+1) = \psi(x) + \frac1x$ and $\zeta(m, x+1) = \zeta(m, x) - x^{-m}$ (exact rational corrections), then

$$
\psi\Bigl(\frac pq\Bigr) = -\gamma - \ln 2q - \frac\pi2\cot\frac{\pi p}{q} + 2\sum_{l=1}^{\lfloor (q-1)/2\rfloor}\cos\frac{2\pi lp}{q}\,\ln\sin\frac{\pi l}{q}
\qquad (0 \lt p \lt q)
$$

(Gauss's digamma theorem; $\gamma$ cancels because $\sum_j c_{j,1} = 0$), $\zeta(m, 1) = \zeta(m)$, $\zeta(m, \tfrac12) = (2^m - 1)\zeta(m)$,
$\zeta(2l) = \frac{(-1)^{l+1}B_{2l}(2\pi)^{2l}}{2\,(2l)!}$ with the Bernoulli numbers ($\sum_{j=0}^{m}\binom{m+1}{j}B_j = 0$), and odd
$\zeta(m)$ stay as `zeta(m)` (evaluable to any number of digits). A Hurwitz value $\zeta(m, a)$, $m \ge 2$, with another
$a$ has no form in $\zeta(m)$; such a series is returned as the sum over the poles with $\psi^{(m-1)}$ described below (for example
$\sum_{n\ge0}\frac{1}{(3n+1)^2} = \frac19\psi^{(1)}(\tfrac13)$). Examples:
$\sum_{n\ge1}\frac{1}{n(2n+1)} = \psi(\tfrac32) - \psi(1) = 2 - 2\ln 2$ and
$\sum_{n\ge0}\frac{1}{(3n+1)(3n+2)} = \frac13\bigl(\psi(\tfrac23) - \psi(\tfrac13)\bigr) = \frac{\pi}{3\sqrt3}$.

An irreducible quadratic factor $(n - x)^2 + \omega^2$ with rational $x$ and $\omega^2$, of multiplicity up to $8$,
has the pole pair $x \pm i\omega$. A term $c_j(n - x + i\omega)^{-j}$ and its conjugate sum to
$2\operatorname{Re}\bigl(c_j\frac{(-1)^j}{(j-1)!}\,\psi^{(j-1)}(k - x + i\omega)\bigr)$, and the recurrence moves the argument to $x_0 + i\omega$,
$x_0 \in [0, 1)$. The reflection formula $\psi(1 - z) - \psi(z) = \pi\cot\pi z$ gives

$$
\operatorname{Im}\psi(i\omega) = \frac{1}{2\omega} + \frac\pi2\coth\pi\omega, \qquad
\operatorname{Im}\psi\bigl(\tfrac12 + i\omega\bigr) = \frac\pi2\tanh\pi\omega,
$$

and the derivatives in $\omega$ give $\operatorname{Im}\psi^{(m)}$ for even $m$ and $\operatorname{Re}\psi^{(m)}$ for odd $m$ at these points. The other
parts have no closed form, so `Sum` returns an elementary value exactly when their coefficients cancel between all poles with
the same $\omega$, $x_0$ and $m$. For $x_0 \notin \{0, \tfrac12\}$ the reflection formula relates the points $x_0 + i\omega$ and
$1 - x_0 + i\omega$: with the coefficients $K$ and $K'$ of $\psi^{(m)}$ there, the sum is elementary if $K = -(-1)^m\overline{K'}$, and then
contains $\cot\bigl(\pi(x_0 - i\omega)\bigr)$, written with sine, cosine, $\sinh$ and $\cosh$, as for
$\sum_{n\ge0}\Bigl(\frac{1}{(n+1/4)^2+1} + \frac{1}{(n+3/4)^2+1}\Bigr)$. So $\sum_{n\ge1}\frac{1}{n^2 + 1} = \frac{\pi\coth\pi - 1}{2}$,
$\sum_{n\ge0}\frac{1}{n^2 + n + 1} = \frac{\pi}{\sqrt3}\tanh\frac{\pi\sqrt3}{2}$, $\sum_{n\ge1}\frac{1}{n^4 + 4} = \frac{\pi\coth\pi - 1}{8}$ and
$\sum_{n\ge1}\frac{1}{(n^2+1)^2}$ are elementary. In $\sum\frac{1}{n(n^2 + 1)}$ the value $\operatorname{Re}\psi(1 + i)$ remains, and the poles may have no
simple form either ($\sum\frac{1}{n^3 + n + 1}$). Then `Sum` returns an exact sum over the poles (a
<xref:AxiomSharp.Core.Solving.RootSumExpression>, evaluable to any number of digits). For simple poles the residues add up to $0$ and

$$
\sum_{n\ge k}\frac{P(n)}{Q(n)} = -\sum_{Q(\alpha)=0}\frac{P(\alpha)}{Q'(\alpha)}\,\psi(k - \alpha) .
$$

A pole $\alpha$ of multiplicity $m$ has the principal part $\sum_{j=1}^{m} c_j(n - \alpha)^{-j}$. With $P(\alpha + t) = \sum_i a_i t^i$ and
$Q(\alpha + t) = t^m\sum_i b_i t^i$ the quotient $\sum_l d_l t^l$ of the two series gives $c_{m-l} = d_l$; every $c_j$ is a polynomial in
$\alpha$ (reduced modulo the polynomial of the roots, $b_0$ inverted by the extended Euclidean algorithm). The higher terms sum to
derivatives of $\psi$ (`polygamma1`, `polygamma2`, …, written $\psi^{(1)}, \psi^{(2)}, \dots$):

$$
\sum_{n\ge k}\frac{1}{(n - \alpha)^{j}} = \zeta(j, k - \alpha) = \frac{(-1)^j}{(j-1)!}\,\psi^{(j-1)}(k - \alpha) \qquad (j \ge 2).
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#RationalSeriesSums)]

**Geometric terms over linear factors.** For $\sum_{n\ge k}\frac{P(n)}{Q(n)}\,x^n$ with rational $-1 \le x \lt 1$, where $Q$ splits into rational linear
factors (and $\deg P \lt \deg Q$ for $x = -1$), division with remainder and partial fractions leave geometric moments and
$\Phi(b) = \sum_{m\ge0}\frac{x^m}{m + b}$ with $b = \frac pq \in (0, 1]$. With $t^q = x$ and $\omega = e^{2\pi i/q}$,

$$
\Phi\Bigl(\frac pq\Bigr) = -t^{-p}\sum_{j=0}^{q-1}\omega^{-jp}\ln(1 - \omega^j t),
$$

written with real logarithms and arctangents; for $x = -1$ the same sum runs over the roots of $\zeta^q = -1$. This covers every
$q \le 60$. For even $q$ and $-1 \lt x \lt 0$ no root $t$ is real; the roots $re^{\pm i\theta}$ with $r^q = |x|$, $\theta = \frac{(2j+1)\pi}{q}$ are then paired
(for $q = 2$ this is one arctangent). For example
$\sum_{n\ge1}\frac{(1/2)^n}{n(n+1)} = 1 - \ln 2$ and $\sum_{n\ge0}\frac{(-1)^n}{3n+1} = \frac13\Bigl(\ln 2 + \frac{\pi}{\sqrt3}\Bigr)$.

A pole of order $m \ge 2$ (up to $21$) needs $\sum_{i\ge0}x^i/(i+b)^m$. For $b = 1$ it is $\operatorname{Li}_m(x)/x$ (see
[Polylogarithm](core.md#polylogarithm)), for $b = \frac12$ and $x \gt 0$ it is $2^{m-1}\bigl(\operatorname{Li}_m(\sqrt x) - \operatorname{Li}_m(-\sqrt x)\bigr)/\sqrt x$, and for
$x = -1$ it is a difference of Hurwitz zeta values for every $b$: `zeta` and powers of $\pi$ where they exist (such as
$\sum_{n\ge0}\frac{(-1)^n}{(2n+1)^3} = \frac{\pi^3}{32}$), otherwise `polygamma` values (Catalan's constant for the exponent $2$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#GeometricPoleSeries)]

**Algebraic poles.** A rational or alternating series is a sum over the roots of the denominator of digamma and polygamma
values. Where reflection applies it is elementary, also for real irrational pairs: with $\theta^2 = 2$,
$\sum_{n\ge1}\frac{1}{n^2-2} = \frac14 - \frac{\pi}{2\sqrt2}\cot\pi\sqrt2$ and
$\sum_{n\ge1}\frac{(-1)^n}{n^2-2} = \frac14 - \frac{\pi}{2\sqrt2\sin\pi\sqrt2}$. `SumCases` sums repeated integer and
half-integer poles with polylogarithms.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#AlgebraicPoleSeries)]

**A ratio with letters or irrational constants.** `SeriesAnalysis.SumCases` returns $\sum_{n\ge k}\frac{P(n)}{Q(n)}x^n$ together with
its conditions, for roots of $Q$ that are integers below $k$ (logarithm $\ln(1-x)$, $-1 \lt x \lt 1$) or half-integers
($\ln\frac{1+\sqrt x}{1-\sqrt x}$, $0 \lt x \lt 1$) or other fractions with a denominator $q \le 12$ (logarithms and arctangents in
$x^{1/q}$, $0 \lt x \lt 1$; a negative constant $x$ is refused for $q \gt 2$), with $x \ne 0$ where the formula divides by $x$. An irrational constant $x$ is
checked against $|x| \lt 1$ and needs no condition, so `Sum` returns it too ($x \lt 0$ with half-integer roots gives an arctangent).
Integer and half-integer roots may be repeated (polylogarithms, half-integers for
$x \gt 0$ only); other fractions must be simple roots.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#ParametricPowerSeries)]

**Alternating sums over conjugate poles.** For $x = -1$ simple factors $(n - c)^2 + \omega^2$ are elementary in two cases ($\omega = i\theta$ turns $\sinh$ and $\cosh$
into $\sin$ and $\cos$), from
$\sum_{m\ge0}\frac{(-1)^m}{m^2+\omega^2} = \frac{1}{2\omega^2}+\frac{\pi}{2\omega\sinh\pi\omega}$ (integer $c$, constant numerator over the factor) and
$\sum_{m\ge0}\frac{(-1)^m(m+1/2)}{(m+1/2)^2+\omega^2} = \frac{\pi}{2\cosh\pi\omega}$ (half-integer $c$, numerator a multiple of $n - c$):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#AlternatingPolePairSeries)]

With parameters in the denominator, `Sum` also takes a term $P(n)/\prod_i(a_in+b_i)^{m_i}$ with $\deg Q \ge \deg P + 2$:
partial fractions over the parameters, then `digamma` and `polygamma` values, for example
$\sum_{n\ge1}\frac{n}{(n+a)^3} = \psi'(1+a) + \frac a2\,\psi''(1+a)$. For a smaller degree difference the series diverges
and `Sum` returns `null`. The value is undefined where an $a_i$ is $0$, where poles which differ for general parameters
coincide (they are not listed, unlike `ClosedSum.Requirements` of a finite sum), and where a pole is an index of the sum.

`PowerSeries` gives the radius of convergence of $\sum a_n (x - x_0)^n$ and tests both end points:

$$
R = \lim_{n\to\infty}\left|\frac{a_n}{a_{n+1}}\right| \quad\text{or}\quad R = \frac{1}{\lim_{n\to\infty}\sqrt[n]{|a_n|}} .
$$

A series with gaps $\sum a_n (x - x_0)^{pn}$ (`PowerSeries(a, n, x0, start, power: p)`) is a power series in $w = (x - x_0)^p$:
$R = R_w^{1/p}$, and the end points $x_0 \pm R$ correspond to $w = R_w$ (both, $p$ even) or $w = \mp R_w$ ($p$ odd). For
$\sum_{n \ge 1}\frac{(x-1)^{3n}}{8^n n}$: $R_w = 8$, $R = 2$, interval $[-1, 3)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#SeriesConvergence)]

### Limits

<xref:AxiomSharp.Calculus.Limits> computes $\lim_{x\to a} f(x)$ and $\lim_{x\to\pm\infty} f(x)$. For rational
functions it cancels the common factor exactly, otherwise it substitutes, applies L'Hôpital's rule to $0/0$
and decides the sign of a pole from the one-sided values; at infinity it compares degrees.
The point may be symbolic: `f.Limit(x, Pi)` substitutes $x = \pi + t$ and takes $t \to 0$.
Everything else goes through the **algebra of limits**: the limit of a sum, product, quotient, power or elementary
function follows from the limits of its parts with the rules $c \pm \infty = \pm\infty$, $c/0^{\pm} = \pm\infty$
($c \ne 0$), $e^{-\infty} = 0$, $\ln 0^{+} = -\infty$, $\arctan(\pm\infty) = \pm\frac{\pi}{2}$, "bounded times a
null sequence tends to $0$" (squeeze theorem) and "$\sin$, $\cos$ of $\pm\infty$ oscillate". The indeterminate forms
are resolved by L'Hôpital's rule ($\frac00$, $\frac\infty\infty$), by writing $0\cdot\infty$ as a quotient, by
the leading terms $c\,x^{p}$ of algebraic expressions ($\sqrt{x^{2} + 1}/x \to 1$), by
$a + b = a\,(1 + b/a)$ and by the conjugate $\sqrt u - v = \frac{u - v^{2}}{\sqrt u + v}$ for $\infty - \infty$; when the
divergent terms are of the same order, two logarithms are merged ($\ln(x^{2} + x) - \ln x = \ln(x + 1)$) and
other sums are written over a common denominator with
$\ln(c\,u) = \ln c + \ln u$ split off, so that they cancel: $-\frac{\ln x}{1 + x} - \ln(1 + x) + \ln x
= \frac{x \ln x - (1 + x)\ln(1 + x)}{1 + x} \to 0$ for $x \to 0^{+}$; a
variable exponent is written as $u^{v} = e^{v \ln u}$, so $\left(1 + \frac1x\right)^{x} \to e$.
Products and quotients of factorials, $\Gamma$, polynomials, $c^{ax+b}$ and $u^{ax+b}$ at infinity are decided by
comparing growth orders with Stirling's formula $\Gamma(z + a) \sim \sqrt{2\pi}\,z^{z+a-1/2}e^{-z}$ (valid for real and
integer variables): $\frac{n!}{2^n} \to \infty$, $\frac{n!}{n^n} \to 0$, $\frac{n!\,e^{n}}{n^{n}\sqrt n} \to \sqrt{2\pi}$.
The result <xref:AxiomSharp.Calculus.LimitValue> holds the value (`Symbolic` keeps an irrational limit such as
$\pi/2$ exactly), the sign of an infinite limit, whether the limit exists and the method used (`LimitMethod`, readable in `Description`); numerical extrapolation
is the last resort and is flagged with `IsExact == false`.

At infinity, reciprocal arguments are removed first: $x = \pm\frac1t$ turns $x\sin\frac1x$ into $\frac{\sin t}{t}$. The form
$1^\infty$ is decided by $\lim u^v = e^{\lim (u - 1)v}$, for example $\left(\frac{\sin x}{x}\right)^{1/x^2} \to e^{-1/6}$ for $x \to 0$.

Functions with a kink or a jump ($|x|$, $\operatorname{sgn} x$, $\lfloor x\rfloor$) are replaced by their formula on each side first, so
$\lim_{x\to0}\frac{|x|}{x}$ does not exist. Domains and assumptions are used, also for further letters:
$\lim_{x\to\infty} e^{-ax} = 0$ for $a > 0$, see [Consequences for integrals and limits](../articles/domains.md#consequences-for-integrals-and-limits).

$$
\lim_{x\to 1}\frac{x^{2}-1}{x-1} = 2, \qquad \lim_{x\to 0}\frac{\sin x}{x} = 1, \qquad
\lim_{x\to\infty}\frac{3x^{2}+1}{x^{2}} = 3
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#SeriesAndMaclaurin)]

**Limits with letters.** Where the sign of a letter decides, `Limit` refuses and `LimitCases` or `LimitAtInfinityCases` return one value
per case, each with its conditions: the sign of an expression $g$ gives $g \gt 0$, $g = 0$ (solved for a letter and inserted) and
$g \lt 0$; the sign of $\ln h$ gives $h \gt 1$, $h = 1$ and $0 \lt h \lt 1$. So $\lim_{x\to\infty} x^a$ is $\infty$, $1$ or $0$.
An exponential beats every power, and a power of $x$ every power of $\ln x$, also with letters as exponents. Each case also states
what makes the function real and defined: a divisor with letters is not 0, and a base $a$ under an exponent with $x$ is positive
(for $a \le 0$ there is no case).

**Orders of growth.** Where letters stand in bases or exponents, or where the algebra of limits does not decide, the summands of
numerator and denominator are compared: at infinity each behaves like $K\,G^x x^C$, at a finite point like $K\,(x-p)^C$. So
$\lim_{x\to\infty} a^x/b^x$ is $\infty$, $0$ or $1$ by $a \gt b$, $a \lt b$, $a = b$; $(x^a-1)/(x^b+1)$ has a case for every sign
of $a$, $b$ and $a-b$; and $\lim_{x\to 0} \sin(ax)/\sin(bx) = a/b$ for $b \ne 0$ only, since for $b = 0$ the divisor is identically
$0$. A value of a letter for which a divisor vanishes identically, such as $a = 1$ in $1/(a^x-1)$, has no case. An assumed
inequality between letters, such as `a - b > 0`, is used in the form in which the comparison asks for it.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#LimitCases)]

**Integrals with letters.** `Antiderivatives.IntegrateCases` integrates rational functions whose coefficients contain letters and returns one antiderivative per case of their signs
(a simple factor $f$ of degree 5 and above contributes $\sum_{f(\alpha) = 0} \frac{A(\alpha)}{f'(\alpha)}\ln(x - \alpha)$ while the resultant of $f$ and $f'$ does not vanish;
a power $\frac{A}{f^l}$ contributes the sum of the residues of $\frac{A(s)}{f(s)^l}\ln(x - s)$ at the roots of $f$, where a pole $\frac{c}{(s - \alpha)^j}$ gives $c\ln(x - \alpha)$ for $j = 1$
and $-\frac{c}{(j - 1)(x - \alpha)^{j - 1}}$ for $j \ge 2$);
`TryIntegrate` takes the case that the assumptions leave. `ImproperIntegrals.Evaluate` accepts letters, too. It first proves from their domains that integrand and antiderivative are
continuous inside the interval, and reports conditions such as $a \ne b$ as `Requirements`. Gaussian and Dirichlet integrals have closed forms for $A, k \gt 0$:

$$
\int_0^\infty x^n e^{-Ax^2}dx = \frac{\Gamma\left(\frac{n+1}{2}\right)}{2A^{(n+1)/2}}, \qquad
\int_{-\infty}^\infty e^{-Ax^2+Bx+C}\,dx = \sqrt{\frac\pi A}\,e^{C + \frac{B^2}{4A}}, \qquad \int_0^\infty\frac{\sin kx}{x}\,dx = \frac\pi2 .
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#IntegralsWithLetters)]

### Laplace transform

For a function $f(t)$ defined for $t \ge 0$ the Laplace transform is

$$
F(s) = \mathcal{L}\{f\}(s) = \int_0^{\infty} e^{-st} f(t)\,dt ,
$$

which exists for $\operatorname{Re} s$ larger than the growth rate of $f$ (for example $s \gt a$ when $|f(t)| \le Me^{at}$).
<xref:AxiomSharp.Calculus.Transforms.Laplace> computes it by rules instead of integrating: a table of basic pairs
plus theorems that reduce every other input to the table. Coefficients may be symbolic ($\sin\omega t$ with a variable
$\omega$ gives $\omega/(s^2+\omega^2)$).

| $f(t)$ | $F(s)$ | | rule | |
|---|---|---|---|---|
| $1$ | $\dfrac{1}{s}$ | | linearity | $\mathcal{L}\{af + bg\} = aF + bG$ |
| $t^{n}$ | $\dfrac{n!}{s^{n+1}}$ | | first shifting theorem | $\mathcal{L}\{e^{at}f(t)\} = F(s-a)$ |
| $t^{\nu}$, $\nu \gt -1$ | $\dfrac{\Gamma(\nu+1)}{s^{\nu+1}}$ | | multiplication by $t^n$ | $\mathcal{L}\{t^n f(t)\} = (-1)^n F^{(n)}(s)$ |
| $e^{at}$ | $\dfrac{1}{s-a}$ | | second shifting theorem | $\mathcal{L}\{u(t-a)f(t)\} = e^{-as}\mathcal{L}\{f(t+a)\}$ |
| $\sin at$, $\cos at$ | $\dfrac{a}{s^{2}+a^{2}}$, $\dfrac{s}{s^{2}+a^{2}}$ | | impulse | $\mathcal{L}\{\delta(t-a)f(t)\} = f(a)e^{-as}$ |
| $\sinh at$, $\cosh at$ | $\dfrac{a}{s^{2}-a^{2}}$, $\dfrac{s}{s^{2}-a^{2}}$ | | time scaling | $\mathcal{L}\{f(at)\} = \frac1a F(\frac sa)$ |
| $u(t-a)$ | $\dfrac{e^{-as}}{s}$ | | differentiation | $\mathcal{L}\{f^{(n)}\} = s^nF - \sum_{k=0}^{n-1}s^{n-1-k}f^{(k)}(0)$ |
| $\delta(t-a)$ | $e^{-as}$ | | integration | $\mathcal{L}\{\int_0^t f\,d\tau\} = F(s)/s$ |
| | | | convolution | $\mathcal{L}\{f * g\} = F(s)\,G(s)$, $(f*g)(t) = \int_0^t f(\tau)g(t-\tau)\,d\tau$ |

Here $u(t)$ is the unit step (`Transforms.Heaviside`, $u(t) = 1$ for $t \ge 0$, else $0$) and $\delta$ the Dirac impulse
(`Transforms.Delta`). Products and squares of $\sin$ and $\cos$ are first rewritten with the product-to-sum identities
($\sin^2 t = \frac12(1-\cos 2t)$), a phase $\sin(at+b)$ with the addition theorem, and $\sinh$, $\cosh$ inside products as
$\frac12(e^{u} \mp e^{-u})$. Results that are rational in $s$ are returned as one fraction with a factored denominator.
The derivative, integral, shift, scaling and convolution theorems are also available as functions of $F$
(`OfDerivative`, `OfIntegral`, `TimeShift`, `FrequencyShift`, `TimeScaling`, `Convolution`).

Powers $\sin^n$, $\cos^n$ are first written with multiple angles. Periodic waves that are polynomials between their jumps are
recognised when written with $\lfloor at+b\rfloor$ (rational $a$, $b$), $\lvert\cdot\rvert$, $\operatorname{sign}$ or
$(-1)^{\lfloor at+b\rfloor}$, as are $\arcsin(\sin at)$, $\arccos(\cos at)$, $\arctan(\tan at)$ and $\operatorname{sign}(\cos at)$
with rational $a$. With the period $T$ and integration by parts on every piece,
$F(s) = \int_0^T e^{-st}f(t)\,dt \,/\, (1 - e^{-sT})$ in closed form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#LaplaceRules)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#LaplaceTransformTable)]

**Division by $t$, logarithm, error function, periodic functions.** If $f(t)/t$ has a finite limit at $0^+$,

$$
\mathcal{L}\Bigl\{\frac{f(t)}{t}\Bigr\}(s) = \int_s^\infty F(\sigma)\,d\sigma = \lim_{\sigma\to\infty} G(\sigma) - G(s), \qquad G' = F,
$$

(integrate $e^{-\sigma t}f(t)$ over $\sigma \in [s, \infty)$ and exchange the order); sums of logarithms in $G$ are combined into one
logarithm before the limit is taken, so that $\ln(s+1) - \ln(s+2) \to 0$ is found. $\cos t/t$ (not integrable at $0$) is rejected.
Further table entries:

$$
\mathcal{L}\{\ln at\} = -\frac{\gamma + \ln(s/a)}{s}, \qquad
\mathcal{L}\{\operatorname{erf} at\} = \frac{1}{s}\,e^{s^2/(4a^2)}\operatorname{erfc}\frac{s}{2a} \qquad (a \gt 0),
$$

with Euler's constant $\gamma = -\psi(1)$ (written `digamma(1)`, evaluable through the AdvancedFunctions registry); the first follows
from $\int_0^\infty e^{-u}\ln u\,du = \Gamma'(1) = -\gamma$ with $u = st$, the second by parts from
$\operatorname{erf}' t = \frac{2}{\sqrt\pi}e^{-t^2}$ and completing the square. With $\frac{d}{dt}\operatorname{erf}\sqrt{at} =
\sqrt{a/\pi}\,t^{-1/2}e^{-at}$ and $\mathcal{L}\{t^{-1/2}e^{-at}\} = \sqrt{\pi/(s + a)}$ the differentiation theorem gives
$\mathcal{L}\{\operatorname{erf}\sqrt{at}\} = \frac{\sqrt a}{s\sqrt{s + a}}$. Products $\ln(at)\sin bt$, $\ln(at)\cos bt$ are the imaginary and
real parts of $\mathcal{L}\{e^{ibt}\ln t\} = -\frac{\gamma + \ln(s - ib)}{s - ib}$ (first shifting theorem with a complex shift), with
$\ln(s - ib) = \frac12\ln(s^2 + b^2) - i\arctan\frac bs$:

$$
\mathcal{L}\{\ln t\,\sin bt\} = \frac{s\arctan\frac bs - b\bigl(\gamma + \frac12\ln(s^2 + b^2)\bigr)}{s^2 + b^2}, \qquad
\mathcal{L}\{\ln t\,\cos bt\} = -\frac{s\bigl(\gamma + \frac12\ln(s^2 + b^2)\bigr) + b\arctan\frac bs}{s^2 + b^2} .
$$

**Special functions and non-integer powers.** A term $c\,t^{\nu}\,g(t)$ with one of the following factors $g$ has a
table entry ($a \gt 0$, $c \gt 0$, $p \gt 0$, $J_n$, $I_n$ the Bessel functions):

| $f(t)$ | $F(s)$ |
|---|---|
| $J_n(at)$ | $\dfrac{(\sqrt{s^2+a^2}-s)^n}{a^n\sqrt{s^2+a^2}}$ |
| $J_n(at)/t$, $n \ge 1$ | $\dfrac{(\sqrt{s^2+a^2}-s)^n}{n\,a^n}$ |
| $J_0(a\sqrt t)$, $I_0(a\sqrt t)$ | $\dfrac{e^{\mp a^2/(4s)}}{s}$ |
| $\sin a\sqrt t$, $\sinh a\sqrt t$ | $\dfrac{a\sqrt\pi}{2s^{3/2}}\,e^{\mp a^2/(4s)}$ |
| $\sin(a\sqrt t)/t$ | $\pi\operatorname{erf}\dfrac{a}{2\sqrt s}$ |
| $\sin a\sqrt t/\sqrt t$, $\sinh a\sqrt t/\sqrt t$ | $\sqrt{\pi/s}\,e^{\mp a^2/(4s)}\operatorname{erfi}$ resp. $\operatorname{erf}\dfrac{a}{2\sqrt s}$ |
| $\cos a\sqrt t$, $\cosh a\sqrt t$ | $\dfrac1s\mp\dfrac{a\sqrt\pi}{2s^{3/2}}e^{\mp a^2/(4s)}\operatorname{erfi}$ resp. $\operatorname{erf}\dfrac{a}{2\sqrt s}$ |
| $1/(t+c)$, $c \gt 0$ (higher powers by parts) | $-e^{cs}\operatorname{Ei}(-cs)$ |
| $\ln(at+b)$, $a, b \gt 0$ | $\bigl(\ln b - e^{bs/a}\operatorname{Ei}(-bs/a)\bigr)/s$ |
| $\cos a\sqrt t/\sqrt t$, $\cosh a\sqrt t/\sqrt t$ | $\sqrt{\pi/s}\;e^{\mp a^2/(4s)}$ |
| $\operatorname{erf}(a/\sqrt t)$ | $\dfrac{1-e^{-2a\sqrt s}}{s}$ |
| $e^{-c/t}/\sqrt t$, $e^{-c/t}\,t^{-3/2}$ | $\sqrt{\pi/s}\,e^{-2\sqrt{cs}}$, $\sqrt{\pi/c}\,e^{-2\sqrt{cs}}$ |
| $e^{-pt^2+qt+r}$ | $e^{r}\sqrt{\dfrac{\pi}{4p}}\,e^{(s-q)^2/(4p)}\operatorname{erfc}\dfrac{s-q}{2\sqrt p}$ |
| $t^{\nu}\sin at$, $t^{\nu}\cos at$ ($\nu$ not an integer) | $\Gamma(\nu+1)\,\dfrac{\sin\text{ or }\cos\,\bigl((\nu+1)\arctan(a/s)\bigr)}{(s^2+a^2)^{(\nu+1)/2}}$ |
| $t^{\nu}\ln at$ ($\nu \gt -1$, not an integer) | $\dfrac{\Gamma(\nu+1)}{s^{\nu+1}}\bigl(\psi(\nu+1)-\ln(s/a)\bigr)$ |
| $\ln^2 at$ | $\dfrac{(\gamma+\ln(s/a))^2+\pi^2/6}{s}$ |
| $\operatorname{Si}(at)$ | $\dfrac{\arctan(a/s)}{s}$ |
| $\operatorname{Ci}(at)$ | $-\dfrac{\ln(1+s^2/a^2)}{2s}$ |
| $\operatorname{Ei}(-at)$ | $-\dfrac{\ln(1+s/a)}{s}$ |
| $\lvert\sin at\rvert$, $\lvert\cos at\rvert$ | $\dfrac{a\coth\frac{\pi s}{2a}}{s^2+a^2}$, $\dfrac{s+a/\sinh\frac{\pi s}{2a}}{s^2+a^2}$ |
| $\operatorname{sign}(\sin at)$ | $\dfrac{\tanh\frac{\pi s}{2a}}{s}$ |
| $\lfloor at\rfloor$ | $\dfrac{1}{s\,(e^{s/a}-1)}$ |

A term with $\operatorname{erfc}$ is transformed as $1-\operatorname{erf}$, for example
$\mathcal{L}\{\operatorname{erfc}(a/\sqrt t)\} = e^{-2a\sqrt s}/s$.

The Gaussian row takes numbers $p$, $q$, $r$, or letters when $p$ is proven positive (`using var positive = Assumptions.That(a > 0);`
for $e^{-at^2}$); without that the transform stays an unevaluated integral, because it diverges for $p \lt 0$.

The trigonometric row needs $\nu \gt -1$, the sine also allows $\nu = -\frac32$.

$\operatorname{Ei}(x) = \gamma + \ln|x| + \sum_{k\ge1} x^k/(k\cdot k!)$ is the exponential integral ($E_1(x) = -\operatorname{Ei}(-x)$) and
$\operatorname{erfi}(x) = \frac{2}{\sqrt\pi}\int_0^x e^{u^2}du$; both evaluate to the requested digits. The inverse transform knows
$-e^{cs}\operatorname{Ei}(-cs) \mapsto 1/(t+c)$; the images of the other rows with special functions have no inverse rule.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#LaplaceSpecialFunctions)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#LaplaceIntegralsAndPeriodic)]

For a $T$-periodic $f$,
`Laplace.Periodic(f, t, s, T)` takes $f$ on one period and returns

$$
\mathcal{L}\{f\}(s) = \frac{1}{1 - e^{-sT}}\int_0^T e^{-st} f(t)\,dt ,
$$

where the integral over one period is the transform of the window $f(t)\,(1 - u(t - T))$ (second shifting theorem); pieces inside
the period are written with unit steps.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#LaplaceDivisionLogPeriodic)]

Also covered are $t^a$ with a letter $a$ whose domain proves $a \gt -1$ ($\Gamma(a+1)/s^{a+1}$), Laguerre polynomials
(by their finite sum), $J_0(at)$, $I_0(at)$ and $\operatorname{Si}(at)$ with a letter $a$, and delayed pieces $u(t-a)\,f(t-a)$ whose
$f$ has a transform. `Laplace.ConvergenceAbscissa(f, t)` returns a number $\sigma$ such that the integral converges for
$\operatorname{Re} s \gt \sigma$: $a$ for $e^{at}$, $|a|$ for $\sinh at$, $\cosh at$ and $I_n(at)$, $0$ for bounded and polynomial factors and
$-\infty$ for impulses and $e^{-pt^2}$; sums take the maximum and products add, so the bound is sufficient, not necessarily sharp.
It is `null` when there is no transform rule or the growth is not recognised. The worked solution of `Transform` states the same
bound.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#LaplaceSpecialPairs)]

Inverse pairs of functions that are not rational in $s$, also as sums, multiples and delayed by $e^{-as}$ ($a \gt 0$ and
$b$ constants; a letter must have a domain that proves its sign):

| $F(s)$ | $f(t)$ |
|---|---|
| $s^{-\nu} e^{-a\sqrt s}$, $\nu \in \{0, \frac12, 1, \frac32\}$ | $\dfrac{a\,e^{-a^2/4t}}{2\sqrt{\pi t^3}}$, $\dfrac{e^{-a^2/4t}}{\sqrt{\pi t}}$, $\operatorname{erfc}\dfrac{a}{2\sqrt t}$, its integral |
| $(s+b)^{-\nu}$, $\nu \gt 0$ not an integer | $t^{\nu-1}e^{-bt}/\Gamma(\nu)$ |
| $1/\sqrt{s^2 \pm a^2}$ | $J_0(at)$, $I_0(at)$ |
| $e^{\mp a/s}/s$ | $J_0(2\sqrt{at})$, $I_0(2\sqrt{at})$ |
| $1/(\sqrt s + a)$ | $1/\sqrt{\pi t} - a\,e^{a^2t}\operatorname{erfc}(a\sqrt t)$ |
| $1/(s\sqrt{s+a})$ | $\operatorname{erf}(\sqrt{at})/\sqrt a$ |
| $\arctan(a/s)$, $\arctan(a/s)/s$ | $\sin(at)/t$, $\operatorname{Si}(at)$ |
| $\ln\frac{s+b}{s+c}$, $\ln(1 + a^2/s^2)$ | $(e^{-ct} - e^{-bt})/t$, $2(1-\cos at)/t$ |

#### Inverse transform by partial fractions

`InverseTransform` inverts sums of terms $e^{-as}R(s)$ with a rational function $R = P/Q$ (rational coefficients) and a
delay $a \ge 0$ (a factor $e^{+as}$, $a \gt 0$, is not the transform of a causal function and is rejected). $P/Q$ is reduced
to lowest terms; a polynomial part $\sum_k c_k s^k$ gives $\sum_k c_k\,\delta^{(k)}(t)$, because
$\mathcal{L}\{\delta^{(k)}(t - a)f(t)\} = (-1)^k\frac{d^k}{dt^k}\bigl[f(t)e^{-st}\bigr]_{t=a}$ (in particular $\mathcal{L}\{\delta^{(k)}\} = s^k$).
The derivatives are written `delta'`, `delta''`, … (`Transforms.DeltaDerivative(u, k)`), the names the symbolic derivative of `delta` produces. The roots of $Q$ are
computed **exactly**: rational roots by the rational root theorem, the other roots as elements
$(a + b\sqrt d) + i\,(c + e\sqrt d)$ of a field $\mathbb{Q}(\sqrt d, i)$ — irreducible quadratic factors by the quadratic formula, irreducible
quartic factors such as $s^4 + 1$ by locating their roots numerically and confirming them by exact evaluation. Multiple
roots are found by the square-free decomposition, so multiplicities are exact.

At a pole $s_0$ of order $m$ let $g_0, g_1, \dots, g_{m-1}$ be the Taylor coefficients of $g(s) = (s - s_0)^m R(s)$ at $s_0$
(computed by exact polynomial division). They are the partial fraction coefficients,
$R(s) = \sum_{s_0}\sum_{j=1}^{m} \frac{g_{m-j}}{(s - s_0)^{j}}$, and since $\mathcal{L}\{t^{j-1}e^{s_0 t}/(j-1)!\} = 1/(s - s_0)^{j}$
the inverse is the sum of the residues of $R(s)\,e^{st}$:

$$
f(t) = \sum_{s_0} e^{s_0 t}\sum_{k=0}^{m-1} g_{m-1-k}\,\frac{t^{k}}{k!} .
$$

The terms of a pair of complex conjugate poles $s_0 = \alpha \pm i\beta$ are combined into the real form
$2\operatorname{Re}\bigl(e^{s_0t}P(t)\bigr) = 2e^{\alpha t}\bigl(\operatorname{Re}P(t)\cos\beta t - \operatorname{Im}P(t)\sin\beta t\bigr)$,
so $\frac{s+3}{s^2+2s+5} = \frac{(s+1)+2}{(s+1)^2+4}$ gives $e^{-t}(\cos 2t + \sin 2t)$. A delay gives $u(t-a)\,f(t-a)$.
Where the step is $0$, the exact evaluation does not look at the other factors, so $\frac{u(t-2)}{\sqrt{\pi(t-2)}} = \mathcal{L}^{-1}\{e^{-2s}/\sqrt s\}$
is $0$ for $t \lt 2$ (compiled `double` evaluation returns `NaN` there).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#InverseLaplace)]

**Coefficients in a quadratic field.** If the coefficients of $R = P/Q$ involve one square root $\sqrt d$ ($d \gt 0$ not a square;
multiples $\sqrt{r^2d} = r\sqrt d$ are recognised), write $P = P_0 + \sqrt d\,P_1$, $Q = Q_0 + \sqrt d\,Q_1$ with rational
polynomials and multiply by the conjugate $\bar Q = Q_0 - \sqrt d\,Q_1$:

$$
\frac PQ = \frac{P\bar Q}{Q\bar Q} = \underbrace{\frac{P_0Q_0 - dP_1Q_1}{Q_0^2 - dQ_1^2}}_{R_1}
+ \sqrt d\,\underbrace{\frac{P_1Q_0 - P_0Q_1}{Q_0^2 - dQ_1^2}}_{R_2} .
$$

$R_1$ and $R_2$ have rational coefficients, so by linearity $\mathcal{L}^{-1}\{R\} = \mathcal{L}^{-1}\{R_1\} + \sqrt d\,\mathcal{L}^{-1}\{R_2\}$.
For $\frac{1}{s - \sqrt2}$: $R_1 = \frac{s}{s^2 - 2}$, $R_2 = \frac{1}{s^2 - 2}$, and $\cosh\sqrt2t + \sqrt2\,\frac{\sinh\sqrt2t}{\sqrt2} = e^{\sqrt2t}$.
The inverse Z-transform uses the same split.

**Irreducible cubic factors.** The roots of an irreducible cubic factor $q$ of $Q$ do not lie in a field $\mathbb{Q}(\sqrt d, i)$,
so they are handled separately. If $Q = q\,H$ with $\gcd(q, H) = 1$, the extended Euclidean algorithm gives $H^{-1} \bmod q$ and
the exact split

$$
\frac{P}{qH} = \frac{N}{q} + \frac{P_0}{H}, \qquad N = P\,H^{-1} \bmod q, \qquad P_0 = \frac{P - N H}{q} .
$$

At a simple root $\rho$ of $q$ the residue of $\frac{N}{q}e^{st}$ is $\frac{N(\rho)}{q'(\rho)}e^{\rho t} = r(\rho)\,e^{\rho t}$ with the polynomial
$r = N\,(q')^{-1} \bmod q$ of degree $\le 2$ (rational coefficients), so $\mathcal{L}^{-1}\{N/q\} = \sum_\rho r(\rho)\,e^{\rho t}$.
The roots of $q = s^3 + a s^2 + b s + c$ are written exactly: with $s = y - a/3$, $y^3 + py + q_0 = 0$ and $\Delta = q_0^2/4 + p^3/27$,

* $\Delta \gt 0$ (Cardano): $u, v = \sqrt[3]{-q_0/2 \pm \sqrt\Delta}$, one real root $u + v - \frac a3$ and the pair
  $\sigma \pm i\omega$ with $\sigma = -\frac{u+v}{2} - \frac a3$, $\omega = \frac{\sqrt3}{2}(u - v) \gt 0$; the pair contributes
  $2e^{\sigma t}\bigl(\operatorname{Re} r(\sigma + i\omega)\cos\omega t - \operatorname{Im} r(\sigma + i\omega)\sin\omega t\bigr)$;
* $\Delta \lt 0$ (three real roots, trigonometric form):
  $\rho_k = 2\sqrt{-p/3}\,\cos\bigl(\frac13\arccos\bigl(\frac{3q_0}{2p}\sqrt{-3/p}\bigr) - \frac{2\pi k}{3}\bigr) - \frac a3$, $k = 0, 1, 2$.

($\Delta = 0$ would mean a repeated and hence rational root.) For $\frac{1}{s^3 - 2}$, $r(\rho) = \frac{1}{3\rho^2} = \frac{\rho}{6}$. The Z-transform
uses the same split for $F(z)/z$, with $\frac{A}{z - \rho} \mapsto A\rho^n$ and $\sigma \pm i\omega = R e^{\pm i\theta}$,
$R = \sqrt{\sigma^2 + \omega^2}$, $\theta = \arccos(\sigma/R)$.

A **repeated** cubic factor $q^m$ is split off the same way ($N = P\,H^{-1} \bmod q^m$). Its principal part at a root $\rho$ is
computed once in the field $\mathbb{Q}(\rho) = \mathbb{Q}[y]/(q)$, whose elements are polynomials of degree $\le 2$ in $\rho$
(products reduced modulo $q$, inverses by the extended Euclidean algorithm): with $u = s - \rho$ and $q(s) = u\,Q_\rho(s)$,

$$
\frac{N}{q^m} = \frac{G(u)}{u^m}, \qquad G = \frac{N}{Q_\rho^{\,m}} = \sum_{k \ge 0} g_k u^k, \qquad a_{-l} = g_{m-l}\ (l = 1, \dots, m),
$$

where the Taylor coefficients of $N(\rho + u)$ and $Q_\rho(\rho + u) = q(\rho + u)/u$ follow from the binomial theorem and $G$ from
power-series division. The same polynomials $a_{-l}(\rho)$ serve all three roots, and
$\mathcal{L}^{-1}\bigl\{\sum_l a_{-l}(s - \rho)^{-l}\bigr\} = e^{\rho t}\sum_l a_{-l}\frac{t^{l-1}}{(l-1)!}$, while the Z-transform uses
$\frac{z}{(z - \rho)^{l}} \mapsto \binom{n}{l-1}\rho^{\,n-l+1}$. For example $\frac{1}{(s^3 - 2)^2}$ has $a_{-2} = \frac{1}{9\rho^4}$ and
$a_{-1} = -\frac{\rho}{18}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#InverseLaplaceCubic)]

#### Initial value problems

`SolveInitialValueProblem` solves $a_n y^{(n)} + \dots + a_1 y' + a_0 y = f(t)$ with $y(0) = y_0, \dots, y^{(n-1)}(0) = y_{n-1}$:
the differentiation theorem turns the equation into the algebraic equation

$$
P(s)\,Y(s) = F(s) + \sum_{k=1}^{n} a_k\sum_{j=0}^{k-1} s^{k-1-j}y_j, \qquad P(s) = \sum_{k=0}^{n} a_k s^k ,
$$

which is solved for $Y(s)$ and inverted by partial fractions. The initial values are built in, so no constants have to
be fitted afterwards. The result is checked by substituting $y$ into the equation (at several points $t \gt 0$) and into
the initial values; `LaplaceSolution.Verified` reports the outcome. The worked solution lists the transformed equation,
$Y(s)$, the poles, the partial fraction decomposition and the term of each pole.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#LaplaceInitialValueProblem)]

#### Parameters in transforms and residues

The coefficients of $F(s)$, $F(z)$ and of a function with residues may contain letters. The denominator is factored over $\mathbb{Q}$ in the variable and the
letters, and the partial fractions are calculated exactly with quotients of polynomials in the letters. For a quadratic factor $(s - h)^2 - \delta$ the sign of
$\delta$ decides the form:

$$
\frac{B(s - h) + C}{(s - h)^2 - \delta} \;\longmapsto\; \begin{cases}
e^{ht}\left(B\cosh wt + \frac{C}{w}\sinh wt\right) & \delta = w^2 \gt 0 \\
e^{ht}\left(B\cos\omega t + \frac{C}{\omega}\sin\omega t\right) & \delta = -\omega^2 \lt 0 \\
e^{ht}(B + Ct) & \delta = 0
\end{cases}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#ParametersInTransforms)]

* `InverseCases` returns <xref:AxiomSharp.Calculus.ParameterCases`1>: one `Value` per case with its `Requirements`. `For(a.Is(4))` chooses the case and inserts the values.
* `InverseTransform` returns the function itself if there is only one case, and the symbolic inverse if a sign is open. A domain such as `Domain.PositiveReals` decides signs.
* Letters without a domain are read as real numbers. Values where different poles coincide, such as $a = b$ in $\frac{1}{(s + a)(s + b)}$, belong to no case: insert them first.
* `ResidueCalculus.ResidueCases` and `SymbolicMobiusTransformation.FixedPointCases` give poles with residues and fixed points in the same way.
* In `ResidueCases` the variable `i` is the imaginary unit: $\frac{1}{z - ia}$ has its pole at $ia$, and $\frac{1}{(z - ia)(z - i)}$ has the cases $a \ne 1$ and
  $a = 1$, because the poles meet there. The poles are found through $\lvert Q\rvert^2 = (\operatorname{Re} Q)^2 + (\operatorname{Im} Q)^2$, a real polynomial.

**Residues and Laurent series with other coefficients.** `Residues(f, z)`, `Residue`, `Laurent` and `LaurentAt` also take
coefficients in one field $\mathbb{Q}(\sqrt d, i)$: square roots of rationals and the variable `i` as the imaginary unit. The poles
are found through the norm of the denominator $Q$, the product of $Q$ with its conjugates under $\sqrt d \mapsto -\sqrt d$ and
$i \mapsto -i$. This product has rational coefficients, and for each of its irreducible factors $R$ the common divisor $\gcd(Q, R)$
holds the poles belonging to $R$. Where a pole lies outside $\mathbb{Q}(\sqrt d, i)$, `Residues` tries the case analysis of
`ResidueCases` and accepts its result if every location is built from square roots, as for $\frac{1}{z^2 - \sqrt2}$ (poles
$\pm\sqrt[4]{2}$) and $\frac{1}{(z - \sqrt2)(z^2 - 3)}$; otherwise the function is rejected. With letters as coefficients, `Residues(f, z)` returns the poles for general values of the letters (different poles stay
different, leading coefficients do not vanish) if the case analysis has a single case without conditions; where the signs of the
letters matter, it refers to `ResidueCases`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#ResiduesWithCoefficients)]

### Fourier series

A function $f$ on $[-L, L]$, continued with period $2L$, has the Fourier series

$$
f(x) \sim \frac{a_0}{2} + \sum_{n=1}^{\infty}\left(a_n\cos\frac{n\pi x}{L} + b_n\sin\frac{n\pi x}{L}\right),\qquad
a_n = \frac1L\int_{-L}^{L} f(x)\cos\frac{n\pi x}{L}\,dx,\quad b_n = \frac1L\int_{-L}^{L} f(x)\sin\frac{n\pi x}{L}\,dx .
$$

If $f$ is piecewise continuously differentiable the series converges to $f(x)$ at points of continuity and to the mean
of the one-sided limits at jumps. In complex form $f \sim \sum_{n=-\infty}^{\infty} c_n e^{in\pi x/L}$ with
$c_0 = \frac{a_0}{2}$, $c_n = \frac{a_n - i b_n}{2}$ and $c_{-n} = \overline{c_n}$. Parseval's identity states

$$
\frac1L\int_{-L}^{L} f(x)^2\,dx = \frac{a_0^2}{2} + \sum_{n=1}^{\infty}\left(a_n^2 + b_n^2\right).
$$

<xref:AxiomSharp.Calculus.FourierSeries> takes $f$ as an expression or as a list of `FourierPiece`s; `abs`, `sgn` and
`heaviside` of linear arguments are split into pieces automatically. $L$ can be any positive constant (rational, a rational
multiple of $\pi$, $\sqrt2$, …), and the end points of the pieces may be irrational. For polynomial pieces the coefficients are found **in closed form in $n$** by repeated integration by parts,

$$
\int p(x)\cos kx\,dx = p\,\frac{\sin kx}{k} + p'\,\frac{\cos kx}{k^2} - p''\,\frac{\sin kx}{k^3} - \dots ,
$$

with $k = n\pi/L$ and the values $\sin n\pi = 0$, $\cos n\pi = (-1)^n$ at the end points. For the square wave
$\operatorname{sgn} x$ this gives $b_n = \frac{2(1-(-1)^n)}{n\pi}$ ($\frac{4}{n\pi}$ for odd $n$, $0$ for even $n$), for the sawtooth
$x$ it gives $b_n = \frac{2(-1)^{n+1}}{n}$ and for $|x|$ it gives $a_0 = \pi$, $a_n = \frac{2((-1)^n - 1)}{\pi n^2}$.
Pieces that are exponential polynomials $\sum c\,x^me^{ax}$ (constants $c$, $a$ of any kind) have a closed form as well: with
$\lambda = a + ik$,

$$
\int x^me^{\lambda x}\,dx = e^{\lambda x}\sum_{j=0}^{m}(-1)^j\frac{m!}{(m-j)!}\frac{x^{m-j}}{\lambda^{j+1}}, \qquad
\frac{1}{\lambda^{j+1}} = \frac{(a - ik)^{j+1}}{(a^2 + k^2)^{j+1}},
$$

and the real (imaginary) part is the integral against $\cos kx$ ($\sin kx$); for $e^x$ on $[-1, 1]$,
$a_n = \frac{(-1)^n(e - e^{-1})}{1 + n^2\pi^2}$.

Pieces that are sums of $c\,x^m$, $c\,x^m\sin(bx+d)$ and $c\,x^m\cos(bx+d)$ (products and powers of sines and cosines are
first reduced to such sums) have a closed form too: the product-to-sum identities turn $\sin(bx+d)\cos kx$ and its relatives
into $\sin$ and $\cos$ of $\omega x \pm d$ with $\omega = k \pm b$, and

$$
\int x^m e^{i\omega x}\,dx = -e^{i\omega x}\sum_{j=0}^{m}\frac{m!}{(m-j)!}\,\frac{i^{j+1}x^{m-j}}{\omega^{j+1}} \qquad (\omega \ne 0).
$$

Such a term may also carry an exponential factor $e^{ax}$, as in $e^x\sin x$ or $x^2e^{x/2}\cos 2x$: then $\lambda = a + i\omega$ takes
the place of $i\omega$, the denominators are powers of $a^2 + \omega^2$, and no index is resonant. On $[-\pi, \pi]$,
$e^x\sin x$ has $a_1 = -\frac{2\sinh\pi}{5\pi}$ and $b_1 = \frac{4\sinh\pi}{5\pi}$. A letter as rate $a$ is taken to be non-zero.

Without an exponential factor, at a **resonant** index, $n\pi/L = |b|$, the formula divides by zero: these $n$ are listed in `ResonantIndices`, `An` and `Bn` do
not hold there, and `A(n)`, `B(n)` integrate the term with $\omega = 0$ directly. $x\sin x$ on $[-\pi, \pi]$ has
$a_1 = -\frac12$ and otherwise $a_n = -\frac{2(-1)^n}{n^2-1}$. `abs`, `sgn` and the step function of $\sin(bx+d)$ or
$\cos(bx+d)$ are split at their zeros, so $|\sin x|$ is covered. Other pieces are integrated separately for every $n$ with the antiderivative
engine. `PartialSum(N)` returns $S_N(x)$, `C(n)` the complex
coefficient, and `Parseval(N)` compares both sides of Parseval's identity (the difference is the energy of the omitted
harmonics and tends to $0$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierSeriesSquareWave)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierSeriesExponential)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierSeriesResonance)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierSeriesExponentialSine)]

A single linear denominator $g = a + b\cos\kappa x + c\sin\kappa x$ with $\kappa = \pi/L$ and $a > \sqrt{b^2+c^2}$ also has
closed coefficients, under a trigonometric polynomial $N(x)/g$ or as $\ln g$. With $D = \sqrt{a^2-b^2-c^2}$ and
$w = -\frac{b+ic}{a+D}$ one has $|w|<1$ and $g = \frac{a+D}{2}\,|1-\bar w e^{i\kappa x}|^2$, so the geometric series and the
logarithmic series give the coefficients of $1/g$ and $\ln g$ as powers of $w$. From the degree $K$ of $N$ on, $c_n$ is a
geometric sequence; the smaller indices are finite sums and are listed in `ResonantIndices`. With letters, `Conditions` states
when the formulas hold. A constant numerator over a denominator with a real zero is refused, since the integral diverges.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#FourierSeriesRational)]

### Fourier transform

$$
F(\omega) = \mathcal{F}\{f\}(\omega) = \int_{-\infty}^{\infty} f(t)\,e^{-i\omega t}\,dt,\qquad
f(t) = \frac{1}{2\pi}\int_{-\infty}^{\infty} F(\omega)\,e^{i\omega t}\,d\omega .
$$

The transform is complex in general, so <xref:AxiomSharp.Calculus.Transforms.Fourier> returns a
<xref:AxiomSharp.Calculus.ComplexExpression> (real and imaginary part as expressions). Table ($a \gt 0$) and rules:

| $f(t)$ | $F(\omega)$ | | rule | |
|---|---|---|---|---|
| $\delta(t)$ | $1$ | | shift | $f(t - t_0) \mapsto e^{-i\omega t_0}F(\omega)$ |
| $1$ | $2\pi\delta(\omega)$ | | scaling | $f(at) \mapsto \frac{1}{\lvert a\rvert}F(\omega/a)$ |
| $e^{-a\lvert t\rvert}$ | $\dfrac{2a}{a^2+\omega^2}$ | | modulation | $f(t)\cos\omega_0t \mapsto \frac12[F(\omega-\omega_0) + F(\omega+\omega_0)]$ |
| $e^{-at^2}$ | $\sqrt{\pi/a}\;e^{-\omega^2/(4a)}$ | | frequency shift | $e^{i\omega_0 t}f(t) \mapsto F(\omega - \omega_0)$ |
| $\operatorname{rect}(t)$ | $\dfrac{2\sin(\omega/2)}{\omega}$ | | derivative | $f^{(n)} \mapsto (i\omega)^nF(\omega)$ |
| $\dfrac{1}{t^2+a^2}$ | $\dfrac{\pi}{a}e^{-a\lvert\omega\rvert}$ | | multiplication by $t$ | $t f(t) \mapsto iF'(\omega)$ |
| $u(t)e^{-at}$ | $\dfrac{1}{a+i\omega}$ | | convolution | $f * g \mapsto F\,G$, $(f*g)(t) = \int f(\tau)g(t-\tau)\,d\tau$ |
| $u(t)$, $\operatorname{sgn} t$ | $\pi\delta(\omega) + \dfrac{1}{i\omega}$, $\dfrac{2}{i\omega}$ | | duality | $F(t) \mapsto 2\pi f(-\omega)$ |

$\operatorname{rect}(t)$ is $1$ for $|t| \lt \frac12$ and $0$ for $|t| \gt \frac12$ (`Transforms.Rect`). Linear arguments $f(at+b)$
are handled by shift and scaling together, $f(at+b) \mapsto \frac{1}{|a|}e^{i\omega b/a}F(\omega/a)$. The inverse transform
uses the duality: $\mathcal{F}^{-1}\{F\}(t) = \frac{1}{2\pi}\mathcal{F}\{F(\tau)\}(-t)$. Inputs without a rule are returned as the
unevaluated integrals $\int f\cos\omega t\,dt$ and $-\int f\sin\omega t\,dt$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierTransformPairs)]

**Further closed forms.** All in the convention above, as distributions where the integral does not converge:

| $f(t)$ | $F(\omega)$ |
|---|---|
| $\lvert t\rvert^n$, $n$ odd | $\dfrac{2\,(-1)^{(n+1)/2}\,n!}{\omega^{n+1}}$ (Hadamard finite part) |
| $\operatorname{sgn}(t)\,e^{-a\lvert t\rvert}$ | $\dfrac{-2i\omega}{a^2+\omega^2}$ |
| $P(t)/Q(t)$, $\deg P \ge \deg Q$ | transform of the polynomial part (derivatives of $\delta$) plus that of the proper remainder |
| $\sin$, $\cos$ (and their powers) over a polynomial | modulation of the rational function, e.g. $\sin t/t \mapsto \pi\operatorname{rect}(\omega/2)$ written with $\operatorname{sgn}$ |

**Hyperbolic functions, $1/\lvert t\rvert$ and $\ln\lvert t\rvert$.** These also take a linear argument $at+b$ and a constant numerator.

| $f(t)$ | $F(\omega)$ | meaning |
|---|---|---|
| $\operatorname{sech} t$ | $\pi\operatorname{sech}(\pi\omega/2)$ | ordinary integral |
| $\tanh t$ | $-i\pi\operatorname{csch}(\pi\omega/2)$ | distribution: principal value at $\omega = 0$ |
| $\operatorname{sech}^2 t$ | $\pi\omega\operatorname{csch}(\pi\omega/2)$ | ordinary integral; the value at $\omega = 0$ is the limit $2$ |
| $1/\sinh t$ | $-i\pi\tanh(\pi\omega/2)$ | principal value |
| $1/\lvert t\rvert$ | $-2\ln\lvert\omega\rvert - 2\gamma$ | finite part |
| $\ln\lvert t\rvert$ | $-\pi/\lvert\omega\rvert - 2\pi\gamma\,\delta(\omega)$ | $1/\lvert\omega\rvert$ as finite part |

$1/\lvert t\rvert$ is not integrable at $0$; the finite part used here pairs it with a test function $\varphi$ as
$\int_{\lvert t\rvert\lt1}\frac{\varphi(t)-\varphi(0)}{\lvert t\rvert}\,dt + \int_{\lvert t\rvert\gt1}\frac{\varphi(t)}{\lvert t\rvert}\,dt$. Another cut adds a multiple of
$\delta(t)$, that is a constant to the transform. $1/\lvert at+b\rvert$ means $\frac{1}{\lvert a\rvert}\cdot\frac{1}{\lvert t+b/a\rvert}$ with this cut. $\operatorname{sgn}(t)/t$ is the same as $1/\lvert t\rvert$, and $\ln (at+b)^2 = 2\ln\lvert at+b\rvert$. Euler's constant $\gamma$ is written as
$-\operatorname{digamma}(1)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierSpecialPairs)]

A power $|t|^k$ (integer $k \le 11$) beside other factors is rewritten as $t^k$ or $t^k\operatorname{sgn}t$. Away from the jumps the
sign and absolute value forms give the value of $F$; impulses are written as $\delta(\omega)$ terms.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#FourierFurtherPairs)]

**Rational functions (residue theorem).** Every other rational $R = P/Q$ with $\deg Q \ge \deg P + 1$ and no real poles is
transformed symbolically in $\omega$. For $\omega \gt 0$ the factor $e^{-i\omega z}$ decays in the lower half-plane, for $\omega \lt 0$
in the upper one, so by Jordan's lemma

$$
F(\omega) = -2\pi i\sum_{\operatorname{Im} z_k \lt 0}\operatorname{Res}_{z_k}\bigl(R(z)\,e^{-i\omega z}\bigr)\quad(\omega \gt 0), \qquad
F(\omega) = 2\pi i\sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}_{z_k}\bigl(R(z)\,e^{-i\omega z}\bigr)\quad(\omega \lt 0),
$$

with $\operatorname{Res}_{z_0} = e^{-i\omega z_0}\sum_{k=0}^{m-1} g_{m-1-k}\frac{(-i\omega)^k}{k!}$ at a pole of order $m$ ($g_j$ the Taylor
coefficients of $(z - z_0)^m R(z)$) and $e^{-i\omega z_0} = e^{\omega\operatorname{Im} z_0}(\cos(\omega\operatorname{Re} z_0) - i\sin(\omega\operatorname{Re} z_0))$.
The poles are found exactly as for the residues below (rational, quadratic, or quartic with roots in $\mathbb{Q}(\sqrt d, i)$); terms of
conjugate poles are combined exactly. An even $R$ gives $F(\omega) = F_+(|\omega|)$, an odd one $\operatorname{sgn}(\omega)\,F_+(|\omega|)$,
otherwise $F = u(\omega)F_+(\omega) + (1 - u(\omega))F_-(\omega)$. For example

$$
\mathcal{F}\Bigl\{\frac{1}{1+t^4}\Bigr\} = \frac{\pi}{\sqrt2}\,e^{-|\omega|/\sqrt2}\Bigl(\cos\frac{\omega}{\sqrt2} + \sin\frac{|\omega|}{\sqrt2}\Bigr), \qquad
\mathcal{F}\Bigl\{\frac{1}{(1+t^2)^2}\Bigr\} = \frac{\pi}{2}(1 + |\omega|)\,e^{-|\omega|}.
$$

Simple **real poles** make the integral a Cauchy principal value
$\operatorname{PV}\!\int = \lim_{\varepsilon\to0}\bigl(\int_{-\infty}^{x_0-\varepsilon} + \int_{x_0+\varepsilon}^{\infty}\bigr)$. Indenting the contour by
a half circle around each real pole adds half of its residue: $-\pi i\operatorname{Res}_{x_0}$ for $\omega \gt 0$ and
$+\pi i\operatorname{Res}_{x_0}$ for $\omega \lt 0$. So $\mathcal{F}\{1/t\} = -i\pi\operatorname{sgn}\omega$ and
$\mathcal{F}\bigl\{\frac{1}{t^2 - 1}\bigr\} = -\pi\sin|\omega|$; a multiple real pole gives the Hadamard finite part (the transform in the sense of distributions), e.g. $\mathcal{F}\bigl\{\frac{1}{t^2}\bigr\} = -\pi|\omega|$. Parametric case lists (`TransformCases`) give the same finite parts for multiple real poles $(t - t_0)^{-m}$ with a letter in $t_0$; a repeated pair of real roots of a quadratic factor with a letter is still left out.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#FourierRational)]

Decay rates may be letters in $e^{-at^2+bt}$, $e^{-a|t|}$ and $u(t)\,e^{-at}$ when their domain proves $a \gt 0$; without that proof
the transform stays a pair of integrals. A Gaussian over a quadratic with rational $a, b^2 \gt 0$ is the convolution

$$
\mathcal{F}\left\{\frac{e^{-at^2}}{t^2+b^2}\right\} = \frac{\pi}{2b}e^{ab^2}\left[e^{-b\omega}\operatorname{erfc}\left(b\sqrt a - \frac{\omega}{2\sqrt a}\right)
+ e^{b\omega}\operatorname{erfc}\left(b\sqrt a + \frac{\omega}{2\sqrt a}\right)\right].
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#FourierDampedPairs)]

### Z-transform

The Z-transform of a sequence $f[n]$, $n = 0, 1, 2, \dots$ is the power series in $z^{-1}$

$$
F(z) = \mathcal{Z}\{f\}(z) = \sum_{n=0}^{\infty} f[n]\,z^{-n} ,
$$

convergent outside a circle $|z| \gt R$. <xref:AxiomSharp.Calculus.Transforms.ZTransform> uses the table and rules

| $f[n]$ | $F(z)$ | | rule | |
|---|---|---|---|---|
| $\delta[n-k]$ | $z^{-k}$ | | linearity | $af + bg \mapsto aF + bG$ |
| $1$, $u[n]$ | $\dfrac{z}{z-1}$ | | damping | $a^n f[n] \mapsto F(z/a)$ |
| $a^n$ | $\dfrac{z}{z-a}$ | | multiplication by $n$ | $n f[n] \mapsto -zF'(z)$ |
| $n$ | $\dfrac{z}{(z-1)^2}$ | | delay | $u[n-k]f[n-k] \mapsto z^{-k}F(z)$ |
| $\sin\omega n$ | $\dfrac{z\sin\omega}{z^2 - 2z\cos\omega + 1}$ | | advance | $f[n+k] \mapsto z^kF(z) - \sum_{j=0}^{k-1}f[j]z^{k-j}$ |
| $\cos\omega n$ | $\dfrac{z(z-\cos\omega)}{z^2 - 2z\cos\omega + 1}$ | | | |

$\delta[n]$ is the Kronecker delta (`Transforms.KroneckerDelta`). $\sin$ and $\cos$ of rational multiples of $\pi$ with
denominators $1, 2, 3, 4, 6$ are evaluated exactly. The inverse transform of a rational $F$ decomposes $F(z)/z$ into
partial fractions as above; with $\mathcal{Z}\{\binom{n}{j-1}p^{\,n-j+1}\} = \frac{z}{(z-p)^j}$ each term
$\frac{A}{(z-p)^j}$ of $F(z)/z$ gives $A\binom{n}{j-1}p^{\,n-j+1}$ (for $p = 0$: $A\,\delta[n-j+1]$). Conjugate poles
$p = \rho e^{\pm i\theta}$ give $\rho^n(\dots\cos n\theta + \dots\sin n\theta)$, with $\theta$ an exact rational multiple of $\pi$ when
$p^N$ is real and positive for some $N \le 24$. Coefficients in one quadratic field $\mathbb{Q}(\sqrt d)$ are split into
$R_1 + \sqrt d\,R_2$ by the conjugate denominator as for the Laplace transform, so $\frac{z}{z - \sqrt2}$ gives $(\sqrt2)^n$.

`SolveDifferenceEquation` solves $a_K y[n+K] + \dots + a_0 y[n] = f[n]$ with $y[0], \dots, y[K-1]$ through the advance theorem,
$P(z)Y(z) = F(z) + \sum_k a_k\sum_{j\lt k} y[j]z^{k-j}$, and checks the result against the recurrence for $n = 0, \dots, 12$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#ZTransformDifferenceEquation)]

### Ordinary differential equations

`Solver.Differential((x, y, dy) => dy + y - x)` recognises the type of an equation and chooses the method, see
[Solving problems](../articles/solving.md#differential-equations). The methods below can also be called directly.

The class <xref:AxiomSharp.Calculus.OrdinaryDifferentialEquations> offers the single methods as functions returning an
<xref:AxiomSharp.Calculus.ODESolution>. The implemented solution formulas are:

* separable: $y'=f(x)g(y)\Rightarrow \int \frac{dy}{g(y)} = \int f(x)\,dx + C$,
* linear first order: $y'+p\,y=q \Rightarrow y = e^{-\int p}\Bigl(\int q\,e^{\int p}\,dx + C\Bigr)$,
* Bernoulli: $y'+p\,y=q\,y^{n}$ with $z=y^{1-n}$ gives the linear equation $z'+(1-n)p\,z=(1-n)q$,
* exact: $M\,dx+N\,dy=0$ with $\partial M/\partial y=\partial N/\partial x$,
* linear with constant coefficients: $a_n y^{(n)}+\dots+a_1y'+a_0y=g(x)$; the roots $r_k$ of the
  characteristic polynomial $\sum a_k r^{k}=0$ give $y=\sum C_k e^{r_k x}$ for simple real roots,
  $x^{j}e^{rx}$ for multiple roots and $e^{\alpha x}(C\cos\beta x + D\sin\beta x)$ for complex pairs
  $\alpha\pm i\beta$. The characteristic polynomial is factorised over $\mathbb{Q}$; roots of linear and quadratic factors and
  of quartic factors splitting over $\mathbb{Q}(\sqrt d, i)$ are exact with square roots, irreducible cubic factors give exact
  roots in Cardano's or the trigonometric form, and only roots of other irreducible factors of degree $\ge 4$ (for example
  $r^5 - r - 1$, which has no expression in radicals) are approximations with an error below $10^{-30}$ (`IsExact = false`).

The solvers take the variables as objects, `SolveSeparable(f, g, x, y)`, `SolveLinearFirstOrder(p, q, x)`,
`SolveExact(M, N, x, y)`, `BuildHomogeneousSolution(ode, x)`, `FindParticularSolution(ode, x)` and `new FirstOrderODE(f, x, y)`;
the solutions contain these objects. The forms with names are for input read at run time.

For a right-hand side made of terms $x^{d}e^{rx}\cos\omega x$ and $x^{d}e^{rx}\sin\omega x$ `LinearODESolver.FindParticularSolution`
finds a particular solution by undetermined coefficients. With $\lambda = r + i\omega$ and the characteristic polynomial $P$ it solves
$\sum_j \frac{P^{(j)}(\lambda)}{j!}u^{(j)} = x^{d}$ for the polynomial $u$ and takes the real or imaginary part of $u\,e^{\lambda x}$;
for an $s$-fold root $\lambda$ of $P$ (resonance) $u$ starts at $x^{s}$. Other terms throw `NotSupportedException`.

A first-order solver returns an unevaluated `integral(…)` marker when an integral has neither a rule nor an elementary
antiderivative (Risch algorithm); `ODESolution.IsExact` is then `false`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#LinearOdeWithConstantCoefficients)]

Initial value problems can be integrated numerically. With step $h$:

$$
y_{n+1} = y_n + h\,f(x_n,y_n) \quad(\text{Euler}), \qquad
y_{n+1} = y_n + \tfrac{h}{6}\bigl(k_1 + 2k_2 + 2k_3 + k_4\bigr) \quad(\text{Runge-Kutta 4})
$$

Implicit Euler for stiff equations (Newton's method with the exact $\partial f/\partial y$) and Runge-Kutta-Fehlberg are also provided.
Euler's method runs in exact rational arithmetic; the higher-order methods too, but the step results
grow quickly in size.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#NumericalInitialValueProblem)]

#### Adaptive integration with dense output and events

<xref:AxiomSharp.Calculus.AdaptiveIntegrator> integrates $y' = f(t, y)$ in any IEEE floating point type with the
pair of Dormand and Prince (order 5, error estimate of order 4, adaptive steps), forwards or backwards. The
<xref:AxiomSharp.Calculus.IntegrationRun`1> holds the accepted steps and gives every value between them from the
interpolation polynomial of order 4. A <xref:AxiomSharp.Calculus.CrossingEvent`1> locates the zeros of a function
$g(t, y)$ on that polynomial, with a direction (rising or falling in the order of the run) and optionally ending the
run. A start on the zero set is not an event, a tangency is reported as a touch and not as a crossing. All results are
numerical: the tolerance bounds the error of one step, not the accumulated error. It is also the method behind
`ValueAt` of a solution without a closed form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#AdaptiveIntegrationWithEvents)]

### Partial differential equations

<xref:AxiomSharp.Calculus.PartialDifferentialEquations> describes
$Au_{xx}+Bu_{xy}+Cu_{yy}+Du_x+Eu_y+Fu=G$ and classifies it by the discriminant

$$
\Delta = B^{2}-4AC:\qquad \Delta\lt 0 \text{ elliptic},\quad \Delta = 0 \text{ parabolic},\quad \Delta\gt 0 \text{ hyperbolic.}
$$

`ClassifyPDE()` works with constant coefficients; `ClassifyAt(("x", x0), ("y", y0))` classifies at a point, which
matters for equations of mixed type such as the Tricomi equation $y\,u_{xx}+u_{yy}=0$ (elliptic for $y\gt 0$,
hyperbolic for $y\lt 0$). `StandardPDEs.HeatEquation2D` ($u_t=\alpha^{2}u_{xx}$ in $(x,t)$) is parabolic and
`WaveEquation2D` ($u_{tt}=c^{2}u_{xx}$) hyperbolic.

The exact series solutions are in <xref:AxiomSharp.Calculus.BoundaryValueProblems> (next sections).

### Systems, series solutions and boundary value problems

<xref:AxiomSharp.Calculus.BoundaryValueProblems> collects the exact methods:

* linear systems $\mathbf x' = A\mathbf x + \mathbf b(t)$ with a constant matrix:
  $\mathbf x = e^{At}\mathbf x_0 + \int_0^t e^{A(t-s)}\mathbf b(s)\,ds$ with the matrix exponential of
  [LinearAlgebra](linear-algebra.md) (`MatrixFunctions.Exp`);
* the Frobenius method for $x^{2}y'' + x\,p(x)\,y' + q(x)\,y = 0$ with polynomials or rational functions $p$, $q$ finite at $0$
  (the equation is multiplied by the common denominator, and the series converge at least up to the nearest complex pole
  of $p$ and $q$; other coefficients analytic at $0$, such as $\sin x$, $e^{x}$, $\ln(1 + x)$ or $\frac{\sin x}{x}$, are
  expanded into their exact Taylor series, see below): $y = x^{r}\sum a_k x^{k}$,
  the indicial equation $r(r-1) + p_0 r + q_0 = 0$ ($p_0 = p(0)$, $q_0 = q(0)$) and, for polynomials, the recurrence
  $a_k F(r+k) = -\sum_{j=1}^{k} a_{k-j}\bigl((r+k-j)p_j + q_j\bigr)$; when the roots differ by an integer the smaller
  one is returned only if its series needs no logarithm (`FrobeniusSecondSolution` below). `LegendreSeries` and
  `BesselSeries` are the special cases
  $a_{k+2} = \frac{k(k+1) - \ell(\ell+1)}{(k+1)(k+2)}a_k$ and
  $J_\nu(x) = \sum_k \frac{(-1)^k}{k!\,(k+\nu)!}\left(\frac x2\right)^{2k+\nu}$;
* Sturm–Liouville problems $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[0, L]$ with constant coefficients and Dirichlet or
  Neumann ends: $k_n = \frac{n\pi}{L}$ (equal conditions) or $\frac{(2n-1)\pi}{2L}$ (mixed),
  $\lambda_n = \frac{p\,k_n^{2} - q}{r}$ with eigenfunctions $\sin k_n x$ or $\cos k_n x$; with periodic conditions
  $y(0) = y(L)$, $y'(0) = y'(L)$ (`SturmLiouvillePeriodic`) $A\cos kx + B\sin kx$ needs $\cos kL = 1$, so $k_n = \frac{2\pi n}{L}$ with the
  eigenfunction $1$ for $n = 0$ and the double eigenvalue with $\cos k_n x$ and $\sin k_n x$ for $n \ge 1$;
* a source $q(x)$ in $u_t = \alpha^2 u_{xx} + q$ or $u_{tt} = c^2 u_{xx} + q$ (last argument before `terms` of
  `HeatEquation`/`WaveEquation` with two `EndCondition`s): with $Q'' = -q/\alpha^2$ (or $-q/c^2$) the difference $u - Q$
  solves the problem without source and with the end values reduced by those of $Q$ (of $Q'$ at Neumann ends); a source
  $q(x, t)$ and time-dependent end values are handled by Duhamel's principle (see below);
* separation of variables $u = X(x)\,T(t)$ with the sine coefficients $b_n = \frac2L\int_0^L f\sin\frac{n\pi x}{L}\,dx$
  (closed form in $n$ for polynomial data, otherwise computed for each $n$):

$$
u_t = \alpha^{2}u_{xx}:\ u = \sum_{n\ge1} b_n e^{-\alpha^{2}k_n^{2}t}\sin k_n x, \qquad
u_{tt} = c^{2}u_{xx}:\ u = \sum_{n\ge1}\Bigl(b_n\cos ck_nt + \frac{\beta_n}{ck_n}\sin ck_nt\Bigr)\sin k_n x,
$$

$$
\Delta u = 0 \text{ on } [0, a]\times[0, b],\ u(x, b) = f:\ u = \sum_{n\ge1} b_n\frac{\sinh k_n y}{\sinh k_n b}\sin k_n x
\qquad \Bigl(k_n = \frac{n\pi}{L}\Bigr).
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#SystemsAndBoundaryValueProblems)]

**Logarithmic second solution.** If the indicial roots $r_1 \ge r_2$ differ by an integer $N$, the second solution has the form

$$
y_2 = c\,y_1\ln x + x^{r_2}\sum_{k\ge0} b_k x^{k}, \qquad y_1 = x^{r_1}\sum_{k\ge0} a_k x^{k} .
$$

With $L[y] = x^{2}y'' + x\,p\,y' + q\,y$ and $L[y_1] = 0$ one finds $L[y_1\ln x] = 2xy_1' + (p - 1)y_1 = \sum_m d_m x^{r_1+m}$,
$d_m = a_m F'(r_1 + m) + \sum_{j=1}^{m} p_j a_{m-j}$, so the coefficients of $x^{r_2+k}$ in $L[y_2] = 0$ read

$$
b_k F(r_2 + k) + \sum_{j=1}^{k} b_{k-j}\bigl((r_2 + k - j)p_j + q_j\bigr) + c\,d_{k-N} = 0 \qquad (d_m = 0 \text{ for } m \lt 0).
$$

For $N \gt 0$ the factor $F(r_2 + N) = F(r_1)$ vanishes and $d_0 = F'(r_1) = N$, which fixes $c$ and leaves $b_N$ free ($b_N = 0$
is chosen; $b_0 = 1$); $c = 0$ means that no logarithm is needed. For a double root ($N = 0$) $c = 1$ and $b_0 = 0$.
`FrobeniusSecondSolution` computes $c$ and the $b_k$ exactly:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#LogarithmicFrobeniusSolution)]

**Analytic coefficients.** If $p$ or $q$ is not a rational function, both are expanded into Taylor series
$p = \sum p_kx^k$, $q = \sum q_kx^k$ as far as the recurrence needs them; the same recurrences then hold with infinitely many
$p_k$, $q_k$, and the series of $y$ converge at least up to the nearest singularity of $p$ and $q$. The coefficients must be
rational: sums, products, quotients (removable zeros of the denominator cancel), integer powers, roots of series with
constant term $1$, $\exp$, $\sin$, $\cos$, $\tan$, the hyperbolic functions, $\arctan$ and $\arcsin$ of a series vanishing at
$0$, and $\ln$ of a series with constant term $1$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#AnalyticFrobeniusCoefficients)]

**Irrational and complex indicial roots.** The roots of $F(r) = r^2 + (p_0 - 1)r + q_0$ are $r = a \pm \omega$ with
$a = \frac{1 - p_0}{2}$ and $\omega^2 = m = a^2 - q_0$. If $m$ is not a rational square, the coefficients lie in the field
$\mathbb{Q}(\omega)$: $c_k = u_k + v_k\,\omega$, and since $2a + p_0 - 1 = 0$,

$$
F(r + k) = k^2 + 2k\omega, \qquad \frac{1}{u + v\omega} = \frac{u - v\omega}{u^2 - mv^2},
$$

so the recurrence runs exactly with pairs of rationals. The roots differ by $2\omega$, never by an integer, so both solutions are
series. For $m \gt 0$ they are $x^{a \pm \sqrt m}\sum(u_k \pm v_k\sqrt m)x^k$. For $m \lt 0$, $\omega = i\beta$ with $\beta = \sqrt{-m}$
and $x^{i\beta} = e^{i\beta\ln x} = \cos(\beta\ln x) + i\sin(\beta\ln x)$; the real and imaginary parts of the complex solution are
two real solutions,

$$
y_1 = x^a\sum_k x^k\bigl(u_k\cos(\beta\ln x) - \beta v_k\sin(\beta\ln x)\bigr), \qquad
y_2 = x^a\sum_k x^k\bigl(\beta v_k\cos(\beta\ln x) + u_k\sin(\beta\ln x)\bigr)
$$

(`FrobeniusRadical`; `Frobenius` returns the same two solutions).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#ComplexIndicialRoots)]

**Robin conditions.** For $\alpha_0 y(0) + \beta_0 y'(0) = 0$, $\alpha_1 y(L) + \beta_1 y'(L) = 0$ (with
<xref:AxiomSharp.Calculus.RobinCondition>) and $k^{2} = (\lambda r + q)/p \gt 0$, the solution that satisfies the left condition is
$y = \beta_0 k\cos kx - \alpha_0\sin kx$, and the right condition gives the exact characteristic equation

$$
D(k) = (\alpha_1\beta_0 - \alpha_0\beta_1)\,k\cos kL - (\alpha_0\alpha_1 + \beta_0\beta_1 k^{2})\sin kL = 0,
$$

for example $\tan k = -k$ for $y(0) = 0$, $y'(1) + y(1) = 0$. Its roots are transcendental. `SturmLiouville(x, L, left, right, …)`
returns $D$ as an expression and the eigenvalues $\lambda = (p k^{2} - q)/r$ with a guaranteed error bound. No eigenvalue can be
missed, because their number below any $\lambda$ is known exactly from the **Prüfer angle**: with $y = \rho\sin\theta$,
$p\,y' = \rho\cos\theta$ the angle obeys $\theta' = \frac1p\cos^2\theta + (q + \lambda r)\sin^2\theta$, starts at the value
$\theta(0) \in [0, \pi)$ fixed by the left condition, increases strictly with $\lambda$ and passes the multiples of $\pi$ only upwards
(at $y = 0$, $\theta' = 1/p \gt 0$). Hence $\theta(L; \lambda) = m\pi + \varphi$ with $m$ the number of zeros of $y$ in $(0, L]$ and
$\varphi \in [0, \pi)$ the angle of $(p\,y'(L), y(L))$ modulo $\pi$, and the $n$-th eigenvalue solves
$\theta(L; \lambda) = \theta_b + n\pi$ ($\theta_b \in (0, \pi]$ the angle of $(-\alpha_1p, \beta_1)$), so

$$
N(\lambda) = \#\{\text{eigenvalues} \lt \lambda\} = m + [\varphi \gt \theta_b] .
$$

Intervals of $k$ are halved until each contains exactly one eigenvalue, however close two of them lie (two bound states at the ends
of a long interval differ by $O(e^{-hL})$), and then bisected on the sign of $D(k)/k$; a sign is used only when $|D(k)/k|$ exceeds
the evaluation error at the context precision, so $|\lambda - \tilde\lambda| \le \frac pr\,2k_{\max}\delta$ ($\delta$ the half width of
the final bracket) holds rigorously. $k = 0$ is an eigenvalue iff $\alpha_0(\alpha_1 L + \beta_1) = \alpha_1\beta_0$
($y = \beta_0 - \alpha_0 x$). Conditions with the "wrong" sign can produce eigenvalues $\lambda \lt -q/r$: with $k = is$,
$y = \beta_0 s\cosh sx - \alpha_0\sinh sx$ and $(\alpha_1\beta_0 - \alpha_0\beta_1)\,s\cosh sL = (\alpha_0\alpha_1 - \beta_0\beta_1 s^{2})\sinh sL$,
whose roots are isolated by the same count (here $m \le 1$ since $y = \cosh sx\,(\beta_0s - \alpha_0\tanh sx)$). The record `SturmLiouvilleProblem.Solve` delegates to the exact
Dirichlet/Neumann solver.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#RobinEigenvalues)]

**Variable coefficients.** `SturmLiouvilleCertified` gives proven bounds for the eigenvalues of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[a, b]$ with functions $p(x), r(x) \gt 0$ and
$q(x)$. The system $y' = \frac vp$, $v' = -(q + \lambda r)\,y$ is integrated with Taylor polynomials in outward rounded interval arithmetic, including the remainder. Zeros of $y$ are at
least $\pi / \sqrt{\max\frac1p\cdot\max(q + \lambda r)}$ apart, so with shorter steps the signs at the nodes give the exact number of zeros and with it $N(\lambda)$. Bisection on
$N(\lambda) \lt n \Rightarrow \lambda_n \ge \lambda$ and $N(\lambda) \ge n \Rightarrow \lambda_n \lt \lambda$ encloses every eigenvalue. Integrating once more with the whole interval $[\lambda^-, \lambda^+]$ in place of $\lambda$ gives `EigenfunctionBounds`: proven bounds of the
solution with $y(a) = \beta_0$, $y'(a) = -\alpha_0$ at every node, valid for the unknown exact eigenvalue:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#CertifiedEigenvalues)]

**Infinite intervals.** `null` as an end means $\pm\infty$, with `RobinCondition.Bounded`: the eigenfunctions are square-integrable. The interval is cut at $\pm L$.
With $y = 0$ at the cuts the quadratic form $\int p\,y'^2 - q\,y^2$ ranges over fewer functions, so by the min-max principle the eigenvalues come out too large; with $y' = 0$
the problem splits into the cut interval and the outer part, where the form is at least $m\int r\,y^2$ if $-q - m\,r \gt 0$ there. For polynomial coefficients this is proven exactly
by Sturm sequences with $m$ above the upper bounds, so the eigenvalues with $y' = 0$ are lower bounds. Other smooth coefficients are proven with interval arithmetic on
$[L, X]$ (bisected) and on the tail $[X, \infty]$. $L$ doubles until both are close:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#InfiniteIntervalEigenvalues)]

**Continuous spectrum.** When $-q/r$ stays bounded at an infinite end, the spectrum above its lower bound $m$ beyond the cut is continuous (for example $[0, \infty)$ for $-y'' = \lambda y$).
Then $m$ is enclosed by interval arithmetic, and only the eigenvalues whose upper bound lies below $m$ are returned, possibly fewer than asked for: the Pöschl-Teller well
$-y'' - 6\operatorname{sech}^2(x)\,y = \lambda y$ gives $-4$ and $-1$, and $-y'' = \lambda y$ on $[0, \infty)$ gives none.

Close to the continuous spectrum the eigenfunction decays slowly, and the cuts with $y = 0$ and $y' = 0$ no longer separate the eigenvalue from it. So with a
continuous spectrum the solver first tries another closure of the cut interval (the cuts above are the fallback). Beyond the cut the
equation reads $(p\,y')' = Q\,y$ with $Q = -q - \lambda r$; if $0 \lt Q_1 \le Q \le Q_2$ and $0 \lt p_1 \le p \le p_2$ there (interval arithmetic on pieces of the tail),
the square-integrable solution has no zero beyond the cut and its slope $s = p\,y'/y$ satisfies $s' = Q - s^2/p$, which keeps it in $[-\sqrt{p_2 Q_2}, -\sqrt{p_1 Q_1}]$:
a value above this band lets $y$ grow exponentially, one below it reaches a zero. That band takes the place of a boundary condition at the cut, and the count of
eigenvalues below $\lambda$ is proven as at a singular end. The count is certified at the largest $\lambda^*$ below the floor where the signs are decided, and the
eigenvalues below $\lambda^*$ are returned. The well $-y'' - 6.005001\operatorname{sech}^2(x)\,y = \lambda y$ ($\nu = 2.001$, $\nu(\nu + 1) = 6.005001$) has the bound
states $-(\nu - n)^2$, the last one $-10^{-6}$ with an eigenfunction like $e^{-|x|/1000}$; it is enclosed to $10^{-9}$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#NearContinuousSpectrum)]

Eigenvalues closer to the continuous spectrum than the tail bounds can resolve (about $e^{-2L}$ for this well) and eigenvalues embedded in it are not reported.

The cost grows with $L$ and the number of eigenvalues. Each integration step also encloses the Taylor series over the whole step, starting from a symmetric box;
such series stay symmetric, so only their magnitudes are computed.

**Periodic conditions.** `SturmLiouvillePeriodicCertified` takes $y(a) = y(b)$, $p(a)y'(a) = p(b)y'(b)$ and counts double eigenvalues twice. The monodromy $M(\lambda)$, which maps $(y, p y')$
from $a$ to $b$, has $\det M = 1$; $\lambda$ is an eigenvalue when its trace $\Delta(\lambda) = 2$. The Prüfer angle gains $F(\varphi) = \theta(b; \varphi) - \varphi$, which has period
$\pi$ in the start angle and so stays in an interval shorter than $\pi$; that interval moves up with $\lambda$, and an eigenvalue is a $\lambda$ where it reaches or leaves an even
multiple of $\pi$. So the number below $\lambda$ is the number $m$ of zeros of the solution with $y(a) = 0$, or $m + 1$: the even one of the two when $\Delta \gt 2$, the odd one otherwise.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#PeriodicCertifiedEigenvalues)]

**Singular ends.** Where $p$ vanishes or $q$ has a pole, as in Bessel's equation at $x = 0$ or Legendre's at $x = \pm1$, `RobinCondition.Bounded` selects the smaller solution. With the
distance $t$ to the end, $p = t^\kappa P(t)$ and $y = t^s u$, the exponent solves $s(s + \kappa - 1)P(0) = -\lim_{t\to0} t^{2-\kappa}q$, and $u$ is analytic with $u(0) = 1$. Its
series is enclosed on a short first interval with a bound for the remainder; from there the steps grow geometrically:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#SingularEigenvalues)]

**Heat and wave equation with Robin ends.** For $\alpha_0u + \beta_0u_x = v_0$ at $x = 0$ and $\alpha_1u + \beta_1u_x = v_1$ at $x = L$
(constant $v_0$, $v_1$, for example Newton cooling $u_x + hu = hu_\infty$) the steady state $w = A + Bx$ solves
$\alpha_0A + \beta_0B = v_0$, $\alpha_1A + (\alpha_1L + \beta_1)B = v_1$ (uniquely unless $k = 0$ is an eigenvalue), and $v = u - w$ is
expanded in the Robin eigenfunctions $X_n$, which are orthogonal:

$$
c_n = \frac{\int_0^L (f - w)X_n\,dx}{\int_0^L X_n^2\,dx}, \qquad
\int_0^L (A\cos kx + B\sin kx)^2dx = \frac{(A^2 + B^2)L}{2} + \frac{(A^2 - B^2)\sin 2kL}{4k} + \frac{AB(1 - \cos 2kL)}{2k} .
$$

The heat solution is $u = w + \sum c_ne^{-a^2\lambda_nt}X_n$; the wave solution uses $\cos(ck_nt)$, $\sin(ck_nt)/(ck_n)$ (or
$\cosh$, $\sinh$ for $\lambda_n \lt 0$). Because $\lambda_n$ are certified approximations, the modes carry rational approximations
and there is no general term in $n$.

A time-independent source $q(x)$ is passed after the two conditions; then $w = Q + A + Bx$ with $Q'' = -q/a^2$ (or $-q/c^2$), and $A$, $B$
follow from the two end conditions. For example $u_t = u_{xx} + 2$, $u(0) = 0$, $u_x(1) + u(1) = 0$ has $w = \frac32x - x^2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#RobinHeatEquation)]

### Boundary values, d'Alembert and the Laplace equation

**Inhomogeneous boundary values.** For $u_t = \alpha^{2}u_{xx}$ (or $u_{tt} = c^{2}u_{xx}$) on $[0, L]$ with constant values
$u = A$ or $u_x = A$ at $x = 0$ and $u = B$ or $u_x = B$ at $x = L$ (<xref:AxiomSharp.Calculus.EndCondition>), the solution is split
into $u = w + v$. The particular solution $w$ carries the boundary values,

$$
w_{DD} = A + \frac{(B - A)x}{L}, \qquad w_{DN} = A + Bx, \qquad w_{ND} = B + A(x - L), \qquad
w_{NN} = Ax + \frac{(B - A)x^{2}}{2L} + \alpha^{2}\frac{B - A}{L}\,t
$$

(for the wave equation the last term is $c^{2}\frac{B - A}{2L}t^{2}$; for $A \ne B$ with insulated ends there is no steady
state, the heat content grows linearly), and $v$ solves the problem with homogeneous conditions and $v(x, 0) = f - w(x, 0)$.

**Neumann and mixed conditions.** $X'' = -k^{2}X$ with the four combinations of $X = 0$ (D) and $X' = 0$ (N) has the eigenfunctions

$$
DD:\ \sin\frac{n\pi x}{L}, \qquad NN:\ 1,\ \cos\frac{n\pi x}{L}, \qquad DN:\ \sin\frac{(2n-1)\pi x}{2L}, \qquad ND:\ \cos\frac{(2n-1)\pi x}{2L},
$$

with $c_n = \frac2L\int_0^L f X_n\,dx$ (and $c_0 = \frac1L\int_0^L f\,dx$ for NN). The mixed coefficients are the odd harmonics of the
Fourier series on $[-2L, 2L]$ of the continuation of $f$ that is symmetric (DN) or antisymmetric (ND) about $x = L$; they have a
closed form in $n$ for polynomial data. The heat solution is $v = c_0 + \sum c_n e^{-\alpha^{2}k_n^{2}t}X_n$, the wave solution
$v = c_0 + d_0 t + \sum\bigl(c_n\cos ck_nt + \frac{d_n}{ck_n}\sin ck_nt\bigr)X_n$; `SeparatedSolution.Particular` holds $w$ plus the
mode $n = 0$.

**d'Alembert's formula.** On the whole line, $u_{tt} = c^{2}u_{xx}$ with $u(x, 0) = f$, $u_t(x, 0) = g$ is solved by two travelling waves,

$$
u(x, t) = \frac{f(x - ct) + f(x + ct)}{2} + \frac{1}{2c}\int_{x - ct}^{x + ct} g(s)\,ds .
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#InhomogeneousBoundaryValues)]

**Orthonormal eigenfunctions and expansions.** `SturmLiouvilleBasis` returns the eigenfunctions of
$-(py')' - qy = \lambda ry$ (constant coefficients, Dirichlet or Neumann ends) with $\int_0^L y_n^2\,r\,dx = 1$, the coefficients
$c_n = \int_0^L f\,y_n\,r\,dx$ of a function and the partial sum $\sum c_ny_n$. `SturmLiouvilleCauchyEuler` does the same for
$x^2y'' + \alpha xy' + (c + \lambda)y = 0$ on $[a, b]$, $0 \lt a \lt b$, with the weight $x^{\alpha-2}$: with $t = \ln(x/a)$,
$L = \ln(b/a)$ and $h = (\alpha-1)/2$ the eigenvalues are $\lambda_n = (n\pi/L)^2 + h^2 - c$. Two Neumann ends add the constant
function with $\lambda_0 = -c$. One Dirichlet and one Neumann end have a closed form only for $\alpha = 1$. For $\alpha \ne 1$ the overload with `digits`
returns the equation $\theta\cos\theta = \mu\sin\theta$ ($\theta = k\ln\frac ba$, $\mu = \pm\frac{\alpha-1}2\ln\frac ba$), eigenvalues
$\lambda = k^2 + \left(\frac{\alpha-1}2\right)^2 - c$ enclosed with error bounds, and eigenfunctions with approximated $k$; for
$\mu \gt 1$ the lowest mode is hyperbolic. No expansion coefficients are computed there.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#CauchyEulerMixedEnds)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#SturmLiouvilleBasis)]

**Robin ends with time-dependent data.** For $\alpha_0u + \beta_0u_x = a(t)$ at $0$ and $\alpha_1u + \beta_1u_x = b(t)$ at $L$ the
eigenvalues have a closed form for Dirichlet or Neumann ends and for equal ratios $\alpha_0/\beta_0 = \alpha_1/\beta_1 = -h$, that is
$u_x - hu$ given at both ends. Then $X_n = k_n\cos k_nx + h\sin k_nx$ with $k_n = n\pi/L$ together with $X_0 = e^{hx}$
($\lambda_0 = -h^2$) is an orthogonal basis, the line $w = c_0(t) + c_1(t)x$ with $c_1 = (A - B)/(hL)$, $c_0 = (c_1 - A)/h$ carries the
end values $A, B$ of $u_x - hu$, and each mode of $u - w$ solves $T_n' + \alpha^2\lambda_nT_n = F_n$. Pass the two end values as a tuple.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#EqualRobinHeat)]

**Different ratios.** The eigenvalues then solve a transcendental equation. The overload with `digits` returns a
`RobinHeatSolution`: the spectrum (equation and eigenvalues, as for `SturmLiouville` with Robin conditions) and the series
$u = w + \sum_{n\le N} T_n(t)X_n(x)$, where $w$ is a polynomial in $x$ taking the end values and $T_n$ follows from Duhamel's
principle. The Prüfer angle counts the eigenvalues below any $\lambda$, so none is missed or listed twice; negative and zero
eigenvalues are included. What is proved: each eigenvalue lies within its `ErrorBound` ($\le 10^{-d}$ for `digits` $= d$). What is
not: the eigenfunctions and coefficients use the rational approximations of the eigenvalues, and neither their errors nor the
tail after $N$ terms are bounded. A forcing rate close to $-a^2\lambda_n$ (or a forcing frequency close to $ck_n$) makes the
eigenvalues be enclosed more narrowly until the two are separated; an eigenvalue $\lambda_n \ne 0$ is transcendental, so an
algebraic rate is never exactly resonant. A rate which stays unseparated, letters in the data and a projection without an
antiderivative are refused.

The wave overload takes $u_t(x,0) = g$ as well and returns a `RobinWaveSolution`: $T_n'' + c^2\lambda_nT_n = F_n$ with
$F = q - w_{tt} + c^2w_{xx}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#UnequalRobinHeat)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#UnequalRobinWave)]

The wave equation takes the same data and an initial velocity: $T_n'' + c^2\lambda_nT_n = F_n$ with $F = q - w_{tt}$, so the modes
$n \ge 1$ oscillate with $ck_n$, while $X_0 = e^{hx}$ grows and decays,
$T_0 = c_0\cosh cht + \frac{d_0}{ch}\sinh cht + \int_0^t\frac{\sinh ch(t-s)}{ch}F_0(s)\,ds$. A forcing rate $\pm ck_n$ (oscillating) or
$\pm ch$ (exponential) is resonant and gives a factor $t$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#EqualRobinWave)]

**Time-dependent sources and boundary values.** The source $q(x, t)$ and the end values $A(t)$, $B(t)$ may depend on the time
(same `HeatEquation`/`WaveEquation` overloads with two `EndCondition`s). The lifting function $w$ is the one above with
$A(t)$, $B(t)$ and without the $t$-terms of the insulated case, and $v = u - w = \sum T_n(t)X_n(x)$ has homogeneous end
conditions and the forcing $F = q - w_t + \alpha^2w_{xx}$ (heat) or $F = q - w_{tt} + c^2w_{xx}$ (wave) with the coefficients
$F_n(t)$. Duhamel's principle gives each mode:

$$
T_n = c_ne^{-\alpha^2k_n^2t} + \int_0^t e^{-\alpha^2k_n^2(t-s)}F_n(s)\,ds, \qquad
T_n = c_n\cos ck_nt + \frac{d_n}{ck_n}\sin ck_nt + \int_0^t\frac{\sin ck_n(t-s)}{ck_n}F_n(s)\,ds .
$$

The integrals are exact when $q$ is a sum of products $g(t)h(x)$ (an exponential, sine or cosine of a linear combination of
$x$ and $t$ is split) and $g$, $A$, $B$ are sums of $c\,t^me^{at}$, possibly times one sine or cosine of $bt + d$. A forcing
at an eigenfrequency ($a = -\alpha^2k_n^2$ for heat, $b = \pm ck_n$ for the wave) is detected and integrated separately; the
result then has no `GeneralTerm`, only the partial sum. Other time dependence is refused.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#TimeDependentData)]

**Laplace equation on a rectangle and on a disk.** With data on all four sides of $[0, a]\times[0, b]$ the problem is the sum of four
problems with data on one side ($k_n = \frac{n\pi}{a}$, $m_n = \frac{n\pi}{b}$, $\beta_n$ the sine coefficients of the respective data):

$$
u = \sum_{n\ge1}\Bigl(\beta^{(1)}_n\frac{\sinh k_n(b - y)}{\sinh k_n b} + \beta^{(2)}_n\frac{\sinh k_n y}{\sinh k_n b}\Bigr)\sin k_n x
+ \Bigl(\beta^{(3)}_n\frac{\sinh m_n(a - x)}{\sinh m_n a} + \beta^{(4)}_n\frac{\sinh m_n x}{\sinh m_n a}\Bigr)\sin m_n y .
$$

In polar coordinates $\Delta u = u_{rr} + \frac1r u_r + \frac{1}{r^{2}}u_{\theta\theta}$; separation $u = R(r)\Theta(\theta)$ with a
$2\pi$-periodic $\Theta$ gives $\Theta = \cos n\theta, \sin n\theta$ and $r^{2}R'' + rR' - n^{2}R = 0$, whose solution bounded at the
centre is $R = r^{n}$. With the Fourier coefficients $a_n$, $b_n$ of the boundary values $u(R, \theta) = f(\theta)$ on $[-\pi, \pi]$,

$$
u(r, \theta) = \frac{a_0}{2} + \sum_{n\ge1}\left(\frac rR\right)^{n}\bigl(a_n\cos n\theta + b_n\sin n\theta\bigr);
$$

the value at the centre is the mean $\frac{a_0}{2}$ of the boundary values.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#LaplaceRectangleAndDisk)]

**Poisson equation.** `PoissonRectangle` and `PoissonDisk` solve $\Delta u = q$ (the stationary state of
$u_t = \alpha^2\Delta u + s$ has $q = -s/\alpha^2$) with the same boundary data. On the rectangle the solution is the
Laplace solution plus $\sum Y_n(y)\sin k_nx$, $k_n = \frac{n\pi}{a}$, where

$$
Y_n'' - k_n^2Y_n = q_n(y), \quad Y_n(0) = Y_n(b) = 0, \qquad
Y_n = P_n(y) - P_n(b)\frac{\sinh k_ny}{\sinh k_nb}, \quad P_n(y) = \int_0^y\frac{\sinh k_n(y - s)}{k_n}q_n(s)\,ds,
$$

exact for a source that is a sum of products $g(x)h(y)$ with $h$ built from $y^me^{\alpha y}$, sine and cosine. On the disk
$q$ is a sum of products of a polynomial in $r$ and a trigonometric polynomial in $\theta$; each term $r^p\cos m\theta$ has
the particular solution $\frac{r^{p+2}\cos m\theta}{(p+2)^2 - m^2}$, or $\frac{r^m\ln r\cos m\theta}{2m}$ for $m = p + 2$,
and the harmonic remainder is `LaplaceDisk` with the data $f - w(R, \theta)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PdeExamples.cs#PoissonEquation)]

### Special-function equations

The power series of Bessel's equation $x^{2}y''+xy'+(x^{2}-\nu^{2})y=0$ and of Legendre's equation come from
`BoundaryValueProblems.BesselSeries` and `LegendreSeries`. The class
<xref:AxiomSharp.Calculus.SpecialFunctions> wraps gamma, beta, error, Bessel, Legendre, Hermite, Laguerre,
Chebyshev, hypergeometric and elliptic functions as **symbolic** function expressions; numerical values are
provided by the module <xref:AxiomSharp.AdvancedFunctions.SpecialFunctions> (see
[AdvancedFunctions](advanced-functions.md)).

### Multivariable functions

<xref:AxiomSharp.Calculus.MultivariableFunction> bundles an expression with its ordered variables. It offers
partial derivatives, the gradient, the Hesse matrix, the Laplacian and a linear approximation. For a plain expression
the same results are available as fluent members, `f.Gradient(x, y)` (a `Vector`), `f.Hessian(x, y)` (a `Matrix`) and
`f.Laplacian(x, y)`:

$$
\nabla f = \Bigl(\frac{\partial f}{\partial x_1},\dots,\frac{\partial f}{\partial x_n}\Bigr), \qquad
H_f = \Bigl(\frac{\partial^{2} f}{\partial x_i\,\partial x_j}\Bigr), \qquad
\Delta f = \sum_i \frac{\partial^{2} f}{\partial x_i^{2}}
$$

**Local extrema.** A local extremum of a differentiable $f$ is a stationary point, $\nabla f = \mathbf 0$.
<xref:AxiomSharp.Calculus.MultivariableExtrema>`.CriticalPoints(f, x, y, …)` solves this system exactly for polynomial
and rational $f$ by elimination: an equation in one variable is solved exactly and its roots are substituted, an
equation $w\,G = 0$ splits into the cases $w = 0$ and $G = 0$, an equation linear in a variable is solved for it, and
two equations polynomial in a common variable are replaced by their resultant (the Sylvester determinant, which
vanishes exactly at the common roots). Each stationary point is classified by the Hesse matrix $H_f$ and its leading
principal minors $D_k$ (Sylvester's criterion):

* all $D_k \gt 0$: $H_f$ positive definite, **local minimum**;
* $(-1)^k D_k \gt 0$ for all $k$: negative definite, **local maximum**;
* $\det H_f \ne 0$ otherwise, or $\det H_f = 0$ with diagonal entries of opposite sign or a negative principal
  $2\times 2$ minor: indefinite, **saddle point**;
* otherwise $H_f$ is only semidefinite and the second-order test does **not decide** (`Inconclusive`), as for
  $x^{2} + y^{4}$ at the origin.

For $n = 2$ this is the familiar rule: minimum if $f_{xx}f_{yy} - f_{xy}^{2} \gt 0$ and $f_{xx} \gt 0$, maximum if the
determinant is positive and $f_{xx} \lt 0$, saddle point if it is negative. `MultivariableFunction.FindCriticalPoints`
uses the exact solver first and falls back to Newton's method from a grid of starting points; `FindCriticalPoints(a, b)` proves the
list complete in the cube $[a, b]^n$ (`CertifiedSystems` on $\nabla f = 0$, see [Core](core.md));
<xref:AxiomSharp.Calculus.HessianMatrix>`.ClassifyCriticalPoint` applies the same criterion at a given point.

For $f = xy(1 - x - y)$ the system $y(1 - 2x - y) = 0$, $x(1 - x - 2y) = 0$ splits into four cases with the solutions
$(0, 0)$, $(1, 0)$, $(0, 1)$ (saddle points: $f_{xx} f_{yy} = 0$, $f_{xy} = \pm 1$) and $(\frac13, \frac13)$ with
$D_1 = -\frac23$, $D_2 = \frac49 - \frac19 = \frac13$, a maximum with $f = \frac{1}{27}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#ExtremaOfSeveralVariables)]

Multiple integrals are computed numerically by <xref:AxiomSharp.Calculus.MultipleIntegration>
(midpoint rule on rectangles, Monte Carlo, adaptive, polar, cylindrical and spherical coordinates with the
Jacobians $r$, $r$ and $r^{2}\sin\theta$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#GradientHessianAndDoubleIntegral)]

### Lagrange multipliers

To find extrema of $f(\mathbf{x})$ under the constraints $g_j(\mathbf{x})=0$,
<xref:AxiomSharp.Calculus.LagrangeOptimization> solves the stationarity system of the Lagrange function by
Newton's method:

$$
L(\mathbf{x},\boldsymbol{\lambda}) = f(\mathbf{x}) - \sum_{j}\lambda_j g_j(\mathbf{x}), \qquad
\nabla_{\mathbf{x}} L = \mathbf{0},\quad g_j = 0
$$

The method needs a starting point; the ready-made `ClassicalProblems` (rectangle, cylinder, box,
closest point) choose one themselves; `CylinderSurfaceAreaOptimization(V)` does not iterate at all but evaluates the closed
form $r = \sqrt[3]{V/(2\pi)}$, $h = 2r$ with arbitrary-precision $\pi$ and root, so that $V = 10^{400}$ works too. `MultivariableExtrema.Lagrange(f, [x, y, …], g1, g2, …)` solves the same system
exactly by elimination (see above) and needs no starting point.

Both classify a stationary point with the **bordered Hesse matrix** ($m$ constraints, $n$ variables, $J$ the Jacobian
of the constraints, $H_L$ the Hesse matrix of $L$ with respect to $\mathbf x$):

$$
\bar H = \begin{pmatrix} 0 & J \\ J^{T} & H_L \end{pmatrix}
$$

Let $\bar D_k$ be its leading principal minors for $k = 2m+1, \dots, m+n$. The point is a constrained local minimum if
$(-1)^{m}\bar D_k \gt 0$ for all these $k$, a constrained local maximum if $(-1)^{k-m}\bar D_k \gt 0$ for all of them,
no extremum if all are non-zero without either pattern, and undecided if one of them vanishes. For $x + y$ on the
circle $x^{2} + y^{2} = 2$: $1 = 2\lambda x = 2\lambda y$ gives $(\pm1, \pm1)$ with $\lambda = \pm\frac12$, and
$\bar D_3 = 8\lambda(x^{2} + y^{2}) = 16\lambda$ is positive at $(1, 1)$ (maximum) and negative at $(-1, -1)$ (minimum).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#LagrangeMultipliers)]

### Calculus of variations

`Variational.Functional` states $J[y] = \int L(x, y, y', \dots)\,dx$; inside the Lagrangian `dy`, `d2y`, ... are the derivatives,
with several functions `du[i]`. The result is a `VariationalProblem`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#VariationalCalculus)]

Unknown functions with names of their own are objects; a result is then asked for by object and order,
`Derivative(phi, 1)` and `Momentum(phi)`, never by a composed name such as `dphi`. The multiplier of a side condition can
be an object too:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#VariationalFunctionObjects)]

* `EulerLagrange()`: $\sum_k (-1)^k \frac{d^k}{dx^k}\frac{\partial L}{\partial y^{(k)}} = 0$ with steps, one equation per function
  (letters stay symbols).
* `FirstIntegrals()`: the momentum of a function that $L$ does not contain (cyclic), and the Beltrami identity when $L$ does not
  contain $x$.
* `NaturalConditions()` for free ends and `Transversality(g)` for an end point on the curve $y = g(x)$.
* `Subject(G)` adds an isoperimetric side condition $\int G\,dx = c$ with the multiplier `lambda`.
* `IsExtremal`, `FirstVariation`, `SecondVariation` check curves; `Legendre()` gives the matrix $\partial^2 L/\partial y^{(n)}\partial y^{(n)}$.
  The Legendre condition (positive semidefinite for a minimum) is necessary only: no method claims a minimum.
* `Solve()` and `SolveSystem()` hand the equations to the differential equation solvers. Where those find no closed form (the catenary
  and the brachistochrone among them), the result says so and the equations and first integrals remain.

### Multiple integrals

The short form `f.Integrate((x, 0, 1), (y, 0, x))` lists the variables from the outermost to the innermost, as in
$\int_0^1\int_0^x f\,dy\,dx$ (`IteratedIntegrals.Integrate` takes them innermost first); a single integral is `f.Integrate(x, 0, 2)` or
`f.Integrate(x, 0..2)`. <xref:AxiomSharp.Calculus.IteratedIntegrals> evaluates iterated integrals from the inside out (Fubini); the bounds of an
inner integral may depend on the outer variables, as for a normal region
$\iint_B f\,dA = \int_a^b\int_{g(x)}^{h(x)} f(x, y)\,dy\,dx$. With a `CoordinateSystem` the transformation formula

$$
\int_B f\,d\mathbf x = \int_{B'} f(\mathbf x(\mathbf u))\,|\det J|\,d\mathbf u, \qquad
|\det J| = r \text{ (polar, cylindrical)}, \quad r^{2}\sin\theta \text{ (spherical)}
$$

is applied and a Cartesian integrand is rewritten in the new coordinates. `Properties` returns the mass
$m = \int\rho\,dV$ (area or volume for $\rho = 1$), the centre of mass $\bar x_i = \frac1m\int x_i\,\rho\,dV$ and the moments
of inertia $I_x = \iint y^{2}\rho\,dA$, $I_y$, $I_0 = I_x + I_y$ in the plane and $I_x = \iiint (y^{2}+z^{2})\rho\,dV$,
$I_y$, $I_z$ in space. If an inner antiderivative is not found, the rest is evaluated by nested adaptive Gauss–Kronrod
quadrature: on each subinterval the 15-point Kronrod rule $K_{15}$ and its embedded 7-point Gauss rule $G_7$ are applied,
$|K_{15} - G_7|$ estimates the local error, and the subinterval with the largest error (the propagated error of the inner integrals
included) is halved until the total is below $10^{-10}$ relative. Kinks of the integrand are thereby refined locally, and
`MultipleIntegralResult.ErrorEstimate` reports the estimate (a heuristic, usually pessimistic, not a proven bound).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#MultipleIntegrals)]

### Vector calculus

The class <xref:AxiomSharp.Calculus.VectorField> (components given as expressions) and the static class
<xref:AxiomSharp.Calculus.VectorCalculus> (working with `LinearAlgebra` vectors) provide

$$
\operatorname{grad}f = \nabla f, \qquad
\operatorname{div}\mathbf{F} = \sum_i \frac{\partial F_i}{\partial x_i}, \qquad
\operatorname{rot}\mathbf{F} = \Bigl(\frac{\partial F_3}{\partial y}-\frac{\partial F_2}{\partial z},\;
\frac{\partial F_1}{\partial z}-\frac{\partial F_3}{\partial x},\;
\frac{\partial F_2}{\partial x}-\frac{\partial F_1}{\partial y}\Bigr)
$$

(the curl needs three components; a plane field $\mathbf F = (P, Q)$ has the scalar curl
$\operatorname{rot}\mathbf F = \frac{\partial Q}{\partial x} - \frac{\partial P}{\partial y}$, the $z$-component of the curl of $(P, Q, 0)$:
`VectorField.ScalarCurl()`, `VectorCalculus.Curl(F, x, y)`) and the Laplacians in cylindrical and spherical coordinates (`VectorCalculus.CoordinateTransforms`). The
nested classes `GreensTheorem`, `StokesTheorem` and `DivergenceTheorem` only return the integrand of the right-hand
side; the integrals themselves and both sides of the theorems are computed by `FieldIntegrals` and
`IntegralTheorems` (below).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#VectorFieldDivergence)]

### Curvilinear coordinates

A coordinate system <xref:AxiomSharp.Calculus.CoordinateSystem> is given by the map
$\mathbf r(u_1,u_2,u_3) = (x, y, z)$ from the coordinates $u_i$ to Cartesian coordinates (in the plane two
coordinates). Everything else is derived symbolically from the map:

$$
J_{ij} = \frac{\partial x_i}{\partial u_j}, \qquad
g_{ij} = \frac{\partial\mathbf r}{\partial u_i}\cdot\frac{\partial\mathbf r}{\partial u_j} = (J^{T}J)_{ij}, \qquad
h_i = \sqrt{g_{ii}} = \Bigl|\frac{\partial\mathbf r}{\partial u_i}\Bigr|, \qquad
\mathbf e_i = \frac{1}{h_i}\frac{\partial\mathbf r}{\partial u_i}.
$$

The $h_i$ are the scale (Lamé) factors and $\mathbf e_i$ the local unit vectors. The system is *orthogonal* when
$g_{ij} = 0$ for $i \ne j$; then $ds^2 = \sum_i h_i^2\,du_i^2$, the volume element is $dV = h_1h_2h_3\,du_1\,du_2\,du_3$,
and the coordinate surface $u_1 = \text{const}$ has the surface element $dS = h_2h_3\,du_2\,du_3$. With
$H = h_1h_2h_3$ and the components $a_i$ of a field in the basis $\mathbf e_i$, the differential operators are

$$
\nabla f = \sum_i \frac{1}{h_i}\frac{\partial f}{\partial u_i}\,\mathbf e_i, \qquad
\nabla\cdot\mathbf a = \frac{1}{H}\sum_i \frac{\partial}{\partial u_i}\Bigl(\frac{H}{h_i}\,a_i\Bigr), \qquad
\Delta f = \frac{1}{H}\sum_i \frac{\partial}{\partial u_i}\Bigl(\frac{H}{h_i^{2}}\frac{\partial f}{\partial u_i}\Bigr),
$$

$$
(\nabla\times\mathbf a)_1 = \frac{1}{h_2h_3}\Bigl(\frac{\partial (h_3a_3)}{\partial u_2}-\frac{\partial (h_2a_2)}{\partial u_3}\Bigr)
\quad\text{and cyclically.}
$$

Predefined systems (with the domains in which the derived square roots are positive):

| System | Map | Scale factors | Volume element |
|---|---|---|---|
| `Cartesian`, `Cartesian2D` | $(x, y, z)$ | $1, 1, 1$ | $dx\,dy\,dz$ |
| `Polar` $(r, \varphi)$ | $(r\cos\varphi,\; r\sin\varphi)$ | $1, r$ | $r\,dr\,d\varphi$ |
| `Cylindrical` $(\rho, \varphi, z)$ | $(\rho\cos\varphi,\; \rho\sin\varphi,\; z)$ | $1, \rho, 1$ | $\rho\,d\rho\,d\varphi\,dz$ |
| `Spherical` $(r, \theta, \varphi)$ | $(r\sin\theta\cos\varphi,\; r\sin\theta\sin\varphi,\; r\cos\theta)$ | $1, r, r\sin\theta$ | $r^2\sin\theta\,dr\,d\theta\,d\varphi$ |

Here $r, \rho > 0$, $0 < \theta < \pi$ (polar angle measured from the $z$-axis) and $\varphi$ is the azimuth.
Any other map can be passed to the constructor, e.g. parabolic cylinder coordinates
$x = \tfrac12(u^2 - v^2)$, $y = uv$, $z = z$ with $h_u = h_v = \sqrt{u^2+v^2}$. Results are brought into a normal form:
rational functions in the coordinates, $\pi$, $\sin$, $\cos$ and roots, with $\sin^2 u + \cos^2 u = 1$ applied and
common factors cancelled, so that for example $\Delta r^2 = 6$ comes out as the constant $6$. `FromCartesianField`
rewrites a Cartesian expression in the new coordinates, `FromCartesianComponents` / `ToCartesianComponents` convert
vector components ($a_i = \mathbf e_i\cdot\mathbf A$, $\mathbf A = \sum_i a_i\mathbf e_i$), and `ToCartesianPoint`,
`FromCartesianPoint` and `TransformPoint` convert points (azimuth in $[0, 2\pi)$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VectorAnalysisExamples.cs#CurvilinearCoordinates)]

**Non-orthogonal systems.** If $g_{ij} \ne 0$ for some $i \ne j$ there is no orthonormal basis along the coordinate lines, and
fields are described by contravariant components $a^i$ ($\mathbf A = \sum_i a^i\,\partial\mathbf r/\partial u_i$, i.e.
$\mathbf a = J^{-1}\mathbf A$) or covariant components $a_i = g_{ij}a^j$. With the inverse metric $g^{ij}$ (`InverseMetricTensor`, from
the adjugate), $\sqrt g = \det J$ and the Christoffel symbols

$$
\Gamma^k_{ij} = \tfrac12 g^{kl}\bigl(\partial_i g_{jl} + \partial_j g_{il} - \partial_l g_{ij}\bigr)
$$

(`Christoffel(k, i, j)`; for a map into flat space $\Gamma^k_{ij} = (J^{-1}\partial_i\partial_j\mathbf r)^k$) the operators are

$$
(\nabla f)^i = g^{ij}\partial_j f, \qquad
\nabla\cdot\mathbf a = \frac{1}{\sqrt g}\partial_i\bigl(\sqrt g\,a^i\bigr) = \partial_ia^i + \Gamma^i_{ij}a^j, \qquad
\Delta f = \frac{1}{\sqrt g}\partial_i\bigl(\sqrt g\,g^{ij}\partial_j f\bigr), \qquad
(\nabla\times\mathbf a)^i = \frac{1}{\sqrt g}\,\varepsilon^{ijk}\partial_j a_k
$$

(`ContravariantGradient`, `ContravariantDivergence`, `Laplacian`, `ContravariantCurl`; `ToContravariantComponents`,
`FromContravariantComponents`, `LowerIndex`, `RaiseIndex` convert components). The sign of $\sqrt g = \det J$ cancels in the divergence
and the Laplacian and gives the orientation in the curl. `VolumeElement` is $\det J$ and `SurfaceElement(i)` is
$\sqrt{g_{jj}g_{kk} - g_{jk}^2}$. `Gradient`, `Divergence` and `Curl` with components in the orthonormal basis $\mathbf e_i$ exist
for orthogonal systems only, because that basis is not defined otherwise.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VectorAnalysisExamples.cs#NonOrthogonalCoordinates)]

### Line and surface integrals

<xref:AxiomSharp.Calculus.FieldIntegrals> computes integrals over parametrised curves
(<xref:AxiomSharp.Calculus.ParametricCurve>), surfaces (<xref:AxiomSharp.Calculus.ParametricSurface>) and solids
(<xref:AxiomSharp.Calculus.ParametricSolid>) by reducing them to iterated integrals over the parameters:

$$
\int_C f\,ds = \int_{t_0}^{t_1} f(\mathbf r(t))\,|\mathbf r'(t)|\,dt, \qquad
\int_C \mathbf F\cdot d\mathbf r = \int_{t_0}^{t_1} \mathbf F(\mathbf r(t))\cdot\mathbf r'(t)\,dt,
$$

$$
\iint_S f\,dS = \iint f(\mathbf r(u,v))\,|\mathbf r_u\times\mathbf r_v|\,du\,dv, \qquad
\iint_S \mathbf F\cdot d\mathbf S = \iint \mathbf F(\mathbf r(u,v))\cdot(\mathbf r_u\times\mathbf r_v)\,du\,dv,
$$

$$
\iiint_V f\,dV = \iiint f(\mathbf r(u,v,w))\,|\det J|\,du\,dv\,dw .
$$

A surface with two components is a plane region with $dA = |\det \partial(x,y)/\partial(u,v)|\,du\,dv$. The bounds
of the second parameter may depend on the first one (and those of the third on the first two), so regions such as
$0 \le x \le 1$, $x^2 \le y \le x$ are written directly (`ParametricSurface.PlaneRegion`); `CoordinateSystem.Region`
and `CoordinateSystem.Solid` build regions from a coordinate system. The orientation of a flux integral is given
by $\mathbf r_u\times\mathbf r_v$.

The integrand is first brought into the normal form described above; then each parameter is integrated
symbolically with the antiderivative engine, innermost first, and the bounds are inserted ($F(b) - F(a)$, which
requires a continuous integrand). If no antiderivative is found, the remaining parameters are integrated with a
nested adaptive Simpson rule in rational arithmetic and the result is flagged as approximate
(`FieldIntegralResult.IsExact == false`, `Exact == null`). Exact results may contain $\pi$ and roots, for example the
flux of $(x, y, z)$ through the unit sphere: $\mathbf r_\theta\times\mathbf r_\varphi = \sin\theta\,\mathbf e_r$,
$\mathbf F\cdot\mathbf e_r = 1$, so $\int_0^{\pi}\!\int_0^{2\pi}\sin\theta\,d\varphi\,d\theta = 4\pi$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VectorAnalysisExamples.cs#LineAndSurfaceIntegrals)]

### Integral theorems

<xref:AxiomSharp.Calculus.IntegralTheorems> computes both sides of

$$
\oint_{\partial D} P\,dx + Q\,dy = \iint_D \Bigl(\frac{\partial Q}{\partial x}-\frac{\partial P}{\partial y}\Bigr)dA
\quad\text{(Green)}, \qquad
\oint_{\partial S}\mathbf F\cdot d\mathbf r = \iint_S (\nabla\times\mathbf F)\cdot d\mathbf S \quad\text{(Stokes)},
$$

$$
\oint_{\partial V}\mathbf F\cdot d\mathbf S = \iiint_V \nabla\cdot\mathbf F\,dV \quad\text{(Gauss, divergence theorem)}
$$

independently and returns a <xref:AxiomSharp.Calculus.TheoremCheck> with both values, the contributions of the
boundary pieces and whether the two sides agree (exactly, or within the numerical tolerance when a side had to be
computed numerically). The boundary is generated from the parametrisation: the edges of the parameter rectangle,
traversed counterclockwise in the $(u, v)$-plane, and the six faces of the parameter box, each with the sign that
makes its normal point outward. For an orientation-preserving parametrisation ($\det J > 0$ inside the parameter
domain) this is the positively oriented boundary. Degenerate pieces (the centre $r = 0$ of the disk, the poles
$\theta = 0, \pi$) contribute zero, and the seam $\varphi = 0 \equiv 2\pi$ is traversed twice in opposite directions
and cancels. Explicit boundary curves or surfaces can be passed instead. Inside `Steps.Capture` the theorem is
reported as a worked solution: statement, every boundary piece, the curl or divergence, the iterated integrals and
the final comparison.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VectorAnalysisExamples.cs#IntegralTheorems)]

### Complex analysis

<xref:AxiomSharp.Calculus.ComplexAnalysis> treats a complex function $f(z)$, $z = x + iy$, through its real and
imaginary part, $f = u(x, y) + i\,v(x, y)$. `ComplexFunction.FromExpression(f, "z")` performs the split symbolically
(the variable `i` is the imaginary unit), using

$$
e^{x+iy} = e^{x}(\cos y + i\sin y), \qquad \sin(x + iy) = \sin x\cosh y + i\cos x\sinh y, \qquad
\frac{1}{x + iy} = \frac{x - iy}{x^2 + y^2},
$$

the analogous formulas for $\cos$, $\sinh$, $\cosh$, integer powers by repeated multiplication, and the principal
logarithm $\operatorname{Log} w = \ln|w| + i\operatorname{Arg} w$. The non-holomorphic functions $\bar z$ (`conj`),
$\operatorname{Re} z$, $\operatorname{Im} z$ and $|z|$ are accepted as well.

#### Cauchy–Riemann equations and holomorphy

$f = u + iv$ is complex differentiable at $z_0$ iff $u$, $v$ are (real) differentiable there and the
**Cauchy–Riemann equations**

$$
u_x = v_y, \qquad u_y = -v_x
$$

hold at $z_0$; then $f'(z_0) = u_x + i\,v_x$. $f$ is **holomorphic** at $z_0$ if it is complex differentiable on a whole
neighbourhood. `CauchyRiemann()` differentiates symbolically and brings the residuals $u_x - v_y$ and $u_y + v_x$ into a
rational/trigonometric normal form: if both reduce to $0$ the equations hold identically (`Holds`, `IsExact`); a residual
that is non-zero at a sample point refutes them rigorously. `IsHolomorphicAt(z0)` additionally requires that $u$, $v$
and their partial derivatives are defined at $z_0$; `IsComplexDifferentiableAt(z0)` checks the equations at the single
point. For $|z|^2 = x^2 + y^2$ the residuals are $2x$ and $2y$: complex differentiable at $0$, but holomorphic nowhere.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#CauchyRiemann)]

A real function $u$ is **harmonic** if $\Delta u = u_{xx} + u_{yy} = 0$; real and imaginary parts of holomorphic
functions are harmonic. `HarmonicFunctions.FindHarmonicConjugate` integrates $v_y = u_x$ in $y$ and fixes the remaining
function of $x$ from $v_x = -u_y$ (for $u = x^3 - 3xy^2$ it returns $v = 3x^2y - y^3$). `PoissonIntegral` evaluates the
solution of the Dirichlet problem in the unit disk,
$u(r,\theta) = \frac{1}{2\pi}\int_0^{2\pi}\frac{1 - r^2}{1 - 2r\cos(\theta - \varphi) + r^2}\,f(\varphi)\,d\varphi$, by the
trapezoidal rule (error of order $r^N$ for smooth $f$).

#### Möbius transformations

A **Möbius transformation** $T(z) = \frac{az + b}{cz + d}$ with $ad - bc \ne 0$ is a bijection of the extended plane
$\hat{\mathbb C} = \mathbb C \cup \{\infty\}$ with $T(-d/c) = \infty$ and $T(\infty) = a/c$. It is conformal and maps circles
and lines to circles and lines. Composition corresponds to the product of the coefficient matrices
$\begin{pmatrix} a & b \\ c & d \end{pmatrix}$, the inverse to $\begin{pmatrix} d & -b \\ -c & a \end{pmatrix}$.
<xref:AxiomSharp.Calculus.ComplexAnalysis.MobiusTransformation> has exact Gaussian-rational coefficients; a point is a
`ComplexOf<Rational>?`, with `null` for $\infty$.

* **Three points.** For distinct $z_1, z_2, z_3$ there is exactly one Möbius transformation with $T(z_k) = w_k$. It
  preserves the **cross ratio**, so it is obtained from
  $\frac{(w - w_1)(w_2 - w_3)}{(w - w_3)(w_2 - w_1)} = \frac{(z - z_1)(z_2 - z_3)}{(z - z_3)(z_2 - z_1)}$ as
  $T = S_w^{-1}\circ S_z$, where $S_z$ sends $z_1, z_2, z_3$ to $0, 1, \infty$ (`FromThreePoints`, `CrossRatio`).
* **Fixed points.** $T(z) = z$ means $cz^2 + (d - a)z - b = 0$; for $c \ne 0$
  $z = \frac{a - d \pm\sqrt\Delta}{2c}$ with $\Delta = (a - d)^2 + 4bc$, for $c = 0$ the point $\infty$ is fixed. The root is
  exact: Gaussian rational, $\sqrt{q}$, or $\sqrt{p + iq} = \sqrt{\tfrac{|\Delta| + p}{2}} + i\operatorname{sgn}(q)\sqrt{\tfrac{|\Delta| - p}{2}}$.
* **Classification** by the normalised trace $\tau = \frac{(a + d)^2}{ad - bc}$: parabolic ($\tau = 4$, one fixed point),
  elliptic ($0 \le \tau \lt 4$, conjugate to a rotation), hyperbolic ($\tau \gt 4$, conjugate to a dilation), loxodromic
  otherwise.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#Mobius)]

<xref:AxiomSharp.Calculus.SymbolicMobiusTransformation> has `ComplexExpression` coefficients (algebraic numbers such as $\sqrt2$,
$\pi$, or parameters). It applies, composes, inverts and builds the map through three points in the same way; quotients are
rationalised, $\frac pq = \frac{p\bar q}{|q|^2}$, and brought into the normal form of rational functions with roots, so identities
such as $T^{-1}\circ T = \mathrm{id}$ are decided exactly. `Classify` uses $\tau$ when it is a constant (the case $\tau = 4$ exactly)
and returns `null` when $\tau$ depends on parameters. `FixedPoints` gives the exact fixed points if the signs of the
real and imaginary part of $(a - d)^2 + 4bc$ are known; otherwise `FixedPointCases` lists them for every sign.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#SymbolicMobius)]

`ConformalMappings` also contains the exponential, logarithmic, power, square root, Joukowsky
$w = \frac12\left(z + \frac1z\right)$ and Cayley $w = \frac{z - i}{z + i}$ maps on `ComplexOf<Rational>` values.

#### Laurent series and singularities

A function holomorphic in an annulus $r_1 \lt |z - z_0| \lt r_2$ has a unique **Laurent series**
$f(z) = \sum_{n=-\infty}^{\infty} c_n (z - z_0)^n$ there; $\sum_{n \lt 0}$ is the principal part. For a rational function
`Laurent(f, z, z0, minPower, maxPower, radius)` decomposes $f$ into partial fractions
$q(z) + \sum_p\sum_k \frac{A_{p,k}}{(z - p)^k}$ with exact poles $p$ and expands each fraction by the binomial series
($w = z - z_0$, $\delta = p - z_0$):

$$
\frac{1}{(w - \delta)^k} = (-1)^k\sum_{n\ge0}\binom{n + k - 1}{k - 1}\frac{w^{n}}{\delta^{\,n+k}} \quad (|w| \lt |\delta|), \qquad
\frac{1}{(w - \delta)^k} = \sum_{n\ge0}\binom{n + k - 1}{k - 1}\frac{\delta^{\,n}}{w^{n+k}} \quad (|w| \gt |\delta|).
$$

Which expansion applies is decided exactly by comparing $|\delta|^2$ with $\rho^2$ for the circle $|z - z_0| = \rho$
(`radius`; without it the punctured disk around $z_0$ is used). The radius of convergence of the Taylor series of a rational
function is the distance to the nearest pole (`ComplexSeries.RadiusOfConvergence`, for example $\sqrt 2$ for
$1/(z^2 - 2)$ at $0$). `LaurentAt` takes an algebraic centre $z_0 \in \mathbb{Q}(\sqrt d, i)$ (an `AlgebraicNumber`), for example
the pole $\sqrt2$ of $\frac{1}{z^2 - 2} = \frac{1}{w(w + 2\sqrt2)} = \frac{\sqrt2}{4}w^{-1} - \frac18 + \frac{\sqrt2}{32}w - \dots$; all poles
must then lie in $\mathbb{Q}(\sqrt d, i)$ or $\mathbb{Q}(i)$. For $f = \frac{1}{z(z - 1)}$:

$$
f = -\frac1z - 1 - z - z^2 - \dots \quad (0 \lt |z| \lt 1), \qquad f = \frac{1}{z^2} + \frac{1}{z^3} + \dots \quad (|z| \gt 1).
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#LaurentSeries)]

**Letters in the function or the centre.** `LaurentCases(f, z, center, minPower, maxPower)` takes real letters, square roots and the
variable `i` as imaginary unit, also in the centre. With $w = z - z_0$ and $f = \frac{p_0 + p_1 w + \dots}{q_0 + q_1 w + \dots}$ the first
coefficient $q_k \ne 0$ gives $f = w^{-k}\sum_n s_n w^n$, $s_n = \frac{1}{q_k}\bigl(p_n - \sum_{j=1}^{n} q_{k+j}\,s_{n-j}\bigr)$.
Where the letters can make $q_k$ zero, another case follows with a pole of higher order. Each case also reports
`PoleDistances`, the distances from $z_0$ to the other poles for general values of the letters (their minimum is the radius of
convergence; empty: no other pole; `null`: not determined, as for an irreducible cubic factor or a quadratic one in $z - z_0$
with letters in its linear coefficient), and `OuterRadius` when the
radius is a single expression:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#LaurentCases)]

An isolated singularity $z_0$ is **removable** if the principal part vanishes, a **pole of order $m$** if $c_{-m} \ne 0$ and
$c_n = 0$ for $n \lt -m$, and **essential** if infinitely many $c_n$ with $n \lt 0$ are non-zero, as for
$e^{1/z} = \sum_{n \ge 0}\frac{1}{n!\,z^n}$. A **branch point** ($\sqrt z$, $\ln z$ at $0$) is not an isolated singularity.
`ClassifySingularity` decides rational functions exactly (order of $z_0$ as a root of the numerator minus that of the
denominator). For other expressions orders add under products and subtract under quotients, an entire transcendental
function ($e^w$, $\sin$, $\cos$, $\sinh$, $\cosh$) of an argument with a pole has an essential singularity, and the order of
an analytic sum whose terms may cancel ($e^z - 1$, $\sin z - z$) is the index of the first non-zero Taylor coefficient
$f^{(k)}(z_0)/k!$, evaluated to 30 digits (`IsExact` is then `false`).

**Residues at essential singularities.** At a point $z_0$, `ResidueAt` and `LaurentCoefficients` also take finite sums
$P(w) + \sum_j Q_j(w)\,g_j(c_j w^{-k_j})$ in $w = z - z_0$ with Laurent polynomials $P, Q_j$, rational $c_j \ne 0$, $k_j \ge 1$ and
$g_j \in \{\exp, \sin, \cos\}$. Each coefficient is a finite sum, for example
$\operatorname{Res}_{z=0} z^m e^{c/z} = c^{m+1}/(m+1)!$ for $m \ge -1$; the principal part is infinite, so you ask for the powers
you need. For $e^{aw + b/w + c}$ with rational $a, b \ne 0$ both halves of the exponent give infinite sums, which are Bessel
functions: $c_j = e^c\,a_j \sum_n \frac{(ab)^n}{n!\,(n+|j|)!}$ with $a_j = a^j$ for $j \ge 0$ and $b^{-j}$ otherwise, so
$\operatorname{Res}_{z=0} e^{z + 1/z} = I_1(2)$ ($J$ instead of $I$ for $ab \lt 0$).
The argument may also be $a + c\,w^{-k}$, separated by the addition theorems:
$\operatorname{Res}_{z=1}\cos\frac{z}{z-1} = -\sin 1$. And $\exp(c/w^k)$ may be divided by one linear factor $1 - w/p$ with rational
$p \ne 0$, for $0 \lt |w| \lt |p|$: with $i = j - m$ the coefficient of $w^j$ in $w^m e^{c/w^k}/(1-w/p)$ is
$p^{-i}\big(e^{c/p^k} - \sum_{n \lt N} \frac{(c/p^k)^n}{n!}\big)$, where $N$ is the number of $n \ge 0$ with $nk + i \lt 0$, so
$\operatorname{Res}_{z=0} \frac{e^{1/z}}{1-z} = e - 1$. Every other essential singularity (other products of two such functions,
other denominators, $\sin(z + 1/z)$, $\tan(1/z)$) gives `null`. So does $e^{z + 1/z^2}$, whose residue
$\sum_{n \ge 1} \frac{1}{n!\,(2n-1)!}$ has no closed form among the functions of the library.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#EssentialResidue)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#Singularities)]

**The point at infinity.** $f$ is classified at $\infty$ through $g(w) = f(1/w)$ at $w = 0$
(`ClassifySingularityAtInfinity`): a pole of order $m$ at $\infty$ means $f \sim c\,z^m$ (polynomials of degree $m$), a zero of
order $k$ means $f \sim c\,z^{-k}$, and $e^z$, $\sin z$ have essential singularities there. `LaurentAtInfinity` is the Laurent
series in the outermost annulus $|z| \gt R$ ($R$ the largest modulus of a pole), with finitely many positive powers; for
$\frac{z^2+1}{z-2} = z + 2 + \frac{5}{z-2}$ it is $z + 2 + \sum_{n\ge0} 5\cdot 2^n z^{-n-1}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusLimitsExamples.cs#LaurentAtInfinity)]

**Meromorphic quotients.** `ComplexAnalysis.LaurentCoefficients(f, z, z0, m, M)` returns the exact coefficients
$c_m, \dots, c_M$ around a real point $z_0$ built from rationals and $\pi$, for quotients, products and integer powers of
$z$, $\exp$, $\sin$, $\cos$, $\tan$, $\cot$ and the hyperbolic functions, and `ResidueCalculus.ResidueAt(f, z, z0)` returns
$c_{-1}$. With $w = z - z_0$ each part is a series whose coefficients lie in $\mathbb{Q}(\pi)$; since $\pi$ is transcendental,
a vanishing coefficient is decided exactly, so a quotient is divided after the first non-zero coefficient of its denominator:
$e^z/z^3$ has $c_{-1} = \frac12$, $1/\sin z$ has residue $-1$ at $\pi$, $z/(e^z - 1) = 1 - \frac z2 + \frac{z^2}{12} - \dots$
The result is `null` for essential singularities and branch points, for trigonometric functions whose argument at $z_0$ is not
a multiple of $\frac\pi2$ (hyperbolic ones: not $0$), and for sums of terms with different constant factors $e^{u(z_0)}$.

With letters, the function has to be a quotient $N/D$ of entire functions (polynomials, $\exp$, $\sin$, $\cos$, $\sinh$, $\cosh$;
$\tan$ and its relatives are split into sine and cosine). The coefficients come from derivatives at $z_0$. The order of the pole is
the first derivative of $D$ that is not 0; if the letters decide whether it vanishes, a `NotSupportedException` names the
expression to assume non-zero: $\operatorname{Res}_{z=0} e^z/\sin(az) = 1/a$ under `Assumptions.That(a.NotEqualTo(0))`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#MeromorphicResidues)]

**Integrals over a period.** For a rational $R$ without a pole on the circle, $t = \tan(x/2)$ turns
$\int_0^{2\pi}R(\cos x, \sin x)\,dx$ into the real-line integral
$\int_{-\infty}^{\infty}R\bigl(\frac{1-t^2}{1+t^2}, \frac{2t}{1+t^2}\bigr)\frac{2\,dt}{1+t^2}$, summed by residues (`PeriodicIntegral`, and
`PeriodicIntegralCases` with letters). On the real line `ImproperIntegrals.Evaluate` also uses residues (Jordan's lemma) for
$R(x)\cos ax$ and $R(x)\sin ax$ with a rational $a \ne 0$, $\deg Q \gt \deg P$ and no real pole. No principal value is taken there.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#PeriodicIntegrals)]

**Roots of binomials.** The poles from an irreducible factor $z^n - c$ (degree at most 24) are
$z_k = \sqrt[n]{|c|}\,e^{i\varphi_k}$, with $\varphi_k = 2\pi k/n$ for $c \gt 0$ and $\pi(2k+1)/n$ for $c \lt 0$. `Residues` writes them
with radicals and cosines, for repeated poles and with a factor $e^{\lambda z}$, such as
$\operatorname{Res}_{z_k}\frac{z}{(z^4 - 3)^2} = -\frac{1}{72}z_k^2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#BinomialResidues)]

Poles may also be given by radicals of positive rationals. All radicals are placed in one number field, so equal poles
written differently are merged and cancelled factors are recognised exactly. A binomial factor $z^n - b$ with
$n \in \{3, 4, 6\}$ and rational $b$ splits in the same field, which then holds $\sqrt[n]{|b|}$ and the square root in the $n$-th
roots of unity, so $\frac{1}{(z - \sqrt[3]2)(z^3 - 2)}$ has a double pole at $\sqrt[3]2$ and two simple ones.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#MixedRadicalResidues)]

A complex rational exponent
$e^{(a + ib)z}$ is accepted with rational coefficients.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#RadicalPoleResidues)]

### Cauchy principal values

For $f = R$, $R\cos ax$ or $R\sin ax$ with simple real poles, `ResidueCalculus.CauchyPrincipalValue(f, x)` is

$$\operatorname{PV}\int_{-\infty}^{\infty} f = 2\pi i \sum_{\operatorname{Im} z_k \gt 0} \operatorname{Res} + \pi i \sum_{\operatorname{Im} z_k = 0} \operatorname{Res}$$

(with $e^{i|a|z}$ for the trigonometric factor), and `CauchyPrincipalValue(f, x, from, to)` integrates over a finite interval.
`RealIntegral`, `FourierIntegral` and `ImproperIntegrals` never return a principal value.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#PrincipalValues)]

#### Logarithm and powers

With the principal argument $\operatorname{Arg} z \in (-\pi, \pi]$ (branch cut along the negative real axis) the
logarithm is multivalued:

$$
\log_k z = \ln|z| + i(\operatorname{Arg} z + 2\pi k), \qquad z^{w} = e^{w\log_k z}, \qquad k \in \mathbb{Z},
$$

$k = 0$ giving the principal values. An integer $w$ gives one value of $z^w$, $w = p/q$ in lowest terms gives $q$ values
(the $q$-th roots, `Roots`), any other $w$ infinitely many (`DistinctPowerValues`). <xref:AxiomSharp.Calculus.ComplexAnalysis.Branches>
returns these values for Gaussian-rational $z$ as exact expressions: $\operatorname{Arg}$ is a multiple of $\frac{\pi}{4}$ on the
axes and diagonals and $\arctan\frac ba$ (corrected by $\pm\pi$ for $a \lt 0$) otherwise, and $\ln|z|$ is $\ln r$ when $|z| = r$
is rational. For symbolic or algebraic $z = a + ib$ (`ComplexExpression`) constant parts are decided by their signs in the same way;
with free parameters the half-angle form $\operatorname{Arg} z = 2\arctan\frac{b}{|z| + a}$ is used, which is valid everywhere off the
negative real axis.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComplexFunctionsExamples.cs#LogarithmBranches)]

#### Special functions of a complex argument

`SpecialComplexFunctions` computes, in rational arithmetic to `EvaluationContext.Digits` digits: $\Gamma(z)$ by Stirling's
series after the shift $\Gamma(z) = \Gamma(z + N)/\prod_{j \lt N}(z + j)$ and the reflection $\Gamma(z)\Gamma(1 - z) = \pi/\sin\pi z$;
$\zeta(s)$ by the accelerated alternating series $\zeta(s) = (1 - 2^{1-s})^{-1}\sum_{k\ge1}(-1)^{k-1}k^{-s}$ and the functional
equation; $\operatorname{erf} z$ by its power series; the branches $W_k$ of $We^{W} = z$ by Halley's iteration; and
Weierstrass' $\wp$ by its Laurent series at $z/2^j$ followed by the duplication formula
$\wp(2u) = \frac{(6\wp^2 - g_2/2)^2}{4(4\wp^3 - g_2\wp - g_3)} - 2\wp(u)$, after reducing $z$ modulo the period lattice
$\Lambda = \mathbb{Z}\omega_1 + \mathbb{Z}\omega_2$ to the point of $z + \Lambda$ nearest to $0$. The periods (`WeierstrassPeriods`) come from
the roots $e_1, e_2, e_3$ of $4t^3 - g_2t - g_3$ and the arithmetic–geometric mean, $\Omega = \pi/M(\sqrt{e_i - e_k}, \sqrt{e_i - e_j})$
(for $g_2 = 4$, $g_3 = 0$: $\pi/M(\sqrt2, 1) = 2.62205\ldots$), each checked by $\wp(z_0 + \Omega) = \wp(z_0)$, Gauss-reduced and refined
by halves that are periods as well. After the reduction all points $z'/2^i$ of the duplication lie in the half Voronoi cell of $0$,
away from the half periods where $\wp' = 0$ makes the denominator vanish, so $\wp$ stays accurate next to every lattice point. Line and circular contour integrals of
`ComplexIntegration` uses the composite Simpson rule for line integrals (error $O(h^4)$) and the trapezoidal rule for circles (geometric convergence); `TaylorCoefficients` differentiates $f = u + iv$ symbolically
($f^{(n)} = \partial_x^n u + i\,\partial_x^n v$).

#### Residues

If $f$ has an isolated singularity at $z_0$, its Laurent series $f(z) = \sum_{k=-\infty}^{\infty} c_k (z - z_0)^k$ defines the
residue $\operatorname{Res}_{z_0} f = c_{-1}$. At a pole of order $m$

$$
\operatorname{Res}_{z_0} f = \frac{1}{(m-1)!}\lim_{z\to z_0}\frac{d^{\,m-1}}{dz^{\,m-1}}\Bigl[(z - z_0)^m f(z)\Bigr],
$$

for a simple pole of $f = P/Q$ simply $P(z_0)/Q'(z_0)$. `ComplexAnalysis.ResidueCalculus` handles $f(z) = R(z)\,e^{\lambda z}$
with a rational function $R = P/Q$ (rational coefficients) and rational $\lambda$. The poles are the exact roots of $Q$
(see the inverse Laplace transform), and the limit is evaluated without limits: $(z - z_0)^m f(z)$ is expanded into its
Taylor series at $z_0$ by exact polynomial division in $\mathbb{Q}(\sqrt d, i)$, and the coefficient of $(z - z_0)^{m-1}$ is
the residue (with $e^{\lambda z} = e^{\lambda z_0}\sum_k \lambda^k (z-z_0)^k/k!$ for the exponential factor).

A simple **irreducible cubic factor** $q$ of $Q$ has roots outside every field $\mathbb{Q}(\sqrt d, i)$. It is split off first,
$R = \frac{P_0}{Q_0} + \frac{N}{q}$ with $N = P\,Q_0^{-1} \bmod q$ (Bézout identity), and at each root $\rho$ of $q$ the residue is

$$
\operatorname{Res}_\rho \frac{N}{q}e^{\lambda z} = \frac{N(\rho)}{q'(\rho)}e^{\lambda\rho} = r(\rho)\,e^{\lambda\rho},
\qquad r = N\,(q')^{-1} \bmod q,\ \deg r \le 2 ,
$$

with $\rho$ in Cardano's or the trigonometric form (`CubicFormula` in Core) and, for the pair $\rho = \sigma \pm i\omega$,
$r(\sigma + i\omega) = r_0 + r_1\sigma + r_2(\sigma^2 - \omega^2) + i\,\omega(r_1 + 2r_2\sigma)$. For example $\operatorname{Res}_\rho\frac{1}{z^3 - 2} = \frac{1}{3\rho^2} = \frac{\rho}{6}$.
A repeated factor $q^m$ gives poles of order $m$ with the principal part $\sum_l a_{-l}(\rho)(z - \rho)^{-l}$ computed in
$\mathbb{Q}(\rho)$ (see the inverse Laplace transform) and
$\operatorname{Res}_\rho = e^{\lambda\rho}\sum_{l=1}^{m} a_{-l}(\rho)\,\frac{\lambda^{l-1}}{(l-1)!}$; for $\frac{1}{(z^3 - 2)^2}$ it is $-\frac{\rho}{18}$.
`ContourIntegral` decides whether such a root lies inside the circle from approximations of increasing accuracy (up to 240 digits);
`RealIntegral` and `FourierIntegral` reject them, since a cubic always has a real root (a pole on the path of integration).

**Factors without simple roots**, such as $x^4 + x + 1$, need no formula for the roots. For a non-real root the principal root gives
$i\operatorname{sgn}(\operatorname{Im}\alpha) = -\frac{\sqrt{-\alpha^2}}{\alpha}$, so the sum over the upper half-plane becomes a sum over **all** roots
(a <xref:AxiomSharp.Core.Solving.RootSumExpression>):

$$
\int_{-\infty}^\infty \frac{P(x)}{q(x)}\,dx = -\pi\sum_{q(\alpha)=0}\frac{P(\alpha)}{q'(\alpha)}\,\frac{\sqrt{-\alpha^2}}{\alpha},
\qquad e^{i\operatorname{sgn}(\operatorname{Im}\alpha)\,w\alpha} = e^{-w\sqrt{-\alpha^2}} .
$$

`RealIntegral`, `FourierIntegral`, `Transforms.Fourier` and `ImproperIntegrals` use it; a real root of $q$ is excluded by Sturm's theorem. `ContourIntegral` adds all residues of
such a factor when the circle encloses all of its roots.

**Letters as coefficients.** `RealIntegralCases` and `Transforms.Fourier.TransformCases` return one value per case of the signs of the letters. Cases in which the integral diverges are not
listed. With $u = x - h$

$$
\int_{-\infty}^\infty\frac{Bu + C}{(u^2 + \omega^2)^l}\,dx = \frac{C\,\pi}{4^{l-1}\,\omega^{2l-1}}\binom{2l-2}{l-1},
$$

and the Fourier transform follows from $G_1 = \frac\pi\omega e^{-\omega|w|}$ and $G_l = -\frac{1}{2\omega(l-1)}\frac{\partial G_{l-1}}{\partial\omega}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#HalfPlaneSums)]

The **residue theorem** states $\oint_C f\,dz = 2\pi i\sum_k \operatorname{Res}_{z_k} f$ for a positively oriented closed curve
$C$ enclosing the poles $z_k$ (and no pole on $C$). `ContourIntegral` applies it to circles $|z - c| = r$, deciding exactly
which poles lie inside. Two classes of real integrals follow by closing the real axis with a large half circle:

$$
\int_{-\infty}^{\infty} R(x)\,dx = 2\pi i\sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}_{z_k} R
\quad(\deg Q \ge \deg P + 2),\qquad
\int_{-\infty}^{\infty} R(x)\,e^{iax}\,dx = 2\pi i\sum_{\operatorname{Im} z_k \gt 0}\operatorname{Res}_{z_k}\bigl(R\,e^{iaz}\bigr)
\quad(a \gt 0,\ \deg Q \ge \deg P + 1),
$$

provided $Q$ has no real roots. The second one (Jordan's lemma; for $a \lt 0$ the lower half-plane is used) yields
$\int R\cos ax\,dx$ as real and $\int R\sin ax\,dx$ as imaginary part. For example $\int_{-\infty}^{\infty}\frac{dx}{1+x^4}$: the
poles in the upper half-plane are $e^{i\pi/4}$ and $e^{3i\pi/4}$ with residues $-\frac{z_k}{4}$, whose sum is
$-\frac{i\sqrt2}{4}$, so the integral is $2\pi i\cdot(-\frac{i\sqrt2}{4}) = \frac{\pi}{\sqrt 2}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#ResidueIntegrals)]

### Quotients of elementary functions

`Residues(f, z, center, radius)`, `ContourIntegral` and `ComplexSeries.RadiusOfConvergence` also take $f = g/h$ with an entire
$g$ (polynomials, $\exp$, $\sin$, $\cos$, $\sinh$, $\cosh$) and a product $h$ of powers of polynomials with roots in quadratic
fields, of $\sin$, $\cos$, $\sinh$, $\cosh$ of $az+b$ ($a \ne 0$ rational, $b = p + q\pi$), of $s\,e^{az+b} + t$ ($s$, $t \ne 0$ rational, such as $2e^z - 4$ or $e^{z+1} - 1$) and of exponentials;
$\tan$, $\cot$ and the like count as quotients. The singularities are then points $\alpha + (x + iy)\pi + r\ln b$ with algebraic
$\alpha$ and rational $x$, $y$, $r$; this form is unique by Baker's theorem, and their position relative to a circle is decided
exactly (or refused). Away from the real axis each factor is written as $w^\mu g(w)$ with $g(0) \ne 0$ at $w = z - z_0$, and the
residue at a pole of order $m$ is the coefficient of $w^{m-1}$ in the quotient of these Taylor series: $\frac{1}{(e^z-1)^2}$ has a
double pole with residue $-1$ at $2\pi i$, and $\frac{1}{e^z - 2}$ the residue $\frac12$ at $\ln 2 + 2\pi i k$. This goes up to
order 8, and above order 1 it needs a numerator whose zeros are known (not a sum such as $e^z + z$).
With such a numerator a simple pole off the real axis may be removable: the point is left out if its residue simplifies to
zero ($\frac{\cosh z + 1}{\sinh z}$ is regular at $i\pi$), listed if the residue is not zero at 50 digits, and otherwise the
call is refused.

`RadiusOfConvergence` only has to know whether a singularity is there. At a denominator zero off the real axis it decides the
order of the zero of such a numerator from its derivatives: a polynomial with rational coefficients is evaluated exactly at an
algebraic point, and cannot vanish at an algebraic number plus a nonzero rational multiple of $\pi$ or $i\pi$; any other value
is zero if it simplifies to zero and nonzero if 50 digits separate it from zero. So $\frac{e^z + z}{z^2+1}$ has radius $1$ at
the origin, and $\frac{e^{z^2+1} - 1}{(z^2+1)(z-3)}$ radius $3$. If neither test works, the call is refused.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransformsExamples.cs#ElementaryResidues)]

## Variables as objects

Members that take a variable accept the variable object; results contain the object the caller passed, and two variables of the same
name stay apart. This covers also the polar area and arc length, the economic applications, `SubstitutionIntegration` and the
trigonometric, hyperbolic, Weierstrass and Euler substitutions with a new variable, the Poisson integral,
`ComplexFunction.FromExpression(f, z, x, y)` and `SolveHomogeneous(f, x, y, u)`. The overloads with names are for input read at run time.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusAnalysisExamples.cs#VariableObjects)]

## Exact vs. approximate

| Area | Result type | Exact? |
|---|---|---|
| `Differentiate`, `NthDerivative`, `LeibnizRule`, `MaclaurinSeries` | `Expression` | exact, symbolic; evaluates exactly for polynomials and `exp`/`sin`/`cos` at rational points where Core's evaluation is exact (`sin 0`, `exp 0`) |
| `Integration.Antiderivative`, `DefiniteIntegral.Compute`, `IntegralTables`, `IntegralRules` | `Expression` | exact when a rule applies, otherwise unevaluated |
| `NumericalIntegration`, `MultipleIntegration`, `IntegralApplications` | `Rational` / result object | approximation, but computed in exact rational arithmetic (nodes and weights of Gauss rules are rational approximations); `IntegralApplications` is exact (or 30 digits with $\pi$) when an antiderivative exists |
| Sequence limits, series sums, convergence verdicts | `Rational` / `ConvergenceResult` | numerical estimate (last term or averaged ratio), no proof |
| Euler / Runge-Kutta on `OrdinaryDifferentialEquations` | `ODESolution` | rational arithmetic, truncation error of the method; `ToDouble()` for display |
| Laplace, Fourier and Z-transforms, their inverses, `SolveInitialValueProblem`, `SolveDifferenceEquation`, `FourierSeries` | `Expression` / `ComplexExpression` | exact ($\pi$, $e^{a}$, $\sqrt d$ stay symbolic); the `Verified` flags and the Parseval check are numerical |
| `ComplexAnalysis.ResidueCalculus` | `ComplexOf<Rational>` / `ComplexExpression` / `Expression` | exact |
| ODE solution formulas (`LinearODESolver`, first-order solvers) | `Expression` | exact where a closed form exists |
| `CoordinateSystem` operators, scale factors | `Expression` / `Vector` | exact, symbolic normal form |
| `FieldIntegrals`, `IntegralTheorems` | `FieldIntegralResult`, `TheoremCheck` | exact (with $\pi$, roots) when every parameter has an antiderivative, otherwise adaptive Simpson (flagged) |
| `ComplexFunction.FromExpression`, `CauchyRiemann`, `MobiusTransformation`, `Laurent`, `Branches` | `Expression` / `ComplexOf<Rational>` | exact; `ClassifySingularity` exact for rational functions, otherwise with numerically evaluated Taylor coefficients |
| `SpecialComplexFunctions`, `ComplexIntegration`, `PoissonIntegral` | `ComplexOf<Rational>` / `Rational` | approximate to the context's digits (rational arithmetic) |
| `CurveAnalysis.NumericalMethods` | `double` | floating point |

`NumericalMethods.NewtonMethod` and `SecantMethod` with a rational start value and `digits` iterate in rational arithmetic.
`ValueAt(x)` of a differential equation returns a `double`; `ValueAt(x, digits)` returns a `Rational` with that many
correct decimals (see [differential equations](../articles/solving.md#differential-equations)).

## Worked solutions (steps)

Inside `Steps.Capture` the module records a worked solution: one step per differentiation rule (sum, constant
factor, product, quotient, power, chain rule, table entry), the integration rule, table entry, substitution or
partial fraction decomposition used, the method of a limit (cancellation, substitution, L'Hôpital, pole sign),
convergence tests, Taylor coefficients, and for differential equations the method, the characteristic polynomial,
its roots and the constants $C_1, C_2, \dots$ of the general solution; for transforms every table entry and theorem
applied, the poles, the partial fraction decomposition and the term of each pole; for residues the order of each
pole, its residue and the poles enclosed by the contour. Outside a capture nothing is recorded.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CalculusExamples.cs#WorkedSolutionsWithSteps)]

## Behaviour by design

These are deliberate properties of the implementation rather than missing features:

* `Differentiate` tidies its result (constant folding, collecting coefficients) but does not fully simplify.
  Unknown functions give `name'(arg)`. `DifferentialCalculus.Differentiate` (older API) leaves unsupported shapes as an
  unevaluated `DerivativeExpression`, and `DerivativeExpression.Evaluate` then throws `NotSupportedException`.
* `ExtremaFinder.FindCriticalPoints` searches an interval (default $[-10, 10]$) for non-polynomials; use
  `CurveAnalysis.AnalyzeFunction` for an exact discussion.
* `CurveAnalysis` finds zeros that no algebraic rule covers (for example of $x + \sin x$ or $e^{x} - x - 2$) as
  [certified real roots](core.md#certified-real-roots). Only if the roots on the whole line are not proved, it uses a window ($[-10, 10]$ unless given),
  and the behaviour at infinity is then not discussed. The periodicity test knows $\sin$, $\cos$, $\tan$, $\cot$, $\sec$, $\csc$ of linear arguments
  only. Sign charts use one sample point per interval, which is rigorous when all zeros of the derivative are proved.
* The algebra of limits reads the sign of a vanishing non-rational factor off a few points close to the limit
  point; L'Hôpital's rule is applied at most a dozen times per limit.
* `IntegralApplications` uses the fundamental theorem when an antiderivative exists (splitting $|f|$ at the zeros
  of $f$) and falls back to the adaptive Simpson rule otherwise; the fallback is approximate.
* `IteratedIntegrals` assumes that the bounds describe the region correctly (lower $\le$ upper) and that $\det J$ keeps
  its sign on it (the sign is taken at one interior point); the quadrature fallback is floating point (about 12 digits at
  best) with an estimated, not proven, error.
* `SpecialFunctionIntegrals` gives closed forms of $\Gamma$ only at positive integers and half-integers (otherwise
  `gamma(s)` stays symbolic), and the table does not match integrands: the entries are called by name.
* `AnalyzeConvergence` and `ComputeLimit` without a formula extrapolate numerically from finitely many terms
  (ratio test, Gauss test, Leibniz test, Richardson extrapolation). Borderline cases are reported as inconclusive,
  and pathological sequences can still fool them. A sequence with a `Formula` is evaluated symbolically.
* The Z-transform of $\sin\omega n$ with a transcendental $\cos\omega$ (for example $\omega = 1$) is computed, but cannot be
  inverted (only coefficients in $\mathbb{Q}$ or one field $\mathbb{Q}(\sqrt d)$ are).
* Linear systems $\mathbf x' = A\mathbf x + \mathbf b$ need a constant matrix: for variable coefficients the fundamental matrix
  has no closed form in general.
* The Robin heat and wave solutions carry rational approximations of the transcendental eigenvalues and coefficients (no general
  term in $n$).
* `ClassifyPDE` returns `Unknown` for coefficients that depend on the variables; use `ClassifyAt(point)`.
* `VectorField.IsConservative` decides $\partial_i F_j = \partial_j F_i$ exactly for rational components (canonical normal form)
  and when the normal form (rational in $\sin$, $\cos$, roots) of the difference is $0$; a non-zero normal form of transcendental
  components (for example with $e^{x+y}$ against $e^xe^y$) is checked by evaluation at several rational points.
* The nested classes `VectorCalculus.StokesTheorem`, `GreensTheorem`, `DivergenceTheorem` return integrands only;
  use `IntegralTheorems` to compute both sides.
* `ComplexFunction.FromExpression` writes $\operatorname{Arg} w$ as $\arctan(v/u)$, which is the principal argument only for
  $\operatorname{Re} w \gt 0$ (elsewhere it differs by the constant $\pm\pi$, so derivatives and the Cauchy–Riemann test are
  unaffected); functions other than the listed elementary ones are rejected. A "holds" verdict of `CauchyRiemann` that
  the normal form cannot confirm rests on evaluation at sample points (`IsExact == false`).
* `SpecialComplexFunctions` are approximations to the requested digits; $\zeta$ needs more terms as $|\operatorname{Im} s|$
  grows and $\operatorname{erf}$ uses about $0.87|z|^2$ guard digits.

## Values and variables by object

`MultivariableFunction.Evaluate` takes values by variable in any order, and `SecondOrderPDE` takes its two variables.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ReferenceArgumentExamples.cs#ByVariable)]

## Limitations and known issues

Genuine gaps, checked against the implementation (design decisions and numerical fallbacks are listed under
[Behaviour by design](#behaviour-by-design)):

* **Rounded values:** `LimitValue.Value` of an irrational limit is a rounding to 30 digits (`IsExact` is `false`); the exact
  term is `Symbolic` or `ToExpression()`. `CriticalPoint.IsExact` is `false` for the points of Newton's method, even if
  they look exact.
* **Adaptive integration:** the method is explicit and not suited to stiff equations; the accumulated error is not
  estimated. Events are found from 8 samples per step and a search around every smallest absolute value: several zeros
  without such an extremum within an eighth of a step can be missed (limit the longest step), and a contact closer to
  zero than the tolerance is reported as a touch.
* **Definite integrals with letters:** continuity is decided for denominators, logarithms and roots that are linear in the
  integration variable, for factors without letters, and where the assumptions give a sign. Otherwise (for example
  $1/(t^2 + k^2)$, $\tan kt$, $t^a$ or a function such as `gamma`) `Continuity().IsDecided` is false and a step says so;
  the value is then not certified. Conditions from different parts are not checked against each other.

* **Calculus of variations:** one independent variable (no field theories); side conditions are integrals only (no differential or
  inequality constraints); no Jacobi (conjugate point) condition and no sufficiency test; `SolveSystem()` takes first derivatives
  only; equations with roots are not simplified, so they can be longer than the textbook form.
* **Fluent forms:** the range in `f.Integrate(x, 0..2)` takes non-negative integers only (a C# `Range`; otherwise
  `f.Integrate(x, lower, upper)`). Polynomial systems
  are solved by `(e1, e2).Solve(x, y)` from [AlgebraicStructures](algebraic-structures.md).

**Integration**

**Binomial differentials.** For $\int x^m(a + bx^n)^p\,dx$ with rational $m$, $n \ne 0$, $p$ and nonzero constants $a$, $b$ (rationals, letters, or products of them, free of $x$; also after rewriting such as $\frac{1}{\sqrt{x^3 + 1}} = x^0(1 + x^3)^{-1/2}$) the
integral is elementary exactly when one of $p$, $\frac{m+1}{n}$, $\frac{m+1}{n} + p$ is an integer (Chebyshev's theorem); otherwise `RischIntegration` returns `NotElementary`.
In the three elementary cases a substitution gives a rational integrand: $x = t^s$ for $p \in \mathbb{Z}$ ($s$ the common denominator of $m$ and $n$); $a + bx^n = t^s$ for $\frac{m+1}{n} \in \mathbb{Z}$
($s$ the denominator of $p$); $ax^{-n} + b = t^s$ for $\frac{m+1}{n} + p \in \mathbb{Z}$. So $\int\frac{x^2\,dx}{\sqrt{1 + x^3}} = \frac23\sqrt{1 + x^3}$ is elementary, while
$\int\frac{dx}{\sqrt{x^3 + 1}}$ and $\int\sqrt[3]{1 + x^2}\,dx$ ($\frac{m+1}{n} = \frac12$, $\frac{m+1}{n} + p = \frac56$) are proved not elementary. Letters as $a$, $b$ are allowed: the decision depends only on $m, n, p$, so $\int\frac{dx}{\sqrt{x^3 + a}}$ and $\int\sqrt{a + bx^3}\,dx$ are `NotElementary` for every nonzero $a$, $b$.
In the elementary cases the substitutions run with $a$, $b$ as parameters, for example $\int\frac{x^2\,dx}{\sqrt{a + bx^3}} = \frac{2}{3b}\sqrt{a + bx^3}$ and $\int\sqrt{x}\,(a + bx)\,dx$; if the rational integrator needs a square root of a parameter
(as for $\int\frac{dx}{x\sqrt{a + bx^2}}$) the result is `Undecided` unless the sign is declared with `Assumptions.That`: then the inner integral uses $\pm q^2$ as above, so with $a > 0$ the integral is
$\frac{1}{2\sqrt a}\ln\left|\frac{\sqrt{a + bx^2} - \sqrt a}{\sqrt{a + bx^2} + \sqrt a}\right|$ and with $a < 0$ it is $\frac{1}{\sqrt{-a}}\arctan\frac{\sqrt{a + bx^2}}{\sqrt{-a}}$; $\int\frac{dx}{\sqrt{a + bx^2}}$ is decided for $b > 0$ and for $b < 0, a > 0$. Results with fractional powers of $x$ hold for $x > 0$.


* The Risch algorithm decides the transcendental case over $\mathbb{Q}$ and sums $\sum_k R_k(x)e^{ik\theta(x)}$ with a polynomial $\theta$. For other trigonometric integrands and for
  roots an antiderivative may be found, but a failure is no proof: $\int\sqrt{x}\tan x\,dx$ is `Undecided` (the tangent is decided only with a polynomial argument and above at most one exponential or logarithm, see above). Only binomial differentials $\int x^m(a + bx^n)^p\,dx$ (rational $m, n, p$; $a, b$ rational or letters) are decided among the roots (see below); other algebraic integrands are `Undecided` unless they are elliptic of the form $\frac{A(x)}{\sqrt{P(x)}}$. Symbolic constants such as $\pi$, $e^{2}$ or $\ln 2$
  are `Undecided` in `RischIntegration`, too (the public `Integrate` returns closed forms for constant factors such as $\int\frac{\ln 2}{x^2+1}\,dx$ and $\int e^{2}x\,dx$, tested); letter parameters are part of the constant field and give generic answers (see above), except that residues needing a square root of a
  parameter expression of undecided sign (no declared sign: $\int\frac{dx}{x^2 + a}$) are `Undecided`; a residue polynomial of degree $\ge 3$ over $\mathbb{Q}(a, \dots)$ is a root sum for rational functions of $x$ with a square-free denominator, and `Undecided` in extensions by a logarithm or exponential. Residues that are roots of an irreducible cubic, of a quartic not splitting over a
  field $\mathbb{Q}(\sqrt d, i)$ or of degree $\ge 5$ are supported for rational functions (as a sum over the roots) and in an extension by a logarithm or an exponential over $\mathbb{Q}$
  only for integrands $k(t)\,Dt/d(t)$ with $k, d \in \mathbb{Q}[t]$ (for example $\frac{1}{x(\ln^3 x + \ln x + 1)}$ or $\frac{e^x}{e^{3x} + e^x + 1}$, a sum
  of $\ln(t - \alpha)$ over the roots of $d$); otherwise they stay `Undecided` (with parameters see above). Undecided, too, are limited integration over a transcendental
  coefficient field and the cancellation cases of the Risch differential equation above $\mathbb{Q}(x)$
  (`RischIntegrationTests.Unsupported_inputs_are_undecided`).
* Elliptic integrals are found only in the Legendre forms above (first and second kind with a linear amplitude or the amplitude $\arcsin x$); the third kind $\Pi$ only with a pole $1/(1 - nx^2)$ or $1/(1 - n\sin^2 g)$ on the first-kind forms, poles at rational points of cubic and quartic radicands with rational roots, and the pole $1/(a + bT)$ above (no second-kind or imaginary-modulus variants, no irrational or letter poles on a cubic radicand such as $\frac{1}{(x^2+1)\sqrt{x^3-x}}$), other moduli such as $K \gt 1$, a letter quartic that is not a product of factors $\alpha - \beta x^2$ with rational $\beta$ and non-standard combinations stay unevaluated. For cubics and quartics without an even-power form, only the cases of "Cubics and quartics at their roots" are reduced: the real roots of $P$ must be rational (and a quartic without real roots must factor over $\mathbb{Q}$ or be even), the poles must be rational (no irreducible quadratic factor in the denominator), no poles for an even quartic with two non-rational complex factors, $|h| \le 5$, degrees of numerator and denominator at most 16; letter coefficients are not covered. The forms with complex roots are large expression trees: the search for an elementary antiderivative before them can take minutes for repeated poles.
* Genus 2 ($y^2 = P$, $\deg P \in \{5, 6\}$): third kind decided by the torsion criterion for rational poles and rational residues at infinity; poles over irrational points, a non-square leading coefficient with residue at infinity, coefficients with letters and searches beyond 60 unknowns stay `Undecided` (`HyperellipticReductionTests`).
* $R(x, \sqrt{ax^2 + bx + c})$ is always decided when the conic has a rational point (square $a$ or $c$, or a rational root). Without one, common cases are
  decided too (for example $\frac{1}{\sqrt{2x^2+3}}$ and $\frac{1}{(x^2+1)\sqrt{2x^2+3}}$), but that is not guaranteed; the same holds for several different radicals.
  Radicals mixed with exponentials are decided for one exponential $e^{rx}$ with rational $r \ne 0$ and a radicand that is linear in $x$ with rational coefficients, when the exponent is exactly $rx$
  (`ExponentialOverRoot`: $\int\sqrt{x}\,e^x\,dx$ and $\int\frac{e^x}{\sqrt{x+1}}\,dx$ are `NotElementary` by Liouville's theorem, since the
  equations $a' + ra = A$ and $b' + (r + \frac{q'}{2q})b = B$ for $e^{rx}(a + b\sqrt q)$ have no rational solution; $\int e^x\bigl(\sqrt{x+1} + \frac{1}{2\sqrt{x+1}}\bigr)dx = e^x\sqrt{x+1}$ is elementary).
  Other radicals mixed with transcendental functions (such as $\sqrt{x}\sin x$ or $e^x\sqrt{x^2+1}$, and also $\sqrt{x}\,e^{x+1}$) may stay `Undecided`. It may also give root sums ($\sum_{\alpha^4 = -1/3}\dots$) instead of arctangents; $\int\frac{A(x)}{\sqrt{P(x)}}\,dx$ with a polynomial $A$ and a square-free $P$ of degree 3 is decided (for degree 4 only when the reduction leaves a constant);
  the third kind $\frac{A}{B\sqrt P}$ with rational poles is decided when a pole is a point of infinite order ($\frac{1}{(x - 1)\sqrt{x^3 + 1}}$). Points of finite order
  (pseudo-elliptic integrals) are decided as well, with the logarithm of a function on the curve. A quartic $P$ with a rational root $r$
  is reduced to a cubic by $x = r + \frac1u$ ($\sqrt P = \frac{\sqrt{Q(u)}}{u^2}$ with $Q(u) = u^4P(r + \frac1u)$), so
  $\int\frac{dx}{x\sqrt{x^4 - 1}}$ is found elementary and $\int\frac{dx}{(x - 2)\sqrt{x^4 - 1}}$ is proved not elementary; for $d \lt 0$ the logarithm takes its
  real form $\frac{2}{N\ell\sqrt{|d|}}\arctan\frac{\sqrt{|d|}A_1}{B_1\sqrt P}$. Poles of higher order are first lowered by Hermite reduction on the
  curve: with $B = UV^m$ and $S \equiv -\frac{A}{(m-1)UV'P} \pmod V$ the term $\frac{S\sqrt P}{V^{m-1}}$ takes one order away, so
  $\int\frac{x^3 - 2}{2x^2\sqrt{x^3 + 1}}\,dx = \frac{\sqrt{x^3 + 1}}{x}$ and $\int\frac{x^2\,dx}{\sqrt{x^4 - 1}}$ is proved not elementary.
  A quartic without a rational root but with a rational point (a square leading coefficient, or $P(x_0) = s^2$ at a small $x_0$, moved to infinity by
  $x = x_0 + \frac1u$) maps to a cubic by $w = Y - su^2 - \beta u$, where $\frac{du}{Y} = \frac{2\,dw}{v}$ and $v^2$ is a cubic in $w$
  ($\int\frac{dx}{x\sqrt{x^4 + 1}}$ is elementary, $\int\frac{dx}{(x - 1)\sqrt{2x^4 + 1}}$ is not). Without a rational point no point is needed: a positive leading
  coefficient $a$ is taken out, $\int\frac{R}{\sqrt P}\,dx = \frac{1}{\sqrt a}\int\frac{R}{\sqrt{P/a}}\,dx$, and $y^2 = P/a$ has rational points at infinity; both curves
  are isomorphic over $\mathbb Q(\sqrt a)$, and being elementary does not depend on the field of constants. With $a \lt 0$, $x = x_0 + \frac1u$ at a rational $x_0$ with
  $P(x_0) \gt 0$ comes first. So $\int\frac{x\,dx}{\sqrt{3x^4 + 3}}$ and $\int\frac{x\,dx}{\sqrt{6 - 3x^4}}$ are elementary and $\int\frac{x^2\,dx}{\sqrt{3x^4 + 3}}$ is not,
  although $y^2 = 3x^4 + 3$ and $y^2 = 6 - 3x^4$ have no rational point (modulo 3). Conjugate poles whose sum is a point of finite order are pseudo-elliptic: the chord $h = Y - \lambda x - \nu$ through them
  adds $\frac{m}{\ell\sqrt d}\ln\left|\frac{h}{\bar h}\right|$ to the logarithm ($\int\frac{-x^2 + 4x + 2}{3(x^2 + 2x + 4)\sqrt{x^3 + 1}}\,dx$ is elementary).
  Poles at the three roots $\theta$ of an irreducible cubic factor work in $\mathbb Q(\theta)$: when $P(\theta) = d\,t(\theta)^2$ with $\deg t \le 2$ and rational residue ratios,
  $Y = t(x)$ passes through the three points and a fourth rational point $R$, so their sum is $-R$ and the chord $Y - t(x)$ enters the logarithm as above
  ($\int\frac{10x^2 - 10x - 8}{(x^3 - 7x^2 + 16x - 24)\sqrt{x^3 + 1}}\,dx$ is elementary, $R = (2, 3)$ of order 6).
  An irreducible factor of degree $n \ge 4$ works the same way with $\deg t \lt n$: $t$ comes from a factor $h$ of degree $n$ of $\chi(z^2)$, where $\chi$ is the characteristic
  polynomial of $s = \frac{P(\theta)}{d}$ ($h(z) = E(z^2) + zO(z^2)$ gives $t = -\frac{E(s)}{O(s)}$; for even $n$ the class $d$ is searched among the known classes and small
  square-free products). $Y = t(x)$ meets the curve again at the roots of $q = \frac{P/d - t^2}{g}$: rational roots $b$ add the points $(b, -t(b))$, a quadratic factor adds
  the third point $R$ of the chord through its two conjugate points, and that chord enters the logarithm with the opposite weight. So
  $\int\frac{-7x^3 + 17x^2 + 14x - 33}{(x^4 - x^3 + x^2 - 15x + 19)\sqrt{x^3 - 2}}\,dx$ is not elementary (the points sum to $(3, 5)$), while
  $\int\frac{x^4 - 5x^3 + 17x^2 - 14x - 2}{(x^4 - 7x^3 + 15x^2 - 14x + 12)\sqrt{x^3 + 1}}\,dx$ is (they sum to $(0, 1)$ of order 3); with $\deg t = 2$ the four points
  sum to zero, as in $\int\frac{x^4 + 2x^3 + 12x^2 + 4x - 4}{(x^4 - 5x^3 - 4x^2 + 16x + 15)\sqrt{x^3 + 1}}\,dx = \ln\left|\frac{\sqrt{x^3 + 1} - t}{\sqrt{x^3 + 1} + t}\right|$, $t = x^2 - 2x - 4$.
  An irrational ratio $\frac{c}{t} = r_0 + r_1\sqrt D$ splits the divisor: $r_1(Q_\alpha - Q_{\bar\alpha})$ is an own component, a rational point on the twist $dD\,Z^2 = P$
  (the line through $(\alpha, t)$ and $(\bar\alpha, -\bar t)$ is $Y = \sqrt D(mx + k)$); infinite order there proves the integral not elementary
  ($\int\frac{dx}{(x^2+2)\sqrt{x^3-1}}$: the point $(-\frac12, -\frac38)$ on $-8Z^2 = x^3 - 1$). Finite order makes it a further point class with the weight
  $\frac{r_1 D}{N(t)}$ and the chord $Z - mx - k$, handled as above ($\int\frac{-x^2 + 2x + 1}{(x^2 - x + 2)\sqrt{7x^3 + 7}}\,dx$ is elementary: $(0, -1)$ has order 3 on $Z^2 = x^3 + 1$).
  At a factor $g$ of higher degree an irrational ratio $\rho = \frac{c}{t}$ is decided when it lies in a quadratic subfield of $\mathbb Q(\theta)$ ($\rho^2 = a\rho + b$,
  so $s = \rho - \frac a2$ has $s^2 = D$; possible only for even $\deg g$): with $T_1 = \frac{st}{D}$ the points $(\theta, T_1(\theta))$ lie on the twist $dD\,Z^2 = P$
  with the rational weight $D$, the rest $\frac a2$ stays on $dY^2 = P$, and each part is summed through $Y = t(x)$ or $Z = T_1(x)$ as above.
  For $g = x^4 + 3x^2 + 1$ ($\sqrt 5 = \pm(2\theta^2 + 3)$) and $T = x^2 + x + 1$, $10x^3 + 10x - 5T^2 = -5g$, so
  $\int\frac{-x^4 + x^3 - x + 1}{g\sqrt{10x^3 + 10x}}\,dx = -\frac{\sqrt5}{10}\ln\left|\frac{\sqrt{10x^3 + 10x} - \sqrt5\,T}{\sqrt{10x^3 + 10x} + \sqrt5\,T}\right|$, while
  $\int\frac{x^3 + x^2 + x}{g\sqrt{2x^3 + 2x}}\,dx$ is not elementary (on the twist the four points sum to $-2(\frac12, \frac52)$, of infinite order on $Z^2 = 10x^3 + 10x$).
  Ratios of degree three and more over $\mathbb Q$ stay open.
  Poles at roots of $P$ (branch points) carry no residue: with $P = GH$ and $B = G^kU$, a multiple of $\left(S\sqrt P/G^k\right)'$ removes them one order at a time,
  $S \equiv \frac{A}{(\frac12 - k)UG'H} \pmod G$ ($\int\frac{dx}{(x-1)\sqrt{x^3-1}}$ leaves $\int\frac{x-1}{3\sqrt{x^3-1}}\,dx$, which is not elementary).
  Irrational poles of degree four and more stay undecided where the cases above do not apply, and so does a quartic that is negative at every probed point.
* `ImproperIntegrals.Evaluate` reports `Undecided` when there is no antiderivative and neither a power (or power-logarithm) comparison, $s f \not\to 0$
  nor the Dirichlet test (one factor $\sin$/$\cos$ of a polynomial phase, or a rewritten sum of oscillations as above) decides,
  for example for $\int^\infty\sin e^{x}\,dx$ (non-polynomial phase). It splits only at rational singular points.
* Without `digits`, an integral without closed form has about 15 digits or no value at all (`Value = null`). `Quadrature` computes slowly
  decaying oscillations only for factors $\sin p(x)$ or $\cos p(x)$ with polynomials $p$ (rational coefficients) and their
  sums, products and natural powers (up to $16$, at most $32$ terms after rewriting), each term times a factor proven
  monotone or absolutely integrable; an oscillation in a denominator or inside another function is refused, and so is a
  convergent sum whose terms diverge on their own and do not combine by phase, such as $\sin(x+1) - \cos 1\,\sin x - \sin 1\,\cos x$. A phase of degree three or more with several terms is
  refused when it runs through many periods before the point from which it can be inverted, and features of the factor count with
  their image under the phase, so that $\frac{\sin(x^3+x)}{(x-100)^2+1}$ is out of reach. It refuses when the polynomials of that factor have roots (by Fujiwara's bound) more than
  $\min(2048, 50\,000/\max(25, d))$ half periods out for $d$ digits, for example $\frac{\sin x}{(x-10^5)^2+1}$, and very slow tails such as $x^{-1.05}$. Its accuracy is estimated from
  the agreement of step sizes, not proven.

* Limits with further letters use the algebra of limits only (no numerical fallback). A quotient of two diverging parts with a
  letter in the base is decided only for sums, products and quotients of $x^C$, $c^{kx+m}$ and $e^{kx+m}$ (at a finite point: powers
  of $x$ and $\sin$, $\tan$, $\sinh$, $\tanh$, $\arcsin$, $\arctan$, $\cos$, $\cosh$, $\exp$ by their first term): not for $e^{x^2}$,
  logarithms or a letter in both base and slope, such as $a^{bx}$; a cancellation of first terms is not followed further.
  `LimitCases` needs $g = 0$ to be solvable for a letter (linear in a
  letter, or a polynomial in one letter with rational roots), and `ln h` cases assume $h \gt 0$; $a^x$ with $a \le 0$ is not covered. Improper integrals with letters (also in the bounds, `EvaluateBetween`) need an elementary antiderivative (or, with numbers as bounds, a
  Gaussian or Dirichlet integral) and the signs of the letters; otherwise they are `Undecided` (`IntegralLetterTests.Missing_signs_leave_the_integral_undecided`).

**Series and sequences**

* `SeriesAnalysis` needs the term as a formula in $n$; non-rational terms need one of the listed closed forms.
* `Sum` leaves $\sum x^n P(n)/Q(n)$ unevaluated (`null`) for irrational poles unless $x = -1$, for irrational or parametric $x$ unless
  the poles are integers, half-integers or simple fractions with a denominator up to $12$ (`SumCases`; fractions for
  $0 \lt x \lt 1$), for shift denominators above $60$, and for repeated poles with a shift that is not a whole number, except
  half-integers with $x \gt 0$ and every shift for $x = -1$. Irrational poles with other ratios are values of the Lerch
  function, for which there is no expression node.
* `Test` expands the whole term in powers of $n$ and $\ln n$ (and $(-1)^n$) when it can. It stays undecided, and says why in
  `Description`, when a coefficient would be irrational, the expansion holds a geometric factor, factorial or letter, or the largest
  term of a quotient or root is not a single power of $n$; a sum which has no expansion is decided from its parts only when
  at most one part diverges.
* Pole pairs of rational series are only reduced to elementary functions for $x \pm i\omega$, or real $x \pm \theta$, with rational
  $x$ and $\omega^2 = -\theta^2$ (for $x \notin \frac12\mathbb{Z}$ only $\omega^2 \gt 0$ together with the mirrored pair at $1 - x$ modulo $1$;
  real irrational pairs only if simple); irrational $\omega^2$ and real parts which cancel only through relations between different
  $\omega$ are not found. Every other rational or alternating series is a sum of digamma and polygamma values over the roots.
* Finite sums such as $\sum_{k=1}^{n} 2^k/k$ have no elementary closed form and stay unevaluated.

**Transforms, Fourier series and residues**

* `CauchyPrincipalValue` needs rational coefficients, a rational frequency and simple real poles (a pole of odd order above 1,
  where the symmetric limit can exist, is refused too). On finite intervals the poles inside must be roots of factors of
  degree 1 or 2; with $\cos ax$ or $\sin ax$ all poles must be rational and simple, and the functions `Ci` and `Si` in the
  result have no built-in numeric evaluation.
* `Residues(f, z)` (all poles) and `Laurent` (with radii) need rational functions with coefficients in one field
  $\mathbb{Q}(\sqrt d, i)$ that also contains the poles. `Residues` (not `Residue` or `Laurent`) also finds further square-root
  poles and radicals of positive rationals written in the
  factors, such as $\frac{1}{(z - \sqrt[3]2)(z - \sqrt3)(z^2 - 3)}$; there the factors with radicals must be linear in $z$ (or
  quadratic with square-root discriminant), the others split over $\mathbb{Q}$ into degrees 1 and 2 and binomials $z^n - b$
  with $n \in \{3, 4, 6\}$, and the radicals generate a field of degree at most 16. So $\frac{1}{z^3 - \sqrt2}$, a factor such as
  $z^5 - 2$ beside a radical and nested radicals are refused.
  A complex rational exponent $e^{(a + ib)z}$ needs rational coefficients and factors of degree at most 3 or binomials. Letters are accepted by `Residues` and
  `ResidueCases` only. With `i` beside the letters, the poles must be roots of real factors of degree 1 or 2 ($\frac{1}{z^2 - ia}$ is refused),
  and every case in which poles meet must be solvable for a letter. Laurent series with letters come from `LaurentCases`;
  other meromorphic quotients have `LaurentCoefficients` and `ResidueAt` at single real points built from rationals and $\pi$,
  or, as a quotient of entire functions with letters, at points with letters (pole order up to 10; no case distinction).
  With a centre and a radius, `Residues`, `ContourIntegral` and `RadiusOfConvergence` also take the quotients of elementary
  functions described above; they refuse other denominators (for example $\sin z - z$, $2e^z + z$, $e^z - \pi$, $\sin z^2$), poles of
  order above 8 away from the real axis, poles there under a numerator with unknown zeros (a sum such as $e^z + z$) where a value of
  the numerator or one of its derivatives can be neither simplified to zero nor told apart from it, and circles with more than a few
  thousand candidate points. Inverse transforms (Laplace and Z) need rational
  coefficients or coefficients in one quadratic field $\mathbb{Q}(\sqrt d)$ (several independent roots, such as $\sqrt2$ and $\sqrt3$
  together, are not split). The inverse transforms handle irreducible factors of any degree and multiplicity (from degree 4 on as a sum over the roots).
  Residues at roots of other irreducible factors that are not binomials (for example of $\frac{1}{z^5 - z - 1}$) come as polynomials $r(\theta)$ in
  $\theta = \operatorname{RootOf}(g, k)$, non-real ones as $\operatorname{Re} r(\theta)$ and $\operatorname{Im} r(\theta)$ (<xref:AxiomSharp.Core.Solving.AlgebraicPartExpression>,
  evaluable to any accuracy), without an exponential factor $e^{\lambda z}$ only (binomial factors up to degree 24, which have radical and trigonometric forms, also take $e^{\lambda z}$). When the circle of `ContourIntegral` separates the roots of such a factor,
  the residues are taken at the roots inside it, also with $e^{\lambda z}$: with the principal part $\sum_j c_j(\theta)(z - \theta)^{-j}$ the residue is
  $C(\theta)e^{\lambda\theta}$, $C = \sum_j c_j\frac{\lambda^{j-1}}{(j-1)!}$, split into real and imaginary parts by $\theta = a + ib$. The Fourier transform of a function with
  a real pole at a root without simple form is not supported. `Laurent`/`LaurentAt` expand
  around centres in one field $\mathbb{Q}(\sqrt d, i)$ whose poles lie in the same field (at a cubic root only the principal part is
  available, through the residues). With letters as coefficients, factors of the denominator that contain letters must have degree 1, 2 or 3.
  Cubes $s^3 + c$ split as $(s + \sigma\rho)(s^2 - \sigma\rho s + \rho^2)$ with $\rho = \sqrt[3]{|c|}$, one set of cases for each sign $\sigma$ of $c$; other cubics
  $t^3 + Pt + Q$ (after $s = t - \frac b3$) by the sign of $\Delta = -4P^3 - 27Q^2$: three real roots with cosines for $\Delta \gt 0$, one real root with $\sinh$ or $\cosh$
  and a complex pair for $\Delta \lt 0$ (cases by the signs of $P$ and $Q$; $P = 0$ and $\Delta = 0$ need the values inserted first). Biquadratic factors $s^4 + ps^2 + q$ split by $\Delta = p^2 - 4q$:
  for $\Delta \gt 0$ into $s^2 \mp v_1$, $s^2 \mp v_2$ with $v_{1,2} = \frac{|p| \pm \sqrt\Delta}{2}$ (cases by the signs of $p$ and $q$), for $\Delta \lt 0$ into
  $(s^2 - ks + r)(s^2 + ks + r)$ with $r = \sqrt q$ and $k = \sqrt{2r - p}$. Other quartics with letters such as
  $\frac{1}{s^4 + as + 1}$ are shifted by $s = t - \frac b4$ to $t^4 + pt^2 + qt + r$ and split by Ferrari's identity
  $t^4 + pt^2 + qt + r = (t^2 + y)^2 - \left(wt - \frac{q}{2w}\right)^2$, $w = \sqrt{2y - p}$, where $y$ is the largest root of the resolvent cubic
  $y^3 - \frac p2 y^2 - ry + \frac{pr}{2} - \frac{q^2}{8}$ (cases by its discriminant, as for cubics); the two quadratic factors then split by their own signs.
  `For` decides the resulting conditions without letters to 40 digits. Binomials $s^n + c$ of degree 5 and above split by the sign of $c$ into $s \pm \varrho$ and
  $(s - \varrho\cos\theta)^2 + \varrho^2\sin^2\theta$ with $\varrho = \sqrt[n]{|c|}$ and $\theta = \frac{(2k+1)\pi}{n}$ ($c \gt 0$) or $\frac{2k\pi}{n}$ ($c \lt 0$);
  trinomials $s^{2m} + ps^m + q$ ($m \ge 3$) split by $\Delta = p^2 - 4q$ into two binomials $s^m - r_{1,2}$ ($\Delta \gt 0$) or into $m$ quadratics with
  $\varrho = \sqrt[2m]{q}$ and $\theta_k = \frac{\varphi + 2k\pi}{m}$, $\cos\varphi = -\frac{p}{2\sqrt q}$ ($\Delta \lt 0$);
  other simple factors $f$ of degree 5 and above with letters give a sum over their roots, $\sum_{f(\alpha) = 0} \frac{A(\alpha)}{f'(\alpha)}e^{\alpha t}$
  (Laplace) or $\frac{A(\alpha)}{f'(\alpha)}\alpha^n$ (Z), under the condition that the resultant of $f$ and $f'$ does not vanish
  ($s^5 + as + 1$: $a^5 \ne -\frac{3125}{256}$); with numbers for the letters it is the `RootSumExpression` of rational coefficients. A power $f^l$ gives
  $\frac{1}{(l-1)!}\frac{d^{l-1}}{ds^{l-1}}\frac{A(s)e^{st}}{q(s)^l}\Big|_{s=\alpha}$ with $q = \frac{f}{s - \alpha}$; the other consumers (residues, real integrals, Fourier) still need degree 4 at most. Residues with a letter in $e^{\lambda z}$ need factors of degree 1 or 2 throughout.
* The forward Laplace transform leaves terms without a rule as the unevaluated integral, for example products of two special
  functions (such as $J_0(t)\sin t$ or $J_0(t)^2$), special functions of other arguments than the tabulated ones (such as
  $\operatorname{erf}(at)$ with a letter $a$), logarithms and reciprocals of other than linear arguments
  with positive root shift ($1/(t-1)$ has a pole on the path), and $f(t)/t$ whose antiderivative
  $\int F\,ds$ the engine does not find or whose limit at $\infty$ the algebra of limits cannot decide. For example $(1 - \cos t)/t^2$
  stays unevaluated. Other periodic
  functions than $\lvert\sin at\rvert$, $\lvert\cos at\rvert$, $\operatorname{sign}(\sin at)$, $\lfloor at\rfloor$ and the waves of the
  Laplace section (for example $\lfloor t \rfloor$ under a sine, or jumps at irrational points) are recognised only through
  `Laplace.Periodic` (one period given explicitly). The inverse transforms of non-rational functions are those of the table
  in the Laplace section; $\operatorname{Si}$ and $\operatorname{Ci}$ in a result cannot be evaluated numerically in an expression context.
  A delayed inverse such as $u(t-2)/\sqrt{\pi(t-2)}$ is evaluated for $t \gt 2$ only: before the delay the root has no real value.
* The Fourier transform covers the table, the rules and rational functions (real poles as principal values, multiple ones as Hadamard finite parts, i.e. in the sense of distributions: $1/t^2 \mapsto -\pi|\omega|$) whose
  denominator factors are supported by the residue calculus; other inputs, such as $\operatorname{sech}^3 t$, $\tanh^2 t$, $\ln(t^2+1)$ or $1/\sqrt{\lvert t\rvert}\,\ln\lvert t\rvert$, $e^{-t^2}/(t^4+1)$ or $e^{-|t|}/(t^2+1)$, stay as a pair of integrals
  (`FourierTransformTests.Unsupported_functions_stay_as_integrals`). For $\deg Q = \deg P + 1$ without symmetry the value at
  the jump $\omega = 0$ is the right-hand limit.
* Fourier series have a closed form in $n$ for sums of terms $c\,x^me^{ax}$, possibly times one sine or cosine of a linear
  argument (products and powers of sines and cosines are reduced first), piece by piece, and, on one piece $[-L, L]$, for a
  trigonometric polynomial over one linear denominator $a + b\cos\frac{\pi x}{L} + c\sin\frac{\pi x}{L}$ or its logarithm (with
  letters only if $b$ or $c$ is zero, or neither contains one; no powers or products of denominators). Other pieces (for example $\sin x^2$,
  $\frac{1}{x+4}$ or $\sinh x\sin x$ written with `sinh`) are integrated for each $n$ and need $L$ to be a rational multiple of $\pi$
  and an antiderivative the engine finds.

**Differential equations**

* `BoundaryValueProblems.SturmLiouville` (and the record `SturmLiouvilleProblem.Solve`, which delegates to it) needs
  constant coefficients $p$, $q$, $r$. `SturmLiouvilleCertified` takes variable ones that are smooth inside the interval. A singular end must be a regular singular point of
  rational coefficients with a rational exponent $s$ (`CertifiedEigenvaluesTests.Singular_or_rough_coefficients_are_rejected`), and only the bounded solution is possible there; at an infinite
  end the coefficients must be polynomials and $-q$ must grow beyond the eigenvalues (no continuous spectrum). Its bounds are limited by double precision; the eigenfunction bounds hold at the nodes only and need a regular left end. Periodic conditions with variable coefficients (`SturmLiouvillePeriodicCertified`) give double eigenvalues only to about $10^{-8}$, since $\Delta - 2$ is of second order there.
* `Frobenius` and `FrobeniusRadical` need $p$, $q$ analytic at $0$ with rational Taylor coefficients (the indicial roots
  may be rational, irrational or complex); coefficients such as $e^{1 + x}$ or $\pi x$ are refused.
* Separation of variables covers constant boundary values (Dirichlet/Neumann in any combination, Robin ends with a rational
  $L$), the rectangle and the disk; `SturmLiouvilleBasis` needs constant $p, q, r$ and Dirichlet or Neumann ends, and variable
  coefficients other than Cauchy–Euler ones have certified numerical eigenvalues only; time-dependent boundary values and sources in closed form only for Robin ends of equal ratio $\alpha_0/\beta_0 = \alpha_1/\beta_1$ besides
  Dirichlet/Neumann ends; other ratios are covered with enclosed eigenvalues (`digits`), but with
  no error bound for the coefficients or the truncation. Data must have the form
  $\sum g(t)h(x)$ with $g$ built from $t^me^{at}$, sine and cosine; a stationary source on the rectangle or the disk goes through
  `PoissonRectangle` and `PoissonDisk` (Dirichlet data only). With Robin ends a source needs a letter-free $q$ and speed and
  end conditions for which $k = 0$ is not an eigenvalue (Neumann at both ends with a source: use the `EndCondition` overloads). For Dirichlet/Neumann
  ends $L$ must be rational or a rational multiple of $\pi$, and non-polynomial data need an antiderivative of each term times
  $\sin$/$\cos$. `DAlembert` needs an antiderivative of $g$.

**Vector, multivariable and complex calculus**

* `CoordinateSystem`: a derived scale factor
  $\sqrt{g_{ii}}$ is simplified only when $g_{ii}$ is a single term $c\prod a_k^{2m_k}$; otherwise it stays a root. The root is
  $\sqrt c\prod a_k^{m_k}$ with the sign that follows from the declared domains; coordinates without a domain follow the standard one ($r > 0$, $0 < \theta < \pi$).
  The normal form does not factor multivariate polynomials, so a quotient is only cancelled when the denominator is a
  single term or divides the numerator exactly. Inverse point maps exist for the predefined systems only.
* `FieldIntegrals` and `IntegralTheorems` integrate symbolically only where the antiderivative engine finds an
  antiderivative for every parameter (no check for discontinuities of the integrand inside the domain); otherwise they
  fall back to a nested adaptive Simpson rule (tolerance $10^{-10}$, approximate, slow for nested two- and
  three-dimensional fallbacks; values below about $10^{-5}$ keep their digits relative to their size, not to the tolerance). Lengths $|\mathbf r'|$, $|\mathbf r_u\times\mathbf r_v|$, $|\det J|$ are simplified
  only when their square is a single term whose root has one sign at sample points. The generated boundaries assume an
  orientation-preserving parametrisation of a parameter rectangle or box.
* `MultivariableExtrema` solves the stationarity systems exactly only when elimination succeeds (polynomial and rational
  equations; resultants up to a Sylvester matrix of size 7); otherwise `IsComplete` is `false`, and
  `MultivariableFunction.FindCriticalPoints` falls back to Newton's method from a grid (at most three variables);
  `FindCriticalPoints(a, b)` proves completeness in a cube, but degenerate critical points stay undecided there.
  A continuum of stationary points (for example $(x - y)^{2}$) is not listed.
* `Laurent` (`LaurentAt` for algebraic centres) needs rational functions with coefficients in $\mathbb{Q}(\sqrt d, i)$ and no
  letters (same restrictions on the poles as the residues). `LaurentCases` takes letters, but expands only in the punctured disk around
  the centre, without its radius, and `PoleOrder` belongs to general values of the letters; `ClassifySingularity` falls back to numerically evaluated Taylor
  coefficients for transcendental expressions (at most ten derivatives), returns `Unknown` when summands of equal negative
  order may cancel; at $\infty$ the same applies to $f(1/w)$ (`ClassifySingularityAtInfinity`).

## See also

* API reference: <xref:AxiomSharp.Calculus.SymbolicDifferentiation>, <xref:AxiomSharp.Calculus.Integration>,
  <xref:AxiomSharp.Calculus.IntegralTables>, <xref:AxiomSharp.Calculus.NumericalIntegration>,
  <xref:AxiomSharp.Calculus.InfiniteSeries>, <xref:AxiomSharp.Calculus.Transforms>, <xref:AxiomSharp.Calculus.FourierSeries>,
  <xref:AxiomSharp.Calculus.OrdinaryDifferentialEquations>, <xref:AxiomSharp.Calculus.LinearODESolver>,
  <xref:AxiomSharp.Calculus.MultivariableFunction>, <xref:AxiomSharp.Calculus.VectorCalculus>,
  <xref:AxiomSharp.Calculus.CoordinateSystem>, <xref:AxiomSharp.Calculus.FieldIntegrals>, <xref:AxiomSharp.Calculus.IntegralTheorems>,
  <xref:AxiomSharp.Calculus.ComplexAnalysis>, <xref:AxiomSharp.Calculus.CoreCompat>
* Related modules: [AdvancedFunctions](advanced-functions.md) (numerical special functions),
  [Formulas](formulas.md) (small stand-alone differentiation/integration facade),
  [Core](core.md) (expressions and `Rational`), [LinearAlgebra](linear-algebra.md) (`Vector`, `Matrix`),
  [AlgebraicStructures](algebraic-structures.md) (factorisation in several variables),
  [NumericalAnalysis](numerical-analysis.md) (general root finding and interpolation)
