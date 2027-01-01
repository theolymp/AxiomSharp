# Symbols: names, identity and kinds

A variable in AxiomSharp is a reference to a **symbol** (`Symbol`). The symbol carries a structured name, a
declared *kind* (scalar, vector, matrix, ...) and, optionally, a [domain and guards](domains.md). This page explains how symbols are
created, why two variables called `x` can be different, and how formulas render and bind them.

## Variables know their name

`var x = Var.New();` creates a fresh variable and names it after the C# variable it is assigned to, so a name is
never typed twice. `SymbolScope` is the factory that adds a default domain and keeps the list of what it created:
`var t = scope.Variable();`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#Names)]

* The name comes from the AxiomSharp **source generator**: at compile time it replaces each `Var.New()` /
  `scope.Variable()` / `scope.Indexed()` call that initializes a declaration (`var x = …`, a field or property initializer, or `x = …`)
  by a call of the explicit-name overload with `"x"` (a C# interceptor). The package switches the interceptors on
  (`InterceptorsNamespaces` gets `AxiomSharp.Generated`); if they are off, analyzer AXS0006 reports each such call.
  Anywhere else (`list.Add(Var.New())`) the variable stays unnamed.
* Without the generator, `scope.Variable(out var x)` and `scope.Variables(out var a, out var b)` (up to four) read
  the names `x`, `a`, `b` through `[CallerArgumentExpression]`.
* `Var.New("v_0")` and `scope.Variable("v_0")` take an explicit name, which is parsed into a structured symbol (below).
* A symbol may have no name (`scope.Unnamed()`); it prints as `#n`.
* `scope.Scalar(out var s)`, `scope.Vector(3, out var v)` and `scope.Matrix(2, 3, out var M)` declare the kind.

## Identity is the symbol, never the name

Two symbols with the same name are different symbols: `x` in one context and `x` in a nested one must not be
confused. Equality of `VariableExpression` is therefore the identity of its symbol. Formulas render the clash
visibly (first `x` plain, further ones `x_(2)`, in LaTeX `x_{(2)}`):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#Identity)]

The name-based conveniences stay and **resolve against the symbols of the expression**:

| Call | Meaning |
|---|---|
| `f.Evaluate(x.Is(2))` | binds exactly the symbol `x` |
| `f.Evaluate(("x", 2))` | binds every symbol named `x` in `f` |
| `f.Differentiate(x)`, `f.Integrate(x)`, `f.Solve(x)`, `f.Limit(x, a)` | exactly that symbol (also with homonyms in `f`); the others are parameters |
| `f.Differentiate("x")`, `f.Substitute("x", e)` | the symbol named `x`; `AmbiguousSymbolException` if two symbols of `f` share the name |
| `f.SymbolNamed("x")`, `f.GetSymbols()` | look up / list the symbols of an expression |

### Shared symbols for formulas written by name

There is always a scope: outside a local one it is the process-wide root `SymbolScope.Global` (created on first use).
It holds the **shared symbols**: `Expression.Variable("x")`, `Expression.Variables("x", "y")` and
`new VariableExpression("x")` are the low-level, unscoped way to name a variable and always return the shared symbol of
that name, inside a local scope too: the same object for the same name, so independently written formulas agree on
`x`. `Var.Get("x")` is the scoped lookup: the `x` of the current scope (next section), or the shared one outside any.
Use `Var.New()` when you need distinct symbols. The root records only these by-name variables; a `Var.New()`
outside a local scope is not kept anywhere, so the root does not grow with every fresh variable.
All three are typed `VariableExpression`, so they fit every typed overload below. A local that should later hold any
formula is declared as `Expression` (`Expression f = x; f += 1;`), because `var f = x;` infers `VariableExpression`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#Shared)]

### Equal names in algorithms

A solver or a transform keeps symbols of the same name apart as well. The symbol that was passed is the unknown, every other one is a
parameter and keeps its domain and guards:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#EqualNames)]

Own algorithms that identify variables by name get the same behaviour from `SymbolIsolation.Distinct`: it runs them with one symbol per
name and translates the result back.

Methods that take a variable by name (Fourier series, the first-order solvers, vector fields and their potential) mean the variable
of that name in the expressions they are given, and their results contain it. Binding a value with `x.Is(...)` picks the variable
itself, also where another one has the same name.

Some analyses keep their letters as strings, so they cannot tell two variables of one name apart: multivariable functions, vector
fields and Hessian matrices, circuit and parametric transfer functions, parametric linear systems and ranks, the letters of Routh and
Lyapunov conditions and the recurrences of creative telescoping. They throw an `ArgumentException` that names the variable instead of
merging the two; rename one of them. A `MultivariatePolynomialRing` over typed variables accepts only those symbols, and a compile
parameter given as a string means the only variable of that name (or the shared one). A ring built
from names takes the symbols of a ring over typed variables that it is combined with, in either order of the operands.

Limitations: `Simplify` does not cancel a common factor in a quotient that contains two variables of one name.

## Scopes: declare, reuse, shadow

`using var scope = SymbolScope.Begin(Domain.Reals);` makes a local scope **ambient** for the rest of the block,
including the async calls it starts (`AsyncLocal`); `SymbolScope.Current` is that scope, or `SymbolScope.Global`
outside any. Inside it every variable belongs to the scope:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#Scopes)]

* `Var.New()` registers with the scope and takes its default domain.
* `Var.Get("x")` is the `x` of the scope: found in this scope or an enclosing one, otherwise declared.
  `Expression.Variable("x")` stays the shared symbol and is not the scope's `x`.
* A name passed to an algorithm (`f.Integrate("x")`, `f.Differentiate("x")`) is resolved against the formula: it
  means the `x` that occurs in `f`, whichever scope it comes from.
* A scope works like a dictionary: `scope.Variable("x")` **declares** and throws `ArgumentException` if the scope already
  has an `x`; `scope.GetOrAdd("x")` **reuses**; `scope.TryGet("x", out var x)` and `scope.Find("x")` only look up.
  Generated declarations (`var t = scope.Variable();`) may run repeatedly in a loop and never throw.
* A nested scope may declare a name again. The inner variable **shadows** the outer one for lookups by name, and a
  formula with both renders them apart ($x + x_{(2)}$).
* Name-based algorithms (`Differentiate`, `Integrate`, …) run outside the ambient scope on temporarily renamed
  symbols, so their results refer to the scope's own variables.

A local scope does not see the by-name variables of `SymbolScope.Global`, so what other code of the process asked for
by name never leaks into it. A scope created with `new SymbolScope()` is not ambient; it is only a factory with a
default domain.

## Structured names, LaTeX, Typst and MathML

A name is parsed into base, subscripts, superscripts, accent and style. The syntax is `alpha_1`, `x_{i,j}`,
`T_max`, `v'`, `E^*`, `x^(k)`; a trailing number (`x1`) is a subscript; Greek names (`alpha`, `Omega`, `ω`) become
Greek letters. `ToLatex()`, `ToTypst()` and `ToMathMl()` of an expression and `Symbol.ToLatex()` / `Symbol.ToTypst()` /
`Symbol.ToMathMl()` use the structure:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#Structured)]

An explicit `latex:` / `mathMl:` display name replaces the generated one. `scope.Indexed("a")` creates a family
(`var a = scope.Indexed();` takes the name from the declaration, like `scope.Variable()`):
`a[1, 2]` is $a_{1,2}$, and the same indices give the same variable. Its members take the domain of the family
(`scope.Indexed("a", domain: Domain.Reals)`, else the scope's default). A symbolic index gives an `IndexedExpression`:
`a[i]` is $a_i$, `a[i + 1]` is $a_{i + 1}$, and substituting `i = 3` (or evaluating with `i.Is(3)`) turns it into the
member `a[3]` itself. Differentiating by a member gives the Kronecker delta: `a[i].Differentiate(a[3])` is
$\delta[i - 3]$ (1 for $i = 3$, else 0), and the chain rule carries it through ($\partial a_i^2 / \partial a_3 = 2 a_i\,\delta[i - 3]$).

## Variable lists

Every "with respect to these variables" parameter takes a `VariableList`, an ordered list of symbols (duplicates
rejected). One variable, `params`, a collection expression, a tuple and names all convert:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#VariableList)]

A collection expression of variables (`[x, y]`) and of names (`["x", "y"]`) are different overloads where both exist
(`EquationSolver.SolveSystem`, `PolynomialSystems.Solve`), so neither is ambiguous. `var (x, y) = Expression.Variables(...)`
gives `VariableExpression`s, which is what the lists want.

Single-variable parameters take the typed `VariableExpression` the same way, in every module (`Differentiate`,
`Integrate`, `Limit`, `Solve`, the numerical quadratures, the integral applications, complex analysis, polynomial
roots, inequalities, ...). The by-name overload stays as the plain-text short form and forwards to the same code:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#TypedVariables)]

## Kinds and their inference

A symbol has a **kind**: scalar, vector (dimension), matrix (rows, columns), function, set or proposition.
`KindInference.Infer` works like type inference over a formula (a constant is a scalar, `+` needs equal kinds, a
denominator and a function argument are scalars, matrix times vector is a vector). Every inferred kind carries its
reason; conflicts are reported with their place; what the formula leaves open is listed as ambiguous:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SymbolExamples.cs#Kinds)]

A symbol that occurs only in scalar contexts is defaulted to scalar and marked `KindOrigin.Defaulted` (never silent).

## Limitations

See [Core](../modules/core.md#limitations-and-known-issues): typed symbols that make misuse a compile error are a later stage. Domains, guards and
assumptions are described in [Domains, guards and assumptions](domains.md).
