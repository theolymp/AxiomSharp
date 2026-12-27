# Generic numerics and the number tower

The generic algorithms of AxiomSharp are written once, against the weakest algebraic structure they need, and work with
every type that has that structure: BCL types (`double`, `BigInteger`, `Complex`), the library's own exact types
(`Rational`, `Integer`, `Real`, `GF<P>`, `ComplexOf<T>`) and third-party types. This page explains how that is built and
why. The user-facing samples are in [Core](../modules/core.md#generic-algebra-witnesses-euclid-gfp) and
[LinearAlgebra](../modules/linear-algebra.md).

## Constrain on BCL interfaces

C# extension members can add methods and operators to an existing type, but they cannot make it implement an
interface. A constraint on an interface of our own would therefore lock out `double`, `Complex` and `BigInteger`.
Generic code constrains on the **.NET generic-math interfaces** only (`IAdditionOperators<T,T,T>`,
`IMultiplyOperators<T,T,T>`, `IAdditiveIdentity<T,T>`, `IDivisionOperators<T,T,T>`, `IBinaryInteger<T>`, ...), and
asks for exactly the operators it uses. A ring element is a type with $+$, $-$, $\cdot$, negation, $0$ and $1$; a field
element additionally has $/$. The library's own types implement the same interfaces, so they satisfy the same constraints.

## Witnesses carry the meaning

Operators do not say whether `/` is exact field division (`Rational`, `GF<P>`), rounded (`double`) or truncating
(`BigInteger`), whether equality is exact, what the characteristic is, or how to choose a pivot. That is the job of a
**witness**: a struct implementing a static-abstract interface *about* $T$ (`IRingOps<T>`, `IFieldOps<T>`,
`IEuclideanOps<T>`, `IOrderedOps<T>`). A witness works for BCL types because it is ours, not theirs. Default witnesses are
picked by overloads, so callers never name them; the explicit form is available for unusual semantics:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#FieldWitnessesByHand)]

An inexact witness says so (`ApproxField<double>.IsExact` is `false`); exact algorithms such as fraction-free elimination
are selected for exact fields, floating-point ones for the rest. At run time the same structure is seen as an
`ICoefficientRing<T>` (the view that `Polynomial<T>` and `Expression<R>` hold as their domain); `WitnessRing` and
`WitnessField` adapt a witness, and the runtime structures of AlgebraicStructures implement it directly.

## Constructors nest

Type constructors take a coefficient type and return a type that again has the structure its parameter supports:
`Rational<T>` (fractions), `ComplexOf<R>`, `Polynomial<R>`, `MultivariatePolynomial<R>`, `Matrix<R>`, `PowerSeries<R>`,
`Quantity<T>`, `Expression<R>` and `Factored<R, U>`. They nest freely, for example `Matrix<Polynomial<GF<P7>>>` or
`Polynomial<ComplexOf<Rational>>`. An operation exists exactly where the mathematics allows it: determinants need a ring,
inverses and the polynomial gcd need a field, and the compiler checks this through constrained extension members.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#GenericMatrixRingAndField)]

## Coercion up, retraction down

Embeddings that lose nothing are implicit: integers to `Rational` to `ComplexOf<Rational>` or `Expression`, a coefficient to
the constant polynomial. The way back is one explicit pattern everywhere, `TryRetract(out T)` and `Retract()` (which
throws `InvalidCastException`). The library never builds towers automatically; overload resolution and the implicit
operators decide.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#RetractionDownTheTower)]

## Exactness and speed

`Rational`, `Integer` and `Rational<T>` are exact; `Integer` grows on demand from a machine word to `BigInteger`.
`double` and `decimal` run through the same generic code with their approximate witnesses. The generic kernels are
written so that the JIT specialises them per witness (static abstract members, no boxing); a runtime domain costs one
interface call per operation. Kernels that dominate run time, such as polynomial multiplication, work on spans.

## Laws as tests

Every structure comes with a generic law suite (associativity, distributivity, identities, inverses, division with
remainder, round trips of conversions). A type that claims a structure runs the suite on generated values; inexact types
run it with a tolerance. A type added later, also by a third party, gets the checks with one line.

## Limitations

* A type without the BCL operator interfaces (for example `Complex` before .NET 11's `Complex<T>`) needs its own witness
  and its own extension block; a single block cannot serve both `double` and exact fields, because C# does not rank
  extension blocks by their constraints.
* `Expression` implements the operator interfaces and has the witness `ExpressionField`, but its zero test is
  simplification and therefore only as strong as the rewrite rules; `Expression<R>` or a typed domain decide zero exactly.
* Not every API is generic: the constants of an `Expression` are `Rational`s and many module APIs take `Rational`.

See also: [Polynomials](polynomials.md), [Expressions over a coefficient domain](expressions-over-rings.md),
[Architecture](architecture.md).
