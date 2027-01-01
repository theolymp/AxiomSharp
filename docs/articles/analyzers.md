# Analyzers: misuse is a diagnostic, not a surprise

The `AxiomSharp` meta-package ships the Roslyn analyzer package `AxiomSharp.Analyzers` (in the package under
`analyzers/dotnet/cs`). Referencing `AxiomSharp` is enough; the checks run in the IDE and in `dotnet build`. They
catch the mistakes that compile but compute something other than the mathematics: integer division before an exact
conversion, a condition with free variables, structural `==` on expressions.

| ID | Severity | Finding | Code fix |
|---|---|---|---|
| AXS0001 | warning | condition with free variables is never true | none (bind or solve) |
| AXS0002 | warning | integer division converted to `Rational`, `ComplexOf<Rational>` or `Expression` | `(Rational)1 / 2` |
| AXS0003 | info | `double` literal converted to `Rational`/`ComplexOf<Rational>` loses exactness | `0.1m` |
| AXS0004 | retired | (`default(Rational)` is zero now) | |
| AXS0005 | info | `==` on expressions is structural equality | `a.EqualTo(b)` |
| AXS0007 | info | known function named by a string | member of `Fn` |
| AXS0006 | warning | `var x = Var.New()` cannot take its name: interceptors are off | enable them, or `Var.New("x")` |

The repository itself is built with these analyzers (`Directory.Build.targets`), so every project in it is checked
the same way as a consumer of the package.

Severities follow the usual `.editorconfig` mechanism, for example
`dotnet_diagnostic.AXS0003.severity = none`.

## AXS0001: condition with free variables

`if`, `?:` and `while` on a `Condition`, `Inequality` or `BooleanExpression` use `operator true`, which holds only
for a *closed* formula that is provably true. A formula that contains a symbol is neither true nor false and silently
takes the else branch:

For example `if (x > 1)` with `var x = Expression.Variable("x")` never executes. Ask `(x > 1).Decide()` (a `bool?`),
bind the symbol first (`(x > 1).Substitute("x", 2)`) or solve the formula instead.

The analyzer reports a condition when the operation tree contains a variable that comes from `Expression.Variable`,
`SymbolScope.Variable`, `new VariableExpression(...)`, `BooleanExpression.Variable` or a parameter, field or local of
type `VariableExpression`/`BooleanVariable`. It follows locals through their initialiser (`var c = x < 3; if (c)`),
and it does **not** report when a binding call (`Substitute`, `Evaluate`, `Bind`, `With`, `At`, `Is`, `Decide`,
`Solve`) sits in the expression. A parameter typed just `Expression` or `Condition` is unknown and never reported.

## AXS0002: integer division before the conversion

`Rational r = 1 / 2;` is `0`: the compiler divides the integers first. The analyzer reports an integer division
(`int`, `long`, ...) that is converted to `Rational`, `ComplexOf<Rational>` or `Expression`, unless it divides evenly and
constant (`6 / 3`). The fix converts the left operand: `(Rational)1 / 2`, `(Expression)a / b`.
Conversion to `Integer` is not reported: `Integer i = 7 / 2` is the integer quotient and usually intended.

## AXS0003: floating-point literals

`Rational r = 0.1;` converts the *binary* double nearest to 0.1 and approximates it with a tolerance of $10^{-15}$.
The analyzer informs about literals that are not short binary fractions (`0.5`, `0.25`, `3.0` are exact and not
reported). The fix is the decimal literal `0.1m`, which converts exactly; `Rational.Parse("0.1")` and
`1.Over(10)` are equivalent.

## AXS0004: retired

Earlier versions warned about `default(Rational)`, which had denominator 0. It is the number zero now (see
[Core](../modules/core.md)), so the rule was removed. The id is not reused.

## AXS0005: `==` on expressions

`x == 2` on `Expression` is the structural equality of the record and yields a `bool`; `x + 1 == 1 + x` is `false`.
When the code is an `if`, `while` or `?:` condition the analyzer points to the equation `x.EqualTo(2)`; the fix
rewrites `a == b` to `a.EqualTo(b)` and `a != b` to `!a.EqualTo(b)` (a literal left operand is moved to the right).
Comparisons with `null` are not reported.

## AXS0006: variable name cannot be captured

Reported by the source generator (not by the analyzer) for each `var x = Var.New()` or `var x = scope.Variable()`
when the project does not enable interceptors for the namespace `AxiomSharp.Generated`. The AxiomSharp package sets
this in its build props; a project that clears `InterceptorsNamespaces` or references the generator directly adds

```xml
<InterceptorsNamespaces>$(InterceptorsNamespaces);AxiomSharp.Generated</InterceptorsNamespaces>
```

or passes the name explicitly (`Var.New("x")`). Without the fix the variable is unnamed (`#n`).

## For contributors

Source: `src/AxiomSharp.Analyzers` (`netstandard2.0`, required by Roslyn), tests in `tests/AxiomSharp.Analyzers.Tests`
(`Microsoft.CodeAnalysis.Testing`; each test compiles a snippet against the real AxiomSharp assemblies and marks the
expected diagnostic with `{|AXS0002:1 / 2|}`). The checks register on operation kinds only after a cheap type test, so
code that does not use AxiomSharp types costs nearly nothing. The solution itself does not reference the analyzer,
so its own code (for example uninitialised `Rational` arrays in numerical kernels) does not trigger diagnostics.

## AXS0007: function named by a string

`new FunctionExpression("tanh", x)` and `Expression.Function("tanh", x)` with the canonical name of a known function
are reported; the fix writes `Fn.Tanh(x)`, which builds the same node. Only literal names are reported. Other spellings
(`arctan`), `sqrt` (`Fn.Sqrt` builds a power) and your own function names are not.

## The mark naming the library

The source generator of the `AxiomSharp` package writes one line into every assembly it compiles:

```csharp
[assembly: System.Reflection.AssemblyMetadata("UsesLibrary", "AxiomSharp")]
```

* **What:** the name of the library, and nothing else. No data about you, your machine or your project.
* **Why:** so that use of the library can be recognised under its [licence](https://github.com/theolymp/AxiomSharp#license).
* **Nothing is sent:** it is a constant attribute in your own assembly; there is no network access, at build time or at run time.

It is written once per assembly, adds no warnings, and is left out where the assembly already declares it and in the library's
own assemblies. A project that references single module packages only, without the generator, gets no mark.
