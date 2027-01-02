# Architecture

AxiomSharp is a set of small assemblies on top of one foundation, `AxiomSharp.Core`. This page explains how the
foundation is put together: the number types, the immutable expression tree, the visitor and rewriter
infrastructure, and the rule-based simplification engine. The mathematics behind each part is described on the
[Core module page](../modules/core.md).

## Module dependencies

Every library except `AxiomSharp.Algorithms`, which needs no other package, depends on `AxiomSharp.Core`, directly or
through another module.

```mermaid
graph TD
    Core[AxiomSharp.Core]
    Core --> Logic & Sets & NumberTheory & LinearAlgebra & AdvancedFunctions & Units & Conversion[NumberSystems.Conversion]
    LinearAlgebra --> AlgebraicStructures & Geometry & GraphTheory & Quantum & Physics
    Physics --> Quantum
    Units --> Physics & Calculus & Control & Audio & Realtime
    AlgebraicStructures --> Calculus & Combinatorics & Visualization
    AdvancedFunctions --> Calculus & Visualization
    Optimization & Physics --> Statistics
    Statistics --> Visualization
    Calculus --> Formulas & NumericalAnalysis & Optimization & SignalProcessing & Topology & Physics
    Logic --> Optimization & SignalProcessing
    SignalProcessing --> Control
    Control & Logic & Visualization --> Circuits
    Circuits & Units --> Antennas
    Calculus & LinearAlgebra & Units & AdvancedFunctions --> Optics
    Calculus & LinearAlgebra & Units & Physics --> Chemistry
    Core --> Color
    Core --> Finance
    Core & LinearAlgebra & Calculus --> Dynamics
    Core & LinearAlgebra & Statistics & Calculus & Dynamics & Units & Chemistry --> Biology
    Core --> Languages
    Core & Units & Physics & LinearAlgebra --> Astronomy
    Core & Calculus & Units & Physics --> Earth
    Core --> Streaming
    Streaming --> SignalProcessing
    Streaming --> Realtime
    SignalProcessing --> Audio
    Formulas --> FunctionalAnalysis
    NumericalAnalysis --> FunctionalAnalysis
    Algorithms[Algorithms]
```

`A --> B` means that B depends on A. Every arrow is a `ProjectReference`; references that already follow from a chain
of arrows are left out (a unit test compares the diagram with the project files). The meta-package `AxiomSharp`
references all modules, the analyzers and the source generator, which are not shown.

## Numbers

The library is generic over its number types where an algorithm only needs the operations of a ring or a field:

| Type | Role | Exactness |
|---|---|---|
| `Integer` | $\mathbb{Z}$, a machine word that grows into `BigInteger` | exact |
| `Rational`; `Rational<T>`, `Rational<TNum, TDen>` | $\mathbb{Q}$ as a reduced fraction, over `BigInteger` or over a chosen integer type | exact; a fixed-width `T` can overflow |
| `Real` | computable reals such as $\sqrt2$, $\pi$, $e$ | digits on demand; [comparison](../modules/core.md) of non-exact values stops at a digit limit |
| `ComplexOf<T>` | complex numbers over `Rational`, `Real`, `double` and other component types | that of `T` |
| `NumberField`, `CyclotomicNumber` | algebraic extensions of $\mathbb{Q}$ | exact |
| `GF<P>` | finite prime fields | exact |
| `FixedPoint32/64/128` | decimal fixed point $r/10^d$ on `int`, `long`, `BigInteger` | exact for $+,-$, truncating for $\cdot,/$ |

Generic algorithms are constrained on the BCL generic-math interfaces and take the meaning of the operations from
*witnesses* (`IRingOps<T>`, `IFieldOps<T>`, ...) or from a domain value (`ICoefficientRing<T>`), so they also run on
BCL types such as `double` and `BigInteger`. `Polynomial<T>`, `MultivariatePolynomial<R>`, `Matrix<T>`,
`PowerSeries<R>`, `Quantity<T>` and `Expression<R>` take their element type as a parameter; see
[Generic numerics](generic-numerics.md).

`Rational` is the default of the symbolic layer, not the only number type: the constants of an `Expression` are
`Rational`s (other domains enter through [`Expression<R>`](expressions-over-rings.md)), `Expression.Evaluate` returns a
`Rational` (irrational values to the `digits` of the `EvaluationContext`), `Expression.ToReal()` gives an exact `Real` for
a closed expression, and many module APIs take and return `Rational`. The record structs are immutable and equality is
structural. `default(Rational)` is zero, like `Rational.Zero`.

## The expression tree

`Expression` is an abstract record. The concrete nodes are also records, so trees are immutable, have structural
equality and can be shared freely between threads and between results:

```mermaid
classDiagram
    class Expression {
        +Evaluate(variables) Rational
        +GetVariables() ImmutableHashSet
        +Simplify() Expression
        +Expand() Expression
        +Accept(visitor) T
    }
    Expression <|-- ConstantExpression
    Expression <|-- VariableExpression
    Expression <|-- NegateExpression
    Expression <|-- FunctionExpression
    Expression <|-- BinaryExpression
    BinaryExpression <|-- AddExpression
    BinaryExpression <|-- SubtractExpression
    BinaryExpression <|-- MultiplyExpression
    BinaryExpression <|-- DivideExpression
    BinaryExpression <|-- PowerExpression
    Expression <|-- DomainAwareExpression
    Expression <|-- IndexedExpression
    Expression <|-- ScalarExpression~R~
```

* Building a tree with `+ - * /`, `Expression.Pow` or the function factories computes nothing.
* Modules derive further nodes, for example matrices, vectors, sets, predicates, shapes, derivatives and integrals.
* `ScalarExpression<R>` is a constant of another coefficient domain, `IndexedExpression` a member of a symbolic family.
* `Evaluate` walks the tree with a dictionary of variable values and returns an exact `Rational`.
* `Simplify` and `Expand` are implemented *inside* the nodes (`SimplifyInternal`, `ExpandInternal`) and cached
  in the static `ExpressionCache` (weak references; entries are looked up by hash code and confirmed by structural equality; two bounded tables, the older one is dropped when the newer one is full).

## Visitors and rewriters

New operations on trees are added from the outside with the visitor pattern: every node implements
`Accept<T>(IExpressionVisitor<T>)`, which calls the matching `VisitAdd`, `VisitMultiply`, ... method.

* `ExpressionVisitor<T>` is a base class with one virtual method per node type; unhandled node types fall back
  to `DefaultVisit`, which throws.
* `ExpressionRewriter` is a visitor that returns `Expression` and rebuilds only the nodes whose children
  changed, so unchanged subtrees keep their reference identity. Substitution and similar transformations derive
  from it.

See the visitor and rewriter samples on the [Core page](../modules/core.md#visitors-and-rewriters).

## Simplification

There are two simplification mechanisms:

1. **Built-in local rules**: `Expression.Simplify()` applies identities (`x + 0`, `x * 1`, `x^0`, ...) and
   constant folding at each node, bottom-up, with caching. Cheap and always available.
2. **Rule engine**: `SimplificationEngine` holds a prioritised list of `ISimplificationRule`s. A rule is a
   *pattern* (built with `Pattern.Var`, `Pattern.Add`, `AdvancedPattern.CommutativeAdd`, ...) plus a replacement
   function (`ReplacementRule`), optionally guarded by a condition (`ConditionalRule`).

```mermaid
flowchart LR
    E[Expression] --> S[simplify children]
    S --> R{highest-priority rule that matches}
    R -- found --> A[apply replacement] --> S
    R -- none --> O[result]
    A -. at most MaxSteps .-> O
```

The engine simplifies the children first, then tries the rules from the highest to the lowest priority; after
every successful application it starts over with the new expression until no rule matches or
`SimplificationContext.MaxSteps` is exhausted. `SimplifyWithDetails` returns the steps taken.

## Equation solving and domains

`EquationSolver` takes an expression $f$ meaning $f(x)=0$: polynomials (radicals up to degree four, rational and
algebraic roots, with worked steps), invertible functions, radical, exponential, logarithmic and Lambert $W$ forms;
what has no closed form goes to certified real root finding or a numerical search. `Solver` and `Problem` build systems,
inequalities, optimisation, integer unknowns and differential equations on top, see
[Solving problems](solving.md) and the [limitations](../modules/core.md#limitations-and-known-issues).

Domains (`Domain`, `IDomain<T>`) describe admissible values. `DomainAwareEvaluator` evaluates an expression
after checking the variable domains and the arguments of partial functions ($\ln$, $\sqrt{\ }$, $\arcsin$,
division). Symbols carry domains and guards of their own, see [Domains, guards and assumptions](domains.md).

## Design principles

* **Exact first.** Anything that can be done exactly is done exactly. Irrational values are computed with
  `RationalMath` to the requested number of digits, or kept as exact `Real`s or symbolic expressions.
* **Immutable data.** Numbers and expressions never change; operations return new values.
* **Executable documentation.** Every code sample in these pages is a unit test in
  `tests/AxiomSharp.Docs.Tests` (see [Writing Documentation](writing-docs.md)).

## Further reading

* [Generic numerics and the number tower](generic-numerics.md): BCL interfaces, witnesses, nesting type constructors.
* [One polynomial type](polynomials.md) and [Expressions over a coefficient domain](expressions-over-rings.md).
* [Symbols, names and kinds](symbols.md) and [Domains, guards and assumptions](domains.md).
* [Solving problems](solving.md#how-the-solver-is-built) and [Integrating algebraic functions](algebraic-integration.md).
