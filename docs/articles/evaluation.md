# Evaluation, Variables and Worked Solutions

Every expression in AxiomSharp can be evaluated in three ways – by name, by position, or step by step –
and every algorithm can report the steps it takes. This page shows the API; the
[conventions for modules](extending.md) describe how the modules implement it.

## Binding variables

A variable is bound to a value with a `Binding`. There is no need to build a dictionary:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Bindings)]

* `x.Is(value)` binds a symbolic variable (exactly its symbol, see [Symbols](symbols.md)), created with
  `Expression.Variable` / `Expression.Variables` or `SymbolScope`.
* `("name", value)` tuples work for `Rational`, `int`, `long`, `BigInteger`, `decimal` (exact) and `double`.
* `nameof(x)` gives the name of a C# variable without repeating it as a string literal.

`Var.Of(value)` goes one step further: it reads the name from the C# argument expression (via
`[CallerArgumentExpression]`), so a C# variable or parameter named like the symbolic variable binds it
directly:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#NameOf)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#NameOfHelper)]

`Var.Of(p.Speed)` binds `"Speed"`; anything that is not a variable or member access (`Var.Of(2 + 3)`) is
rejected – use `Var.Named(name, value)` instead.

## Evaluation context and accuracy

Rational results are always **exact**. Irrational results – roots that are not perfect powers, $\pi$, $e^x$,
$\sin x$, $\ln x$ – are approximated with an absolute error below $10^{-d}$, where $d$ is the number of
decimal digits of the `EvaluationContext` (default 30). The approximation is computed with arbitrary-precision
integer arithmetic, not with `double`, so any accuracy can be requested:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Context)]

| Function | Exact when | Otherwise |
|---|---|---|
| $\sqrt[k]{x}$, $x^{p/q}$ | numerator and denominator are perfect $k$-th ($q$-th) powers | Newton iteration |
| $e^x$, $\ln x$, $\log_b x$ | $x = 0$ / $x = 1$ / $x = b^n$ | Taylor / $\operatorname{artanh}$ series |
| $\sin, \cos, \tan$ | $x = 0$ | reduction modulo $2\pi$, Taylor series |
| $\arcsin, \arccos, \arctan$ | $x = 0$ (and $\arccos 1 = 0$) | argument halving, Taylor series |
| $\pi$, $e$ | – | Machin's formula, $e = \exp(1)$ |
| $\lvert x \rvert$, $\operatorname{sign}$, $\lfloor x \rfloor$, $\lceil x \rceil$ | always | – |

The context is also an `IReadOnlyDictionary<string, Rational>`, so it can be passed wherever a dictionary of
values is expected. Further functions can be added per context (`WithFunction`) or globally
(`FunctionRegistry.Register`, for functions of several arguments with their number: `Register(name, 2, function)`); modules
register their special functions there, and a function you registered under the same name stays.

## Compiled functions

`Compile` turns an expression into a function of its variables in a fixed order. Calls are positional and
avoid all name lookups. A subexpression that occurs several times (common in derivatives) is evaluated once per call,
unless the expression calls a function added by the caller. This form computes with exact fractions; where rounded
`double`, `float` or `Half` results are enough, `Compile<T>` is much faster (see [Compiled functions](compiled-functions.md)):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Compile)]

## Substitution and LaTeX

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Substitute)]

## Worked solutions

`EvaluateStepwise` substitutes the variables and then carries out one operation per step, innermost first:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Stepwise)]

The value of each step is computed from the part of the formula it stands for, so the last one is the value of `Evaluate`,
with its guaranteed accuracy. Values shown between are rounded (`IsApproximate`).

The steps render as plain text (`ToString()`), Markdown (`ToMarkdown()`), a LaTeX `aligned` block (`ToLatex()`), a numbered list in Typst
(`ToTypst()`) or an aligned MathML table (`ToMathMl()`).

Algorithms throughout the library – solvers, differentiation and integration, numerical methods,
statistics, optimization – report their intermediate results the same way. Wrap any call in
`Steps.Capture` to receive the result together with its derivation:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Capture)]

Recording is scoped to the current asynchronous flow, so parallel computations do not mix their steps, and
it costs nothing when no capture is active.
