# Conventions for Modules

These rules keep the modules consistent. They apply to new code and to every change of existing code.

## 1. Expressions in, expressions out

Every operation that takes a mathematical function accepts an `Expression` plus the variable(s) it
depends on, in addition to any delegate-based overload:

```csharp
// delegate overload (existing)
public static RootResult Newton(Func<Rational, Rational> f, Func<Rational, Rational> df, Rational x0, ...);

// expression overload (required): derivative computed symbolically where possible
public static RootResult Newton(Expression f, Expression variable, Rational x0, EvaluationContext? context = null, ...);
```

* Evaluate inside loops through `expression.Compile(variable)` (positional, no dictionary lookups), not
  through `Evaluate(dictionary)`.
* A function registered with `FunctionRegistry.Register` should get a floating-point version with
  `FunctionRegistry.RegisterNumeric<T>` for `double`, `float` and `Half` where one makes sense, so that `Compile<T>` accepts it
  (see [Compiled functions](compiled-functions.md)).
* Accept an optional `EvaluationContext? context = null` wherever values, accuracy or user functions matter;
  use `context ?? EvaluationContext.Empty`. Never invent a separate "settings" object for accuracy.
* Return symbolic results as `Expression` where the mathematics is symbolic (derivatives, antiderivatives,
  series, solutions of equations), and exact `Rational` where it is numeric.

## 2. Exact first

* Use `Rational` and `RationalMath` (roots, powers, exp/ln, trigonometry, $\pi$, $e$) instead of
  `double` and `Math`. `RationalMath` is exact whenever the result is rational and otherwise accurate to
  `context.Digits` decimal digits.
  Use `Array.Fill(a, Rational.Zero)` or a collection expression.
* Use `double` only where the method is inherently floating-point (e.g. Monte-Carlo, plotting) and say so in
  the XML documentation.

## 3. Report the steps

Every non-trivial algorithm reports what it does through `Steps`. Reporting is free when no capture is
active; guard only expensive descriptions with `Steps.IsRecording`:

```csharp
Steps.Add("Apply the quotient rule", result, rule: "quotient rule");
Steps.AddFormula("Sample mean", @"\bar x = \frac{1}{n}\sum_{i=1}^{n} x_i");
Steps.AddValue("Sample mean", @"\bar x", mean);
using (Steps.Section($"Iteration {k}")) { ... }
using (Steps.Suppress()) { ... }   // helpers whose inner steps would only clutter the derivation
```

* One step per mathematically meaningful action: rule applied, value computed, iteration finished,
  pivot chosen, test decision taken. Name the rule or formula in plain words.
* Formulas in steps are LaTeX (`Expression.ToLatex()`, `LatexFormatter.Format(Rational)`).
* Offer factories for new kinds of expressions on `Expression` too, as a static extension (`extension(Expression) { public static ... }`, see
  `ExpressionSets`), so that users find everything in one place.
* Write functions in samples and tests as `Fn.Sin(x) * Fn.Exp(x)` (short form of `Expression.Sin(x) * Expression.Exp(x)`);
  the natural logarithm is `Fn.Ln(x)`, function name `ln`. Match on `"ln"` (and the legacy alias `"log"`) in new rules.
* Iterative methods: one `Steps.Section` per iteration with the iterate and the stopping criterion.
* Algorithms that record their own steps wrap internal helper calls (for example `PolyMath.Gcd` inside the Risch
  integrator) in `Steps.Suppress()`; recording resumes when the scope is disposed.

**Readable results.** A result prints what a user would write, never a type name. A record generates its text from its
members, and a list or dictionary there would print as `` ImmutableArray`1[...] ``. Declare such a record `partial` (and the
types around it): the source generator then prints the entries, the first eight of a long list with the count, and
dictionaries and sets sorted by their text, so that the output does not depend on string hashes. Write a `ToString` of its
own where a formula says more. `RecordTextTests` fails for a public record that still prints a type name.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RecordTextExamples.cs#RecordText)]

## 4. Variables without dictionaries

Public APIs that need variable values accept `params ReadOnlySpan<Binding>` or an `EvaluationContext`,
not only `IReadOnlyDictionary<string, Rational>`. Users write `x.Is(2)`, `("x", 2)` or `Var.Of(x)`.

## 5. Documentation

* Explain the mathematics completely on the module page: definitions, the formulas used, conditions
  (domain, convergence), and a worked example. The documentation must be self-contained – do not cite
  or refer to external books, and do not copy text from them.
* Formulas in LaTeX (validated by `node tools/docs/check-latex.mjs`), samples only from
  `tests/AxiomSharp.Docs.Tests` (see [Writing Documentation](writing-docs.md)).
* Every known limitation is listed under *Limitations and known issues* together with the test that
  documents it. When it is fixed, remove it from the list and turn the test into a normal assertion.

## 6. Documentation follows the code, always

Documentation must match the code at every commit. A change to behaviour or API updates, in the same commit, the
module page, the samples in `tests/AxiomSharp.Docs.Tests`, the XML documentation and `docs/articles/scope.md`.
Renaming or removing an API includes searching the docs for the old name.

The *Limitations and known issues* list of each module page is the backlog for improvements and is kept current in
the same way: a change adds the limits it introduces (with a pinning test), removes the ones it fixes and rewrites
partial fixes to the exact remaining limit.

Misuse that compiles but computes something else (integer division before `Rational`, free
variables in an `if`) is covered by the shipped analyzers, see [Analyzers](analyzers.md). A new pitfall in the API
belongs there as a new `AXSnnnn` diagnostic with a test.

## 7. Tests

* Assert exact values (`Rational`) or, for approximations, the guaranteed error bound
  (`Rational.Abs(actual - expected) < tolerance`).
* Reference values come from first principles or a second independent computation, never from the
  implementation under test.

`DoubleApiGuardTests` (integration tests) reflects over all libraries: a public method that takes or returns `double`, `float`
or `Complex` needs an exact sibling of the same name (or name plus `Exact`), or a line with a reason in
`tests/AxiomSharp.IntegrationTests/DoubleApiAllowlist.txt`.

Static fields of two types must not need each other, not even through a mere method call: in the browser a type is
initialised at its first call, and one of the two then sees `null`. `StaticInitializationTests` looks for such circles.

## 8. Proofs for primitive kernels

A new or changed kernel that works on primitive integers only (overflow tiers, bit tricks, residues, encodings)
gets a specification in `tools/prove`, next to its unit tests. `tools/prove.sh` checks the specifications with
[DotNetProve](https://github.com/OnurGumus/DotNetProve) on the .NET 10 SDK. The continuous integration fails
if a proof does. The shipped packages do not depend on the tool.

* A specification states the property independently of the implementation, not by repeating its expression.
* Private methods are listed in `tools/prove/Specs.csproj`; `extract.sh` copies them from the source file before
  each build, so the proof covers the current code.
* Add each new check to `tools/prove/expected.txt`. A check that disappears or becomes conditional fails the run.
* Compare an optimised kernel with a plain version of it where possible (`Reference.cs`).
* Never narrow an assumption only to remove a counterexample.
* State bounds openly: a proof for operands below 16 says nothing about larger ones.
* Generic number types, `BigInteger`, expression trees and floating-point algorithms are out of reach. Keep testing
  them with unit tests.

