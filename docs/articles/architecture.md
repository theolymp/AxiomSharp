# Architecture

AxiomSharp is a set of small assemblies on top of one foundation, `AxiomSharp.Core`. This page explains how the
foundation is put together: the number types, the immutable expression tree, the visitor and rewriter
infrastructure, and the rule-based simplification engine. The mathematics behind each part is described on the
[Core module page](../modules/core.md).

## Module dependencies

Every module references `AxiomSharp.Core`; a few build on each other. `AxiomSharp.Physics` is an empty shell
and references nothing yet.

```mermaid
graph TD
    Core[AxiomSharp.Core]
    Core --> Logic & Sets & NumberTheory & Statistics & Geometry
    Core --> AlgebraicStructures & AdvancedFunctions & Formulas & Units & Conversion[NumberSystems.Conversion]
    Core --> LinearAlgebra
    LinearAlgebra --> Calculus & GraphTheory & NumericalAnalysis
    Calculus --> Optimization
    AlgebraicStructures --> Combinatorics
    Formulas --> FunctionalAnalysis
    Statistics --> Visualization
    AdvancedFunctions --> Visualization
```

The arrows are `ProjectReference`s (`A --> B`: B references A). Because every module speaks the same
`Expression` and `Rational` types, results of one module can be fed into another without conversion.

## Numbers

| Type | Role | Exactness |
|---|---|---|
| `Rational` | $\mathbb{Q}$ as a reduced `BigInteger` fraction; implements `INumber<Rational>` | exact |
| `ComplexOf<Rational>` | $\mathbb{C}$ with `Rational` real and imaginary part | exact for $+,-,\cdot,/$ |
| `FixedPoint32/64/128` | decimal fixed point $r/10^d$ on `int`, `long`, `BigInteger` | exact for $+,-$, truncating for $\cdot,/$ |

`Rational` is the currency of the whole library: `Expression.Evaluate` returns a `Rational`, domain checks take a
`Rational`, and most module APIs accept and return one. The record structs are immutable and equality is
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
```

* Building a tree with `+ - * /`, `Expression.Pow` or the function factories computes nothing.
* `Evaluate` walks the tree with a dictionary of variable values and returns an exact `Rational`.
* `Simplify` and `Expand` are implemented *inside* the nodes (`SimplifyInternal`, `ExpandInternal`) and cached
  in the static `ExpressionCache` (weak references; entries are looked up by hash code and confirmed by structural equality).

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

`EquationSolver` takes an expression $f$ meaning $f(x)=0$, solves polynomial equations directly
(linear, quadratic, cubic, quartic, rational roots, with worked steps), inverts a single function of the variable and otherwise
searches numerically; see the [limitations](../modules/core.md#limitations-and-known-issues).

Domains (`Domain`, `IDomain<T>`) describe admissible values. `DomainAwareEvaluator` evaluates an expression
after checking the variable domains and the arguments of partial functions ($\ln$, $\sqrt{\ }$, $\arcsin$,
division).

## Design principles

* **Exact first.** Anything that can be done in $\mathbb{Q}$ is done in $\mathbb{Q}$; irrational functions go
  through `double` and are converted back to a rational approximation.
* **Immutable data.** Numbers and expressions never change; operations return new values.
* **Executable documentation.** Every code sample in these pages is a unit test in
  `tests/AxiomSharp.Docs.Tests` (see [Writing Documentation](writing-docs.md)).

## Further reading

* [Generic numerics and the number tower](generic-numerics.md): BCL interfaces, witnesses, nesting type constructors.
* [One polynomial type](polynomials.md) and [Expressions over a coefficient domain](expressions-over-rings.md).
* [Symbols, names and kinds](symbols.md) and [Domains, guards and assumptions](domains.md).
* [Solving problems](solving.md#how-the-solver-is-built) and [Integrating algebraic functions](algebraic-integration.md).
