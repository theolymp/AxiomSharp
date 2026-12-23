# Getting Started

This guide shows the smallest useful AxiomSharp program. Every code block on this page is included from a unit
test in `tests/AxiomSharp.Docs.Tests`, so it compiles against the current API and produces the shown results.

## Prerequisites

* The .NET 10 (LTS) or .NET 11 SDK. All libraries multi-target `net10.0;net11.0`.
* A C# editor (Visual Studio, VS Code, Rider, ...).

## Getting the library

AxiomSharp is available as NuGet packages (see [Installation](installation.md)): `dotnet add package AxiomSharp --prerelease`.
To work from source instead, clone the repository and reference the projects you need from your own project;
`AxiomSharp.Core` is the foundation of all other modules:

```bash
git clone https://github.com/theolymp/AxiomSharp
dotnet new console -o MyApp
dotnet add MyApp reference axiom-sharp/src/AxiomSharp.Core/AxiomSharp.Core.csproj
```

Add further modules the same way, for example `AxiomSharp.NumberSystems.Conversion` for positional number
systems (see the [module overview](../modules/index.md)).

## A first program

The program below uses the two central ideas of the library: **exact rational numbers** and **symbolic
expressions**. Add the namespaces `AxiomSharp.Core.NumberSystems` (for `Rational`) and
`AxiomSharp.Core.Expressions` (for `Expression`):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#FirstProgram)]

## Exact arithmetic

`Rational` stores a fraction of two `BigInteger`s in lowest terms, so sums, products and quotients are exact and
comparison is exact. Convert to `double` only at the end, with `ToDouble()`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RationalExamples.cs#ExactArithmetic)]

`default(Rational)` and the elements of `new Rational[n]` are zero, as for `int`. The
[Core page](../modules/core.md#defaultrational-is-zero) explains why and the rounding functions.

## Expressions

An `Expression` is a tree that is built with ordinary operators and evaluated later. `int` and `Rational`
convert implicitly to constants, so `x * x + 2 * x - 3` just works:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExpressionBuildEvaluate)]

Print an expression with `ToString()`. `Simplify()` removes identities, folds constants and collects like terms
and factors, `Expand()` multiplies out products and small binomial powers:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExpressionSimplifyExpand)]

## Formulas for documents and web pages

Typography is built in: every expression, matrix, solution set and worked solution is written as LaTeX, Typst or MathML. No format is
the main one; all three come from the same [notation tree](../modules/core.md#latex-typst-and-mathml).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ReadmeExamples.cs#ReadmeTypography)]

## Things to know early

* `sqrt`, `pi`, non-integer powers and the transcendental functions evaluate exactly where the result is rational and
  otherwise to `EvaluationContext.Digits` digits.
* `EquationSolver` solves polynomial equations up to degree 4 exactly (and rational roots of any degree), see the
  [Core page](../modules/core.md#equation-solving).
* Exact complex numbers are `ComplexOf<Rational>` (`z.Re`, `z.Im`); `System.Numerics.Complex` is the floating-point
  type, and the two names never clash.

## Where next

* Tutorials: [solving equations](tutorials/equations.md), [calculus](tutorials/calculus.md),
  [linear algebra](tutorials/linear-algebra.md), [control and signals](tutorials/control-signals.md)
* [Module overview](../modules/index.md) - what each assembly offers
* [Core](../modules/core.md) - rational and complex numbers, fixed point, expressions, domains
* [Architecture](architecture.md) - how the pieces fit together
* [Writing Documentation](writing-docs.md) - how these pages and their tested samples are produced
