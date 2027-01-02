# Domains, guards and assumptions

A mathematician never writes a formula in a vacuum: $x$ is positive, $n$ counts tools in a box with six slots, a
length is not negative. AxiomSharp keeps this knowledge **on the symbol**, uses it when solving and simplifying, and
says in every result which part of it was needed. This page extends [Symbols, names and kinds](symbols.md).

Three notions are kept apart:

| Notion | Meaning | API |
|---|---|---|
| **Domain** of a variable | the set it ranges over ($x \in \mathbb{R}^+$) | `Symbol.Domain`, `scope.Variable(out x, Domain...)` |
| **Definition domain** of an expression | where it is defined, derived from its parts ($1/x$: $x \ne 0$) | `f.DefinitionConditions()`, `f.DefinitionDomain(x)` |
| **Range** (value set) of an expression | which values it can take, a proven superset ($x^2$: $[0,\infty)$) | `f.Range`, `Assumptions.IsPositive(f)` |

## Domains of variables

`Domain` is a number set ($\mathbb{N}$, $\mathbb{Z}$, $\mathbb{Q}$, $\mathbb{R}$, $\mathbb{C}$) restricted to real intervals;
it is immutable and can be combined. Create variables with a domain through the scope (explicit form), or with a short
form; a predicate whose parameter is the symbolic variable is analysed, not run:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#Domains)]

* Named domains: `Reals`, `Rationals`, `Integers`, `Naturals` (contains 0, counting), `Binary` (0 or 1, see [Yes-or-no unknowns](solving.md#yes-or-no-unknowns)), `PositiveIntegers`, `PositiveReals`,
  `NonNegativeReals`, `NegativeReals`, `NonPositiveReals`, `UnitInterval`, `Complexes`; intervals `Domain.Closed(a, b)`,
  `Open`, `ClosedOpen`, `OpenClosed`; integers from $a$ to $b$ with `Domain.Between(a, b)`; `Domain.Reals.Except(0)`; intersection `a & b`.
* Short forms on the scope: `Real`, `Complex`, `Positive`, `NonNegative`, `Integer`, `Natural`, `Count`, `Length`,
  `Probability`, and `Variable(out x, v => predicate)`.
* **Evaluation respects the domain:** `n.Is(-1)` for $n \in \mathbb{N}$ throws `ValueOutsideDomainException`.
  (Bindings by name, `("n", -1)`, are not checked, see limitations.)
* A predicate may use `&`, `|`, `!` and `EqualTo`; it must concern one variable. Relations between several
  symbols are [guards](#guards-knowledge-beyond-types).

### Dynamic variables

A variable created **without** a domain is *dynamic*: no assumption at all. It behaves like the most general carrier
($\mathbb{C}$) and every result records the conditions it needed instead of silently assuming $\mathbb{R}$. Dynamic is
a first-class state (`Domain.Dynamic`, `domain.IsDynamic`), not an implicit $\mathbb{R}$; `Domain.Complexes` is the same
carrier chosen *explicitly*. A scope can set a default for its scalars, or forbid dynamic variables:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#Dynamic)]

The by-name variables `Expression.Variable("x")` are shared by all formulas and therefore always dynamic: they take
no domain and no guards (`InvalidOperationException`); use a `SymbolScope` for those.

## Conditions are data

Relational operators on expressions build a `Condition`, a tree the solver can analyse, not a C# `bool`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#Conditions)]

`==` keeps its meaning of structural equality, so equations and inequations are `EqualTo` and `NotEqualTo`;
combine with `&`, `|`, `!` (or `&&`, `||`, see below). `Simplify()` decides a condition where the known ranges
prove it (`True`/`False`) and otherwise normalises it (`1/y > 0` becomes `y > 0`, `2y + 1 > 5` becomes `y > 2`).

### Closed conditions are C# conditions

A condition without free symbols has a truth value, so it works in `if`, `?:`, `&&` and `||`. It is decided exactly where
possible (exact for rationals and surds such as $\sqrt2\cdot\sqrt2 = 2$ through `Real`; other irrational values by
rigorous enclosures, then by evaluation with a safety margin; equality of transcendental values only when `Simplify`
proves the difference zero), and never wrongly. A condition with free symbols is
neither true nor false (`Decide()` returns `null`), and so is one that cannot be decided: a transcendental difference
too small to separate within 2000 digits (e.g. $e^{10^{-3000}} - 1 > 0$) that is not provably zero, or an undefined value such as $1/0$. Then `if (c)` and `if (!c)` both take the else branch.
`&&` and `||` keep building conditions when the left operand is not decided. There is deliberately no implicit conversion
to `bool` (it would make `Console.WriteLine(Pi < 4)` print `True`), and `==` stays structural equality; the equation is
`a.EqualTo(b)`.

Solving has short forms as well: `f.Solve(x)` solves $f = 0$, `f.Solve(x, rhs)` solves $f = \mathit{rhs}$, and
`condition.Solve(x)` returns the solution set of an inequality (or of an equation, as points) as intervals with the
worked steps. `f.Limit(x, a)` (namespace `AxiomSharp.Calculus`) is the short form of `Limits.Limit`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#ClosedConditions)]

## Definition domain and range

`DefinitionConditions()` derives where an expression is defined from its parts: denominators $\ne 0$, even roots
$\ge 0$, logarithms $> 0$, $\arcsin$ in $[-1, 1]$. Conditions the known ranges already guarantee are left out. The range is
computed by interval arithmetic with exact endpoints and is a proven *superset* (it ignores dependencies, so
$x - x$ gets the range of two independent copies); `null` means "not known to be real".

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#DefinitionRange)]

## Guards: knowledge beyond types

A **guard** is a condition with a reason and a strength, attached to a symbol (or to a [problem](#word-problems)):

| Strength | Effect |
|---|---|
| `Require` (default) | part of the model: solutions violating it are discarded, `Is(..)` outside it fails |
| `Assume` | used for simplification and solving; results record that they depend on it |
| `Expect` | plausibility only: a violation is a warning in the steps and in `SolutionResult.Warnings` |

Guards may restrict a symbol to a set (`n <= 6`) and are then part of its `EffectiveDomain`; a guard relating several
symbols (`x < y`) is kept and substituted into the solutions as a condition. **Sensible defaults** come from the
meaning of the symbol: `scope.Count` is in $\mathbb{N}$, `scope.Length` is real with the guard "lengths are
non-negative", `scope.Probability` lies in $[0, 1]$. Defaults are visible (`x.Guards`, `IsDefault`) and always
overridable (`allowNegative: true`, `WithoutGuard(reason)`, `WithoutDefaultGuards()`):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#Guards)]

## Assumptions in a block

`using (Assumptions.That(condition)) { ... }` narrows what is known for the duration of the block without touching the
symbol. Blocks nest and are per logical thread. While one is active `Simplify()` bypasses its cache.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#Assumptions)]

## Consequences for solving

`EquationSolver.Solve(equation, x)` with the **variable object** (the string overload resolves the symbol by name when
it is unique in the equation) now

* **discards** solutions outside the domain or violating a `Require`/`Assume` guard (`x² = 4`, $x > 0$: only 2; for
  $x \in \mathbb{N}$ `2x = 3` has no solution), listing them in `Discarded` with the reason and in the steps;
* states **requirements** the solutions need (`Requirements`): denominators that must not vanish, arguments of roots
  and logarithms (only when the variable is real), and the variable's own bounds expressed in the other symbols.
  Conditions the known ranges prove are dropped; weaker ones implied by stronger ones are pruned;
* warns for `Expect` guards (`Warnings`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#SolveDomain)]

For a dynamic unknown nothing about roots is assumed: `x² = a` needs nothing, for real $x$ it requires $a \ge 0$.
`InequalitySolver.Solve(.., x)` with a variable object intersects the result with the real intervals of the domain.

## Consequences for simplification

Where the premise is proven by the known ranges, `Simplify()` applies rules that are unsound in general:
$\sqrt{x^2} = x$ for $x \ge 0$, $-x$ for $x \le 0$, $|x|$ for real $x$ (and stays for a dynamic $x$);
$|a| = a$ for $a \ge 0$; $\ln e^a = a$ for real $a$; $e^{k\ln a} = a^k$, $\ln a^k = k\ln a$ (real $k$) and $(a^u)^v = a^{uv}$ (real $u$) for
$a > 0$. Factors of known sign leave roots and absolute values: $\sqrt{4x^2y} = 2x\sqrt y$ and $|x\,y| = x\,|y|$ for $x \ge 0$ and any $y$.
The steps name the assumption ("rule: assumption"). `Assumptions.Refine(f)` applies only these rules and leaves the form of `f` otherwise unchanged.

## Consequences for integrals and limits

* **Antiderivatives** lose their absolute values: $\int \frac{dx}{x} = \ln x$ for $x > 0$ and $\ln(-x)$ for $x < 0$. $\int x^p\,dx = \frac{x^{p+1}}{p+1}$
  is used if $p \ne -1$ follows from the domain of $p$.
* **Limits** stay in the domain of the variable. For $x > 0$ the point $0$ is approached from the right only; a point that cannot be approached has no limit.
  Integer variables are treated like real ones.
* **Further letters** in a limit are allowed. If their signs matter and are unknown, a `NotSupportedException` names the expression whose sign is needed.
* **Scale factors** of a `CoordinateSystem` use the domains of the coordinates; coordinates without a domain follow the usual convention
  ($r > 0$, $0 < \theta < \pi$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#AssumptionsInCalculus)]

## Word problems

`Problem` collects equations, the unknown and guards (with reasons) and returns the solutions together with the guards
that were used and a worked solution:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/DomainExamples.cs#Problem)]

`Find(x, y)` names several unknowns; the choice of the method and the result are described in
[Solving problems](solving.md). Guards given to the problem (`.Require(cond, reason)`, `.Assume`, `.Expect`) apply to that problem only; guards on a
symbol apply everywhere.

## Limitations

See [Core](../modules/core.md#limitations-and-known-issues): domain checks cover bindings by symbol (not by name),
integer and rational domains are not expressed in symbolic requirements or inequality solutions, `Problem` solves one
unknown, and ranges are interval-arithmetic supersets. Each limitation has a pinning test.
