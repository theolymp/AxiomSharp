# AdvancedFunctions

`AxiomSharp.AdvancedFunctions` provides **numerical** special functions: the gamma and beta functions,
Bessel functions, hypergeometric series, the error function, complete elliptic integrals, the zeta functions and
the classical orthogonal polynomials (Legendre, Hermite, Laguerre, Chebyshev). In contrast to the symbolic
function wrappers in [Calculus](calculus.md) (`AxiomSharp.Calculus.SpecialFunctions`), every method here
returns a number: `double` or `System.Numerics.Complex` in <xref:AxiomSharp.AdvancedFunctions.SpecialFunctions>, and
exact `Rational` values with a chosen number of digits in <xref:AxiomSharp.AdvancedFunctions.RationalSpecialFunctions>. The functions occur throughout engineering mathematics:
Bessel's equation in differential equations, transform tables and tables of integrals.

> [!NOTE]
> The `double` functions aim at close to full double precision (about $10^{-15}$ relative) and are checked
> against identities and reference constants; the `Rational` versions are accurate to the requested number of
> digits. See [Limitations and known issues](#limitations-and-known-issues) for the remaining gaps.

## Installation / namespaces

```csharp
using AxiomSharp.AdvancedFunctions;      // SpecialFunctions
using Complex = System.Numerics.Complex; // gamma, beta, zeta, hypergeometric functions
```

The `double`/`Complex` functions are static members of <xref:AxiomSharp.AdvancedFunctions.SpecialFunctions>; the
arbitrary-precision versions (`Gamma`, `LnGamma`, `Beta`, `Digamma`, `EulerGamma`, `Bernoulli`, `Harmonic`, `Erf`,
`Erfc`, `Erfi`, `Ei`, `BesselJ/Y/I/K`, `EllipticK/E`, `Zeta`, `HurwitzZeta`, `HankelH1/H2`, `ConfluentHypergeometric1F1`, `TricomiU`, `GaussHypergeometric2F1`, `E1`, `UpperIncompleteGamma`,
`LowerIncompleteGamma`, `Polylogarithm`) are in <xref:AxiomSharp.AdvancedFunctions.RationalSpecialFunctions>
and take an optional `digits` argument (default 30).

<xref:AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration> registers the real functions with Core's
`FunctionRegistry` when the assembly is loaded (and again idempotently through `EnsureRegistered()`), so
`FunctionExpression`s with the names `gamma`, `factorial`, `lngamma`, `digamma`/`psi`, `erf`, `erfc`, `erfi`, `ei`, `zeta`,
`elliptick`, `elliptice` and `besselj0` … `besselj20` (likewise `bessely`, `besseli`, `besselk`) can be evaluated
with `Expression.Evaluate`. The precision is taken from the `EvaluationContext`. Other modules that bring their own
`double` special functions (for example Statistics) do not register these names, so there is no conflict.

## Concepts

### Gamma and beta functions

The gamma function extends the factorial to real and complex arguments,

$$
\Gamma(z) = \int_0^{\infty} t^{z-1}e^{-t}\,dt, \qquad \Gamma(n) = (n-1)!, \qquad \Gamma\bigl(\tfrac12\bigr) = \sqrt{\pi},
$$

and satisfies the recurrence $\Gamma(z+1)=z\,\Gamma(z)$ and the reflection formula

$$
\Gamma(z)\,\Gamma(1-z) = \frac{\pi}{\sin \pi z}.
$$

`Gamma(Complex)` uses the Lanczos approximation (parameter $g=7$, nine coefficients, relative error about
$10^{-15}$) and the reflection formula for $\operatorname{Re} z\lt\tfrac12$, which gives access to negative
non-integer arguments. `Gamma(double)` is the real version (also for negative non-integers; `ArgumentException` at the poles). The beta function

$$
B(a,b) = \int_0^1 t^{a-1}(1-t)^{b-1}\,dt = \frac{\Gamma(a)\,\Gamma(b)}{\Gamma(a+b)}
$$

is computed from the gamma function. `IncompleteBeta` returns the regularised function
$I_x(a,b)=B(x;a,b)/B(a,b)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsExamples.cs#GammaAndBeta)]

### Orthogonal polynomials

The polynomials are evaluated with their three-term recurrences, which is stable and exact up to rounding:

| Polynomial | Method | Recurrence | Example |
|---|---|---|---|
| Legendre $P_n$ | `LegendreP(n, x)` | $kP_k=(2k-1)xP_{k-1}-(k-1)P_{k-2}$ | $P_2(x)=\tfrac12(3x^{2}-1)$ |
| Hermite $H_n$ (physicists') | `HermiteH(n, x)` | $H_k=2xH_{k-1}-2(k-1)H_{k-2}$ | $H_3(x)=8x^{3}-12x$ |
| Laguerre $L_n$ | `LaguerreL(n, x)` | $kL_k=(2k-1-x)L_{k-1}-(k-1)L_{k-2}$ | $L_2(x)=\tfrac12(x^{2}-4x+2)$ |
| Chebyshev $T_n$ | `ChebyshevT(n, x)` | $T_k=2xT_{k-1}-T_{k-2}$ | $T_n(\cos\vartheta)=\cos n\vartheta$ |
| Chebyshev $U_n$ | `ChebyshevU(n, x)` | $U_k=2xU_{k-1}-U_{k-2}$ | $U_2(x)=4x^{2}-1$ |

`AssociatedLegendreP(n, m, x)` returns $P_n^m(x)=(-1)^m(1-x^{2})^{m/2}\,P_n^{(m)}(x)$,
`Pochhammer(a, n)` the rising factorial $(a)_n=a(a+1)\cdots(a+n-1)$ and `Binomial(n, k)` the coefficient
$\binom{n}{k}$ as `double`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsExamples.cs#OrthogonalPolynomials)]

### Hypergeometric series

The confluent (Kummer) and Gauss hypergeometric functions are defined by the series

$$
{}_1F_1(a;b;z)=\sum_{n\ge 0}\frac{(a)_n}{(b)_n}\frac{z^{n}}{n!}, \qquad
{}_2F_1(a,b;c;z)=\sum_{n\ge 0}\frac{(a)_n(b)_n}{(c)_n}\frac{z^{n}}{n!}.
$$

A series is summed until its terms decrease and drop below $10^{-17}$ of the partial sum. A non-positive integer $a$ (or $b$)
makes the function a polynomial; a non-positive integer $b$ in ${}_1F_1$ or $c$ in ${}_2F_1$ is a pole unless the polynomial ends
first. Many elementary functions are special cases, which makes good test values: ${}_1F_1(1;1;z)=e^{z}$,
${}_2F_1(1,1;2;z)=-\ln(1-z)/z$, ${}_2F_1(a,b;b;z) = (1-z)^{-a}$, ${}_2F_1(\tfrac12,\tfrac12;\tfrac32;z^2) = \arcsin(z)/z$.

**${}_1F_1$** is entire. For $\operatorname{Re} z \lt 0$ Kummer's transformation ${}_1F_1(a;b;z) = e^{z}\,{}_1F_1(b-a;b;-z)$
replaces the alternating series, whose terms would cancel catastrophically for large $\lvert z\rvert$.

**${}_2F_1$ outside the unit disc.** The series converges for $\lvert z\rvert \lt 1$; the function continues analytically to
the plane cut along $[1, \infty)$. Each of the maps $w = z$, $\frac{z}{z-1}$, $1-z$, $\frac1z$, $\frac{1}{1-z}$, $1-\frac1z$ turns
it into series in $w$:

$$
\begin{aligned}
{}_2F_1(a,b;c;z) &= (1-z)^{-a}\,{}_2F_1\!\left(a, c-b; c; \tfrac{z}{z-1}\right) \\
&= A\,{}_2F_1(a,b;a+b-c+1;1-z) + B\,(1-z)^{c-a-b}\,{}_2F_1(c-a,c-b;c-a-b+1;1-z) \\
&= C\,(-z)^{-a}\,{}_2F_1\!\left(a,a-c+1;a-b+1;\tfrac1z\right) + D\,(-z)^{-b}\,{}_2F_1\!\left(b,b-c+1;b-a+1;\tfrac1z\right) \\
&= C\,(1-z)^{-a}\,{}_2F_1\!\left(a,c-b;a-b+1;\tfrac{1}{1-z}\right) + D\,(1-z)^{-b}\,{}_2F_1\!\left(b,c-a;b-a+1;\tfrac{1}{1-z}\right) \\
&= A\,z^{-a}\,{}_2F_1\!\left(a,a-c+1;a+b-c+1;1-\tfrac1z\right) + B\,(1-z)^{c-a-b}z^{a-c}\,{}_2F_1\!\left(c-a,1-a;c-a-b+1;1-\tfrac1z\right)
\end{aligned}
$$

with $A = \frac{\Gamma(c)\Gamma(c-a-b)}{\Gamma(c-a)\Gamma(c-b)}$, $B = \frac{\Gamma(c)\Gamma(a+b-c)}{\Gamma(a)\Gamma(b)}$,
$C = \frac{\Gamma(c)\Gamma(b-a)}{\Gamma(b)\Gamma(c-a)}$, $D = \frac{\Gamma(c)\Gamma(a-b)}{\Gamma(a)\Gamma(c-b)}$ ($1/\Gamma = 0$
at the poles). $A$, $B$ have poles that cancel when $c-a-b$ is an integer, $C$, $D$ when $a-b$ is an integer (the logarithmic
cases). `GaussHypergeometric2F1` uses a non-degenerate map with $\lvert w\rvert \le 0.9$ when there is one.

**Continuation along the differential equation.** Otherwise (logarithmic cases, and near $e^{\pm i\pi/3}$, where every
$\lvert w\rvert$ is close to $1$) the function is continued analytically as the solution of the hypergeometric equation

$$
z(1-z)\,F'' + \bigl[c - (a+b+1)z\bigr]F' - ab\,F = 0 .
$$

It starts at $z_0 = \tfrac12$ with $F(z_0)$ and $F'(z_0) = \frac{ab}{c}\,{}_2F_1(a+1,b+1;c+1;z_0)$ from the series and walks to $z$
in steps $\Delta$ of at most half the distance $\min(\lvert\zeta\rvert, \lvert 1-\zeta\rvert)$ from the current point $\zeta$ to the
singular points $0$ and $1$. In each step $F(\zeta + t) = \sum_k c_k t^k$ with $c_0 = F(\zeta)$, $c_1 = F'(\zeta)$; writing
$z(1-z) = p_0 + p_1 t - t^2$ and $c - (a+b+1)z = q_0 + q_1 t$, the coefficient of $t^k$ in the equation gives

$$
c_{k+2} = -\frac{\bigl[p_1 k(k+1) + q_0(k+1)\bigr]c_{k+1} + \bigl[-k(k-1) + q_1 k - ab\bigr]c_k}{p_0\,(k+1)(k+2)} ,
$$

and the series converge at least like $2^{-k}$. For $\operatorname{Re} z \gt 1$ the path passes the singular point $1$ through
$\frac{1+\operatorname{Re}z}{2} \mp \frac{\operatorname{Re}z - 1}{2}i$ (below for $\operatorname{Im} z \le 0$), so it never
crosses the cut. The result has full double accuracy, also exactly at $z = e^{\pm i\pi/3}$. Only when a path would need more than
5000 steps is the limit of a degenerate map taken numerically: $c$ (or $b$) is shifted by $\pm h$, $\pm 2h$ with
$h = 5\cdot 10^{-4}$ and extrapolated, $F \approx \frac13\bigl(4\bar F(h) - \bar F(2h)\bigr)$ with the symmetric means
$\bar F$ (error $O(h^4)$). At $z = 1$ Gauss's theorem
${}_2F_1(a,b;c;1) = \frac{\Gamma(c)\Gamma(c-a-b)}{\Gamma(c-a)\Gamma(c-b)}$ applies for $\operatorname{Re}(c-a-b) \gt 0$. On the cut
$z \gt 1$ the value is the limit from $\operatorname{Im} z \lt 0$ (the principal branch of $\ln(1-z)$ and $(1-z)^{s}$):
${}_2F_1(1,1;2;2) = -\ln(-1)/2 = -i\pi/2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsExamples.cs#HypergeometricSeries)]

**Arbitrary precision for real arguments.** `RationalSpecialFunctions.ConfluentHypergeometric1F1(a, b, x, digits)` and
`GaussHypergeometric2F1(a, b, c, x, digits)` take rational parameters and arguments and are accurate to $10^{-\text{digits}}$;
polynomials (non-positive integer $a$, or $b$ for ${}_2F_1$) are summed exactly. ${}_1F_1$ sums its series with guard digits for
the largest term and uses Kummer's transformation for $x \lt 0$. ${}_2F_1$ is real for $x \le 1$ and is evaluated by region:

* $\lvert x\rvert \le \frac12$: the series;
* $x \lt -\frac12$: Pfaff's transformation ${}_2F_1(a,b;c;x) = (1-x)^{-a}\,{}_2F_1\bigl(a, c-b; c; \frac{x}{x-1}\bigr)$, which maps
  $(-\infty, -\frac12)$ onto $(\frac13, 1)$;
* $\frac12 \lt x \lt 1$: the continuation along the differential equation described above, here on the real axis in exact
  arithmetic, from $x_0 = \frac12$ in Taylor steps of at most half the distance to $1$. It needs about
  $\log_2\frac{1}{2(1-x)}$ steps and works unchanged in the logarithmic cases $c - a - b \in \mathbb{Z}$;
* $x = 1$: Gauss's theorem for $c - a - b \gt 0$.

For $x \gt 1$ the value is complex (the branch cut): the real overload does not apply there, the `Complex` and
`ComplexOf<Rational>` ones do.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#RationalHypergeometric)]

**Complex parameters and argument.** With `ComplexOf<Rational>` arguments, `ConfluentHypergeometric1F1(a, b, z, digits)`,
`TricomiU(a, b, z, digits)` (Tricomi's $U$) and `GaussHypergeometric2F1(a, b, c, z, digits)` return real and imaginary
part with an absolute error below $10^{-\text{digits}}$.

- ${}_2F_1$ is evaluated in the whole plane: a power series after one of the maps $z$, $z/(z-1)$, $1-z$, $1/z$,
  $1/(1-z)$, $1-1/z$, and near $e^{\pm i\pi/3}$, where none of them is small, by Taylor continuation of the
  differential equation from $1/2$. The cut is $z \gt 1$; on the cut the value is the limit from
  $\operatorname{Im} z \lt 0$, as for the `double` function.
- $U$ is cut along the negative real axis; on the cut the value is the limit from $\operatorname{Im} z \gt 0$.
- The degenerate (logarithmic) cases, integer $b - a$ or $c - a - b$ for ${}_2F_1$ and integer $b$ for $U$, are computed
  as limits: the parameter is moved by a tiny exact amount and the working precision is doubled.
- Limits (beyond them `NotSupportedException`): $\text{digits} \le 1000$; $|a|, |b|, |z| \le 1000$ for $M$ and $U$;
  $|a|, |b|, |c| \le 200$, $|z| \le 10^{100}$ and polynomial degree $\le 10000$ for ${}_2F_1$. Large limits together
  with many digits take long.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#PreciseComplexHypergeometric)]

### Gamma family, exponential integrals and polylogarithm of complex arguments

`RationalSpecialFunctions` evaluates these at `ComplexOf<Rational>` arguments to a requested number of decimals
(real and imaginary part, absolute error below $10^{-\\text{digits}}$, $\\text{digits} \\le 1000$):

| Function | Branch | Limits |
|---|---|---|
| `Gamma(z)`, `Digamma(z)`, `Polygamma(m, z)` | single valued, poles at $0, -1, -2, \\dots$ | $\\lvert z \\rvert \\le 1000$, $m \\le 100$ |
| `LnGamma(z)` (`LogGamma`) | analytic logarithm, cut $z \\lt 0$, value from above | $\\lvert z \\rvert \\le 1000$ |
| `Erf(z)`, `Erfc(z)` | entire | $\\lvert z \\rvert \\le 50$ |
| `Ei(z)`, `E1(z)` | principal logarithm, cut $z \\lt 0$, value from above | $\\lvert z \\rvert \\le 1000$ |
| `UpperIncompleteGamma(s, z)`, `LowerIncompleteGamma(s, z)` | cut $z \\lt 0$, value from above | $\\lvert s \\rvert \\le 999$, $\\lvert z \\rvert \\le 1000$ |
| `Polylogarithm(n, z)`, integer $n$ | cut $z \\gt 1$ for $n \\ge 1$, value from below | $-100 \\le n \\le 100$, $\\lvert z \\rvert \\le 10^{100}$ |

On the negative real axis `Ei` of a complex argument differs from the real `Ei(x)` by $i\\pi$: the real function is
the principal value.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#PreciseComplexGammaFamily)]

### Zeta, beta, erfi and elliptic integrals of complex arguments

`RationalSpecialFunctions.Zeta(s)`, `Beta(a, b)`, `Erfi(z)`, `EllipticK(k)`, `EllipticE(k)`, `EllipticF(phi, k)`,
`EllipticE(phi, k)` and `EllipticPi(n, phi, k)` take and return `ComplexOf<Rational>` with a number of decimals. $k$ is
the modulus, as in the real functions. `Zeta` is defined everywhere except at the pole $s=1$: for
$\operatorname{Re}s \ge \frac12$ it sums by Euler-Maclaurin and otherwise uses the functional equation.
`Beta` is $\Gamma(a)\Gamma(b)/\Gamma(a+b)$ and throws at the poles of $a$ and $b$.

Branch cuts of the elliptic integrals (principal roots):

* $K(k)$ and $E(k)$: $k^2 \in [1,\infty)$, that is real $k$ with $|k| \ge 1$; on the cut the value is the limit from
  $\operatorname{Im}k^2 \lt 0$. $K(\pm1)$ is a pole, $E(\pm1) = 1$.
* $F$, $E$, $\Pi$ with an amplitude: $k^2\sin^2\varphi \in [1,\infty)$, and for such arguments jumps across
  $\operatorname{Re}\varphi = (m+\frac12)\pi$; for $|\operatorname{Re}\varphi| \le \frac\pi2$ the integral runs along the
  straight path from $0$ to $\sin\varphi$, and $F(\varphi + m\pi, k) = F(\varphi, k) + 2mK(k)$ (the same for $E$, $\Pi$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#PreciseComplexZetaElliptic)]

### Elliptic integrals and Bessel functions

The complete elliptic integral of the first kind with *modulus* $k$ (not the parameter $m=k^{2}$) is

$$
K(k)=\int_0^{\pi/2}\frac{d\theta}{\sqrt{1-k^{2}\sin^{2}\theta}}=\frac{\pi}{2\,\operatorname{AGM}\bigl(1,\sqrt{1-k^{2}}\bigr)},
$$

computed with the arithmetic-geometric mean; $K(0)=\pi/2$. The Bessel functions solve
$x^{2}y''+xy'+(x^{2}-n^{2})y=0$; `BesselJ(n, x)` sums the series

$$
J_n(x)=\sum_{k\ge 0}\frac{(-1)^{k}}{k!\,(n+k)!}\Bigl(\frac{x}{2}\Bigr)^{2k+n}.
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsExamples.cs#EllipticAndBesselValues)]

**Real order.** For a rational order $\nu$ that is not an integer the same series runs with the Gamma function,

$$
J_\nu(x) = \sum_{k\ge 0}\frac{(-1)^{k}}{k!\,\Gamma(k+\nu+1)}\Bigl(\frac{x}{2}\Bigr)^{2k+\nu}, \qquad
I_\nu(x) = \sum_{k\ge 0}\frac{1}{k!\,\Gamma(k+\nu+1)}\Bigl(\frac{x}{2}\Bigr)^{2k+\nu} \qquad (x \gt 0),
$$

and the functions of the second kind follow from the two independent solutions $J_{\pm\nu}$, $I_{\pm\nu}$:

$$
Y_\nu = \frac{J_\nu\cos\nu\pi - J_{-\nu}}{\sin\nu\pi}, \qquad K_\nu = \frac{\pi}{2}\,\frac{I_{-\nu} - I_\nu}{\sin\nu\pi}.
$$

The overloads `BesselJ/Y/I/K(Rational nu, Rational x, digits)` (and `double` versions in `SpecialFunctions`) use them; integer
orders go to the logarithmic series above. Half-integer orders give the spherical Bessel functions in closed form, for example
$J_{1/2}(x) = \sqrt{\frac{2}{\pi x}}\sin x$ and $K_{1/2}(x) = \sqrt{\frac{\pi}{2x}}e^{-x}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsOrderExamples.cs#FractionalBessel)]

**Large arguments.** The power series needs about $x$ terms and, for $J$ and $Y$, about $x\log_{10}e$ guard digits against
cancellation. For large $x$ Hankel's expansion is used instead: with $\mu = 4\nu^2$, $\chi = x - (\frac{\nu}{2} + \frac14)\pi$ and

$$
t_k = \frac{(\mu - 1^2)(\mu - 3^2)\cdots(\mu - (2k-1)^2)}{k!\,(8x)^k}, \qquad P = t_0 - t_2 + t_4 - \dots, \qquad Q = t_1 - t_3 + t_5 - \dots,
$$

$$
J_\nu(x) = \sqrt{\tfrac{2}{\pi x}}\,(P\cos\chi - Q\sin\chi), \qquad Y_\nu(x) = \sqrt{\tfrac{2}{\pi x}}\,(P\sin\chi + Q\cos\chi),
$$

$$
K_\nu(x) = \sqrt{\tfrac{\pi}{2x}}\,e^{-x}\sum_k t_k, \qquad I_\nu(x) \approx \frac{e^{x}}{\sqrt{2\pi x}}\sum_k (-1)^k t_k .
$$

The series in $1/x$ diverge, but for $k \gt \nu - \frac12$ the error of a partial sum is at most the first omitted term, and the
smallest term is about $e^{-2x}$. The expansion is therefore used only when a term below $10^{-(\text{digits}+10)}$ occurs
before the terms grow: from about $x \ge 1.2(\text{digits} + 10) + \lvert\nu\rvert$ for $J$, $Y$, $K$, and from
$2.4(\text{digits}+10) + \lvert\nu\rvert$ for $I$, whose neglected part is $e^{-2x}$ relative to $I_\nu$ and whose absolute
accuracy needs $x\log_{10}e$ more digits. For half-integer $\nu$ the expansion terminates and is exact.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsOrderExamples.cs#LargeArgumentBessel)]

Below the switch-over point (about $x = 48$ for 30 digits) the exact power series is used; its cost grows with $x$ (about $x$
terms with about $0.43\,x$ guard digits each) and with the number of digits, but stays in the millisecond range there.

**Real-valued domain.** For non-integer $\nu$ the power $(x/2)^\nu$ makes $J_\nu(x)$ and $I_\nu(x)$ complex for $x \lt 0$, so
the `Rational` overloads accept $x \ge 0$ ($J_\nu(0) = I_\nu(0) = 0$ for $\nu \gt 0$) and $Y_\nu$, $K_\nu$ need $x \gt 0$; the complex
functions below cover the rest of the plane.

**Complex order and argument.** `SpecialFunctions.BesselJ/Y/I/K(Complex nu, Complex z)` and the Hankel functions
`HankelH1/H2(nu, z)` $= J_\nu(z) \pm iY_\nu(z)$ take complex $\nu$ and $z$ (principal branch, cut along the negative real axis).
For moderate $\lvert z\rvert$ the series

$$
J_\nu(z) = \Bigl(\frac{z}{2}\Bigr)^{\nu}\sum_{k\ge 0}\frac{(-z^{2}/4)^{k}}{k!\,\Gamma(\nu+k+1)}, \qquad
I_\nu(z) = \Bigl(\frac{z}{2}\Bigr)^{\nu}\sum_{k\ge 0}\frac{(z^{2}/4)^{k}}{k!\,\Gamma(\nu+k+1)}
$$

is summed in exact complex rational arithmetic with guard digits for its largest term; $(z/2)^\nu = e^{\nu\operatorname{Ln}(z/2)}$
and $1/\Gamma(\nu+1)$ come from arbitrary-precision complex versions of $\exp$, $\operatorname{Ln}$ and Stirling's series
(after the shift $\frac{1}{\Gamma(s)} = s(s+1)\cdots(s+N-1)/\Gamma(s+N)$). The functions of the second kind use the quotients
above, $Y_\nu = \frac{J_\nu\cos\nu\pi - J_{-\nu}}{\sin\nu\pi}$ and $K_\nu = \frac{\pi}{2}\frac{I_{-\nu} - I_\nu}{\sin\nu\pi}$, and the
logarithmic series for integer $\nu$. Whenever a combination cancels (near integer $\nu$, $K_\nu$ for large
$\operatorname{Re} z$, $H^{(1)}_\nu$ for large $\operatorname{Im} z$) the size of the result is compared with its largest part and
the computation is repeated with the lost digits added, so the result keeps double precision. For large $\lvert z\rvert$ Hankel's
expansion with complex $z$ is used, $H^{(1,2)}_\nu(z) = \sqrt{\frac{2}{\pi z}}\,(P \pm iQ)\,e^{\pm i\chi}$ ($\operatorname{Re} z \ge 0$),
$K_\nu(z) = \sqrt{\frac{\pi}{2z}}e^{-z}\sum_k t_k$ and $I_\nu(z) = e^{-i\nu\pi/2}J_\nu(iz)$. The left half-plane follows from the
reflection formulas ($z = z' e^{\pm i\pi}$, $\operatorname{Re} z' \gt 0$, upper sign for $\operatorname{Im} z \ge 0$):

$$
J_\nu(z) = e^{\pm i\nu\pi}J_\nu(z'), \quad I_\nu(z) = e^{\pm i\nu\pi}I_\nu(z'), \quad
Y_\nu(z) = e^{\mp i\nu\pi}Y_\nu(z') \pm 2i\cos(\nu\pi)J_\nu(z'), \quad
K_\nu(z) = e^{\mp i\nu\pi}K_\nu(z') \mp i\pi I_\nu(z'),
$$

$$
H^{(1)}_\nu(z' e^{i\pi}) = -e^{-i\nu\pi}H^{(2)}_\nu(z'), \qquad H^{(1)}_\nu(z' e^{-i\pi}) = 2\cos(\nu\pi)H^{(1)}_\nu(z') + e^{-i\nu\pi}H^{(2)}_\nu(z'),
$$

and the same with the roles of $H^{(1)}$, $H^{(2)}$ and of $i$, $-i$ exchanged. The tests check the closed forms of half-integer
order ($J_{1/2}(z) = \sqrt{2/(\pi z)}\sin z$, $K_{1/2}(z) = \sqrt{\pi/(2z)}e^{-z}$, $H^{(1)}_{1/2}(z) = -i\sqrt{2/(\pi z)}e^{iz}$) in
all four quadrants, the Wronskians $J_{\nu+1}Y_\nu - J_\nu Y_{\nu+1} = \frac{2}{\pi z}$ and $I_\nu K_{\nu+1} + I_{\nu+1}K_\nu = \frac1z$ for
complex $\nu$, and the recurrences in $\nu$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#ComplexBessel)]

**Arbitrary precision.** `RationalSpecialFunctions.BesselJ/Y/I/K(nu, z, digits)` take the order and the argument as
`ComplexOf<Rational>` (integers convert implicitly) and return real and imaginary part with an absolute error below
$10^{-\text{digits}}$. The branch is the principal one, cut along the negative real axis; on the cut the value is the
limit from $\operatorname{Im} z \gt 0$. The computation is repeated with more digits until two runs agree, so that
cancellation costs time, not accuracy. Limits (beyond them a `NotSupportedException`, or an
`ArgumentOutOfRangeException` for the digits): $\text{digits} \le 1000$, $|\nu| \le 500$, $|z| \le 5000$; beyond
$|z| = 1000$ only Hankel's expansion is used, which needs $|z|$ well above the number of digits and
$|\nu|^2 \le 4|z|$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#PreciseComplexBessel)]

**Any precision.** `RationalSpecialFunctions.HankelH1/H2(nu, z, digits)` take and return `ComplexOf<Rational>`; real and
imaginary part have an absolute error below $10^{-d}$ (a first run of low precision finds the size of the value).
`RationalSpecialFunctions.HurwitzZeta(s, a, digits)` sums by Euler-Maclaurin in exact arithmetic for real or complex $s \ne 1$
and $\operatorname{Re} a \gt 0$, with more terms for more digits; $\zeta(-n, a) = -B_{n+1}(a)/(n+1)$ is exact.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsComplexExamples.cs#PreciseHankelHurwitz)]

### Error function, zeta functions, digamma

The module also offers the error function $\operatorname{erf}(x)=\frac{2}{\sqrt\pi}\int_0^{x}e^{-t^{2}}dt$
with `ComplementaryErrorFunction` and `InverseErrorFunction`, the complete elliptic integral of the second kind
$E(k)$, the Riemann and Hurwitz zeta functions

$$
\zeta(s)=\sum_{n\ge 1}n^{-s}, \qquad \zeta(s,a)=\sum_{n\ge 0}(n+a)^{-s} \qquad (\operatorname{Re}s\gt 1),
$$

the digamma function $\psi=\Gamma'/\Gamma$, `LogGamma` and the Jacobi functions $\operatorname{sn},\operatorname{cn},\operatorname{dn}$.
The methods: erf by its everywhere-positive series $\operatorname{erf}x = \frac{2}{\sqrt\pi}e^{-x^{2}}\sum_{n\ge0}\frac{2^{n}x^{2n+1}}{1\cdot3\cdots(2n+1)}$
for small $x$ and a continued fraction for $\operatorname{erfc}$ otherwise; $\zeta$ by Borwein's alternating-series
acceleration and the functional equation for $s\lt 0$ (exact values $\zeta(-n)$ via Bernoulli numbers);
$\psi$ and $\ln\Gamma$ by shifting the argument and the asymptotic (Stirling) series; $E(k)$ and $K(k)$ by the
arithmetic-geometric mean; the Jacobi functions by the descending Landen transformation; Bessel functions of
integer order by their power series (with harmonic numbers for $Y_n$, $K_n$) evaluated in exact arithmetic, and by Hankel's expansion for large $x$.

At the poles the functions return non-finite values instead of throwing, as the floating-point limits suggest:
`RiemannZeta(1)` is $+\infty$ (the pole of $\zeta$) and `Gamma(Complex)` is non-finite at $0, -1, -2, \dots$.

Bernoulli numbers use the convention $B_1 = -\tfrac12$ ($\frac{t}{e^{t}-1}=\sum B_n\frac{t^{n}}{n!}$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AdvancedFunctionsExamples.cs#ArbitraryPrecisionAndExpressions)]

## Exact vs. approximate

`SpecialFunctions` is **floating point**: results are accurate to roughly 14-15 significant digits within their
domains, so the samples compare with a tolerance (`Assert.Equal(expected, actual, 1e-12)`).
For $J_n$, $Y_n$, $I_n$, $K_n$ of integer order, $\Gamma$, $\ln\Gamma$, erf and erfc the `double` methods are algorithms of their
own (series, continued fraction, backward recurrence, asymptotic expansion) without exact arithmetic; their measured error
bounds are in the XML documentation. The same code serves `Compile<double>` once
`SpecialFunctionRegistration.EnsureRegistered()` has run.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DoublePathExamples.cs#double-paths)]

`RationalSpecialFunctions` computes in exact rational arithmetic with guard digits and rounds the result to the
requested number of decimal digits; exact values are returned exactly (factorials, $\Gamma(n)$, Bernoulli numbers,
$\zeta(0) = -\tfrac12$, $\zeta(-n)$). For exact rational values of the orthogonal polynomials use the symbolic
versions in `AxiomSharp.Calculus` (`Expression.LegendreP(2, x)`, ...).

**Rational counterparts.** `RationalSpecialFunctions` also has the orthogonal polynomials, `Binomial` and `Pochhammer` (exact),
`AssociatedLegendreP`, `InverseErf`, `IncompleteBeta` and the Jacobi elliptic functions (to `digits` places), and aliases under
the names of the `double` methods. `HankelH1`/`HankelH2` and `HurwitzZeta` also take complex arguments as
`ComplexOf<Rational>`.

## Limitations and known issues

* `Compile<double>` covers Bessel functions of the orders 0 to 20; larger orders cannot be compiled. The integer-order
  `double` values have an absolute accuracy near the zeros, not a relative one.
* Complex arguments in arbitrary precision are available for the Bessel and Hankel functions, ${}_1F_1$, $U$,
  ${}_2F_1$, the Hurwitz and Riemann zeta functions, `Beta`, `Erfi`, the elliptic integrals and the functions listed under
  "Gamma family" above. The orthogonal polynomials of `RationalSpecialFunctions` take real arguments.
* Limits of the complex overloads: $|s| \le 1000$ for `Zeta`, $|z| \le 50$ for `Erfi`, $|k|, |n|, |\operatorname{Re}\varphi|
  \le 1000$ and $|\operatorname{Im}\varphi| \le 100$ for the elliptic integrals, at most $1000$ digits. `EllipticPi` of
  complex arguments integrates along the path in Taylor steps: it takes about a second at $30$ digits and much longer
  than $F$ and $E$ when the amplitude is very close to a singularity of the integrand. A pole $1 - n\sin^2\theta = 0$ on
  the path throws `ArgumentException` (no principal values).
* The polylogarithm has integer order for complex arguments; real arguments also take a rational order (see
  [Polylogarithm](core.md#polylogarithm) for the ranges).
* The functions of complex arguments repeat each computation with more digits until both results agree; this is a very
  strong check, not a proof of the error bound. Inputs near the limits, especially with many digits, take long.

## See also

* API reference: <xref:AxiomSharp.AdvancedFunctions.SpecialFunctions>
* Related modules: [Calculus](calculus.md) (symbolic special functions, Bessel/Legendre equations, integrals
  leading to special functions), [Core](core.md) (`Rational`, `Expression`),
  [Statistics](statistics.md)
