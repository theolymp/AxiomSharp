# Tutorial: calculus

Derivatives, integrals, limits and Taylor polynomials of expressions. Add the namespaces
`AxiomSharp.Core.Expressions`, `AxiomSharp.Core.NumberSystems`, `AxiomSharp.Core.Solving` and `AxiomSharp.Calculus`.
The operations are methods on every `Expression`.

## Derivatives

`f.Differentiate(x)` returns the derivative as a new expression, `f.Differentiate(x, n)` the derivative of order $n$.
The result can be evaluated or solved, for example to find the largest value of a function:

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#Derivatives)]

## Integrals

`f.Integrate(x)` is an antiderivative, `f.Integrate(x, a, b)` the definite integral

$$
\int_a^b f(x)\,dx .
$$

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#Integrals)]

## Limits, Taylor polynomials and worked solutions

`f.Limit(x, a)` is the limit at $a$, and `f.Taylor(x, a, n)` the Taylor polynomial of degree $n$ around $a$.
`Steps.Capture` records the rules that were used.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#LimitsAndTaylor)]

## Where next

The [Calculus module](../../modules/calculus.md) covers improper integrals, series, transforms and differential equations.
