---
_layout: landing
---

# AxiomSharp

**Exact symbolic mathematics for .NET 10 and .NET 11.**

AxiomSharp implements the mathematics that engineers and scientists use every day – logic, algebra, geometry,
linear algebra, calculus, transforms, differential equations and statistics – as a C# library: expressions are immutable trees, numbers are exact by default (rationals
$\frac{p}{q} \in \mathbb{Q}$ and integers of any size, exact reals, complex numbers and finite fields), and irrational
values are only approximated to the number of digits you ask for.

**Try it in the browser:** the [playground](playground/index.md) runs AxiomSharp client-side. Type `integrate x^2 sin x`,
`solve x^2 - 5x + 6 = 0` or `limit (1 + 1/x)^x as x -> infinity`, or write C# cells in its notebook.

[!code-csharp[](../tests/AxiomSharp.Docs.Tests/RationalExamples.cs#ExactArithmetic)]

## What is inside

| Area | Modules |
|---|---|
| Foundations | [Core](modules/core.md) · [Logic](modules/logic.md) · [Sets](modules/sets.md) · [Number systems](modules/number-systems-conversion.md) · [Algebraic structures](modules/algebraic-structures.md) |
| Geometry & linear algebra | [Geometry](modules/geometry.md) · [Linear algebra](modules/linear-algebra.md) · [Functional analysis](modules/functional-analysis.md) |
| Analysis | [Calculus](modules/calculus.md) · [Special functions](modules/advanced-functions.md) · [Formulas](modules/formulas.md) |
| Stochastics | [Statistics](modules/statistics.md) · [Combinatorics](modules/combinatorics.md) |
| Algorithms | [Numerical analysis](modules/numerical-analysis.md) · [Optimization](modules/optimization.md) · [Number theory](modules/number-theory.md) · [Graph theory](modules/graph-theory.md) |
| Applied | [Units](modules/units.md) · [Physics](modules/physics.md) · [Quantum](modules/quantum.md) · [Control](modules/control.md) · [SignalProcessing](modules/signal-processing.md) · [Streaming](modules/streaming.md) · [Realtime](modules/realtime.md) · [Audio](modules/audio.md) · [Topology](modules/topology.md) · [Algorithms](modules/algorithms.md) · [Finance](modules/finance.md) · [Visualization](modules/visualization.md) |

See the [module overview](modules/index.md) and the [mathematical scope](articles/scope.md).
[Papers in AxiomSharp](papers/index.md) follows published papers line by line in code, starting with [RSA](papers/rsa.md).

## Design

* **Exact by default** – `Rational` keeps every value in lowest terms; $\frac{1}{3} + \frac{1}{6} = \frac{1}{2}$
  holds exactly, no floating-point error accumulates.
* **Typography built in** – every expression, matrix, solution set and worked solution is written as [LaTeX, Typst or MathML](modules/core.md#latex-typst-and-mathml)
  (`ToLatex()`, `ToTypst()`, `ToMathMl()`). All three come from one notation tree, and readers for LaTeX and Typst convert between them.
* **Generic math** – `Rational` implements `INumber<Rational>`, so it plugs into any generic .NET algorithm, and
  polynomials, matrices and expressions work over other [number types](articles/generic-numerics.md).
* **Fast** – word-sized fractions take a 128-bit fast path; see [Performance](articles/performance.md).
* **Modern .NET** – multi-targets `net10.0` (LTS) and `net11.0`; see [.NET 10 and .NET 11](articles/dotnet-10-11.md).
* **Verified documentation** – every formula on this site is checked by the KaTeX parser and every code
  sample is compiled and executed as a unit test.

## Get started

```bash
dotnet add package AxiomSharp --prerelease
```

This installs every module; [Installation](articles/installation.md) lists the single packages and shows how to build from source.
Continue with [Getting Started](articles/getting-started.md).
