# Formulas

`AxiomSharp.Formulas` is a small, self-contained facade for **calculus on `Expression` trees** with exact
`Rational` results: symbolic differentiation, indefinite and definite integration
and iterated integrals. It depends on `AxiomSharp.Core` and uses the rule engine of
[Calculus](calculus.md) (`Antiderivatives`, the table of derivatives). The project also contains empty
`Physics` and `Trigonometry` folders that are reserved for future formula collections; no types are
defined there yet.

The module is a small facade over [Calculus](calculus.md): it throws `NotSupportedException` instead of returning
unevaluated placeholders, and it rejects improper definite integrals. Use it when predictable behaviour (a result
or an exception) is more important than partial symbolic answers.

## Installation / namespaces

```csharp
using AxiomSharp.Core.Expressions;     // Expression
using AxiomSharp.Core.NumberSystems;   // Rational
using AxiomSharp.Formulas.Calculus;    // extension methods, SymbolicDerivative, SymbolicIntegral, IntegrationBounds
```

> [!NOTE]
> The lenient `Differentiate(this Expression, ...)` and `Integrate(this Expression, ...)` extensions live in
> `AxiomSharp.Calculus` only (`f.Differentiate(x)`, `f.Differentiate(x, 2)`, `f.Integrate(x)`). The throwing variants of
> this module are called `DifferentiateStrict` and `IntegrateStrict`, so importing **both** namespaces is safe.
> Breaking change: until 2026-11-23 both namespaces defined `Differentiate`/`Integrate` with identical signatures
> (ambiguous, CS0121 when both were imported).

## Concepts

### Differentiation

<xref:AxiomSharp.Formulas.Calculus.SymbolicDerivative> (interface
<xref:AxiomSharp.Formulas.Calculus.IDerivative>) applies the standard differentiation rules structurally:

$$
(f+g)'=f'+g', \qquad (fg)'=f'g+fg', \qquad \Bigl(\frac fg\Bigr)'=\frac{f'g-fg'}{g^{2}}
$$

$$
(f^{n})'=n f^{n-1}f' \ (n\text{ constant}), \qquad
(f^{g})'=f^{g}\Bigl(g'\ln f+\frac{g\,f'}{f}\Bigr), \qquad \bigl(f(g)\bigr)'=f'(g)\,g'
$$

with the derivatives of $\sin$, $\cos$, $\tan$ ($=\sec^{2}$), $\ln$, `log` (natural logarithm, as Core evaluates
it), `log10`, $\exp$, $\sqrt{\;}$ and every other function of the Calculus table of derivatives (hyperbolic and
inverse trigonometric functions, `erf`, `gamma`, ...).
The convenience extension methods on `Expression` are `DifferentiateStrict(variable)`,
`DifferentiateStrict(variable, order)` and `PartialDerivative(Dictionary<string,int>)`; all three tidy their result (constant
folding, collected coefficients and powers, so $\frac{d}{dx}x^{3}$ is $3x^{2}$, not $3x^{3-1}$; this is not a full normal form). The partial derivative takes each variable with its order, so
$\partial^{3}f/\partial x\,\partial y^{2}$ is `{ ["x"] = 1, ["y"] = 2 }`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FormulasExamples.cs#ExtensionMethodDerivatives)]

### Indefinite integrals

<xref:AxiomSharp.Formulas.Calculus.SymbolicIntegral> (interface <xref:AxiomSharp.Formulas.Calculus.IIntegral>)
uses the Calculus rule engine: linearity, the power rule and the basic integrals

$$
\int c\,dx=cx, \qquad \int x^{n}dx=\frac{x^{n+1}}{n+1}\ (n\ne-1), \qquad \int x^{-1}dx=\ln|x|,
$$

$$
\int\sin x\,dx=-\cos x, \qquad \int\cos x\,dx=\sin x, \qquad \int e^{x}dx=e^{x}, \qquad \int\ln x\,dx=x\ln x-x
$$

and beyond them linear arguments ($\int\sin 2x\,dx=-\tfrac12\cos 2x$), substitution, partial fractions of rational
functions and integration by parts ($\int x e^{x}dx=(x-1)e^{x}$). Each antiderivative is verified by differentiation.

`IntegrateStrict(variable)` adds a constant of integration as a fresh variable named `C1`, `C2`, ... (the counter
is per `SymbolicIntegral` instance; the extension method shares one static instance, so the number keeps
growing). Because the constant is a variable, the round trip "integrate, then differentiate" returns the
original integrand.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FormulasExamples.cs#IndefiniteIntegralRoundTrip)]

### Definite and multiple integrals

The definite integral uses the fundamental theorem,

$$
\int_a^b f(x)\,dx=F(b)-F(a),
$$

and returns an exact `Rational`. `CalculusExtensions.Bounds(variable, lower, upper)` builds an
<xref:AxiomSharp.Formulas.Calculus.IntegrationBounds> from `Rational`, `decimal` (converted exactly, so
`0.5m` becomes $1/2$) or `int` limits.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FormulasExamples.cs#DefiniteIntegrals)]

`MultipleIntegral` integrates in the order of the list (innermost first). After each step the bounds are
substituted symbolically, so the integrand may depend on all integration variables, e.g.
$\int_0^2\!\int_0^1 xy\,dx\,dy = 1$. With `IntegrationBounds.Region(variable, lower, upper)` the bounds of an inner
integral may be expressions in the variables of the outer integrals, so regions between two curves are integrated as
$\int_a^b\!\int_{g(x)}^{h(x)} f\,dy\,dx$ (a bound that depends on its own or an inner variable is rejected). The order is never
changed automatically: if an inner integral has no antiderivative, reorder the list (and rewrite the region) yourself.

`DefiniteIntegral` uses the fundamental theorem only where the integrand is defined (`CurveAnalysis.Domain` on $[a, b]$:
denominators $\ne 0$, arguments of logarithms $\gt 0$, radicands of even roots $\ge 0$, $\cos u \ne 0$ for $\tan u$ and $\sec u$,
$\sin u \ne 0$ for $\cot u$ and $\csc u$, ...). Isolated points where $f$ is undefined but has a finite (exactly computed) limit
are **removable singularities**, for example $\frac{x^2-1}{x-1}$ at $x = 1$; they do not change the integral. With such points
$a \le p_1 \lt \dots \lt p_k \le b$ the interval is split and

$$
\int_a^b f\,dx = \sum_{i=0}^{k} \bigl(F(p_{i+1}^-) - F(p_i^+)\bigr), \qquad p_0 = a,\ p_{k+1} = b,
$$

where the one-sided limits of the antiderivative replace $F(p)$ if $F$ is not defined there. A removable singularity at an irrational point (a root of a denominator, for example $\frac{x^3-2x}{x^2-2}$ at $\pm\sqrt2$) needs no split: if the greatest common divisor of numerator and denominator cancels the root, $F$ is continuous there and $F(b)-F(a)$ applies. A pole (an infinite or missing
limit) or a gap of positive length makes the integral improper (for example $\int_{-1}^{1}x^{-2}\,dx$, $\int_0^1\ln x\,dx$,
$\int_0^2\tan x\,dx$) and `ArgumentException` is thrown; use `ImproperIntegrals.Evaluate` of the Calculus module for those.

If some step of `MultipleIntegral` has no antiderivative, the remaining iterated integral (with its possibly variable bounds) is
evaluated by nested adaptive Gauss–Kronrod quadrature in `double` (`IteratedIntegrals.Integrate` of the Calculus module): the
15-point Kronrod rule and its embedded 7-point Gauss rule give the local error estimate $|K_{15} - G_7|$, and the subinterval with
the largest error is halved until the total estimate is below $10^{-10}$ relative, so kinks such as $|x - \tfrac13|$ are refined
locally. `MultipleIntegralWithError` returns the value with this estimate (`null` for an exact result); it is an estimate, not a
proven bound, and the value has at most about 12–15 correct digits.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FormulasExamples.cs#MultipleIntegralsAndLimits)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FormulasRegionExamples.cs#RegionIntegrals)]

## Exact vs. approximate

Derivatives and antiderivatives are symbolic `Expression` trees. Definite integrals evaluate the antiderivative at
the bounds with `Expression.Evaluate`: polynomial and rational results are exact `Rational` values; values of
transcendental functions ($e$, $\ln 2$, $\pi$, ...) are rational approximations to 30 digits (Core's default
precision). The only floating-point computation is the quadrature fallback of `MultipleIntegral` (see above); elsewhere,
where no rule applies, the code throws.

## Limitations and known issues

* Integrals without an elementary antiderivative (for example $\int\sin x^{2}\,dx$) and shapes outside the
  integration rules and the Risch fallback of [Calculus](calculus.md) throw `NotSupportedException`.
* The domain check of `DefiniteIntegral` relies on `CurveAnalysis.Domain`: conditions that neither algebra nor the trigonometric
  rules solve are solved numerically on $[a, b]$. Removable singularities at rational points need a limit that is found symbolically; at irrational points they are
  recognised only for quotients of polynomials whose common factor cancels (for example $\frac{x^3-2x}{x^2-2}$ at $\sqrt2$), not
  for transcendental integrands.

## See also

* API reference: <xref:AxiomSharp.Formulas.Calculus.SymbolicDerivative>,
  <xref:AxiomSharp.Formulas.Calculus.SymbolicIntegral>, <xref:AxiomSharp.Formulas.Calculus.CalculusExtensions>,
  <xref:AxiomSharp.Formulas.Calculus.IDerivative>, <xref:AxiomSharp.Formulas.Calculus.IIntegral>,
  <xref:AxiomSharp.Formulas.Calculus.IntegrationBounds>
* Related modules: [Calculus](calculus.md) (broader rule set, numerical integration, differential equations),
  [Core](core.md) (`Expression`, `Rational`), [AdvancedFunctions](advanced-functions.md)
