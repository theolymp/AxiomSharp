# One polynomial type

Univariate polynomials are a single type, `Polynomial<T>` in `AxiomSharp.Core.Algebra`, used by Core, Calculus,
AlgebraicStructures, the Risch integrator and the linear-algebra code (characteristic polynomials). It is dense,
immutable, trimmed, lowest degree first, and carries its coefficient domain as a value:

* `Domain` is an `ICoefficientRing<T>` (see [Generic numerics](generic-numerics.md)). Equality and the zero test go
  through the domain, so elements without structural equality, such as the fields of a Risch tower, work as coefficients.
* The same type serves $\mathbb{Q}$ (`Polynomial.Of(1, -3, 2)`), `double` (`Polynomial.Approx`), a field element type
  (`Polynomial.Of<GF<P7>>(...)`), number fields and any runtime ring (`Polynomial.Over(domain, ...)`).
* The polynomial does not know a variable name. Formatting takes one (`ToLatex("t")`); `PolynomialRing<T>` keeps one for
  display.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AlgebraExamples.cs#PolynomialRingOverQ)]

## Algorithms

The algorithms are packages in `PolyMath` over the domain: multiplication with a Karatsuba threshold, power and
composition, monic gcd with $\gcd(0,0)=0$, extended gcd, the Diophantine equation $sa + tb = c$, the subresultant
resultant, power modulo a polynomial and Yun's square-free decomposition. Kernels run on spans with a struct
domain, so static witnesses stay specialised by the JIT. When a worked solution is being recorded (`Steps.Capture`) the
packages report their Euclidean remainders and gcds; callers that report their own derivation wrap them in
`Steps.Suppress()`.

Members specific to $\mathbb{Q}$ (`RationalRoots`, `Integral`, `SquarefreeFactorization`, conversion from an
`Expression`) are extension members on `Polynomial<Rational>`. `PolynomialRing<T>` of AlgebraicStructures is the structure
$R[x]$ (generator, `FromRoots`, characteristic) and the factorisation over finite fields and number fields; it does not own
the arithmetic. A factorisation is a `Factored<Polynomial<T>, T>` (unit = leading coefficient, factors with multiplicities).

## Semantics worth knowing

| Point | Behaviour |
|---|---|
| Equality | coefficient-wise through `Domain.AreEqual`; the domains must be the same instance or equal |
| `Gcd` | monic; $\gcd(0,0)=0$ |
| Division | `/` and `%` need a unit leading coefficient (otherwise `ArgumentException`); pseudo-division is a separate call |
| Negative index, negative power | index gives $0$, power throws |

Multivariate polynomials, `MultivariatePolynomial<R>`, follow the same pattern over any coefficient ring and an ordered
variable list:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#MultivariateOverAnyRing)]

## Limitations

* Characteristic-$p$ square-free decomposition needs the $p$-th root step and is handled in the finite-field package, not
  in `PolyMath`.
* Division by a non-unit leading coefficient throws instead of returning a pseudo-quotient.

See also: [AlgebraicStructures](../modules/algebraic-structures.md#polynomial-rings), [Core](../modules/core.md).
