# Expressions over a coefficient domain

`Expression` is the untyped symbolic tree whose constants are rational numbers. `Expression<R>` is a typed view of the
same tree whose constants lie in a coefficient domain $R$: a finite field, the integers, the Gaussian rationals, or any
type with an `ICoefficientRing<R>` (see [Generic numerics](generic-numerics.md)). Arithmetic folds constants with the
domain's own rules, so in $\mathrm{GF}(7)$ the sum $3 + 5$ is $1$ and $7x$ is $0$.

## How it works

* **One tree, one extra leaf.** A constant of the domain is a `ScalarExpression<R>` leaf holding the value and its domain.
  Rational constants of $\mathbb{Q}$ stay ordinary `ConstantExpression` nodes, so a `ScalarExpression<Rational>` is never
  built, and no existing node type, visitor or pattern match changes.
* **A typed wrapper.** `Expression<R>` is a record struct of the tree and the domain. Its operators `+ - * /` accept
  `Expression<R>`, `R` and `int`; integers are embedded as $n \cdot 1$ in the domain. `Pow`, `ToString` and `ToLatex` work
  as on `Expression`.
* **Folding in the shared simplifier.** `Expression.Simplify` folds adjacent scalar leaves of the same domain with the
  domain's addition and multiplication and recognises the domain's $0$ and $1$. Leaves of different domains never fold,
  and trees without scalar leaves are untouched.
* **Evaluation into $R$.** `Expression<R>.Evaluate` and `Substitute` fold with the domain; functions are available only
  through an `IFunctionDomain<R>` that knows them (with the chain rule for $\sin$, $\cos$, $\exp$, $\ln$), otherwise
  `NotSupportedException`.
* **Bridges.** `ToExpressionOver` and `ToPolynomial(variable | ring)` convert between polynomials over $R$ and
  `Expression<R>`; `Differentiate` applies the polynomial and rational rules, with scalar leaves differentiating to $0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#ExpressionOverAField)]

## Why a view and not a generic node hierarchy

A hierarchy `Expression<R>` with its own `AddExpression<R>`, `MultiplyExpression<R>` and so on would duplicate every node,
visitor and rule for each domain, and the existing code over $\mathbb{Q}$ could not move to it gradually. A typed view over
the shared tree keeps every algorithm, rule and visitor that already exists, gives the same user-facing type (operators,
simplification, evaluation into $R$), and costs one leaf type and one wrapper.

## Limitations

* Integration and the rule-based simplifier remain over $\mathbb{Q}$; `Differentiate` covers polynomial and rational
  expressions and the functions of an `IFunctionDomain<R>`.
* Rational constants other than integers are lifted into a domain only when it can embed them; otherwise they stay
  unfolded next to the scalar leaves.
* `Expression<R>` does not replace `Expression` in public signatures.

See also: [Core](../modules/core.md), [Polynomials](polynomials.md).
