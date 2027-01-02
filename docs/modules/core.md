# Core

`AxiomSharp.Core` is the foundation of the library: exact rational arithmetic (<xref:AxiomSharp.Core.NumberSystems.Rational>),
complex numbers with rational components, fixed-point decimals of three widths, an immutable expression tree with
evaluation, simplification and expansion, a rule/pattern engine, an equation-solver framework and a domain system.
Every other module depends on it. The mathematics covers positional number representation (fixed-point numbers), arithmetic with real and complex
numbers, and the algebra of equations (linear and quadratic equations and systems, polynomial equations of any degree).

> [!NOTE]
> Equation solving is exact for polynomials up to degree 4 and for every factor of degree $\le 4$ of a polynomial of any
> degree (factorisation over $\mathbb{Q}$); roots of irreducible factors of degree $\ge 5$ are exact `RootOf` values
> (generators of a number field) that evaluate to any accuracy. `Simplify()`
> collects like terms, and `sqrt`, `abs` and $\pi$ are evaluable. What is still approximate or missing is listed under
> [Limitations and known issues](#limitations-and-known-issues).

Variables are references to named, structured `Symbol`s whose identity is the object, not the name; see
[Symbols, names and kinds](../articles/symbols.md) (`SymbolScope`, `scope.Variable(out var x)`, `KindInference`).
Variables also carry a domain, guards and assumptions that the solver and `Simplify()` use, see
[Domains, guards and assumptions](../articles/domains.md) (`Domain`, `Condition`, `Guard`, `Assumptions`, `Problem`).
`AxiomSharp.Core.Domains.Domain` (the older rational-valued proof of concept) and `AxiomSharp.Core.Expressions.Domain`
share a name; add `using Domain = AxiomSharp.Core.Expressions.Domain;` when both namespaces are imported.

## Namespaces

```csharp
using AxiomSharp.Core.NumberSystems;   // Integer, Rational, Real, ComplexOf<T>, FixedPoint32/64/128
using AxiomSharp.Core.Algebra;         // field/Euclidean witnesses, Euclid (gcd), GF<P>
using AxiomSharp.Core.Expressions;     // Expression tree, visitors, domain-aware evaluation
using AxiomSharp.Core.Simplification;  // SimplificationEngine, rules
using AxiomSharp.Core.Solving;         // EquationSolver
using AxiomSharp.Core.Domains;         // Domain, IDomain<T>, intervals, products
using AxiomSharp.Core.Extensions;      // Sum/Average/Sqrt helpers for Rational
```

The exact complex numbers are `ComplexOf<Rational>`; the name `ComplexOf<T>` never clashes with `System.Numerics.Complex`,
so both namespaces can be imported together.

| Area | Types |
|---|---|
| Numbers | <xref:AxiomSharp.Core.NumberSystems.Integer>, <xref:AxiomSharp.Core.NumberSystems.Rational>, <xref:AxiomSharp.Core.NumberSystems.Rational`2>, <xref:AxiomSharp.Core.NumberSystems.Rational`1>, <xref:AxiomSharp.Core.NumberSystems.Real>, <xref:AxiomSharp.Core.NumberSystems.ComplexOf`1>, <xref:AxiomSharp.Core.NumberSystems.AlgebraicNumber>, <xref:AxiomSharp.Core.NumberSystems.CyclotomicNumber>, <xref:AxiomSharp.Core.NumberSystems.NumberField>, <xref:AxiomSharp.Core.NumberSystems.FixedPoint32>, <xref:AxiomSharp.Core.NumberSystems.FixedPoint64>, <xref:AxiomSharp.Core.NumberSystems.FixedPoint128> |
| Expressions | <xref:AxiomSharp.Core.Expressions.Expression> and its node records, <xref:AxiomSharp.Core.Expressions.IExpressionVisitor`1>, <xref:AxiomSharp.Core.Expressions.ExpressionRewriter> |
| Simplification | <xref:AxiomSharp.Core.Simplification.SimplificationEngine>, <xref:AxiomSharp.Core.Simplification.AlgebraicRules>, <xref:AxiomSharp.Core.PatternMatching.Pattern> |
| Equations | <xref:AxiomSharp.Core.Solving.EquationSolver>, <xref:AxiomSharp.Core.Solving.InequalitySolver>, <xref:AxiomSharp.Core.Solving.IntervalSet> |
| Domains | <xref:AxiomSharp.Core.Domains.Domain>, <xref:AxiomSharp.Core.Domains.IDomain`1>, <xref:AxiomSharp.Core.Expressions.DomainAwareEvaluator> |

## Integers and the generic rational family

`Rational` (below) stores `BigInteger` parts. For numbers that stay small that is more than needed, and for fixed
widths it is the wrong tool, so Core offers rational numbers over **any .NET integer type** and an integer that
grows on demand.

### `Integer`: grows on demand

`Integer` is an unbounded integer that keeps values in 64 bits while they fit and switches to a `BigInteger` only when
needed (and back when a result fits again). The *type* stays `Integer`, the *representation* adapts, so there is no
overflow and small values never allocate. It implements `IBinaryInteger<Integer>` and `ISignedNumber<Integer>`
(the BCL generic-math algorithms accept it), converts implicitly from every built-in integer type and from `BigInteger`,
and explicitly (checked) back.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/IntegerExamples.cs#IntegerGrowsOnDemand)]

Bit operations follow two's complement with infinite sign extension (like `BigInteger`); shifts never overflow.
`default(Integer)` is a valid zero.

### `Rational<T>` and `Rational<TNum, TDen>`

`Rational<TNum, TDen>` is $p/q$ in lowest terms with numerator type `TNum` (signed) and denominator type `TDen`;
`Rational<T>` is the common case $T = TNum = TDen$. Both are structs implementing `INumber<>` and
`ISignedNumber<>` through the interface `IRational<TSelf, TNum, TDen>`, which `Rational` implements too (with
`BigInteger` parts), so generic algorithms can accept every member of the family.

* **Overflow is checked.** For fixed-width types every operation throws `OverflowException` instead of wrapping;
  comparison never overflows (it falls back to `BigInteger`). With `Integer` or `BigInteger` nothing overflows.
* **`default` is zero.** The denominator is stored minus one, so `default(Rational<int>)` is $0/1$
  (`default(Rational)` is zero as well, see below).
* **Conversions.** Lossless implicit: the integer type to `Rational<TNum, TDen>`, `Rational<T>` to `Rational<T, T>`, and
  every member to `Rational`. Explicit and checked: `Rational` to the narrower types. Mixed arithmetic such as
  `fast + 1` promotes the `int` literal along int, long, `Rational<long>`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/IntegerExamples.cs#RationalOverAnyIntegerType)]

### Generic exact algorithms

`IntegerMath` holds the small, hot kernels over the BCL interfaces, each asking for the weakest interface it needs:
`Gcd`, `Lcm`, `ExtendedGcd` (`IBinaryInteger<T>`), `Pow` (only `*` and the multiplicative identity, so it also works for
`Rational`, `double`, matrices), and `Sum`, `Dot` (addition/multiplication, delegated to `TensorPrimitives`, which is
vectorised for primitive element types and a plain loop for `Rational` or `Integer`). `SumExact` adds fixed-width
integers without wrapping.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/IntegerExamples.cs#GenericAlgorithms)]

### Generic algebra: witnesses, `Euclid`, `GF<P>`

The design behind these types is described in [Generic numerics and the number tower](../articles/generic-numerics.md); expressions with constants in such a domain are described in [Expressions over a coefficient domain](../articles/expressions-over-rings.md).

.NET's generic-math interfaces know `+ - * /` but not what those operations *mean*: `int` has `/` without being a field,
`double` is only approximately one, and a prime field has no built-in type. Core therefore adds a few **witnesses**
(`AxiomSharp.Core.Algebra`): small structs with static abstract members, so the JIT specialises generic algorithms per
witness (no virtual calls, no boxing) and built-in types need no wrapper. Algorithms still constrain on the
fine-grained BCL interfaces (`IAdditionOperators`, `IMultiplicativeIdentity`, ...), never on `INumber<T>`.

| Witness | Meaning | Default instances |
|---|---|---|
| `IRingOps<T>` | `+ - *`, 0, 1, zero test | `RingOf<T>` for anything with the BCL operators |
| `IFieldOps<T>` | adds exact `/`, `Characteristic`, `IsExact`, pivot/tolerance hooks | `ElementField<T>` (our `Rational`, `Rational<T>`, `GF<P>`), `FieldOf<T>` (`decimal`), `ApproxField<T>` (`double`, `float`, `Half`), `ApproxComplexField` (`System.Numerics.Complex`; on .NET 11 `ApproxComplexField<T>` for `Complex<T>`) |
| `IOrderedFieldOps<T>` | adds `Compare` | `OrderedElementField<T>`, `ApproxField<T>` |
| `IEuclideanOps<T>` | division with remainder, normal form of associates | `IntegerEuclid<T>` for every signed integer type, `PolynomialEuclid<T, TField>` for $K[x]$ |

Our own field types implement the marker `IFieldElement<TSelf>` (bundles the operator interfaces), which is how
`m.Det` on a `Matrix<Rational>` finds `ElementField<Rational>` without being told. (The runtime-structure interfaces
`IRing<T>`, `IField<T>` of [AlgebraicStructures](algebraic-structures.md) are a different concept: values describing a
structure, not types.) `double` is documented as an **approximate field**: field laws hold up to rounding, so
elimination pivots on the largest magnitude and treats entries below $n\varepsilon\max|a_{ij}|$ as zero; the same holds
for `System.Numerics.Complex` with the modulus. The marker cannot be replaced by the operator interfaces alone: `double` has them too,
and C# does not rank extension blocks by their constraints, so the exact and approximate matrix operations would be
ambiguous. Every witness is checked against the field axioms by one generic law suite (`FieldLawTests`: exact witnesses
exactly, approximate ones up to a few ulps).

Algorithms written once over a witness live in two kernels: `FieldMath` (`Horner`, `Determinant`, `Solve`, `Inverse`,
`RowReduce` on plain arrays) and `PolyMath` (`Degree`, `DivRem` of dense coefficient spans, lowest degree first). The
polynomial and matrix helpers of the modules forward to them instead of keeping their own copies. Runtime
structures (a ring chosen at run time) pass their operations as a value: `PolyMath.DivRemByUnit(a, b, leadInverse, ops)`
takes any `IRingValues<T>` struct; `RingValuesOf<T, TRing>` is the value form of a static witness, and the
`PolynomialRing<T>` of AlgebraicStructures and the Risch integrator divide through it.
`ICoefficientRing<T>` extends it to a full coefficient domain as a value (`One`, `Add`, `Negate`, `AreEqual`,
`TryInverse`, `IsField`, `Characteristic`): `WitnessRing<T, TRing>.Instance` and `WitnessField<T, TField>.Instance`
wrap static witnesses, and the runtime `Ring<T>`/`Field<T>` of AlgebraicStructures implement it directly.

`Polynomial<T>` (namespace `AxiomSharp.Core.Algebra`) is the dense univariate polynomial over such a domain:
immutable, trimmed, lowest degree first, with operators (also with scalars), `Evaluate`, `Derivative`, `Compose`,
`Pow`, `DivRem` (`/`, `%` for a unit leading coefficient), `Map` and `ToString`/`ToLatex` in a chosen variable.
`Polynomial.Of(1, -3, 2)` builds $2x^2 - 3x + 1$ over $\mathbb{Q}$, `Polynomial.Approx` over `double`,
`Polynomial.Of<GF<P7>>(…)` over a field element type and `Polynomial.Over(domain, …)` over any domain. The
algorithms are in `PolyMath`: Karatsuba `Multiply`, monic `Gcd` with $\gcd(0,0)=0$, `ExtendedGcd`, `Lcm`,
`Diophantine` ($sa + tb = c$), `Resultant`, `PowerMod` and Yun's `SquarefreeDecomposition` (characteristic $0$,
as `FactorPower<Polynomial<T>>` records; `Factored<Polynomial<T>, T>` holds a full factorisation). The polynomial rings of
AlgebraicStructures (`PolynomialRing<T>`, finite and number fields) and the Risch integrator (over its tower fields)
and the exact $\mathbb{Q}[x]$ code of Core and Calculus use this type (see [One polynomial type](../articles/polynomials.md)). The packages record their steps (Euclidean
remainders, Yun's gcds) when a `Steps.Capture` is active; callers that report their own derivation wrap them in
`Steps.Suppress()`.

`Euclid` holds the algorithms over `IEuclideanOps<T>` with witness-free overloads for the integer types:
`Gcd`, `Lcm`, `ExtendedGcd` (Bézout coefficients), `ModInverse` (result in $[0, m)$, `ArithmeticException` if
$\gcd \ne 1$) and `ModPow` (the modulus may use the full range of the type, e.g. $2^{61} - 1$ for `long`); powers by squaring are `IntegerMath.Pow`. `GF<TModulus>` is $\mathbb{F}_p$ with the prime
fixed in the type (`struct P7 : IPrimeModulus { public static int Value => 7; }`; `P2 ... P13`, `P998244353` and
`P1000000007` are predefined): static, allocation-free, no mixing of moduli, integers convert implicitly (and reduce).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#GcdAndModularInverse)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#PrimeFieldElements)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#FieldWitnessesByHand)]

`PowerSeries<T>` is the formal power series $\sum_{n \ge 0} f_n x^n$ over a coefficient domain, with lazily computed,
memoised coefficients (a `LazySequence<T>`: term $n$ from $n$ and the earlier terms, thread-safe, a term that depends
on itself throws). Operators build new lazy series: the Cauchy product $(fg)_n = \sum_{k} f_k g_{n-k}$, the
reciprocal for a unit $f_0$ ($g_n = -f_0^{-1}\sum_{k=1}^{n} f_k g_{n-k}$), `Pow`, `Derivative` and `Integral`. Over a
field of characteristic zero `Exp` ($f_0 = 0$, from $g' = f'g$), `Log` ($f_0 = 1$, $\int f'/f$) and `Sqrt` ($f_0 = 1$,
from $g^2 = f$) follow from their differential or algebraic equations. `PowerSeries.Fix(f => …)` solves recursive
definitions such as $C = 1 + xC^2$ when coefficient $n$ of the right-hand side needs only $f_0 \dots f_{n-1}$.
`PowerSeries.X` and `PowerSeries.Of` work over $\mathbb{Q}$, `PowerSeries.XOver(domain)` over any domain, and
`Truncate(d)` returns the polynomial up to degree $d$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#LazyPowerSeries)]

Polynomials in several variables take the same coefficient witnesses: `MultivariatePolynomialRing<T>` is $R[x_1, \dots, x_n]$
with a monomial order, and `MultivariatePolynomial<T>` adds, multiplies, substitutes and evaluates (`ValueAt`) over any
ring; `MakeMonic` needs an invertible leading coefficient. Over $\mathbb{Q}$, `new MultivariatePolynomialRing("x", "y")`
also reads expressions and drives Gröbner bases ([AlgebraicStructures](algebraic-structures.md#multivariate-polynomials-and-gröbner-bases)).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#MultivariateOverAnyRing)]

Expressions take a coefficient domain too: `Expression<R>` is a typed view of an `Expression` tree whose constants lie in
$R$ (`ScalarExpression<R>` leaves; rational constants stay `ConstantExpression`, so `Expression<Rational>` is an ordinary
expression). `domain.Variable("x")` and `domain.Constant(c)` start one; the operators fold constants with the domain's
arithmetic and divide by a constant through its inverse, while a non-invertible divisor stays a division in the tree.
`Simplify()` folds every constant subexpression the same way (the shared `Expression.Simplify` does too: sums, differences and products of `ScalarExpression<R>` leaves of one domain, and integers, fold with the domain's arithmetic and like terms are collected over $R$, so $2x + 3x$ is $5x$ and $2x + 5x$ is $0$ in $\mathrm{GF}(7)$; different domains never fold), `Substitute(x, value)` replaces a variable and
`Evaluate(("x", a))` returns the value in $R$. `p.ToExpressionOver()` turns a `Polynomial<R>` or `MultivariatePolynomial<R>` into an
expression, and `e.ToPolynomial("x")` / `e.ToPolynomial(ring)` reads it back (division only by invertible constants). `e.Differentiate("x")` applies the sum, product,
quotient and power rules in $R$, so $(x^7)' = 7x^6 = 0$ in $\mathrm{GF}(7)$, and the chain rule for `sin`, `cos`, `exp` and
`log`. A domain that also implements `IFunctionDomain<R>` evaluates named functions at its constants in `Simplify` and
`Evaluate`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#ExpressionOverAField)]

The generic matrices that use these witnesses are described in [LinearAlgebra](linear-algebra.md#generic-matrices-over-any-ring-or-field).

## Rational numbers

### Definition and normal form

The rational numbers are $\mathbb{Q} = \left\{ \tfrac{p}{q} \;\middle|\; p \in \mathbb{Z},\ q \in \mathbb{N}^* \right\}$
. A `Rational` stores a `BigInteger` numerator and denominator in the *normal form*
:

$$
\frac{p}{q} = \frac{p/g}{q/g}, \qquad g = \gcd(|p|, q), \qquad q > 0 .
$$

The sign always sits in the numerator, so two equal values have identical representations and
`==`, `GetHashCode` and `Equals` agree with the mathematical equality $\tfrac{a}{b} = \tfrac{c}{d} \iff ad = bc$.
Because the numerator and denominator are `BigInteger`, there is no overflow.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#RationalLowestTerms)]

`FromDecimal` converts a `decimal` exactly. `FromDouble` is *not* the binary value: if the shortest round-trip
decimal of $v$ has at most 14 significant digits it returns that decimal exactly, otherwise the first
continued-fraction convergent $\frac pq$ that rounds back to $v$ or satisfies
$|v-\frac pq| < 10^{-15}\min(1,10|v|)$, so `1.0 / 3` becomes $\tfrac13$. For doubles with 15 or more digits the result
need not convert back to the same `double`; `FromShortestDecimal` always does, and `FromDouble(v, 0)` is the exact
binary value. `FromDouble(v, tolerance)` uses an absolute tolerance. `FromShortestDecimal` instead takes the decimal that the shortest round-trip
representation shows, exactly ($10^{-9}\mapsto\tfrac{1}{10^9}$, $1.602176634\times10^{-19}\mapsto\tfrac{1602176634}{10^{28}}$).
The implicit conversions from `float` and `double` use `FromDouble`, those from the integer types and `decimal` are exact.

### Writing rationals

Every form below gives the same exact `Rational` in normal form; pick the one that reads best. Integers convert
implicitly (`Rational r = 3;`, `half + 1`), `1.Over(2)` is the fraction shorthand (also on `long` and `BigInteger`;
a negative numerator in parentheses, `(-1).Over(2)`), `(Rational)1 / 3` divides exactly once one operand is a
`Rational` (a bare `1 / 3` is C# integer division, which analyzer AXS0002 flags), `Rational.Parse("-3/4")` reads text and
`new Rational(5, 6)` is the explicit constructor. All of them, and plain `int`s, go straight into formulas:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#RationalSyntaxes)]

### Arithmetic

For $\tfrac{a}{b}, \tfrac{c}{d} \in \mathbb{Q}$:

$$
\frac{a}{b} \pm \frac{c}{d} = \frac{ad \pm cb}{bd}, \qquad
\frac{a}{b} \cdot \frac{c}{d} = \frac{ac}{bd}, \qquad
\frac{a/b}{c/d} = \frac{ad}{bc}\ (c \ne 0).
$$

The implementation reduces before multiplying (via the gcd of the denominators) so intermediates stay small, and
has fast paths for values that fit into 62 bits. Division by zero throws `DivideByZeroException`;
`Pow(x, n)` accepts negative integer exponents, `Reciprocal()` inverts. `%` is the truncated remainder
$a - b \cdot \operatorname{trunc}(a/b)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RationalExamples.cs#ExactArithmetic)]

### Generic math

`Rational` implements `INumber<Rational>` and `ISignedNumber<Rational>`, so generic algorithms written against
`T : INumber<T>` run unchanged and give exact results:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RationalExamples.cs#GenericMath)]

`Rational.CreateChecked<T>` converts from every built-in integer type, `double`, `float`, `Half` and `decimal`.
The explicit `ToDouble()` and `ToDecimal()` are the only lossy conversions; `ToDouble()` also works for numerators
and denominators with thousands of bits, where a naive `(double)n / (double)d` would give `NaN`.

### Floor, ceiling, rounding

With $\lfloor x \rfloor = \max\{ n \in \mathbb{Z} \mid n \le x \}$ and $\lceil x \rceil = \min\{ n \in \mathbb{Z} \mid n \ge x \}$
:

$$
\lfloor x \rfloor = \left\lfloor \tfrac{p}{q} \right\rfloor, \qquad
\lceil x \rceil = -\lfloor -x \rfloor, \qquad
\operatorname{trunc}(x) = \operatorname{sgn}(x)\,\lfloor |x| \rfloor .
$$

`Rational.Round(x, mode)` rounds to the nearest integer and resolves ties with a `MidpointRounding` value with
the same semantics as `Math.Round(double, MidpointRounding)` (default `ToEven`):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#RationalRounding)]

`ToString("F")` gives `a/b` (or `a` for integers), `"D"` the decimal expansion, `"E"` scientific notation and
`"M"` the mixed number. Formats with a precision (`"F2"`, `"N0"`, `"E3"`) and custom patterns (`"0.00"`) format the decimal value with the given culture.

### `default(Rational)` is zero

`Rational` is a struct, so `default(Rational)`, `new Rational[n]`, uninitialised fields and `out` parameters exist
without a constructor call: their memory is zero-filled. A stored denominator of $0$ is therefore read as $1$, and
such a value is the number $0 = \tfrac{0}{1}$ (equal to `Rational.Zero`, with the same hash code), as for `int` or
`double`. The constructor still rejects a zero denominator with `DivideByZeroException`, so a value built by hand is
always a valid fraction:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#RationalDefaultIsZero)]

### Transcendental functions

`Rational.Log`, `Exp`, `Sin`, `Cos`, `Tan` and the extension `Sqrt` call `RationalMath` with its default accuracy of
$30$ decimal digits (`RationalMath.DefaultDigits`): exact at the trivial points (and `Sqrt` for squares of rationals),
otherwise a rational approximation. Use `RationalMath` (`Ln`, `Exp`, `Sin`, `Atan2`, `Sqrt`, `Pi`, ...) to choose the
accuracy. Expression trees use `EvaluationContext.Digits`; the complex methods take `digits`, and each part of a result is within $10^{-\text{digits}}$.

The accuracy of roots is absolute (error below $10^{-\text{digits}}$), except for roots below $10^{-5}$: there the digits count
relative to the size of the root, so that $\sqrt{2\cdot10^{-80}}\approx1.41\cdot10^{-40}$ keeps them instead of becoming $0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#TinyRoots)]

## Real numbers

`Real` is the top of the numeric tower $\mathbb{Z} \to \mathbb{Q} \to \mathbb{R}$ (`int`/`long` → `Integer` → `Rational` →
`Real`, all conversions implicit and lossless). It is a *computable real*: stored exactly where possible, refinable to
any number of digits on demand.

| Stored as | Examples | Operations |
|---|---|---|
| a `Rational` | $\tfrac13$, $-7$, $\sqrt{16}$ | exact, same speed class as `Rational` |
| a surd sum $\sum q_i\sqrt{d_i}$ | $\sqrt2$, $2\sqrt2 + 1$, $\sqrt2+\sqrt3$, $\sqrt{3+2\sqrt2}=1+\sqrt2$ | $+ - \times /$ exact, equality exact |
| a lazy expression tree | $\pi$, $e$, $\sqrt[3]{2}$, $\sin 1$, $e^{\sqrt2}$ | rigorous rational enclosures to any precision |

The $\sqrt{d_i}$ with distinct square-free $d_i$ are linearly independent over $\mathbb{Q}$, so a surd sum is zero only if
all its coefficients are, which makes `==` on surd sums exact. Special values stay exact: $\sin\frac\pi6=\frac12$,
$e^{\ln 5}=5$, $\arctan 1=\frac\pi4$, $\log_2 8=3$, $8^{2/3}=4$, $\pi-\pi=0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealExamples.cs#RealExactAlgebra)]

### Digits and comparison

`ToString(digits)` rounds to any number of digits; the explicit conversion to `double` is correctly rounded.
Comparing two numbers refines both enclosures (doubling the precision) until they separate. For **algebraic numbers** equality is *proven*: for an
expression of rationals, $+, -, \cdot, /$, roots of any index, and sines and cosines of rational multiples of $\pi$ one can compute a bound
$\varepsilon \gt 0$ such that the value is either $0$ or at least $\varepsilon$ in absolute value (the norm of an algebraic integer other than 0 is at least 1). An
enclosure around 0 that is narrower than $\varepsilon$ leaves only 0.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealExamples.cs#RealAlgebraicProof)]

Equality of other computable reals is undecidable in general, so there the loop stops at `Real.ComparisonDigits` (default 1000) decimal digits: two non-exact values whose
enclosures still overlap are **treated as equal** by `==`, `CompareTo` and `Sign`. That happens for provably equal values
that are not detected structurally and, in principle, for distinct values closer than $10^{-1000}$. `Real.TryCompare(a, b, digits, out sign)`
reports "undecided" instead.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealExamples.cs#RealDigitsAndComparison)]

### Generic math and the tower

`Real` implements `INumber<Real>`, `ISignedNumber<Real>`, `IRootFunctions`, `IPowerFunctions`, `IExponentialFunctions`,
`ILogarithmicFunctions`, `ITrigonometricFunctions` and `IHyperbolicFunctions`, but not the floating-point interfaces (no NaN,
no infinity, no bit layout). `%` is the truncating remainder.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealExamples.cs#RealGenericMathAndTower)]

### From expressions

`Expression.ToReal()` evaluates a *closed* expression exactly (no variables), `Real.ToExpression()` and `ToLatex()` go back.
This is the exact decision procedure behind questions such as "is $\sqrt2\cdot\sqrt2 = 2$?".

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RealExamples.cs#RealFromExpression)]

## Complex numbers

A complex number is $z = x + iy$ with $x, y \in \mathbb{R}$ and $i^2 = -1$.
`ComplexOf<Rational>` (the Gaussian rationals $\mathbb{Q}(i)$) stores both parts as `Rational`, so field operations are exact:

$$
(x_1 + iy_1)(x_2 + iy_2) = (x_1x_2 - y_1y_2) + i(x_1y_2 + x_2y_1), \qquad
\frac{z_1}{z_2} = \frac{z_1 \overline{z_2}}{|z_2|^2} = \frac{(x_1x_2 + y_1y_2) + i(y_1x_2 - x_1y_2)}{x_2^2 + y_2^2},
$$

$$
\overline{z} = x - iy, \qquad \frac{1}{z} = \frac{\overline{z}}{x^2 + y^2}.
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ComplexArithmetic)]

Further members: `ComplexOf<Rational>.Zero/One/I`, `Parse`/`TryParse` (`"3-4i"`), `FromPolar`, `ToPolar`,
`Exp`, `Log`, `Pow`, `Sqrt`, `Sin`, `Cos`, `Tan`, `Sinh`, `Cosh`, `Tanh` (static, an extension block in
<xref:AxiomSharp.Core.NumberSystems.ComplexOfRational>), `Magnitude`, `Argument`, `IsImaginary`, `IsOne` and `ToSystemComplex()` /
`FromSystemComplex(...)` for `System.Numerics.Complex`. The magnitude $|z| = \sqrt{x^2 + y^2}$ is exact when $x^2 + y^2$ is a rational square
(so $|3 + 4i| = 5$); the argument is $\operatorname{atan2}(y, x)$. Both, and the transcendental functions, are computed
from formulas of `RationalMath` functions with [guaranteed accuracy](#guaranteed-accuracy). Each of these functions takes `digits` (1 to 9000, default 30): every part of the result then has an
absolute error below $10^{-d}$; `z.Abs(digits)` and `z.Arg(digits)` are the forms of `Magnitude` and `Argument`. The working
precision rises until the bound is met, also near the poles of the tangent; far from the real axis $\tan z$ is $\pm i$. Exact are
$e^0 = 1$, $\ln 1 = 0$, $\sin 0 = \tan 0 = 0$, $\cos 0 = \cosh 0 = 1$, integer powers with $|w| \le 1000$, square roots which are
Gaussian rationals and $\arg z = 0$ on the positive axis.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericComplexExamples.cs#ComplexDigits)]

> [!NOTE]
> The complex numbers carry no ordering; to sort by modulus compare `Magnitude` explicitly.

### Other component fields

`ComplexOf<T>(Re, Im)` is one generic construction over any component field $T$: `Rational` gives the exact Gaussian
rationals $\mathbb{Q}(i)$, `Real` lazily exact components. With `double` components it behaves like `System.Numerics.Complex`:
`Matrix<T>` pivots on the largest modulus with a rank tolerance. It has `+ - * /`, unary
minus, `Conjugate()`, the exact $|z|^2$ as `NormSquared`, `Reciprocal()`, `Pow(int)` by squaring (negative exponents
included), the constants `Zero`, `One`, `I`, implicit conversion from `T` and `int`, `ToString`/`ToLatex` (`a + bi`) and
`Parse`/`TryParse`. For `Real` and floating-point components there are also `Abs`, `Arg`, `ToPolar()`, `Roots(n)`, `RootsOfUnity(n)` and the principal branches
`Sqrt`, `Exp`, `Log`, `Pow`, `Sin`, `Cos`, `Tan`, `Sinh`, `Cosh`, `Tanh` with their inverses. With `Real` they stay exact: $|3+4i| = 5$, $e^{i\pi} = -1$, and the cube roots of $8i$
are $\sqrt3 + i$, $-\sqrt3 + i$, $-2i$. `z.Convert<Real>()` changes the component type. The type is an `INumberBase`, so it works in generic .NET code, and an `IFieldElement`, hence `Matrix<ComplexOf<Rational>>` has
`Det`, `Inverse()`, `Solve`, `Rank`.
The name differs from .NET 11's `System.Numerics.Complex<T>` on purpose: that type requires an IEEE floating-point
component (`T : IFloatingPointIeee754<T>`), so it cannot hold `Rational` or `Real`, and it does not exist on .NET 10.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericComplexExamples.cs#GenericComplexArithmetic)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericComplexExamples.cs#GenericComplexFunctions)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericComplexExamples.cs#GenericComplexMatrix)]

## Number fields and cyclotomic numbers

<xref:AxiomSharp.Core.NumberSystems.NumberField> is the field $K = \mathbb{Q}[x]/(f)$ for an irreducible polynomial $f$ of
degree $n$. An element (<xref:AxiomSharp.Core.NumberSystems.NumberFieldElement>) is stored as its unique remainder
$a_0 + a_1\theta + \dots + a_{n-1}\theta^{n-1}$ with $\theta = x \bmod f$; products are reduced modulo $f$ and the reciprocal
comes from the extended Euclidean algorithm, $u f + v g = 1 \Rightarrow g^{-1} = v \bmod f$. `Evaluate(root)` maps an element
to a complex number by substituting a numerical root of $f$ for $\theta$. Linear algebra uses this field to compute
eigenvectors and Jordan chains exactly for eigenvalues that are roots of an irreducible factor of degree $\ge 3$.

<xref:AxiomSharp.Core.NumberSystems.CyclotomicNumber> is an exact number of the form
$$ z = \sum_m \sqrt m\, P_m(\zeta_N), \qquad \zeta_N = e^{2\pi i/N}, $$
with rational polynomials $P_m$ reduced modulo the cyclotomic polynomial $\Phi_N$ and distinct squarefree $m$. Square roots
that already lie in $\mathbb{Q}(\zeta_N)$ are rewritten through Gauss sums ($\sqrt p$ or $i\sqrt p$ for an odd prime $p \mid N$,
$\sqrt 2 = \zeta_8 + \zeta_8^{-1}$), so the representation is unique and equality is a comparison of coefficients.
`CosPi(r)`, `SinPi(r)` and `ExpIPi(r)` give $\cos(r\pi)$, $\sin(r\pi)$ and $e^{ir\pi}$ exactly for rational $r$, and
`SumOfRootsOfUnity(w)` gives $\sum_{k=0}^{n-1} w_k\zeta_n^k$ (a discrete Fourier coefficient) in one reduction; the
quantum module uses these numbers as amplitudes. The type is an `IFieldElement`, so `Matrix<CyclotomicNumber>`
eliminates exactly over $\mathbb{Q}(\zeta_N, \sqrt m)$ (determinant, inverse and solve of a discrete Fourier matrix).

## Coercion and retraction

Up the number tower the conversions are implicit and lossless: integers to `Rational`, `Rational` to
`AlgebraicNumber`, `ComplexOf<Rational>` and `Expression`, a coefficient to a constant `Polynomial<T>`, a number to
a dimensionless `Quantity<T>`. Down the tower there is one pattern everywhere: `TryRetract(out target)` returns false
when the value is not in the smaller type, and `Retract()` returns it or throws `InvalidCastException`
(`Quantity<T>`: `DimensionalAnalysisException`). The retractions are `Expression` → `Rational` (constant after
simplification) and → `BigInteger`, `Rational` → `BigInteger`, `AlgebraicNumber`, `CyclotomicNumber`,
`NumberFieldElement` and `Real` → `Rational`, `ComplexOf<T>` → `T`, `Polynomial<T>` → `T` and `Quantity<T>` → `T`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#RetractionDownTheTower)]

## Fixed-point numbers

A fixed-point representation writes a real number as $a = \pm\sum_{k=-m}^{n} a_k B^k$. The three fixed-point
types are the decimal case $B = 10$ with a fixed number $d$ of fractional digits: the value is stored as the
integer $r$ and denotes

$$
a = \frac{r}{10^{d}} .
$$

| Type | Storage | Decimal places $d$ |
|---|---|---|
| <xref:AxiomSharp.Core.NumberSystems.FixedPoint32> | `int` | 0-9 |
| <xref:AxiomSharp.Core.NumberSystems.FixedPoint64> | `long` | 0-18 |
| <xref:AxiomSharp.Core.NumberSystems.FixedPoint128> | `BigInteger` | 0-38 |

Addition, subtraction and comparison act on the raw integers; multiplication and division rescale,

$$
r_1 \odot r_2 = \left\lfloor \frac{r_1 r_2}{10^{d}} \right\rfloor, \qquad
r_1 \oslash r_2 = \left\lfloor \frac{r_1 \cdot 10^{d}}{r_2} \right\rfloor ,
$$

where $\lfloor\cdot\rfloor$ is integer division truncating towards zero: **products and quotients are truncated, not
rounded**. Both operands must have the same $d$, otherwise `InvalidOperationException` is thrown. `checked`
arithmetic makes overflow throw `OverflowException`. Use fixed-point where binary floating point is unwelcome,
for example for money:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#FixedPointMoney)]

`Round` rounds half away from zero ($-1.235 \to -1.24$), `Truncate` towards zero. `Pi(d)` and `E(d)` are correctly rounded
to $d$ decimals (computed with `RationalMath`). `ToString()` and `ToString(null, provider)` print exactly `DecimalPlaces`
digits; `FixedPoint128` formats from its `BigInteger` and is exact for any magnitude, while `ToString(format)` with a
.NET format string goes through `decimal` (28 digits). `default(FixedPoint32)` is a valid zero. `FixedPoint128` additionally
offers `Sqrt` and `ConvertPrecision`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#FixedPointPrecision)]

## Expressions

`Expression` is an immutable abstract record; the operators `+ - * /`, unary `-` and `Expression.Pow` build trees
of `AddExpression`, `SubtractExpression`, `MultiplyExpression`, `DivideExpression`, `NegateExpression` and
`PowerExpression` over leaves `ConstantExpression` (a `Rational`) and `VariableExpression`. `int` and `Rational`
convert implicitly to constants. `decimal` does too, exactly (`0.7m` is $7/10$). Single-argument functions are `FunctionExpression` nodes, functions of several arguments `MultiArgFunctionExpression` nodes
(`Expression.Log/Exp/Sin/Cos/Tan/Asin/Acos/Atan/Sinh/Cosh/Tanh/Sqrt/Root/Abs/Floor/Ceiling/Sign/Function`).
The static class `Fn` is the short form of the same factories: `Fn.Sin(x) * Fn.Exp(x)` builds the tree of
`Expression.Sin(x) * Expression.Exp(x)`, with `Fn.Pi` and `Fn.E` for the constants. The natural logarithm has the
canonical function name `ln` (`Fn.Ln(x)`, `Fn.Log(x)` and `Expression.Log(x)` are the same tree; `Fn.Log(x, b)` is
$\ln x / \ln b$); the legacy name `log` is still evaluated, differentiated and simplified as the natural logarithm and
simplifies to `ln`. Nothing is computed while the tree is built.

The other modules add their own factories to `Expression` as C# 14 static extensions. They appear in IntelliSense as soon as the namespace is
imported, and the original factories (`SetExpression.FiniteSet`, `Matrix.Identity`, ...) stay:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ExpressionFactoryExamples.cs#ExpressionFactories)]

| Namespace | On `Expression` |
|---|---|
| `AxiomSharp.Sets` | `FiniteSet`, `EmptySet`, `UniversalSet`, `SetWhere` |
| `AxiomSharp.Logic` | `True`, `False`, `Proposition`, `ParseLogic`, `ForAll`, `Exists` |
| `AxiomSharp.LinearAlgebra` | `Matrix`, `Vector`, `IdentityMatrix`, `ZeroMatrix`, `DiagonalMatrix`, `ZeroVector`, `UnitVector` |
| `AxiomSharp.Calculus` | `Sinh`, `Cosh`, ..., `Min`, `Max`, `Gamma`, `LogGamma`, `Digamma`, `Beta`, `Erf`, `Erfc`, `Erfi`, `BesselJ/Y/I/K`, `LegendreP`, `HermiteH`, `LaguerreL`, `ChebyshevT/U`, `EllipticK/E` |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ShortFunctions)]
`Evaluate(variables)` computes the exact `Rational` value, `GetVariables()` lists the free variables, and
`Evaluate` throws `ArgumentException` for an unbound variable and `DivideByZeroException` for a zero divisor.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExpressionBuildEvaluate)]

`ToString()` (equal to `ToString("G")`) prints the expression with only the brackets it needs (see [Printing](#printing)), `ToLatex()` gives LaTeX.

### Guaranteed accuracy

`Evaluate` returns a value within $10^{-d}$ of the true one ($d$ = 30 unless the context says otherwise), also through a whole
expression: every step carries a bound of its error, and more working digits are used until the bound is small enough.
Rational results are exact. `Compile` (exact form) gives the same accuracy; `Compile<T>` computes in the number type `T` and
promises none. `EvaluateDouble` and `Real.ToDouble` keep the *relative* accuracy of a `double`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#GuaranteedAccuracy)]

Where the accuracy cannot be reached - a value that is not told apart from a pole, a jump or the boundary of a domain, and
cannot be proved to be it - an `AccuracyException` (an `ArithmeticException`) is thrown; no wrong value is returned. A registered
function has a proved bound if it is registered with a Lipschitz constant, `WithFunction(name, f, lipschitz: 2)`.

The same bounds decide signs. `Condition.Decide`, `Holds` and the solvers claim a sign only if it is proved: a value is
positive, negative, proved to be 0, or undecided, and undecided is never read as 0.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#GuaranteedSign)]

### All functions of Fn

Every known function has a typed member, so no name has to be typed as a string:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#FnFunctions)]

A member only builds the node. Evaluating it needs the package in the last column; without that package the error
names it. The names of the nodes are the constants of `KnownFunctions` (`KnownFunctions.Is(node, KnownFunctions.Atan)`
also accepts the spelling `arctan`). `Log(x, b)`, `Sqrt`, `Root` and `Pow` build quotients and powers, not function
nodes. `Polygamma(0, x)` is `Digamma(x)`; `BesselJ/Y/I/K` with a number $0 \le n \le 20$ and `Polygamma` with
$1 \le m \le 20$ build functions of $x$ alone (`besselj0`, `polygamma1`).

`Simplify` replaces `atan2(y, x)` of constants by a multiple of $\pi$ when $x=0$ or $(y/x)^2$ is $0$, $\frac13$, $1$ or $3$
(with $x$ and $y$ having rational squares): $\operatorname{atan2}(\sqrt3,-1)=\frac{2\pi}3$; $\operatorname{atan2}(0,0)$ stays.

`Differentiate` has a rule for every member of `Fn` in its arguments, except `Zeta` and `Kronecker`; a derivative in an order
or parameter (`BesselJ(x, t)` by $x$, the $a, b, c$ of $_2F_1$) throws `NotSupportedException`.

| Member of `Fn` | Written as | Real domain | Evaluated by |
|---|---|---|---|
| `Sin` | $\sin x$ | $\mathbb{R}$ | Core |
| `Cos` | $\cos x$ | $\mathbb{R}$ | Core |
| `Tan` | $\tan x$ | $x \ne \pi/2 + k\pi$ | Core |
| `Cot` | $\cot x$ | $x \ne k\pi$ | Core |
| `Sec` | $\sec x$ | $x \ne \pi/2 + k\pi$ | Core |
| `Csc` | $\csc x$ | $x \ne k\pi$ | Core |
| `Asin` | $\arcsin x$ | $-1 \le x \le 1$ | Core |
| `Acos` | $\arccos x$ | $-1 \le x \le 1$ | Core |
| `Atan` | $\arctan x$ | $\mathbb{R}$ | Core |
| `Acot` | $\operatorname{acot} x$ | $\mathbb{R}$ | Core |
| `Asec` | $\operatorname{asec} x$ | $x \le -1$ or $x \ge 1$ | Core |
| `Acsc` | $\operatorname{acsc} x$ | $x \le -1$ or $x \ge 1$ | Core |
| `Atan2` | $\operatorname{atan2}\left(y, x\right)$ | $(x, y) \ne (0, 0)$ | Core |
| `Sinh` | $\sinh x$ | $\mathbb{R}$ | Core |
| `Cosh` | $\cosh x$ | $\mathbb{R}$ | Core |
| `Tanh` | $\tanh x$ | $\mathbb{R}$ | Core |
| `Coth` | $\coth x$ | $x \ne 0$ | Core |
| `Sech` | $\operatorname{sech} x$ | $\mathbb{R}$ | Core |
| `Csch` | $\operatorname{csch} x$ | $x \ne 0$ | Core |
| `Asinh` | $\operatorname{arsinh} x$ | $\mathbb{R}$ | Core |
| `Acosh` | $\operatorname{arcosh} x$ | $x \ge 1$ | Core |
| `Atanh` | $\operatorname{artanh} x$ | $-1 < x < 1$ | Core |
| `Acoth` | $\operatorname{arcoth} x$ | $x < -1$ or $x > 1$ | Core |
| `Asech` | $\operatorname{arsech} x$ | $0 < x \le 1$ | Core |
| `Acsch` | $\operatorname{arcsch} x$ | $x \ne 0$ | Core |
| `Exp` | $e^{x}$ | $\mathbb{R}$ | Core |
| `Ln` | $\ln x$ | $x > 0$ | Core |
| `Log` | $\ln x$ | $x > 0$ | Core |
| `Log10` | $\log_{10} x$ | $x > 0$ | Core |
| `Log2` | $\log_{2} x$ | $x > 0$ | Core |
| `Sqrt` | $\sqrt{x}$ | $x \ge 0$ | Core |
| `Cbrt` | $\sqrt[3]{x}$ | $\mathbb{R}$ | Core |
| `Root` | $x^{\frac{1}{3}}$ | $x \ge 0$ | Core |
| `Pow` | $x^{y}$ | $x > 0$ | Core |
| `Abs` | $\left\vert x\right\vert $ | $\mathbb{R}$ | Core |
| `Sign` | $\operatorname{sign} x$ | $\mathbb{R}$ | Core |
| `Floor` | $\lfloor x \rfloor$ | $\mathbb{R}$ | Core |
| `Ceiling` | $\lceil x \rceil$ | $\mathbb{R}$ | Core |
| `Round` | $\operatorname{round} x$ | $\mathbb{R}$ | Core |
| `Fraction` | $\operatorname{frac} x$ | $\mathbb{R}$ | Core |
| `Kronecker` | $\delta\left[x\right]$ | $\mathbb{R}$ | Core |
| `Heaviside` | $u\left(x\right)$ | $\mathbb{R}$ | Calculus |
| `Delta` | $\delta\left(x\right)$ | $x \ne 0$ | Calculus |
| `Rect` | $\operatorname{rect} x$ | $\mathbb{R}$ | Calculus |
| `LambertW` | $W_{0}\left(x\right)$ | $x \ge -1/e$ | Core |
| `LambertWm1` | $W_{-1}\left(x\right)$ | $-1/e \le x < 0$ | Core |
| `Gamma` | $\Gamma\left(x\right)$ | $x \ne 0, -1, -2, \dots$ | AdvancedFunctions |
| `LnGamma` | $\ln\Gamma x$ | $x > 0$ | AdvancedFunctions |
| `Digamma` | $\psi\left(x\right)$ | $x \ne 0, -1, -2, \dots$ | AdvancedFunctions |
| `Polygamma` | $\psi^{\left(m\right)}\left(x\right)$ | $x \ne 0, -1, -2, \dots$ | AdvancedFunctions |
| `Factorial` | $x!$ | $x \ne -1, -2, \dots$ | AdvancedFunctions |
| `Beta` | $\mathrm{B}\left(a, b\right)$ | $a, b > 0$ | AdvancedFunctions |
| `Zeta` | $\zeta\left(x\right)$ | $x \ne 1$ | AdvancedFunctions |
| `Erf` | $\operatorname{erf} x$ | $\mathbb{R}$ | AdvancedFunctions |
| `Erfc` | $\operatorname{erfc} x$ | $\mathbb{R}$ | AdvancedFunctions |
| `Erfi` | $\operatorname{erfi} x$ | $\mathbb{R}$ | AdvancedFunctions |
| `InverseErf` | $\operatorname{erf}^{-1}\left(x\right)$ | $-1 < x < 1$ | AdvancedFunctions |
| `Ei` | $\operatorname{Ei}\left(x\right)$ | $x \ne 0$ | AdvancedFunctions |
| `Li` | $\operatorname{li}\left(x\right)$ | $x > 0$, $x \ne 1$ | AdvancedFunctions |
| `Si` | $\operatorname{Si}\left(x\right)$ | $\mathbb{R}$ | AdvancedFunctions |
| `Ci` | $\operatorname{Ci}\left(x\right)$ | $x > 0$ | AdvancedFunctions |
| `Cin` | $\operatorname{Cin}\left(x\right)$ | $\mathbb{R}$ | AdvancedFunctions |
| `PolyLog` | $\mathrm{Li}_{2} x$ | $x \le 1$ | Core |
| `BesselJ` | $J_{n}\left(x\right)$ | $\mathbb{R}$ | AdvancedFunctions |
| `BesselY` | $Y_{n}\left(x\right)$ | $x > 0$ | AdvancedFunctions |
| `BesselI` | $I_{n}\left(x\right)$ | $\mathbb{R}$ | AdvancedFunctions |
| `BesselK` | $K_{n}\left(x\right)$ | $x > 0$ | AdvancedFunctions |
| `EllipticK` | $K\left(k\right)$ | $-1 < k < 1$ | AdvancedFunctions |
| `EllipticE` | $E\left(k\right)$ | $-1 \le k \le 1$ | AdvancedFunctions |
| `EllipticF` | $F\left(\varphi, k\right)$ | $k^2 \sin^2\varphi < 1$ | AdvancedFunctions |
| `EllipticPi` | $\Pi\left(n; \varphi, k\right)$ | $k^2 \sin^2\varphi < 1$, $n \sin^2\varphi < 1$ | AdvancedFunctions |
| `Hypergeometric1F1` | ${}_{1}F_{1}\left(a; c; x\right)$ | $\mathbb{R}$ | AdvancedFunctions |
| `Hypergeometric2F1` | ${}_{2}F_{1}\left(a, b; c; x\right)$ | $x < 1$ | AdvancedFunctions |

Limitations: there are no members for `re`, `im`, `conj`, the Airy, Fresnel and Dawson functions (no numeric evaluation
registered) or the harmonic numbers (`Harmonic` in the Combinatorics module). The domain column is that of the real
numeric evaluation.

### Reading typed text

`Expression.Parse` reads an expression the way it is typed: juxtaposition multiplies (`2x`, `x y`, `(x+1)(x-1)`) with the same
precedence as `*` and `/`, so `1/2x` is $\tfrac12 x$; `^` (or `**`) binds right to left and stronger than a leading minus, so `-x^2` is $-(x^2)$.
A run of letters splits into the longest known names (functions, `pi`, `e`, Greek letter names) and single-letter variables: `2xsinx` is
$2x\sin x$, `theta` one variable, `x1` and `x_max` names of their own. A function takes a parenthesised argument or, without parentheses,
the following product up to the next function: `sin 2x cos x` is $\sin(2x)\cos(x)$; `sin^2 x` is $(\sin x)^2$, `log_2(x)` the logarithm
to base 2, `|x - 1|` the absolute value, `e^x` the exponential function. Decimals are exact. Errors raise a `FormatException` that names the position; `TryParse` returns false instead.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExpressionParse)]

### Printing

`ToString()` writes only the brackets that the formula needs, by precedence and associativity: `x - (y + z)`,
`x / (y * z)`, `(-x)^2` and `-x^2`, `(1/2)^x`. A product by $-1$ prints as a sign (`-x`), the exponent $\tfrac12$ as
`sqrt(...)`, Euler's number as `e`, an approximate constant inside a formula as `(≈ 0.47)`. For the reader, an exponent
that has a sign or is a power keeps its brackets (`x^(-1)`, `2^(x^y)`), and so does a second sign (`-(-x)`).
A term with a negative factor is written with a minus (`x + -3 * k` prints as `x - 3 * k`).
`Expression.Parse` reads the text back as the same formula; only the grouping of sums and products may differ, so
`a + (b + c)` comes back as `(a + b) + c`. Approximate constants (`≈`) and nodes without input syntax, such as
integrals and derivatives, cannot be read back.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExpressionPrinting)]

### LaTeX, Typst and MathML

`ToLatex()`, `ToTypst()` and `ToMathMl()` (presentation MathML, `display: true` for a block formula) are three writers
of one format-neutral notation tree (`AxiomSharp.Core.Notation.MathNode`): fractions, scripts, roots, fences, matrices,
cases, accents, styles and spacing. Parentheses are decided once in the tree, so the three formats agree. Typst output
uses Typst's own names (`frac`, `sqrt`, `sum`, `alpha`, `dot.op`, `op("arsinh")`), so it reads like hand-written Typst.
`LatexReader.Parse` reads the LaTeX subset the library writes into the same tree; through it every type with a
`ToLatex()` (it implements `IMathFormattable`: polynomials, matrices, interval sets, conditions, domains, quantities,
algebraic and cyclotomic numbers, Karnaugh maps, ...) also has `ToTypst()` and `ToMathMl()`, and a worked solution
(`Derivation`) has `ToTypst()` (a Typst numbered list) and `ToMathMl()` (an aligned table).
`TypstReader.Parse` is the way back from Typst: it reads Typst math (`(a+1)/b`, `sum_(k=1)^n`, `mat(1, 2; 3, 4)`,
`cases(...)`, symbol names and shorthands such as `RR`, `<=`, `->`) into the tree, so a formula written in Typst can be
written out as LaTeX or MathML; `TypstReader.Read` also lists the names it did not know. Simple definitions are expanded
where they are used: `#let norm(x) = $||x||$` followed by `norm(v + w) <= 1`, or `#let R = $RR$` and `x in R^2` (a composite
constant under a script is parenthesised). `#for` over integer ranges and `#if` with a condition over integer constants (`+`, `-`, `*`, the comparisons, `and`, `or`,
`not`, parentheses) are expanded
to terms the same way: `#for k in range(1, 4) [x_k #if k < 3 [+]]` reads as `x_1 + x_2 + x_3` (`range(n)`, `range(a, b)` and
`range(a, b, step)`, bodies in `[...]`, `{...}` or `$...$`, `else` and `else #if` branches; the loop variable replaces the name
and `#name`, and numeric `#let` constants can serve as bounds; a computed constant such as `#let n = 2 * 3` is stored as `6`). The expansion is capped at 1000 iterations, 8 nested levels and
100000 characters; what exceeds the cap or cannot be evaluated is dropped and listed in `Unknown`. `LatexReader` expands user macros
before reading: `\newcommand{\R}{\mathbb{R}}`, `\newcommand{\abs}[1]{\left|#1\right|}` (also with an optional first
parameter `[2][x]`), `\def\half#1{\frac{#1}{2}}` and `\DeclareMathOperator{\rank}{rank}`; a recursive definition stops
after 1000 replacements.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#MathOutput)]

### Simplification and expansion

`Simplify()` works bottom-up (cached). Besides the identities $x + 0 = x$, $x \cdot 1 = x$, $0 \cdot x = 0$, $x - 0 = x$,
$x / 1 = x$, $x^0 = 1$, $x^1 = x$, $1^x = 1$, double negation, $\ln 1 = 0$, $\exp 0 = 1$, $\sin 0 = \tan 0 = 0$ and constant folding
(including exact roots such as $4^{1/2} = 2$ and $8^{2/3} = 4$, partial roots such as $\sqrt 8 = 2\sqrt 2$, $\sqrt{3/4} = \tfrac12\sqrt 3$ and
$\sqrt 2\cdot\sqrt 2 = 2$, and $\sin$, $\cos$, $\tan$ at multiples of $\pi/6$ and $\pi/4$, such as $\sin\tfrac{\pi}{6} = \tfrac12$ and
$\tan\tfrac{2\pi}{3} = -\sqrt 3$, their inverses at the same values, such as $\arccos(-\tfrac12) = \tfrac{2\pi}{3}$, and
denesting $\sqrt{a + b\sqrt c} = \sqrt{\tfrac{a + d}{2}} \pm \sqrt{\tfrac{a - d}{2}}$ when $a^2 - b^2 c = d^2$ is a rational square, such as
$\sqrt{5 + 2\sqrt 6} = \sqrt 3 + \sqrt 2$, and the normal form of $\sin$, $\cos$, $\tan$ at other multiples of $\pi$ and at negated arguments:
$\cos(-u) = \cos u$, $\sin(-u) = -\sin u$, $\tan(-u) = -\tan u$, and the angle $q\pi$ is reduced by the period and the reflections to
$[0, \pi]$ for $\cos$ and to $[0, \tfrac\pi2]$ for $\sin$ and $\tan$, so $\cos\tfrac{14\pi}{9} = \cos\tfrac{4\pi}{9}$) it brings sums and products into a normal form:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExactValues)]


* a sum is reduced to distinct *monomials* with one rational coefficient each (*collect like terms*):
  $x + x = 2x$, $3x - x = 2x$, $x - x = 0$, $xy + yx = 2xy$;
* squares of sine and cosine of the same argument with the same coefficient and cofactor merge (*Pythagorean identity*):
  $\sin^2 u + \cos^2 u = 1$, $3y\sin^2 2x + 3y\cos^2 2x = 3y$, $1 - \sin^2 x = \cos^2 x$;
* a product collects its numeric factors and merges equal bases into powers (*combine like factors*):
  $x \cdot x = x^2$, $2x \cdot 3x = 6x^2$, $(2x)^2 = 4x^2$, $2x/2 = x$.

The operands of a monomial are ordered by their printed form, so the result does not depend on the order in which a
user wrote a product; the terms of a sum keep their order of first appearance, the constant comes last.
`Expand()` distributes products over sums and expands $(a+b)^n$ for $n \le 3$ with the binomial theorem,

$$
(a + b)^2 = a^2 + 2ab + b^2, \qquad (a + b)^3 = a^3 + 3a^2b + 3ab^2 + b^3 ,
$$

larger exponents are left as powers; apply `Simplify()` afterwards to collect terms.
`Simplify()` keeps the shape of a sum: it does not factor sums into products (except the common factor of a quotient, see
below), does not distribute products over sums (that is `Expand()`) and leaves functions of products such as
$\ln(xy)$ as they are.
When a `Steps.Capture` is active, `Simplify()` reports the rules it applies (*constant folding*, *collect like terms*,
*combine like factors*, *power rule*, *exact root*) and bypasses its cache so that every step is visible.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#ExpressionSimplifyExpand)]

A quotient $P(x)/Q(x)$ of two polynomials in one variable with rational coefficients is reduced by their
greatest common divisor $g = \gcd(P, Q)$ (Euclidean algorithm over $\mathbb{Q}$, rule *cancel common factor*):

$$
\frac{P}{Q} = \frac{P/g}{Q/g}, \qquad \frac{x^2 - 1}{x^2 + 2x + 1} = \frac{(x-1)(x+1)}{(x+1)^2} = \frac{x - 1}{x + 1} .
$$

The new denominator is made monic (a constant denominator is divided into the numerator), and a quotient whose gcd is
constant is left unchanged. As in every computer algebra system the cancelled form agrees with the original wherever
$g(x) \ne 0$; the removable points $g(x) = 0$ are dropped. The solvers keep them: `EquationSolver` discards every rational
solution at which a denominator of the original equation vanishes (so $\frac{x^2-1}{x-1} = 2$ has no solution, not $x = 1$),
and `InequalitySolver` works on the uncancelled quotient.

An equation with denominators $D_1, \dots, D_k$ that contain the variable, such as $y - 1/x = 0$, $3/x + 1 = 0$ or
$\frac1x + \frac1{x+1} = 1$, is multiplied by the product $D_1 \cdots D_k$ (each term cancels its own denominator), or by
$\operatorname{lcm}(D_1, \dots, D_k)$ if denominators with rational coefficients share a factor (as in
$\frac1{x-1} + \frac1{x^2-1} = 1$), and
the polynomial equation that remains is solved ($xy - 1 = 0$, so $x = 1/y$ with the requirement $y \ne 0$; the last
example gives $x^2 - x - 1 = 0$). Solutions at which some $D_i$ vanishes are discarded, and the step list reports the
multiplication.

Quotients of polynomials in several variables are cancelled in the same way. The gcd is computed recursively: a polynomial
in $x_1, \dots, x_k$ (variables in ordinal order) is a polynomial in $x_1$ whose coefficients lie in
$\mathbb{Q}[x_2, \dots, x_k]$. Its *content* $\operatorname{cont}(A)$ is the gcd of these coefficients (recursion on one
variable fewer) and its *primitive part* is $\operatorname{pp}(A) = A/\operatorname{cont}(A)$. By Gauss's lemma

$$
\gcd(A, B) = \gcd\bigl(\operatorname{cont} A, \operatorname{cont} B\bigr) \cdot \operatorname{pp}(R_m),
$$

where $R_m$ is the last non-zero member of the primitive pseudo-remainder sequence $R_0 = \operatorname{pp}A$,
$R_1 = \operatorname{pp}B$, $R_{i+1} = \operatorname{pp}\bigl(\operatorname{lc}(R_i)^{k} R_{i-1} \bmod R_i\bigr)$ in $x_1$.
Pseudo-division multiplies by powers of the leading coefficient $\operatorname{lc}$ instead of dividing by it, so every
step stays a polynomial. Example: $\frac{x^2 - y^2}{x^2 + 2xy + y^2} = \frac{(x-y)(x+y)}{(x+y)^2} = \frac{x-y}{x+y}$. The new
denominator gets leading coefficient $1$ in lexicographic order. Intermediate polynomials are limited to 4000 terms and degree
64 per variable; beyond that the quotient is left unchanged The polynomials are elements of the public
<xref:AxiomSharp.Core.Algebra.MultivariatePolynomialRing> (lexicographic order), the same type the Gröbner bases and the
multivariate factorisation of AxiomSharp.AlgebraicStructures work on.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#CancelCommonFactors)]

### Visitors and rewriters

`Expression.Accept<T>(IExpressionVisitor<T>)` dispatches to one `Visit...` method per node type. Derive from
`ExpressionVisitor<T>` and override what you need (the default throws `NotImplementedException`), or from
`ExpressionRewriter`, which rebuilds the tree and preserves reference identity of unchanged subtrees:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#VisitorNodeCount)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#NodeCounterClass)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#RewriterSubstitution)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SubstituteClass)]

## Compiled floating-point functions

`expr.Compile<double>(x, y)` (also `float` and `Half`) turns an expression into a list of instructions for that type;
`CompiledFunction.Create<T>(outputs, parameters)` does so for several expressions that share subexpressions.
Constants are rounded once from their exact values; all further arithmetic is rounded, and special cases give
infinities or NaN instead of exceptions. `Compile(...)` without type argument stays exact. Details:
[Compiled functions](../articles/compiled-functions.md). User functions get floating-point versions with
`FunctionRegistry.RegisterNumeric<T>` or `EvaluationContext.WithNumericFunction<T>`; `NumericCompileOptions.Fast` opts in to
rewrites that may change rounding.
Single calls are turned into IL after 64 calls, or at once by `Prepare()`
([Compiled form](../articles/compiled-functions.md#compiled-form-for-single-calls)).
`CompiledRecursion<T>` does the same for recursions with state ([Recursions](../articles/compiled-functions.md#recursions)).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileDouble)]

## Rule-based simplification

`SimplificationEngine` applies a prioritised list of `ISimplificationRule` objects to the tree until nothing
changes or `SimplificationContext.MaxSteps` (default 1000) is reached. Rules are built from patterns
(`Pattern.Var`, `Pattern.Add`, `AdvancedPattern.CommutativeAdd`, ...) and a replacement function; `CreateDefault()`
registers `AlgebraicRules.All` (identities, self-subtraction $x - x = 0$, $x + x = 2x$, negation rules, constant
folding), `CreateArithmetic()` only the arithmetic subset. `SimplifyWithDetails` records a trace of every application. Unlike
`Simplify()` it does not reorder terms; it rewrites only what its patterns match.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SimplificationEngineRules)]

## Equation solving

For systems, conditions and an automatic choice of the method use `Solver.Solve` or `Problem`, see
[Solving problems](../articles/solving.md). This section describes the solver for one equation.

`EquationSolver.Solve(f, "x")` takes an expression $f$ meaning $f(x) = 0$ and returns a `SolutionResult`: the solutions
as expressions, the method (`SolutionMethod`, with its readable text in `Description`), an exactness flag and the transformation steps (text). If $f$ is a polynomial in $x$
the solution is exact; the coefficients are collected with exact arithmetic (they may contain other variables, then
only linear and quadratic equations are solved).

Conditions and the equation solver agree on waves of a reciprocal, absolute values and roots of squares. Where every
number of a half line solves the equation, the result is an identity (`SolutionMethod.Identity`) with its bound in
`Requirements`. Conditions with infinitely many solutions combine with `|` and `&` where they have a common period:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SolverAgreementExamples.cs#SolverAndCondition)]

**Linear:** $ax + b = 0 \Rightarrow x = -b/a$.

**Quadratic** $ax^2 + bx + c = 0$ with the discriminant $D = b^2 - 4ac$:

$$
x_{1,2} = \frac{-b \pm \sqrt{D}}{2a}, \qquad
D > 0:\ \text{two real roots},\quad D = 0:\ \text{one double root},\quad D < 0:\ \text{two conjugate complex roots}.
$$

For rational coefficients the square root is simplified to $k\sqrt{m}$ with squarefree $m$, so $x^2 - 8 = 0$ gives
$\pm 2\sqrt 2$, and perfect squares give rational roots. Complex roots are written with the variable `i` as
imaginary unit.

**Cubic** $ax^3 + bx^2 + cx + d = 0$: first the rational roots (rational root theorem: every rational root is $\pm p/q$ with
$p \mid d$ and $q \mid a$) are removed. For the rest substitute $x = t - \tfrac{b}{3a}$ to obtain $t^3 + pt + q = 0$ with

$$
p = \frac{3ac - b^2}{3a^2}, \qquad q = \frac{2b^3 - 9abc + 27a^2d}{27a^3}, \qquad \Delta = \frac{q^2}{4} + \frac{p^3}{27}.
$$

For $\Delta > 0$ Cardano's formula gives one real root $t = \sqrt[3]{-q/2 + \sqrt\Delta} + \sqrt[3]{-q/2 - \sqrt\Delta}$ and a complex pair;
for $\Delta < 0$ there are three real roots (the *casus irreducibilis*), given without complex numbers by the trigonometric method

$$
t_k = 2\sqrt{-\tfrac{p}{3}}\,\cos\!\left(\tfrac13 \arccos\!\left(\tfrac{3q}{2p}\sqrt{-\tfrac{3}{p}}\right) - \tfrac{2\pi k}{3}\right), \quad k = 0, 1, 2 .
$$

The numerical approximations of these closed forms (`CubicFormula.Roots`, `CubicRoot.Approximation`, and likewise
`AlgebraicNumber.Approximate`) are rounded to the requested decimals; a part below about $10^{-5}$ keeps that many digits
relative to its size, so the root $t \approx 10^{-40}$ of $x^3 + x - 10^{-40}$ is not reported as $0$.

**Quartic:** after $x = y - \tfrac b{4a}$ the equation is $y^4 + py^2 + qy + r = 0$. If $q = 0$ it is biquadratic: solve
$z^2 + pz + r = 0$ and take $y = \pm\sqrt z$. Otherwise Ferrari's method uses a positive root $m$ of the resolvent cubic
$8m^3 + 8pm^2 + (2p^2 - 8r)m - q^2 = 0$ and solves the two quadratics
$y^2 \mp \sqrt{2m}\,y + \tfrac p2 + m \pm \tfrac{q}{2\sqrt{2m}} = 0$.

Irrational roots stay symbolic (`sqrt` as the power $x^{1/2}$, `cbrt`, `arccos`, `cos`, $\pi$) and evaluate to the
requested digits; complex roots are written $a + b\,i$ with the variable `i`. For higher degrees all rational roots are found and removed; a remaining factor of degree $\ge 5$ is
factored over $\mathbb{Q}$ (next section), factors of degree $\le 4$ are solved by the formulas above, and the roots of
irreducible factors $f$ of degree $n \ge 5$ (for which no general solution in radicals exists) are returned exactly as
<xref:AxiomSharp.Core.Solving.RootOfExpression> values $\operatorname{RootOf}(f, k)$, $k = 0, \dots, n - 1$: the real roots first in
increasing order, then the non-real ones by real and imaginary part, numbered with pairwise disjoint isolating disks (next
section). $\theta = \operatorname{RootOf}(f, k)$ generates the number field $\mathbb{Q}(\theta) \cong \mathbb{Q}[x]/(f)$ (`Field`,
`ToNumberFieldElement()`), in which arithmetic is exact ($\theta^5 = \theta + 1$ for $f = x^5 - x - 1$). A real root evaluates to
`EvaluationContext.Digits` digits, `Approximate(digits)` gives any root with its guaranteed error bound, and a non-real root
reports the variable `i` (like all complex solutions), so filters for real solutions keep working. Its real and imaginary parts, and those of
any polynomial $r(\theta)$ with rational coefficients, are real numbers of their own: <xref:AxiomSharp.Core.Solving.AlgebraicPartExpression>
($\operatorname{Re} r(\theta)$, $\operatorname{Im} r(\theta)$, evaluable to any number of digits). Only a factor that could
not be proven irreducible (degree $\gt 16$, see below) still gives approximations with `IsExact = false`.
`SolveSystem` solves linear systems exactly by Gauss-Jordan elimination (a singular system has no unique solution and
returns no solutions). Its solutions are one tuple in the order of the unknowns. Domains and required guards of the unknowns
apply to it: one disallowed value discards the whole tuple (reason in `Discarded`), and what a symbolic tuple needs is
listed in `Requirements`, also for guards that relate several unknowns.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveEquations)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#QuinticRootOf)]

**Sums over all roots.** <xref:AxiomSharp.Core.Solving.RootSumExpression> is the exact sum $\sum_{f(\alpha) = 0} g(\alpha, x)$ over the complex roots of a
square-free $f \in \mathbb{Q}[\alpha]$. `Simplify()` adds up a summand that is a rational function of $\alpha$ alone: the sum is a trace in
$\mathbb{Q}[\alpha]/(f)$ and therefore rational, $\sum_{\alpha^4 + \alpha + 1 = 0} \alpha^3 = -3$. `RootSumExpression.Of` also takes coefficients with letters
(`IsParametric`; the caller ensures simple roots): it evaluates with numbers for the letters and becomes the rational sum when they are substituted, and
differentiating by a letter in $f$ throws. Integrals and inverse transforms return such sums,
see [Integration](calculus.md#integration).

**Equations with one invertible function.** If $x$ occurs only inside one function application $u = F(g(x))$
(the same $u$ everywhere, e.g. $2\sin^2 x - \sin x - 1 = 0$ or $(e^x)^2 - 3e^x + 2 = 0$), the solver substitutes $t = u$,
solves the polynomial equation in $t$ (if the equation is rational in $t$, such as $\frac{1}{\sqrt x + 1} = \frac13$, the
numerator is solved and roots at which a denominator vanishes are discarded), inverts $F$ for every real root $t_i$ and solves $g(x) = F^{-1}(t_i)$ (again a
polynomial, or another such function). The real inverses, with $k \in \mathbb{Z}$:

$$
\begin{aligned}
e^{g} = c &\iff g = \ln c \quad (c > 0), & \ln g = c &\iff g = e^{c},\\
a^{g} = c &\iff g = \frac{\ln c}{\ln a} \quad (a > 0,\ a \ne 1,\ c > 0), & g^{p/q} = c &\iff g = c^{q/p} \quad (q \text{ even: } c \ge 0),\\
\sin g = c &\iff g = \arcsin c + 2k\pi \ \vee\ g = \pi - \arcsin c + 2k\pi, & \cos g = c &\iff g = \pm\arccos c + 2k\pi \quad (|c| \le 1),\\
\tan g = c &\iff g = \arctan c + k\pi .
\end{aligned}
$$

Periodic solutions contain an integer, normally $k$. If the problem uses $k$ itself, say as a wavenumber or a spring
constant, the first free letter of $n, m, j, l$ takes its place, so $\sin(x - k) = 0$ has the members $k + n\pi$.
`SolutionResult.Parameters` names it, and `Conditions` holds `integer` of it under that name. Roots $t_i$ outside the range of $F$
(e.g. $e^x = -1$, $\sin x = 2$) give no solution; for $g^{2m/q} = c$ both $\pm c^{q/(2m)}$ are returned. The same algorithms
are available as the solution methods `LinearSolutionMethod`, `QuadraticSolutionMethod`, `PolynomialSolutionMethod`
(`CanSolve` checks the degree) and `ExponentialSolutionMethod`, `LogarithmicSolutionMethod`, `TrigonometricSolutionMethod`
(`CanSolve` checks the kind of the single function).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveFunctionEquations)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveRationalInFunctions)]

**One function after an identity.** Several different kernels are reduced to one when they are powers of the same function:

* **Exponentials of one base.** $a^{g_i}$ with $a = r^{m_i}$ for one $r$ (or all $e^{g_i}$), where the non-constant parts of the
  polynomials $m_i g_i$ are rational multiples $n_i u$ of one polynomial $u$: then $a^{g_i} = r^{c_i} t^{n_i}$ with $t = r^{u}$
  and the constant parts $c_i$. So $4^x = t^2$, $2^{2x+1} = 2t^2$ and $e^{-x} = 1/t$ for $t = 2^x$ resp. $e^x$.
* **Trigonometric functions of one argument.** $\cos^2 g = 1 - \sin^2 g$ (or $\sin^2 g = 1 - \cos^2 g$) when the replaced function
  occurs in even powers only; with $\tan g = t$ also $\cos^2 g = 1/(1 + t^2)$.

* **Hyperbolic functions.** $\sinh g = \frac{e^{g} - e^{-g}}{2}$, $\cosh g = \frac{e^{g} + e^{-g}}{2}$ and
  $\tanh g = \frac{\sinh g}{\cosh g}$ turn the equation into one in exponentials, so $\cosh x = 2$ gives
  $x = \ln(2 \pm \sqrt 3)$ and $\tanh x = 2$ has no real solution.

The equation in $t$ may be rational: its numerator is solved, roots at which the denominator vanishes are discarded, and the
function is inverted as above. The recorded steps show the substitution.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveSubstitutedEquations)]

**Multiple angles and both functions.** If $\sin n_i u$, $\cos n_i u$, $\tan n_i u$ with integers $n_i$ (at most 8 in absolute
value) of one polynomial $u$ occur, the multiple angles are expanded in $s = \sin u$ and $c = \cos u$,

$$
\sin 2u = 2sc, \qquad \cos 2u = c^2 - s^2, \qquad f((n+1)u) = 2c\, f(nu) - f((n-1)u) \quad (f = \sin, \cos),
$$

and $c^2 = 1 - s^2$ leaves $A(s) + c\,B(s) = 0$. A common factor of $A$ and $B$ is split off (or only $c$ remains, if that
is possible); otherwise $A^2 = (1 - s^2) B^2$ is solved and the sign of $c = -A/B$ picks $u = \arcsin s + 2k\pi$ or
$u = \pi - \arcsin s + 2k\pi$, so squaring adds no roots. Angles at which a denominator or a tangent is undefined are
discarded, and two angles that differ by $\pi$ are reported as one family $u_0 + k\pi$.

**Amplitude-phase form.** An equation that is linear in the two, $a \sin u + b \cos u = c$ with constants $a, b \ne 0$, is
written as

$$
R \sin(u + \varphi) = c, \qquad R = \sqrt{a^2 + b^2}, \quad \varphi = \operatorname{atan2}(b, a),
$$

with exact $R$ and $\varphi$ ($\arctan \frac ba$, shifted by $\pi$ for $a < 0$). There is no solution for $|c| > R$; for
$c = 0$ the one family is $u = -\varphi + k\pi$, otherwise $u = \arcsin \frac cR - \varphi + 2k\pi$ or
$u = \pi - \arcsin \frac cR - \varphi + 2k\pi$. So $\sin x = \cos x$ gives $x = \frac\pi4 + k\pi$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveAngleEquations)]

**Shifted angles.** Arguments $n_i u + c_i$ with constants $c_i$, such as $x + 1$ or $x + \frac\pi3$, are expanded with the
addition theorems

$$
\sin(v + c) = \sin v \cos c + \cos v \sin c, \qquad \cos(v + c) = \cos v \cos c - \sin v \sin c, \qquad
\tan(v + c) = \frac{\sin(v + c)}{\cos(v + c)},
$$

where $\sin c$ and $\cos c$ stay exact expressions. With irrational coefficients the equation must be in one of the two
functions alone, linear in both (amplitude-phase form), or of degree two in both without linear terms (solved in $2u$).
So $\sin(x + 1) = \cos x$ gives $x = \frac\pi4 - \frac12 + k\pi$, and $\tan(x + 1) = \tan x$ has no solution.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveShiftedAngles)]

**Two waves of equal amplitude.** $a f(P) + b g(Q) = 0$ with $f, g \in \{\sin, \cos\}$, rational $|a| = |b|$ and linear
arguments $P, Q$ with constant coefficients is solved through equal sines or cosines, without expanding the shifts:

$$
\cos P = \cos Q \iff P = \pm Q + 2\pi k, \qquad
\sin P = \sin Q \iff P = Q + 2\pi k \ \text{or}\ P = \pi - Q + 2\pi k .
$$

So $\sin 2(x + 1) + \sin x = 0$ gives $x = \frac{2\pi k - 2}{3}$ and $x = \pi - 2 + 2\pi k$, and
$\sin x = \sin \sqrt2 x$ is solved as well. With equal slopes one of the two branches has no $x$: it holds for no $x$, or
for every $x$ at special values of the letters, which `Requirements` then excludes, as for
$\sin(x + k) - \cos(x - k) = 0$ with $x = \frac\pi4 + k'\pi$ if $\sin(k - \frac\pi4) \ne 0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveEqualWaves)]

**Equal sides.** Two more forms with two terms, where $F, G, f, g$ are polynomials with rational coefficients, $a, b$ positive
rationals or $e$, and $c_1, c_2$ rational factors:

$$
\begin{aligned}
c_1 a^{F} = c_2 b^{G} &\iff F \ln a - G \ln b + \ln \frac{c_1}{c_2} = 0 \quad (c_1 c_2 > 0),\\
\ln f = \ln g &\iff f = g \ \text{and}\ f > 0 .
\end{aligned}
$$

For $c_1 c_2 < 0$ there is no real solution. If $a$ and $b$ are powers of one rational, the exponents are compared directly,
so $4^x = 8^{x+1}$ gives the rational $-3$. Otherwise the logarithms stay exact in the solution; the equation may then be
at most quadratic in $x$, and a negative discriminant means no real solution. Roots of $f = g$ with $f \le 0$ are dropped.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveEqualSides)]

**One logarithm of a product.** Logarithms with a base ($\log_b u = \ln u/\ln b$, bases that are powers of one rational,
`Fn.Log2` and `Fn.Log10` included), several logarithms and a common constant factor are combined first. The arguments may be quotients of polynomials,
$\log_2((1-x)/x) = 0$ gives $1/2$, and $\log_b u = c$ gives $u = b^c$. Every candidate is checked against the arguments of
the original equation; rejected ones are listed in the steps. A logarithm of a number that is not positive makes the
equation nowhere defined over the reals. If both sides become equal ($\ln x^2 = 2 \ln x$), the method is `Identity`: no
single values are listed, and `Requirements` holds the conditions that every solution satisfies, without those that
another one implies (for $\ln x^2 = 2 \ln x$ only $x > 0$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveLogarithmsWithBase)]

**Conditions of the equation as written.** A part that simplification removes still restricts the roots: with
$(x+3)(x-1) + \ln x - \ln x = 0$ the root $-3$ is listed under `Discarded`, and $x/x - 1 = 0$ is an `Identity` for
$x \ne 0$. This covers denominators, even roots, logarithms, the trigonometric and inverse functions with gaps and
$W$, in equations, inequalities and systems.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveAsWritten)]

**Logarithms of quotients in inequalities and systems.** Since $\ln$ increases, $a \ln u + c > 0$ with $a > 0$ is
$u > e^{-c/a}$ where $u > 0$, also for $\log_2$ and $\log_{10}$; an irrational end that is not a number like $e$ alone is
given as a rational approximation and `IsExact` is false. A system of two equations is solved by substitution through
whichever equation and unknown can be isolated.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveLogarithmOfQuotient)]

**Polynomials in one logarithm.** With degree two or more in $t = \log_b u$, the polynomial is solved for $t$ and
$u = b^{t}$, so $\log_2^2 x = 4$ gives $4$ and $\frac14$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveSquaredLogarithm)]

**A logarithm next to a linear term.** $\ln x + m x = c$ is $w e^w = m e^c$ with $w = m x$, so
$\ln x + x = 3$ gives $W(e^3)$. Where no closed form exists but the real roots can be isolated by interval arithmetic,
the method is `Roots isolated, no closed form`: no values are listed, the steps give the intervals, and
`SolutionGoal.NumericalSolution` returns the approximations. `No solution found` means undecided, not that there is none.

**An empty list.** It means that there is no solution only if `SolutionResult.HasNoSolution` is true, as for
$\sec x = 0$. Otherwise the text form writes `[?]`: no method decided, the search was not complete, or the roots have no
closed form, as for $\Gamma(x) = 2$. Reciprocal waves are solved exactly: $\cot u = c$ gives
$u = \frac\pi2 - \arctan c + k\pi$, and $\sec$ and $\csc$ are the reciprocals of $\cos$ and $\sin$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveLogarithmPlusLinear)]

**Sums of logarithms of numbers.** `Simplify` decides whether $\sum r_i \ln q_i$ (rational $r_i$, rational $q_i > 0$, also
over $\ln b$) is zero: the numbers are split by greatest common divisors into pairwise coprime integers, whose logarithms
are linearly independent over the rationals. Over $\ln b$ the sum is compared with $\ln b$ itself and replaced by its value
if that is rational: $\log_2 8 = 3$, $\log_4 8 = 3/2$, $\log_6 4 + \log_6 9 = 2$. A zero sum becomes $0$, $\ln 8 + \ln 3 - 3 \ln 2$ becomes $\ln 3$; a sum that
would not get shorter stays as written. Quotients that differ only in numeric factors are like terms:
$\frac{5/6}{\frac12 \ln 2} - \frac{5/3}{\ln 2} = 0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SimplifyLogarithms)]

**Logarithm identities.** If every logarithm has a monomial argument $c x^n$, then on each sign of $x$ on which all $c x^n$
are positive $\ln(c x^n) = \ln|c| + n t$ with $t = \ln|x|$, so $\ln x^2 = 2 \ln |x|$ and $x = \pm e^{t}$. Otherwise a
linear combination of logarithms of polynomials with rational coefficients becomes one logarithm,

$$
\sum_i n_i \ln u_i = K \iff \prod_i u_i^{n_i} = e^{K} \quad (\text{all } u_i > 0),
$$

and roots at which some $u_i \le 0$ are dropped (with $K \ne 0$ the equation may be at most quadratic).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveLogarithmEquations)]

**Radicals.** With one radical $r = \sqrt[n]{p(t)}$ ($n \le 6$), where $t$ is $x$ or one function $F(x)$ that replaces every
occurrence of $x$, an equation that reads $a(t) + b(t)\, r^j = 0$ after clearing denominators is solved by raising
$-a = b\, r^j$ to the power $n$:

$$
(-a)^n = b^n p^j .
$$

Raising to a power can add roots, so each one is checked exactly: for even $n$ the radicand must be $\ge 0$, and $b\, r^j$
must have the sign of $-a$. Then $F$ is inverted. So $\sqrt{x + 1} = x - 1$ gives only $x = 3$, and
$\sqrt{e^x + 1} = e^x - 1$ gives $t = 3$ (not $t = 0$), that is $x = \ln 3$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveRadicalEquations)]

**Powers of one polynomial.** Several radicals $p(x)^{k_i/n_i}$ of the same $p$ are integer powers of one $t = \sqrt[n]{p}$, where $n \le 12$ is the least
common multiple of the $n_i$. If $x$ also occurs outside the radicals, $p = c x + d$ is needed and $x = (t^n - d)/c$. So $x^{2/3} - x^{1/3} = 1$ becomes
$t^2 - t = 1$ and gives $x = 2 \pm \sqrt 5$. For even $n$ negative $t$ are dropped. Letters are allowed: $\frac{a}{x + \sqrt x} = 1$ becomes $t^2 + t = a$
and gives $x = \frac14 (\sqrt{4a + 1} - 1)^2$; `RequirementsOf` returns the conditions, here $\sqrt{4a + 1} \ge 1$ and that the denominator is not zero.
A solution whose condition no real $a$ satisfies is discarded.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveRationalPowers)]

**Two radicals.** With two different radicals $r = \sqrt[n]{p(t)}$ and $s = \sqrt[m]{q(t)}$, $n m \le 12$, the cleared equation
is $N(t, r, s) = \sum_{i \lt n,\, j \lt m} c_{ij}(t)\, r^i s^j = 0$. The product of $N$ over all complex values of both roots no
longer contains a radical,

$$
P(t) = \prod_{\omega^n = 1} \prod_{\eta^m = 1} N(t, \omega r, \eta s),
$$

and is computed as the determinant of multiplication by $N$ in the basis $r^i s^j$ (the same polynomial as the iterated
resultant). Each real root of $P$ is kept only if the radicands of the even roots are $\ge 0$ there and $N$ vanishes with
the real roots, while the denominator does not. Signs and zeros are proven by [exact real arithmetic](#real-numbers), never
read off a floating-point value. A second argument settles roots of higher degree: $P$ vanishes at the candidate, so if every
factor with $(\omega, \eta) \ne (1, 1)$ is proven nonzero there, the factor with the real roots must be zero. In this way
$\sqrt{x^2 + 1} - \sqrt x = 2$ is solved exactly by the larger real root of
$(x^2 - x - 3)^2 = 16 x$. If one candidate stays undecided, the whole equation is left to the later methods.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveTwoRadicalEquations)]

**Range of the inner argument.** A periodic family $g(x) = v_0 + P k$ is real only while the right-hand side lies in
the range of $g$. For a quadratic or even-power $g$, $e^{h}$, an even root and constant multiples or shifts of these, the
index is shifted (or reversed) so that exactly $k \ge 0$ remains, and `Requirements` states it: $\sin x^2 = \frac12$
gives $x = \pm\sqrt{\pi/6 + 2k\pi}$ and $\pm\sqrt{5\pi/6 + 2k\pi}$ with $k \ge 0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveRestrictedFamilies)]

**Parameters on the right-hand side.** If a family contains a letter, the index cannot be shifted; instead `Requirements`
lists the conditions on the parameter and $k$ under which a member is a real root: $|a| \le 1$ for $\sin u = a$ and
$\cos u = a$, $c \ge 0$ for an even root equal to $c$, and the bounds of the range of $g$ for every family. So
$\sin x^2 = a$ gives $x = \pm\sqrt{\arcsin a + 2k\pi}$ and $\pm\sqrt{\pi - \arcsin a + 2k\pi}$, where each pair is real
only if its radicand is $\ge 0$.

**Which solution needs what.** `Requirements` is the common list of all conditions; `RequirementsOf(solution)` gives
the ones of a single root or family, so for $\sin x^2 = a$ each of the four families has its own radicand condition to
check for the member in question. Neither list repeats a condition, keeps a weaker one next to a stronger one on the
same expression ($u \gt 0$ replaces $u \ne 0$), or keeps one that always holds ($e^{a} \ne 0$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveRequirementsPerSolution)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveParameterFamilies)]

**Products, ranges and reciprocals.** A product with a factor $a\sin(px+q)+b$ or $a\cos(px+q)+b$ is $0$ where one of its
factors is, provided every factor is defined for all real $x$ (other factors: polynomials and $a e^{px+q}+b$); a single
root that a family contains is not listed twice. $\operatorname{erf} g$ and $\tanh g$ lie strictly between $-1$ and $1$, so a
value outside has no solution. $e^{g} = c$ with a quotient $g$ of polynomials means $g = \ln c$, which $\frac1x = 0$ never is.
$\sin \frac{r}{x^2} = c$ gives $x = \pm\sqrt{r/u}$ for the values $u$ of the sign of $r$, so $k \ge 0$. $\sqrt{u^2}$ is $|u|$,
so $\sqrt{x^2} = x$ is the condition $x \ge 0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveProductsAndRanges)]

### Periodic inequalities

If $x$ occurs in all inequalities of a system only inside $\sin$, $\cos$, $\tan$, $\cot$, $\sec$ or $\csc$ of $px+q$, both the
inequalities and their domain repeat with a common period $T$. They are solved on a window around $[0, T)$, and the part
in $[0, T)$ is the whole answer, a `PeriodicIntervalSet` $\bigcup_{k \in \mathbb{Z}} (C + kT)$ with the smallest period of the
set. So $\sin x > \tfrac12$ is $(\frac\pi6 + 2k\pi, \frac{5\pi}6 + 2k\pi)$, and $\sin^2 x > \tfrac14$ has the period $\pi$. If the
set is empty or $\mathbb{R}$, the result is an ordinary `Solution`. A domain of the variable that is bounded cuts the set to
finitely many intervals.

Bounds such as $0 < x < 10$ together with a periodic inequality give finitely many intervals, and a bound may lie on a zero:
$\sin x > 0$ there is $(0, \pi) \cup (2\pi, 3\pi)$. A bounded domain of the variable serves as such a bound. A bound on one side
only, or an interval that does not repeat beside an alternative, gives a mixed result: `InequalityResult.Mixture` is a
`PeriodicMixture` of the periodic set `Repeating` and the finitely many intervals `Rest`, joined or intersected (`IsUnion`).
`Contains` decides points; `Solution` throws, since no list of finitely many intervals exists. Nested combinations such as
`(sin(x) > 0 | x > 5) & x < 20` follow the laws of sets; a union then is $(P \cap W) \cup R$ with the bounded or half-bounded
`Window` $W$ of the periodic part.

A letter in the shift, as in $\sin(x - k) > 0$, gives `InequalityResult.Shifted`, a `ShiftedPeriodicSet`: the set for the
shift $0$ moved by $k$. `At(k.Is(5))` returns the ordinary periodic set. In equations such as
$\sin(x - k) + \cos(x - k) = 0$ the shift stays in the family.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/Package115Examples.cs#shifted-sets)]

Parts that the intervals cover anyway are removed from the periodic set, so $(P \cup I) \cap (Q \cup I)$ is
$(P \cap Q) \cup I$.

In joint conditions (`&`) a letter may also stand where the description splits into cases. The result is then
`InequalityResult.Parametric`, a `ParametricPeriodicSet`: its `Cases` with their conditions `When`, the linear `Bounds`
intersected with them, and the index $n$. `At(k.Is(-3))` gives the ordinary result for values of the letters.

* **A shift next to a bound**, $\sin(x - k) > 0 \wedge x > 0$: the intervals are moved by $k$ and numbered by $n$; `First`
  and `Last` are the first and last index that meets the bound, written with `floor` and `ceil`, and the bound cuts the first
  interval.
* **A letter in front**, $\sin(kx) > 0$: cases $k > 0$, $k < 0$, where dividing by $k$ turns the order of the ends round, and
  $k = 0$, where the argument no longer contains $x$.
* **Two shifts**, $\sin(x - k) > 0 \wedge \sin(x - m) > 0$: with $t = x - k$ the second set is moved by $d = (m - k) \bmod T$
  against the first, $T$ the common period. The order of the ends changes only where an end of one set meets an end of the
  other, so there are finitely many such values of $d$, and between two of them the ends are fixed expressions.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#ParametricPeriodic)]

Parts whose periods have a rational quotient, such as $\sin x$ and $\sin 2x$, repeat with their common period and need no
cases. If the quotient is irrational, as for $\sin x$ and $\cos(\sqrt2\,x)$, nothing repeats and the refusal says so; with
bounds on both sides the intervals are finitely many and are listed. Other places of a letter, such as alternatives (`|`),
different letter factors or more than two shifts, are refused with the reason.

A quotient of logarithms of powers of one base is simplified to its rational value. `gamma(x+h) = c` with rational $c$ on
$x + h > 0$ is solved completely: $\Gamma$ is convex there with minimum $0.8856\ldots$ and is at least 1 outside $(1, 2)$,
so a smaller $c$ has no solution or two certified ones in $(1, 2)$, and $c \ge 1$ has exact integer roots where $c$ is a
factorial. $\Gamma(g) = 0$ has no solution. On the whole line other values have infinitely many negative solutions, which
are not listed.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/Package115Examples.cs#log-gamma)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/Package115Examples.cs#gamma-below-one)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#PeriodicMixtures)]

Without bounds, if every inequality is $a\,F(px+q) + b \mathrel{R} 0$ with one trigonometric $F$, rational $a$ and a constant $b$ that
$F$ crosses, no root is searched: the ends are $\arcsin$, $\arccos$, $\arctan$ or $\operatorname{arccot}$ of the threshold and
the poles of $F$, moved by $px+q$ (`Method` is then `EquationSolver`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#PeriodicInequalities)]

### Mixed transcendental equations

Equations that mix a function with the bare variable ($\sin x = x$, $e^x + x = 1$) have no closed form in general. The solver finds
all their real roots by the [interval Newton method](#certified-real-roots). If it proves that the list is complete and every root has a
simple closed form, the result is exact, even for the default goal. Otherwise the roots are returned for `SolutionGoal.NumericalSolution`
with `IsExact = false`. `IsComplete` tells whether other real roots are excluded.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#MixedTranscendental)]

### Certified real roots

`CertifiedRoots.Find(f, x)` returns all real roots of $f$ on the whole line, `CertifiedRoots.Find(f, x, a, b)` those in $[a, b]$, with a proof that
none is missing. Ranges for which the proof fails are listed in `Undecided`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#CertifiedRoots)]

The method computes with intervals whose ends are always rounded outwards, so the result contains every possible value:

* **No root.** $0 \notin f(X)$ proves that $X$ has no root. The enclosure
  $f(X) \subseteq f(m) + f'(m)(X - m) + \frac12 f''(X)(X - m)^2$ with the midpoint $m$ becomes sharp quickly when $X$ shrinks. The derivatives
  come from automatic differentiation.
* **Exactly one root.** If $0 \notin f'(X)$, $f$ is strictly monotone on $X$. Opposite signs at the ends prove one root, equal signs none. The
  interval Newton step $N(X) = m - \frac{f(m)}{f'(X)}$ contains the root and shrinks $X$ to about 15 digits. Further Newton steps give 40.
* **Multiple roots.** No finite accuracy shows that a value is exactly $0$. Simple closed forms $c$ (fractions, multiples of $\pi$, square roots,
  logarithms, powers of $e$) are tried: if $f(c) = \dots = f^{(m-1)}(c) = 0$ exactly and $0 \notin f^{(m)}(X)$, then $c$ is the only root in
  $X$ and has multiplicity $m$.
* **Unbounded ranges.** If $f^{(n)}$ has one sign on $[a, \infty)$ and $f(a), \dots, f^{(n-1)}(a)$ have the same one, there is no root in $[a, \infty)$.
* **Poles.** $f = \frac ND$ is searched through $N$; a root of $N$ counts only where $f$ is defined.

A box that is not settled is divided. $\sin x = 0$ has infinitely many roots, so a search on the whole line stays incomplete; give a range then.

`erf` is enclosed by its monotony. The step functions `sign`, `floor`, `ceil`, `round`, `frac` and `heaviside` are enclosed by
their hull where a jump lies inside a box, without a derivative, so a jump is never taken for a root and never hides one.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#JumpFunctionRoots)]

Systems $f_1 = \dots = f_n = 0$ with as many equations as unknowns: `CertifiedSystems.Find(equations, unknowns, a, b)` returns every
solution in the cube $[a, b]^n$, each with a box that proves it. A box without a solution is excluded when some $f_i(X)$ misses $0$; the
Krawczyk operator $K(X) = m - Y f(m) + (I - Y J(X))(X - m)$, with the Jacobian matrix $J(X)$ enclosed over the box and
$Y \approx J(m)^{-1}$, contains every solution in $X$. $K(X)$ strictly inside $X$ proves exactly one solution. Short fractions that solve
the system exactly come out exact. Solutions with a singular Jacobian matrix, such as a line that touches a parabola, stay in undecided
boxes (`IsComplete` is then `false`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#CertifiedSystems)]

`CertifiedRoots.IsContinuousOn(f, x, a, b, out gap)` proves that $f$ is continuous on $[a, b]$ (every piece of a
subdivision has a finite enclosure), or finds a point `gap` of $[a, b]$ where $f$ is not defined: a proved root of the
denominator at which the numerator is proved not to vanish. Definite integrals use it before the fundamental theorem.

Every step is reported through `Steps` (see [Evaluation](../articles/evaluation.md)): wrap the call in `Steps.Capture`
to get the worked solution, with the rule or formula of each step:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#SolveWithSteps)]

### Lambert W

The Lambert $W$ function is the inverse of $w \mapsto w e^w$. It has two real branches, both built in:

| Name | Factory | Domain | Range |
|---|---|---|---|
| `lambertw` ($W_0$) | `Fn.LambertW` | $u \ge -\frac1e$ | $w \ge -1$ |
| `lambertwm` ($W_{-1}$) | `Fn.LambertWm1` | $-\frac1e \le u < 0$ | $w \le -1$ |

`RationalMath.LambertW(u, digits)` and `RationalMath.LambertWm1(u, digits)` compute them with any number of digits. An argument within
$10^{-2d}$ of $-\frac1e$ (with $d$ digits) counts as $-\frac1e$, so a rounded $-e^{-1}$ stays in the domain.
`Simplify` knows $W_0(0) = 0$, $W_0(e) = 1$, $W_0(-e^{-1}) = W_{-1}(-e^{-1}) = -1$ and $W(r e^r) = r$ on the range of the branch.
The derivative is $\frac{e^{-W(u)}}{1 + W(u)}$ and an antiderivative is $u W(u) - u + e^{W(u)}$.

The solver uses the branches for equations in one unknown:

* $(a x + b) e^{k x} = c$,
* $x \ln x = c$,
* $a^x = b x + d$, such as $e^x + x = c$,
* $x^x = c$, for $x > 0$ only.

Each is reduced to $w e^w = u$: there is no real solution for $u < -\frac1e$, one for $u = -\frac1e$ (a double root) or $u \ge 0$, and two
for $-\frac1e < u < 0$. The position of $u$ is proved with exact arithmetic; if it cannot be proved, the equation is left to the other
methods.

Other letters are parameters. Then both branches are returned, and `RequirementsOf` gives for each the conditions under which it is a root:
$u \ge -\frac1e$ for $W_0$, $-\frac1e \le u < 0$ for $W_{-1}$, and what the reduction needs, such as $a \ne 0$ and $k \ne 0$ for
$(a x + b) e^{k x} = c$ or $a \ne 0$ for $e^x = a x + b$. At $u = -\frac1e$ both are the same root $w = -1$. Assumptions on the letters remove
branches that can never hold. If a case such as $a = 0$ is left open, the result has `IsComplete = false`. The base of $a^x$ must be a number
or an exact constant.

For $x^x = c$ the result has `IsComplete = false`, because a negative integer $x$ can solve it too
($(-2)^{-2} = \frac14$). Without letters, a simple exact value is preferred to a $W$ form ($x e^x = e$ gives $1$).

Inequalities with `lambertw` or `lambertwm` cut the line at the ends of the domain, $u = -\frac1e$ (and $u = 0$ for $W_{-1}$), so
`Fn.LambertWm1(a) < 0` gives $[-\frac1e, 0)$. An end that has no exact form is a certified approximation, and `ToIntervals` then returns
`null` instead of a set.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#LambertW)]

### Polylogarithm

`Fn.PolyLog(s, u)` (or `Expression.PolyLog`) is $\operatorname{Li}_s(u) = \sum_{k \ge 1} u^k/k^s$ for an integer order $s$, continued to all real $u \le 1$. Orders $s \le 1$
are elementary and returned in that form; $s \ge 2$ is the function `polylog{s}`, evaluated to any number of digits by `RationalMath.PolyLog(s, u, digits)`,
differentiated by $\operatorname{Li}_s' = \operatorname{Li}_{s-1}/u$ and typeset as $\mathrm{Li}_s(u)$. `Simplify` gives the classical values at $0$, $\pm1$ (even powers of $\pi$,
otherwise `zeta(s)`) and, for $s = 2, 3$, at $\frac12$. There is no real value for $u \gt 1$. `Real.PolyLog(s, u)` is the same function for the constructive reals: orders $s \le 1$ are composed
from logarithm and field operations, $s \ge 2$ is enclosed to whatever precision a comparison or `ToString(digits)` asks for, and
`Real.FromExpression` accepts `polylog{s}`. An argument that cannot be told apart from $1$ counts as $1$.

**Rational orders.** `RationalMath.PolyLog(s, u, digits)` and `Expression.PolyLog(s, u)` also take a non-integer rational $s$ (the function
`polylog{p}/{q}`, for example `polylog3/2`). For $s \gt 0$ the argument satisfies $-1000 \le u \le 1$ ($u = 1$ needs $s \gt 1$, where the value is
$\zeta(s)$), for $s \lt 0$ $|u| \le \frac34$; $|s| \le 100$, the denominator is at most $100$. The error bound is proven: for small $|u|$ the series
with a geometric tail bound, for $u = -M \lt -\frac12$ the representation $\operatorname{Li}_s(-M) = -M\int_0^M \frac{d\mu(t)}{1+t}$ with the
positive measure $\mu$ that has the moments $M^k/(k+1)^s$, evaluated with weights from the Chebyshev polynomial $T_n(1 - 2t/M)$ (error at most
$M/T_n(1 + 2/M)$), and for $u \gt \frac12$ the duplication formula $\operatorname{Li}_s(u) = 2^{1-s}\operatorname{Li}_s(u^2) - \operatorname{Li}_s(-u)$.
The degree $n$ grows like the number of digits times $\sqrt M$ and is limited to $4000$; outside these ranges a `NotSupportedException` is thrown.
`Real.PolyLog` and `Simplify` handle integer orders only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#PolyLog)]

## Polynomials of any degree

<xref:AxiomSharp.Core.Solving.PolynomialRoots> handles polynomials $p(x) = \sum_{k=0}^n a_k x^k$ with rational coefficients
of any degree: an exact factorisation over $\mathbb{Q}$, and all complex roots, exact where possible and otherwise with a
guaranteed error bound. The equation solver, the eigenvalue computation of [LinearAlgebra](linear-algebra.md) and the
partial fractions of [Calculus](calculus.md) build on it.

Over $\mathbb{Q}$ the same type, `Polynomial<Rational>` (built with `Polynomial.Of(...)`, `Polynomial.X`,
`Polynomial.Monomial(c, k)`, `Polynomial.Linear(r)`), has extension members for real-root work: `Integral`, `SignAt`,
squarefree factorisation, rational roots (with multiplicities via `RationalRootsWithMultiplicity`), Sturm sequences and
root isolation, `Polynomial.CountRoots`, and `Polynomial.TryFrom(expression, x, out p)` / `p.ToExpression(x)` to convert from and to an
expression. [Calculus](calculus.md) uses it
for partial fractions, limits and algebraic roots; [Functional analysis](functional-analysis.md) for its polynomial spaces.

**1. Square-free decomposition.** A multiple root of $p$ is also a root of $p'$, so $\gcd(p, p')$ collects the repeated
factors. Yun's algorithm writes

$$
p = c\,\prod_{i\ge1} a_i^{\,i}, \qquad a_i \text{ monic, square-free and pairwise coprime},
$$

($a_1$ holds the simple roots, $a_2$ the double roots, ...), with $b_0 = p/\gcd(p,p')$, $d_0 = p'/\gcd(p,p') - b_0'$ and
$a_i = \gcd(b_{i-1}, d_{i-1})$, $b_i = b_{i-1}/a_i$, $d_i = d_{i-1}/a_i - b_i'$.

**2. Rational roots.** Every rational root $r/s$ (in lowest terms) of an integer polynomial satisfies $r \mid a_0$ and
$s \mid a_n$ (insert $x = r/s$ and multiply by $s^n$). The candidates are tested exactly and divided out.

**3. Factors of higher degree.** A polynomial of degree $2$ or $3$ without a rational root is irreducible over $\mathbb{Q}$
(a factorisation would contain a linear factor). For larger degree, let $F$ be the square-free factor scaled to a primitive
integer polynomial with leading coefficient $L$. By Gauss's lemma every factor of $F$ over $\mathbb{Q}$ can be taken with
integer coefficients and a leading coefficient dividing $L$; hence for the set $S$ of its roots

$$
L\prod_{z\in S}(x - z) \in \mathbb{Z}[x] .
$$

The monic integer polynomial $G(x) = L^{n-1}F(x/L)$ is factored modulo several primes $p$ that keep it square-free
(distinct-degree factorisation). A factor over $\mathbb{Z}$ is a product of modular factors for every such $p$, so its degree
is a sum of their degrees for every $p$; if the primes leave only $0$ and $n$, then $G$ is irreducible. Otherwise the factors
for the prime with the fewest of them are split (Cantor–Zassenhaus), lifted to $p^k$ beyond twice Mignotte's coefficient
bound (Hensel) and recombined; with more than 12 of them the recombination uses LLL reduction of their power sums
(van Hoeij). Every factor is confirmed by exact division. For example $x^4 + 4 = (x^2 - 2x + 2)(x^2 + 2x + 2)$ has no
rational root, and the characteristic polynomial of a path with 30 vertices splits into two factors of degree 15.
`WorkLimit` and cancellation apply inside these searches.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/Package115Examples.cs#factor-higher-degree)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#PolynomialFactorisation)]

**4. Roots.** The roots of linear and quadratic factors are exact
($x = -\tfrac b2 \pm \tfrac12\sqrt{b^2 - 4c}$, with $\sqrt{|b^2-4c|} = k\sqrt d$, $d$ square-free). An irreducible quartic can have
all its roots in a field $\mathbb{Q}(\sqrt d, i)$ (like $x^4 + 1$ with roots $\tfrac{\sqrt2}{2}(\pm1 \pm i)$); such roots are found
and checked by exact evaluation. They are returned as <xref:AxiomSharp.Core.NumberSystems.AlgebraicNumber>
$z = (a + b\sqrt d) + i\,(c + e\sqrt d)$, an exact field element (sum, product, conjugate, reciprocal
$\frac1z = \frac{\bar z}{z\bar z}$ with $\frac{1}{n_0 + n_1\sqrt d} = \frac{n_0 - n_1\sqrt d}{n_0^2 - d\,n_1^2}$, exact sign of
$a + b\sqrt d$ by comparing $a^2$ with $d\,b^2$). It is an `IFieldElement`, so `Matrix<AlgebraicNumber>` eliminates exactly
in $\mathbb{Q}(\sqrt d, i)$; entries with surds of two different $d$ throw `InvalidOperationException`.

The roots of all other irreducible factors are approximated with a **guaranteed error bound**. For a monic square-free $p$ of
degree $n$ and distinct approximations $z_1, \dots, z_n$ let

$$
W_i = \frac{p(z_i)}{\prod_{j\ne i}(z_i - z_j)} .
$$

Lagrange interpolation at the nodes $z_j$ gives $p(x) = \prod_j(x - z_j) + \sum_i W_i\prod_{j\ne i}(x - z_j)$, which is the
characteristic polynomial of the matrix $M = \operatorname{diag}(z_1, \dots, z_n) - W\,\mathbf 1^{\mathsf T}$. By Gerschgorin's
theorem for $M$ all roots lie in the union of the disks

$$
|x - (z_i - W_i)| \le (n-1)\,|W_i| ,
$$

and a disk that is disjoint from all others contains exactly one root. The approximations are improved by the
Weierstrass (Durand-Kerner) iteration $z_i \leftarrow z_i - W_i$ in exact rational arithmetic until the disks are disjoint
and their radii below $10^{-\text{digits}}$ (`EvaluationContext.Digits`). A root
below $10^{-5}$ additionally needs a radius that is small relative to it, and its centre keeps its digits instead of rounding
to 0. Real roots are counted with a Sturm sequence;
a disk with a real centre contains a real root, because the root set of a real polynomial is symmetric to the real axis.
Each `PolynomialRoot` carries its centre `Real + i Imaginary`, the radius `ErrorBound` and the multiplicity.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#RootsWithErrorBounds)]

## Inequalities

`InequalitySolver.Solve(lhs, kind, rhs, x)` solves an inequality $f(x) \mathrel{R} g(x)$ in one real variable with
$R \in \{<, \le, >, \ge, \ne\}$ (`InequalityKind`) and returns an `InequalityResult`: the solution set as an
`IntervalSet`, an exactness flag, the methods used (`InequalityMethod` flags, listed in `Description`) and the steps as text. `SolveSystem` solves several inequalities
(`Inequality` records) at once; its solution set is the intersection $L = L_1 \cap L_2 \cap \dots \cap L_n$ of the
individual solution sets.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#SolveInequalities)]

### Interval sets

A real interval has a lower endpoint $a$ and an upper endpoint $b$, each either included (closed bracket) or excluded
(open bracket); the ends $\pm\infty$ are always open:

$$
[a, b] = \{x : a \le x \le b\}, \quad [a, b) = \{x : a \le x < b\}, \quad (a, \infty) = \{x : x > a\}, \quad \{a\} = [a, a].
$$

`RealInterval` stores the endpoints as variable-free expressions, so an endpoint such as $\tfrac12 + \tfrac12\sqrt{13}$
stays exact. `IntervalSet` is a finite union of intervals kept in a normal form: sorted, pairwise disjoint, and two
intervals that overlap or touch in an included point are merged, e.g. $[1, 2) \cup [2, 3] = [1, 3]$, while
$(1, 2) \cup (2, 3)$ stays a union of two intervals. Because the normal form is unique, two sets are equal (`Equals`)
exactly when they contain the same numbers. The operations are union $A \cup B$, intersection $A \cap B$, complement
$\mathbb{R} \setminus A$ and difference $A \setminus B = A \cap (\mathbb{R} \setminus B)$; for example
$\mathbb{R} \setminus \big((-\infty, 2) \cup [3, \infty)\big) = [2, 3)$. `Contains(x)` tests membership, `ToString()`
prints `(-∞, 2) ∪ (3, ∞)` and `ToLatex()` prints `(-\infty, 2) \cup (3, \infty)`.

### Polynomial and rational inequalities: the sign chart

First every term is moved to one side, $h = f - g \mathrel{R} 0$ (adding the same expression to both sides does not
change the solutions). If $h$ is a rational function it is written as a quotient of polynomials with rational
coefficients, $h = P/Q$. Common factors are **not** cancelled and nothing is multiplied by an expression of unknown
sign (multiplying by a negative number would reverse the relation); instead the sign of $h$ is determined everywhere.

1. **Squarefree factorisation.** Every polynomial can be written as $P = c \prod_i a_i^{\,i}$ with a constant $c$ and
   squarefree, pairwise coprime $a_i$; each root of $a_i$ is a root of multiplicity $i$ of $P$. The factors are computed
   exactly from greatest common divisors of $P$ and its derivative: $\gcd(P, P')$ contains every multiple root of $P$
   with multiplicity one less.
2. **Critical points.** These are the real roots of the numerator, the real zeros of the denominator (poles) and the
   zeros of every denominator that occurs in the original expression, e.g. $x = 1$ for $\tfrac{x^2 - 1}{x - 1}$,
   which equals $x + 1$ only for $x \ne 1$. Rational roots are found with the rational root theorem (a root $p/q$ in
   lowest terms of an integer polynomial $a_n x^n + \dots + a_0$ has $p \mid a_0$ and $q \mid a_n$). The other real roots
   are separated with Sturm's theorem: for the sequence $p_0 = p$, $p_1 = p'$, $p_{k+1} = -(p_{k-1} \bmod p_k)$ of a
   squarefree $p$, the number of distinct roots in $(\alpha, \beta]$ is $V(\alpha) - V(\beta)$, where $V(t)$ counts the
   sign changes in $p_0(t), p_1(t), \dots$. Bisecting $(-B, B)$ with the bound $B = 1 + \max_k |a_k/a_n|$ gives one
   isolating interval with rational endpoints per root. The exact value of an irrational root comes from the solution
   formulas of the [equation solver](#equation-solving) (quadratic formula, Cardano's formula or the trigonometric
   method, Ferrari's method): the formula whose value lies in the isolating interval is chosen.
3. **Sign chart.** Between two consecutive critical points $h$ is continuous and has no zero, so by the intermediate value
   theorem its sign is constant there. It equals the sign of $P(t) \cdot Q(t)$ at a rational test point $t$, evaluated
   exactly. A root of odd multiplicity changes the sign of its factor; a root of even multiplicity does not, because
   $(x - r)^{2k} > 0$ for $x \ne r$.
4. **Solution set.** It is the union of the open intervals with the required sign, plus the roots of the numerator for
   $\le$ and $\ge$; poles never belong to it. For $\ne$ it is the domain without the roots.

Example: $\frac{x + 1}{x - 2} \le 0$ has the root $-1$ and the pole $2$:

$$
\begin{array}{c|ccccc}
x & (-\infty, -1) & -1 & (-1, 2) & 2 & (2, \infty) \\ \hline
x + 1 & - & 0 & + & + & + \\
x - 2 & - & - & - & 0 & + \\
h & + & 0 & - & \text{n.d.} & +
\end{array}
\qquad\Longrightarrow\qquad L = [-1, 2).
$$

For $(x - 1)^2 (x + 2) \ge 0$ the double root $1$ does not change the sign, so
$L = [-2, 1) \cup \{1\} \cup (1, \infty) = [-2, \infty)$. A linear inequality $ax + b \mathrel{R} 0$ with irrational
constant coefficients (e.g. $x < \sqrt 2$) is solved directly: $x \mathrel{R} -b/a$ for $a > 0$, with the reversed
relation for $a < 0$.

### Absolute values

By definition $|u| = u$ for $u \ge 0$ and $|u| = -u$ for $u < 0$. The solver splits the real line into the regions
$\{u \ge 0\}$ and $\{u < 0\}$ (each found with a sign chart), replaces $|u|$ in each region by $u$ or $-u$, solves the
resulting inequality and intersects it with its region; the solution set is the union of both cases. This covers
$|f| < c$ (equivalent to $-c < f < c$), $|f| > c$ (equivalent to $f < -c$ or $f > c$), $|f| \mathrel{R} |g|$ and nested
absolute values. Example: $|2x - 3| < 5$ gives $[\tfrac32, 4)$ for $2x - 3 \ge 0$ and $(-1, \tfrac32)$ for $2x - 3 < 0$,
together $L = (-1, 4)$.

`EquationSolver` splits equations with absolute values the same way: both equations are solved and a root is kept only if
$u$ has the sign its case assumed ($|x - 2| = x$: $x - 2 = x$ has no root, $2 - x = x$ gives $x = 1$ with $x - 2 < 0$, so $x = 1$).
`Simplify()` turns the root of a perfect square into an absolute value, $\sqrt{x^2 + 2x + 1} = |x + 1|$, which the equation and
inequality solvers then handle.

### Square roots

$\sqrt u$ is defined only on the domain $D = \{u \ge 0\}$ and is never negative there. Squaring preserves an inequality
only between non-negative numbers ($0 \le a < b \iff a^2 < b^2$ for $a, b \ge 0$), so $\sqrt u \mathrel{R} g$ is split as
follows:

$$
\begin{aligned}
\sqrt u < g &\iff u \ge 0 \ \wedge\ g > 0 \ \wedge\ u < g^2, \\
\sqrt u \le g &\iff u \ge 0 \ \wedge\ g \ge 0 \ \wedge\ u \le g^2, \\
\sqrt u > g &\iff u \ge 0 \ \wedge\ \big(g < 0 \ \vee\ (g \ge 0 \ \wedge\ u > g^2)\big), \\
\sqrt u \ge g &\iff u \ge 0 \ \wedge\ \big(g < 0 \ \vee\ (g \ge 0 \ \wedge\ u \ge g^2)\big),
\end{aligned}
$$

and $\sqrt u \ne g$ is the union of the cases $<$ and $>$. An inequality of the form $A + B\sqrt u \mathrel{R} 0$ is
divided by a constant $B$ (reversing the relation for $B < 0$); a non-constant $B$ is split into the regions $B > 0$,
$B < 0$ and $B = 0$ instead. Example: $\sqrt{x + 3} > x$ on $D = [-3, \infty)$: for $x < 0$ it holds; for $x \ge 0$
squaring gives $x^2 - x - 3 < 0$, i.e. $\tfrac{1 - \sqrt{13}}2 < x < \tfrac{1 + \sqrt{13}}2$, so
$L = [-3, 0) \cup [0, \tfrac{1 + \sqrt{13}}2) = [-3, \tfrac{1 + \sqrt{13}}2)$.

### Other functions

Functions such as $\sin$, $\exp$ and $\ln$ are solved with the [certified real roots](#certified-real-roots) of $f$, of its denominators and of the
arguments that limit its domain. Between two neighbouring ones $f$ is continuous without a root, so one test point decides the sign. If there
are infinitely many roots, bound the variable by another inequality.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#TranscendentalInequalities)]

The area functions $\operatorname{arsinh}$, $\operatorname{arcosh}$, $\operatorname{artanh}$, $\operatorname{arcoth}$, $\operatorname{arsech}$ and
$\operatorname{arcsch}$, the hyperbolic $\coth$, $\operatorname{sech}$, $\operatorname{csch}$, the inverses $\operatorname{arcsec}$,
$\operatorname{arccsc}$, $\operatorname{arccot}$ and the cube root are handled in the same way, with the ends of their domains:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#AreaFunctionInequalities)]

$\operatorname{arcoth}$, $\operatorname{arsech}$, $\operatorname{arcsch}$, $\operatorname{arcsec}$ and $\operatorname{arccsc}$ are read by
`Expression.Parse`, compile to floating point and convert to `Real` as $g(1/x)$; the first three have antiderivatives, such as
$\int \operatorname{arcsch} x\,dx = x \operatorname{arcsch} x + \operatorname{arsinh} |x|$.

A bounded or half-bounded domain belongs to the answer, so no bounding inequality has to be added. At an end of the domain
where the slope is unbounded no enclosure can prove a zero, so the equivalent equation in the argument is solved instead:
$\operatorname{arcosh} u = 0$, $\operatorname{arsech} u = 0$ and $\arccos u = 0$ exactly if $u = 1$, $\arccos u = \pi$ if
$u = -1$, and $\arcsin u = \pm\tfrac{\pi}{2}$ if $u = \pm 1$. Likewise $\operatorname{arcsch} u = c$ exactly if
$u = \operatorname{csch} c$ for $c \ne 0$, and never for $c = 0$. A sum of increasing terms (or of decreasing ones) has at
most one zero, so a common zero of its terms is the only one: $\operatorname{arcosh} x + \sqrt{x - 1} > 0$ holds on $(1, \infty)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#DomainEndInequalities)]

Between its poles $\ln|\Gamma|$ is convex, which gives proven enclosures of $\Gamma$, so roots and inequalities with
`gamma` are certified on bounded ranges that keep away from the poles (register AdvancedFunctions to evaluate it):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#GammaInequality)]

An arc or area function compared with a number is undone by its inverse after checking that the number lies in the range,
so the ends are closed forms. Where no closed form is known, a root is proved to exist in an interval and written with `≈`;
such a result is not exact, and `ConstantExpression.IsApproximate` tells the number apart from a fraction.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#ExactAndApproximateEnds)]

### Exactness and steps

All decisions use exact rational arithmetic: test points and isolating intervals are rational, and the symbolic
endpoints are exact. A root of an irreducible factor $f$ of degree $\ge 5$ is the exact endpoint $\operatorname{RootOf}(f, k)$, where
$k$ is the number of real roots of $f$ below its isolating interval (Sturm count). `IsExact` is `false` only if an endpoint had to
be approximated: a root of a factor that could not be proven irreducible (isolated with Sturm's theorem and bisected to
`EvaluationContext.Digits` digits), or an irrational coefficient in a non-linear inequality. Every step is reported through `Steps`: the transformation to $h \mathrel{R} 0$,
the factorisation, the roots with their multiplicities, the excluded poles, the sign chart as a LaTeX array, the case
splits and the resulting set.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#InequalitySteps)]

## Domains

A domain is a set of admissible values. `Domain` is an abstract class with `Contains(Rational)`; the predefined instances are
`RealDomain` ($\mathbb{R}$), `NaturalDomain` ($\mathbb{N} = \{1, 2, \dots\}$), `IntegerDomain`, `PositiveRealDomain`
($(0,\infty)$), `NonNegativeRealDomain`, `UnitIntervalDomain` ($[0,1]$), plus `IntervalDomain`, `OpenIntervalDomain`,
`ClosedIntervalDomain`, `UnionDomain`, `IntersectionDomain`, `ComplementDomain`, `ConstantDomain` and
`ExclusionDomain<T>`. `ProductDomain`, `SphericalDomain` and `RectangularDomain` model subsets of $\mathbb{R}^n$.
The static class `Domains` offers the same sets as `IDomain<Rational>`.

`DomainAwareEvaluator` checks each variable assignment against its declared domain and the arguments of
partial functions before evaluating: $\ln x$ requires $x > 0$, $\sqrt{x}$ requires $x \ge 0$,
$\arcsin x, \arccos x$ require $|x| \le 1$, and $a/b$ requires $b \ne 0$. A violation throws `DomainViolationException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CoreExamples.cs#DomainChecks)]

`SphericalDomain` (closed balls), `RectangularDomain` (boxes), `ComplexDomain` and `ModularDomain` are point sets of
$\mathbb{R}^n$ with an exact `Intersect`: membership in a ball is $\lVert p - c \rVert^2 \le r^2$, and two balls with centre
distance $d$ are disjoint iff $d^2 > (r_1 + r_2)^2$, nested iff $r_2 - r_1 \ge 0$ and $d^2 \le (r_2 - r_1)^2$; a ball and a box
are disjoint iff the squared distance from the centre to the box (every coordinate clamped to its interval) exceeds $r^2$.
Intersections without a simpler form (a lens of two balls, a ball cut by a box) are a `PointSetIntersection`, which
contains a point iff every part does. Its `Project` throws `NotSupportedException`: the projection of such an intersection onto a
coordinate is in general smaller than the intersection of the projections and has no closed form here. `ComplexDomain`, `RiemannSphereDomain` and `ModularDomain` are these
multidimensional point sets, not scalar `Domain`s.

## Exact vs. approximate

| Exact | Approximate |
|---|---|
| `Rational` arithmetic, comparison, `Floor/Ceiling/Round/Truncate`, `Pow` with integer exponent | `Rational.FromDouble`, implicit `double`/`float` conversions, `ToDouble`, `ToDecimal` |
| `Real` rational and surd forms ($\sqrt2\cdot\sqrt2=2$), exact special values, `==` between exact forms | `Real` lazy values ($\pi$, $e$, $\sin 1$): digits on demand; comparison up to `Real.ComparisonDigits` |
| `ComplexOf<Rational>` field operations (`+ - * /`, conjugate, reciprocal) | `ComplexOf<Rational>.Exp/Log/Pow/Sqrt/Sin/Cos/...`, `FromPolar` |
| `Expression.Evaluate` for `+ - * /`, integer powers, perfect roots | irrational roots, `log`, `exp`, trigonometry: to `EvaluationContext.Digits` digits |
| `FixedPoint*` addition, subtraction, comparison | `FixedPoint*` multiplication/division (truncating), `Sqrt`, `ToDouble` |
| `EquationSolver`: rational roots, `Sqrt` forms, `RootOf` for degree $\ge 5$ | solutions in radicals and `RootOf` evaluated numerically |
| `PolynomialRoots.Factor`, `AlgebraicNumber` arithmetic, roots in $\mathbb{Q}(\sqrt d, i)$ | roots of other irreducible factors (with guaranteed `ErrorBound`) |
| `InequalitySolver`: sign charts, endpoints in radicals or `RootOf` | roots of factors of degree $\gt 16$ not proven irreducible (`IsExact = false`) |

## Limitations and known issues

- [Guaranteed accuracy](#guaranteed-accuracy) is proved for the built-in operators and functions. Registered functions without
  a Lipschitz constant and node types of other modules are compared at two accuracies, which is a check and no proof.
  `Compile<T>` gives no guarantee. The bound of the
  Lambert functions rests on the convergence of Newton's method and is checked by tests, not proved.
- Closed forms are tidied for numbers only: solutions with parameters stay factored, and `1 / (2 / ln(2))` is not turned
  over.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#ApproximateStaysApproximate)]

* Letters in trigonometric inequalities are handled only as one common shift: `sin(x - k) > 0 & x > 0`,
  `sin(x - k) > 0 | sin(x + k) > 0`, `sin(k*x) > 0` and `sin(x - k) > k` throw `NotSupportedException`. A mixture that
  repeats differently on different unbounded intervals, such as `(sin(x) > 0 | x > 5) & (cos(x) > 0 | x < -5)`, is refused.
* `gamma(x + h) = c` is solved only for rational $c$ on a domain inside $x + h > 0$.
* **Approximations.** A number marked `≈` (`ConstantExpression.IsApproximate`) stays marked through `+ - * /`, powers,
  `Simplify`, `Expand`, `Substitute`, differentiation, integration and LaTeX, Typst and MathML output; `0 * x` with an exact
  zero is the exact $0$. Exact algorithms refuse such input (`PolynomialRoots`, `Expression<R>.Over`, Gröbner bases) or answer
  with `IsExact = false` and marked values (`EquationSolver`, `InequalitySolver`). The mark does not survive leaving the
  expression tree: `ConstantExpression.Value`, `Evaluate` and `ToReal` give a plain `Rational`. Equality ignores the mark,
  so expression caches skip terms that carry it.
* **Limits and jumps.** A limit that is not attained is no root, so $\operatorname{arccot} x > 0$ holds for every $x$.
  `floor`, `ceil` and `sgn` compared with a number are turned into the condition for their argument
  ($\lfloor x\rfloor > 2$ is $[3, \infty)$, $\lfloor x\rfloor = 2$ is $[2, 3)$); inside a longer term, such as
  $\lfloor x\rfloor + x > 2$ or $\lfloor x\rfloor = x$, they are not supported. $\tanh$ and $\operatorname{erf}$ of a polynomial
  are compared with numbers outside $(-1, 1)$ by their range.
* **The empty set only with a proof.** `Condition.Solve` throws `NotSupportedException` when no method decides an equation,
  because nothing found is not the same as no solution. An absolute value of which one case holds identically gives whole
  intervals ($|x| = x$ is $[0, \infty)$), and $\sin$, $\cos$, $\tan$ of $\frac{n}{ax + b}$ with numbers $n$, $a$, $b$ give
  families such as $x = \frac{1}{k\pi}$, $k \ne 0$; other arguments of this kind, such as $\sin\frac{1}{x^3}$, are not solved.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#StepsAndCases)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#LimitsAndJumps)]

* **Products and ranges.** A product is solved only if every factor is defined everywhere: $\ln x \sin x = 0$ is refused.
  A solution set of several intervals has no result type in `EquationSolver`; use `Condition.Solve` then.
* **Periodic conditions.** An equation with infinitely many solutions, such as $\sin x = \tfrac12$, gives families with an
  integer parameter in `InequalityResult.Families` (with their `Requirements`); `Solution` and `Contains` then throw.
  Inequalities with infinitely many sign changes that do not [repeat with a period](#periodic-inequalities), such as
  $x \sin x > \tfrac12$ or $\sin x^2 > 0$, throw `NotSupportedException`.
* **Periodic sets.** The arguments must be $px+q$ with all $p$ rational, or all $p$ rational multiples of $\pi$, and the common
  period at most 64 of the shortest ones. The work is bounded by the degree in the sine and cosine of the period: above 64
  (`cos(x)^100`) the inequality is refused, and above 8 in one factor (`sin x + sin 10x`) the ends are not searched for
  closed forms. Alternatives (`|`) of equations with families are joined with other families and with finitely many
  points; requirements of the parameter of one side get a letter of their own. A single point that a family contains is
  not named again; where this cannot be proved (an inverse value inside an expression the simplifier does not reduce)
  the point stays listed. Not solved: alternatives of periodic
  inequalities without a common period, and families with requirements (such as $\sin x^2 = 0$) together with an interval;
  solve each side on its own. Letters are described by cases only in joint conditions with linear bounds: one shift, two
  shifts without a letter factor, or one letter factor with one shift; at most 16 different values of the shift difference
  separate the cases, and neighbouring cases with the same intervals are not merged. A mixed result is not combined further with another periodic set of a different kind. Where an end has no closed form it is approximate (`IsExact` is `false`), and equality of sets and the reduction
  to the smallest period are then not reliable.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#PeriodicEquation)]

Alternatives of such equations and single points give one list of families and points:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InequalityExamples.cs#PeriodicUnions)]

- [`SolverOptions.WorkLimit`](../articles/solving.md#options-for-production-code) counts the work of the built-in exact and numerical methods; it does not interrupt registered methods, custom optimizers or one single large arithmetic operation. A reached limit can lose solutions that were found before it.
* **Inequalities with functions.** A zero at an end of the domain with an unbounded slope is proved where the inverse
  function stands alone, possibly times a constant and plus a constant, or where the expression is strictly monotone there:
  a sum of terms of one direction such as $\operatorname{arcosh} x + \sqrt{x - 1}$. A sum of terms of opposite directions, or
  a product of several functions, with a zero at such an end throws `NotSupportedException`. `gamma` is enclosed for arguments from $-150$ to $10^{12}$ with one derivative only; a range that reaches
  a pole, such as $x > 0$, is refused, and a multiple
  zero of an expression with `gamma` is not proved; other special functions have no interval arithmetic and throw
  `UnknownFunctionException`.
* **Step functions.** A box around a jump of `sign`, `floor`, `ceil`, `round`, `frac` or `heaviside` across zero is never
  decided: the certified search reports "and possibly others" and an inequality throws `NotSupportedException`, also where
  the answer is obvious, as for $\lfloor x \rfloor > 2$. The same holds for a jump at an end of the searched range.
* **Logarithmic equations.** Combining logarithms needs one unknown and no other letters, numerators of coefficients up to
  16 after clearing their denominators, one common constant factor and bases that are powers of one rational; $\ln x + \log_2 x = 3$
  or $\ln x + \ln(x+y) = 0$ are not combined. With constants such as $e^K$ on the right the polynomial may be at most
  quadratic. $\ln x = \ln y$ with a letter $y$ of undeclared domain lists the condition $y \ne 0$ of the complex logarithm,
  not $y > 0$.
* **Conditions that cannot be decided.** Where it cannot be proved whether a condition holds, the solution is listed with
  that condition in `Requirements`, such as $\cos s \ne 0$ for a root $s$ written with radicals.
* **Sums of logarithms of numbers.** Only numbers of at most 4096 bits and at most 64 logarithms per sum are compared; larger
  ones stay as written. Logarithms over different bases, $\ln 2/\ln 3 + \dots$, are not related to each other.

* **Compiled floating-point functions.** Only `double`, `float` and `Half`. Functions without a floating-point version
  (for example `gamma`, `erf`, `lambertw` unless registered with `RegisterNumeric<T>`) and nodes other than arithmetic, powers and functions are rejected when
  compiling, unless the part is constant. Values are rounded: cancellation loses digits that exact evaluation keeps.
  Without `Prepare()` the 65th single call includes the compilation and allocates; NativeAOT and programs of more than
  2000 instructions stay interpreted.
* **Compiled recursions.** States below the smallest normal number are set to zero; infinite and NaN states stay until
  `Reset()`. One running instance serves one processing thread; only `Set` may be called from others. A difference
  equation has one output and must be explicit.

* **`ComplexOf<T>`.** The elementary functions need components that have them: `Real` and floating point; those of `ComplexOf<Rational>` are rounded to `digits` digits when
  the result is irrational (`z.Convert<Real>()` keeps it exact). As an `INumberBase`, `T.Abs` throws for rational components whose modulus is irrational.
  An order does not exist by design: none is compatible with the arithmetic of $\mathbb{C}$.

* **Generic algebra.** `GF<TModulus>` needs a prime below $2^{31}$; a non-prime `IPrimeModulus` is rejected by a
  `TypeInitializationException` on first use (`GfCharacteristicAndRejectedModulus`). `Euclid` has witness-free overloads for the
  signed integer types and for `Polynomial<T>` over a field only,
  and `ApproxField<T>` is documented as approximate (field laws up to rounding). Fixed-width `IntegerEuclid<T>` arithmetic is
  checked and throws `OverflowException`. `Expression<R>` folds its constants through its own operators and
  `Simplify()`; the shared `Expression.Simplify` also collects like terms over $R$ (`Expression<R>.Simplify()` itself only folds
  constants, and an expression with constants of two domains or with fractions is not collected), integration is ℚ-only, and named functions are evaluated only by domains that implement
  `IFunctionDomain<R>`.

* **Rational equations.** `EquationSolver` clears denominators by their least common multiple if they are polynomials (also with letters), otherwise by their product. Nested fractions
  such as `1/(1 + 1/x)` are combined into one fraction first. If the cleared equation is not a polynomial in $x$, the numerator
  goes to the other methods of the [equation solver](#equation-solving), so $\frac{1}{x + \sqrt x} = 1$ and
  $\frac{1}{\ln x + \ln(x + 1)} = 1$ are solved. Letters next to a radical are allowed
  if every radical is a power of one polynomial, as in $\frac{a}{x + \sqrt x} = 1$.
  Solutions that make a denominator vanish are discarded by the pole check: exactly for rational, simplifiable and surd
  roots (through `Real`), otherwise when the denominator is below $10^{-30}$ at 60 digits.
* **Truth value of conditions.** A closed `Condition` is decided through `Real` first: exact forms (rationals and
  surd sums, so $\sqrt2\cdot\sqrt2 = 2$ holds) compare exactly, equality of other algebraic numbers is proven, remaining values by rigorous enclosures up to 100 digits.
  If that fails, the difference is evaluated with a bound of its error, with up to 2000 digits. Equality of transcendental
  values (e.g. $\arctan\frac12 + \arctan\frac13 = \frac\pi4$) is therefore only decided when `Simplify` or the exact reals
  prove the difference zero; otherwise it stays undecided (neither `true` nor `false`), never wrong.
* **Real numbers.** (1) Equality is proven for algebraic numbers as long as the proof needs at most 30,000 binary digits (about 9,000 decimal ones); the need grows with
  the product of the root indices. Beyond that, and for transcendental values, comparison stops at `Real.ComparisonDigits` (default 1000, process-wide): equal
  values that are not detected structurally ($\sin^21+\cos^21$ against $1$) and distinct values closer than about $10^{-1000}$ compare equal;
  `Real.TryCompare` reports undecided. (2) Rationals, sums of square roots and $n$-th roots of rationals ($\sqrt[3]{16} = 2\sqrt[3]2$, $\sqrt[4]4 = \sqrt2$) have a
  normal form, and the $n$-th root of a sum of square roots over at most three primes (five for odd $n$) denests into the same field when that exists with
  small denominators ($\sqrt[3]{7+5\sqrt2} = 1+\sqrt2$, $\sqrt{10+2\sqrt6+2\sqrt{10}+2\sqrt{15}} = \sqrt2+\sqrt3+\sqrt5$; the coefficients come
  from the Galois conjugates by continued fractions and are checked exactly). Square roots of such sums over any number of primes denest one prime
  at a time: with the largest prime $p$, $x = \alpha + \beta\sqrt p$ and $\delta = \sqrt{\alpha^2 - p\beta^2}$ give
  $\sqrt x = \sqrt{\frac{\alpha + \delta}{2}} + \operatorname{sgn}\beta\sqrt{\frac{\alpha - \delta}{2}}$ when all three roots denest again
  ($\sqrt{17 + 2\sqrt6 + 2\sqrt{10} + 2\sqrt{14} + 2\sqrt{15} + 2\sqrt{21} + 2\sqrt{35}} = \sqrt2 + \sqrt3 + \sqrt5 + \sqrt7$).
  One level deeper, $\sqrt{\alpha + \beta\sqrt\gamma}$ with such sums $\alpha, \beta, \gamma$ splits the same way when $\alpha^2 - \beta^2\gamma$ has a
  denested root ($\sqrt{2 + \sqrt2 + 2\sqrt{1 + \sqrt2}} = \sqrt{1 + \sqrt2} + 1$). Two levels deep, $\alpha, \beta, \gamma$ may contain one root
  $n = \sqrt{\gamma_0}$ of such a sum: they are computed as $p + q\,n$ with $n^2 = \gamma_0$ ($\sqrt{2 + \sqrt{1 + \sqrt2} + 2\sqrt{1 + \sqrt{1 + \sqrt2}}} = \sqrt{1 + \sqrt{1 + \sqrt2}} + 1$),
  and the root of a square kept as a product is its absolute value. With several inner roots $n_1, \dots, n_k$ (each $n_j = \sqrt{\gamma_j}$ with $\gamma_j$ built
  from the roots before it, up to four roots) the argument is taken as $a + b\,n_k$ with $a, b$ built from $n_1, \dots, n_{k-1}$, and the same formula runs one level
  lower; for $b = 0$ the root is either that of $a$ or $n_k\sqrt{a/\gamma_k}$
  ($\sqrt{2 + \sqrt2 + \sqrt3 + 2\sqrt{1 + \sqrt2}\sqrt{1 + \sqrt3}} = \sqrt{1 + \sqrt2} + \sqrt{1 + \sqrt3}$).
  Even roots over more primes take the square root first. Other radicals (odd roots over more than five primes, roots outside the field of the inner roots, or more than four inner roots) are compared
  correctly but printed as they were written; `TryGetRational` recognises rational values. The same holds for square roots whose square-free part cannot be certified
  (a cofactor above $10^{15}$ without small prime factors) and for reciprocals of sums with more than four independent square roots.
  (3) There is no NaN or infinity and no `IFloatingPoint` interface; a divisor that is 0 but not recognised at once throws `DivideByZeroException` when evaluated.

* **Symbols (stage B1).** `var x = Var.New()` / `scope.Variable()` take the name only where the call initializes a
  declaration or is assigned (`list.Add(Var.New())` stays unnamed; `VariableNameCaptureTests.OtherPositionsStayUnnamed`),
  and only with the source generator of the AxiomSharp meta-package (single module packages do not carry it; use
  `scope.Variable(out var x)` there). Kinds are checked by `KindInference`, not by the C# type system (no typed `ScalarSymbol`/`VectorSymbol`
  yet), and `FunctionExpression` still names its function by string, so function symbols (`scope.Function(out f)`)
  do not exist. Visitors implementing `IExpressionVisitor<T>` directly throw `NotSupportedException` on a symbolic
  family member `a[i]` unless they override `VisitIndexed` (`ExpressionVisitor<T>` calls `DefaultVisit`,
  `ExpressionRewriter` rewrites the indices). When two different symbols share a name, evaluation, substitution, derivatives, integrals, limits, equations, inequalities,
  systems, problems, Taylor polynomials, transforms and numerical integration keep them apart if the variable is passed as an object (through
  `SymbolIsolation`). `Solver.Differential` and `DifferentialSystem` name their own variable `x_(2)` if a letter is called `x` (`Variable` returns it); they reject two letters of the same
  name, and `FourierSeries` rejects a letter with the name of the variable. Rendering disambiguates homonyms only when the outermost call is
  `ToString()` / `ToLatex()` (not `ToString(format, provider)`), and a node type that exposes no children
  (`GetChildren`) is rendered without disambiguation.
* **Domains, guards and assumptions (stage B2).** Domain checks on evaluation apply to bindings made with the variable
  object (`x.Is(v)`, `(x, v)`), not to bindings by name. Domain predicates and single-symbol guards must reduce to real
  intervals of one variable (`InequalitySolver`: rational functions, `abs`, square roots). Integer and rational
  domains filter constant solutions but are not expressed in symbolic requirements (`n = a/2` states $a \ge 0$, not
  "$a/2$ is an integer") nor in inequality solutions (real intervals). Guards over several symbols are substituted into
  solutions as requirements but do not feed the range analysis; ranges are interval-arithmetic supersets that ignore
  dependencies ($x - x$) and know only $+, -, \cdot, /$, powers, `abs`, `sqrt`, `exp`, `ln`, `sin`, `cos`, `arctan` and the hyperbolic functions
  (`sin` and `cos` have a known sign only on $[0, \pi]$ and $[-\pi/2, \pi/2]$).
  `Problem` uses
  inequalities in several unknowns only as filters, see [Solving problems](../articles/solving.md#limitations). Guards added to or removed from a symbol
  clear the simplification cache; shared by-name variables take no domain or guards. Unit-derived default guards
  (`Length<T>`, section 10 of the design) are not wired; `scope.Length/Count/Probability` are the current defaults.
* **Generic numerics.** `Rational` itself still stores `BigInteger` parts (public `Numerator`/`Denominator` are
  `BigInteger`); `Rational<Integer>` is the Integer-backed type and converts to and from it; its add, multiply, divide and compare use allocation-free 64-bit / `Int128` kernels (`IntegerRationalKernel`). On .NET 10 add and multiply take 0.6 times the time of `Rational` for small values and compare 1.2 times; on .NET 11 add is 0.8 times, multiply 1.3 times and compare 1.1 times (3.4 times inside a full benchmark class run, a JIT effect, see [.NET 10 and .NET 11](../articles/dotnet-10-11.md)); `Rational<long>` is about 1.3 to 2.1 times faster for small values. Values at or above $2^{62}$ leave the kernels and use the general `BigInteger` path. Outside the generic types
  (`Polynomial<T>`, `Matrix<T>`, `Expression<R>`, ...) the library is not generic over the numeric type: `Expression`
  constants and many module APIs (Geometry, GraphTheory, ...) take `Rational`. `Rational<TNum, TDen>`
  with different types converts the denominator to the numerator type for the gcd and therefore throws
  `OverflowException` when it does not fit; parsing and non-trivial conversions (`double`, `decimal`, `Half`) go through
  `Rational` and are slower than the arithmetic. `IntegerMath.Sum` on fixed-width integers wraps like the BCL.
* **Equation solver.** Non-polynomial equations are solved in closed form only when the variable occurs inside a single
  invertible function, possibly after the power and angle identities above, with one or two radicals, or in the two-term forms
  $c_1 a^{F} = c_2 b^{G}$ and $\ln f = \ln g$. A radical equation needs rational polynomials $a$, $b$, $p$ (no
  parameters) and degree at most 24 after raising to powers or elimination. Three or more different radicals, nested
  radicals and two radicals with indices $n m \gt 12$ are not eliminated. With two radicals every candidate must be proved or
  refuted; if the proof needs too many digits, the equation is left to the later methods. Other identities are not used
  (angles that are not integer multiples of one polynomial plus a constant, except for two waves of equal amplitude,
  shifted angles that lead to other forms with irrational coefficients such as $\sin 2(x + 1) + 2 \sin x = 0$, logarithms mixed with other functions
  of $x$ such as $\ln x + x$). A periodic equation in an argument whose
  range is not known (such as $\sin(\sin x) = \frac12$) is not solved by inversion. When the right-hand side of a
  family contains a parameter, the index $k$ is not renumbered (the conditions are in `RequirementsOf`). The
  [Lambert $W$](#lambert-w) forms do not cover a letter as base of $a^x$ or as divisor of the whole term, and $x^x = c$ is solved for $x > 0$ only. For mixed equations such as $\cos x = x$ see
  [certified real roots](#certified-real-roots): irrational roots without a simple closed form are numbers with 40 digits, multiple roots without one
  stay undecided, and two roots closer than about $10^{-8}$ are not separated. Functions without interval arithmetic
  (`erf`, `Gamma`, ...) fall back to the secant method from the starting points $0, \pm 1, \pm 10$.
  For a non-linear `SolveSystem` the result is only as good as the substitution method: it follows one branch, so when that
  tuple violates a domain or guard, another allowed tuple is not searched.
* **Polynomial factorisation.** The factor search is complete (every factor proven irreducible) up to degree 16 of a
  square-free part; above that only factors with up to 6 roots are searched and the rest is flagged
  `IsIrreducible = false`. Its cost grows like $2^{n/2}$ in the degree $n$, and the root approximations need
  $O(n \log \text{(coefficient size)})$ digits, so very large degrees are slow. Exact roots are produced only in fields
  $\mathbb{Q}(\sqrt d, i)$ (degree $1$, $2$ and suitable quartics); cubic factors are solved in radicals by the equation
  solver, not by `PolynomialRoots`.
* **Inequality solver.** Only one variable. With functions other than `abs` and square roots all roots in the range must be proved:
  $\sin x \lt 0$ on the whole line throws `NotSupportedException`, together with $0 \lt x$ and $x \lt 10$ it is solved. Irrational
  endpoints are ordered by evaluation to 60 digits; values closer than $10^{-45}$ are ordered through `Real`, which separates
  algebraic endpoints exactly (`x^2 < 10^100 + 1` keeps the root pairs of $\pm 10^{50}$ and $\pm\sqrt{10^{100}+1}$ apart).
* **LaTeX reader.** `LatexReader` understands the LaTeX the library writes (a test scans every LaTeX command in the
  sources), not arbitrary LaTeX: an unknown command is kept as text and reported in `LatexReader.Read(...).Unknown`,
  and user macros are expanded only for `\newcommand`, `\renewcommand`, `\providecommand`, `\def` with `#1`...`#9`, `\let` and
  `\DeclareMathOperator` (not `\newenvironment`, delimited parameters or category codes). Definitions apply to the whole
  formula, wherever they stand; `\let` copies only a macro defined before it.
* **Typst reader.** `TypstReader` reads Typst *math* only, not the scripting language: imports, `#for` over anything but `range(...)` of
  integer constants, `#if` and `#let` computations beyond integer `+`, `-`, `*`, comparisons and `and`, `or`, `not` (no division,
  `calc` functions, strings or bounds with parentheses in `range(...)`) are not evaluated, and an unknown name is kept as an identifier and reported in
  `TypstReader.Read(...).Unknown`.

## See also

* [Architecture](../articles/architecture.md) - how the expression tree, visitors and the simplification engine fit together
* [Getting started](../articles/getting-started.md)
* <xref:AxiomSharp.Core.NumberSystems.Rational>, <xref:AxiomSharp.Core.Expressions.Expression>, <xref:AxiomSharp.Core.Solving.EquationSolver>
* [NumberSystems.Conversion](number-systems-conversion.md) - polyadic number systems and BCD
* [Logic](logic.md) and [Sets](sets.md) - the other parts of the logic, sets and number systems area
