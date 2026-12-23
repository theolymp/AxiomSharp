# Tutorial: solving equations

This tutorial takes you from one equation to a small word problem. It assumes that you have read
[Getting Started](../getting-started.md). Add the namespaces `AxiomSharp.Core.Expressions`,
`AxiomSharp.Core.NumberSystems` and `AxiomSharp.Core.Solving`.

## One equation

Declare the unknown in a `SymbolScope` and hand an expression to `Solver.Solve`. An expression alone means "equals zero";
a pair `(left, right)` states both sides, and conditions such as `x > 0` follow the list of unknowns.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#OneEquation)]

## Exact results

Roots are kept exact. Ask for digits only when you need them with `Evaluate(digits)`. `HasNoSolution` means that it is
proven that there is no real solution; an empty list alone does not say that.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#ExactRoots)]

## Several unknowns and whole numbers

Give one pair per equation. `point` deconstructs into the values in the order of the unknowns. If only whole numbers make
sense, declare the unknowns with `scope.Integer`: all integer solutions are then searched for.

[!code-csharp[](../../../tests/AxiomSharp.Docs.Tests/TutorialExamples.cs#SeveralUnknowns)]

## Where next

[Solving problems](../solving.md) describes inequalities, optima, puzzles, differential equations, units and how to read a
result.
