# Tutorial: linear algebra

Matrices and vectors with exact entries. Add the namespaces `AxiomSharp.Core.Expressions`,
`AxiomSharp.Core.NumberSystems` and `AxiomSharp.LinearAlgebra`. If `System.Numerics` is imported too, say which
`Vector` you mean: `using Vector = AxiomSharp.LinearAlgebra.Vector;`.

## A linear system

Matrices are written as collection expressions, one inner list per row. To solve $A x = b$ call `a.Solve(b)`;
`Unique` is the only solution.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#Matrices)]

## Singular matrices and eigenvalues

`Solve` also tells you when there is no solution or there are infinitely many. An eigenvalue $\lambda$ of $A$
is a root of $\det(\lambda I - A)$, the characteristic polynomial.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#Eigenvalues)]

## Where next

The [Linear Algebra module](../../modules/linear-algebra.md) covers decompositions, parameters in matrices, vector geometry
and worked elimination steps.
