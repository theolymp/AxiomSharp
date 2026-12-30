# Combinatorics

`AxiomSharp.Combinatorics` counts and enumerates arrangements: factorials, binomial and multinomial
coefficients, permutations, variations and combinations (with and without repetition), Pascal's triangle,
Stirling, Bell, Catalan, Fibonacci and Lucas numbers, integer partitions, compositions, derangements,
inclusion–exclusion, linear recurrences and lattice paths, finite sums (Faulhaber, closed forms with a symbolic bound), means and inequalities between means,
and combinatorial probability (Laplace probability, conditional probability, Bayes' theorem, independence, urn
models, finite probability spaces). All counts are exact `BigInteger` values, all probabilities exact `Rational` values.

Classically this material belongs to arithmetic: factorials and binomial coefficients (Pascal's triangle) and the
counting of permutations, variations and combinations. Probability theory then uses these counts to compute
probabilities.

## Namespaces

```csharp
using AxiomSharp.Combinatorics;
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.Combinatorics.Combinatorics> | factorial, double factorial, binomial, multinomial, Stirling, Bell, Catalan, Fibonacci |
| <xref:AxiomSharp.Combinatorics.Permutations>, <xref:AxiomSharp.Combinatorics.Variations>, <xref:AxiomSharp.Combinatorics.Combinations> | counts and lazy enumeration for the three basic arrangement types |
| <xref:AxiomSharp.Combinatorics.PascalsTriangle> | rows of binomial coefficients |
| <xref:AxiomSharp.Combinatorics.FiniteSums>, <xref:AxiomSharp.Combinatorics.Means>, <xref:AxiomSharp.Combinatorics.Inequalities> | finite sums, Bernoulli numbers, $H \le G \le A \le Q$, Cauchy–Schwarz, Bernoulli |
| <xref:AxiomSharp.Combinatorics.FiniteProducts>, <xref:AxiomSharp.Combinatorics.InfiniteProducts> | closed forms of finite products, convergence and values of infinite products |
| <xref:AxiomSharp.Combinatorics.DiscreteStructures> | partitions, compositions, derangements, inclusion–exclusion, recurrences, lattice paths, Lucas numbers |
| <xref:AxiomSharp.Combinatorics.Probability> | Laplace probability, complement/addition/multiplication rules, conditional probability, independence, total probability, Bayes, urn models, birthday problem |
| <xref:AxiomSharp.Combinatorics.FiniteProbabilitySpace`1> | a finite sample space with exact outcome probabilities: events, conditional probability, (mutual) independence, expectation, variance, product spaces |

> [!NOTE]
> The static class `Combinatorics` has the same name as its namespace. Inside code that itself lives in a
> namespace below `AxiomSharp` (such as the samples in `tests/AxiomSharp.Docs.Tests`) the simple name
> resolves to the namespace, so the samples import the class as `using Comb = AxiomSharp.Combinatorics.Combinatorics;`.
> Client code outside `AxiomSharp.*` can write `Combinatorics.Factorial(n)` directly.

## Counting arrangements

The fundamental counting principle: the sets $M_1,\dots,M_k$ with $n_1,\dots,n_k$ elements
yield $n_1 n_2 \cdots n_k$ ordered $k$-tuples. From $n$ distinguishable objects one can form:

| Arrangement | Without repetition | With repetition |
|---|---|---|
| Permutations (all $n$ objects, order matters) | $P_n = n!$ | $P_n^{n_1,\dots,n_r} = \dfrac{n!}{n_1!\,n_2!\cdots n_r!}$, $\ n = n_1 + \dots + n_r$ |
| Variations of class $k$ (order matters) | $V_n^k = \dfrac{n!}{(n-k)!} = [n]_k$ | $V_{n,k}^{w} = n^k$ |
| Combinations of class $k$ (order irrelevant) | $C_n^k = \dbinom{n}{k} = \dfrac{n!}{k!\,(n-k)!}$ | $C_{n,k}^{w} = \dbinom{n+k-1}{k}$ |

Here $[n]_k = n(n-1)\cdots(n-k+1)$ is the falling factorial. The methods are
`Permutations.WithoutRepetition(n)` / `WithRepetition(n1, ..., nr)`, `Variations.WithoutRepetition(n, k)` /
`WithRepetition(n, k)` and `Combinations.WithoutRepetition(n, k)` / `WithRepetition(n, k)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#CountingFormulas)]

## Binomial coefficients and Pascal's triangle

For integers $0 \le k \le n$:

$$
\binom{n}{k} = \frac{n!}{k!\,(n-k)!}, \qquad
\binom{n}{k} = \binom{n}{n-k}, \qquad
\binom{n}{k} = \binom{n-1}{k-1} + \binom{n-1}{k}, \qquad
\sum_{k=0}^{n}\binom{n}{k} = 2^n .
$$

The coefficients are those of the binomial theorem
$(a+b)^n = \sum_{k=0}^{n} \binom{n}{k} a^{n-k} b^k$ and form row $n$ of Pascal's triangle.
`BinomialCoefficient` evaluates $\binom{n}{k}$ with the multiplicative formula and the symmetry
$k \to n-k$, so intermediate values stay small; it returns $0$ for $k < 0$ or $k > n$.
The multinomial coefficient $\binom{n}{k_1,\dots,k_m} = \frac{n!}{k_1!\cdots k_m!}$ is
`MultinomialCoefficient(n, k1, ..., km)` and requires $\sum k_i = n$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#BinomialCoefficients)]

### Binomial coefficients in expressions

`Expression.Binomial(n, k)` writes $\binom nk$ with the existing operations; there is no separate node, so it prints, differentiates
and substitutes like any other expression. A constant integer $k$ gives $0$ for $k < 0$, the exact number for a rational $n$,
and for $k \le 100$ the polynomial

$$
\binom nk = \frac{n(n-1)\cdots(n-k+1)}{k!},
$$

which holds for every rational $n$. A symbolic $k$ gives $\frac{n!}{k!\,(n-k)!}$, which is defined for integers $0 \le k \le n$;
evaluating it outside this range throws instead of returning $0$ (with `AxiomSharp.AdvancedFunctions` the factorial is the
gamma function, so non-integer arguments evaluate approximately). A constant $k$ that is not an integer and a negative $n$ with a
symbolic $k$ are rejected. `ClosedForm`, `Telescope` and `FiniteProducts` read the result as the polynomial or the factorials.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#BinomialExpression)]

## Enumeration

`Permutations.Generate`, `Variations.GenerateWithoutRepetition/GenerateWithRepetition` and
`Combinations.GenerateWithoutRepetition/GenerateWithRepetition` produce the arrangements lazily as
`ImmutableList<T>`; for an ordered input the order is lexicographic. The number of elements is the count from
the table above, so enumeration is only practical for small inputs ($n!$ permutations).
`DiscreteStructures` offers eager list-based variants (`GeneratePermutations`, `GenerateKPermutations`,
`GenerateCombinations`, `PowerSet`, `CartesianProduct`). `Permutations.Generate` treats equal elements as distinct and
yields all $n!$ lists; `Permutations.GenerateDistinct` enumerates each arrangement of a multiset once.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#Enumeration)]

## Special number sequences

$$
\begin{aligned}
S(n,k) &= k\,S(n-1,k) + S(n-1,k-1), & S(n,1) &= S(n,n) = 1 && \text{Stirling numbers, 2nd kind}\\
B_n &= \sum_{k=0}^{n} S(n,k) = \sum_{k=0}^{n-1}\binom{n-1}{k} B_k && && \text{Bell numbers}\\
C_n &= \frac{1}{n+1}\binom{2n}{n} && && \text{Catalan numbers}\\
F_n &= F_{n-1} + F_{n-2},\ F_0 = 0,\ F_1 = 1; & L_n &= L_{n-1} + L_{n-2},\ L_0 = 2,\ L_1 = 1 && \text{Fibonacci, Lucas}\\
n!! &= n\,(n-2)\,(n-4)\cdots && && \text{double factorial}
\end{aligned}
$$

$S(n,k)$ counts the partitions of an $n$-set into $k$ non-empty blocks, $B_n$ all partitions of an
$n$-set, and $C_n$ for example the binary trees with $n$ nodes and the Dyck paths of length $2n$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#SpecialNumbers)]

## Partitions, derangements and inclusion–exclusion

* The number of *integer partitions* $p(n)$ is computed by dynamic programming; `GeneratePartitions(n)` lists
  them. A *composition* of $n$ into $k$ positive parts is counted by $\binom{n-1}{k-1}$.
* A *derangement* is a permutation without fixed point. Their number satisfies
  $D_n = (n-1)(D_{n-1} + D_{n-2})$, $D_0 = 1$, $D_1 = 0$, equivalently $D_n = n!\sum_{k=0}^{n}\frac{(-1)^k}{k!}$.
* The *inclusion–exclusion principle* gives the size of a union:
  $\bigl\lvert \bigcup_{i=1}^{m} A_i \bigr\rvert = \sum_{\emptyset \ne J \subseteq \{1,\dots,m\}} (-1)^{\lvert J\rvert + 1} \bigl\lvert \bigcap_{j \in J} A_j \bigr\rvert$.
  `InclusionExclusionUnion` sums over all $2^m - 1$ index subsets (at most 30 sets) and reports one step per
  subset size.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#PartitionsAndDerangements)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#InclusionExclusionWithSteps)]

**Restricted partitions and compositions.** `RestrictedPartitions` counts partitions of $n$ into parts from a set
(repeated or distinct), into distinct parts, into at most $k$ parts, and compositions with parts from a set. The generating
functions are exact expressions:

$$\prod_{a\in S}\frac1{1-x^a}, \qquad \prod_{a\in S}(1+x^a), \qquad \prod_{i=1}^{k}\frac1{1-x^i}, \qquad
\frac1{1-\sum_{a\in S}x^a}.$$

For a finite set $S$, `Formula` returns the quasi-polynomial: one polynomial of degree at most $\lvert S\rvert-1$ for every
residue of $n$ modulo $L = \operatorname{lcm} S$, valid for all $n \ge 0$, since the generating function is
$N(x)/(1-x^L)^{\lvert S\rvert}$ with $\deg N \lt \lvert S\rvert L$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#RestrictedPartitionCounts)]

## Recurrences, lattice paths and generating functions

`SolveLinearRecurrence(n, initialValues, coefficients)` evaluates $a_n = c_1 a_{n-1} + c_2 a_{n-2} + \dots + c_k a_{n-k}$
for given initial values. A lattice path from $(0,0)$ to $(m,n)$ with unit steps right and up is a word
with $m$ letters R and $n$ letters U, hence there are $\binom{m+n}{m}$ of them; the Dyck paths of
length $2n$ are counted by $C_n$. The negative binomial series
$(1-x)^{-k} = \sum_{n \ge 0} \binom{n+k-1}{k-1} x^n$ gives `NegativeBinomialCoefficient(n, k)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#RecurrencesAndPaths)]

The power series of a rational function $N(x)/D(x)$ with $d_0 \ne 0$ has the coefficients
$c_m = \bigl(a_m - \sum_{j \ge 1} d_j c_{m-j}\bigr)/d_0$, computed by `SeriesCoefficients` (exact `Rational`) and
`ExtractCoefficients` (integer coefficients; it throws if one is fractional). `Permutations.GenerateDistinct`
enumerates the arrangements of a multiset, whose number is the multinomial coefficient $n!/(n_1!\cdots n_r!)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#GeneratingFunctionsAndMultisets)]

## Finite sums, means and inequalities

`FiniteSums` evaluates sums with exact arithmetic:

* arithmetic series $\sum_{k=0}^{n-1}(a+kd) = \frac n2\,(2a + (n-1)d)$ and geometric series
  $\sum_{k=0}^{n-1} a q^k = a\,\frac{1-q^n}{1-q}$; the infinite geometric series $a/(1-q)$ requires $\lvert q\rvert < 1$;
* power sums $S_p(n) = \sum_{k=1}^{n} k^p$ by Faulhaber's formula
  $S_p(n) = \frac{1}{p+1}\sum_{j=0}^{p}\binom{p+1}{j} B_j^{+} n^{p+1-j}$ with the Bernoulli numbers $B_j$ (recurrence
  $\sum_{j=0}^{m}\binom{m+1}{j}B_j = 0$, $B_1^{+} = +\tfrac12$); `PowerSumPolynomial(p)` returns the coefficients;
* `Sum` and `Product` over an `Expression` in the summation index (compiled once, one step per term).

`Means` computes the arithmetic mean $A$, harmonic mean $H = n/\sum x_i^{-1}$, geometric mean $G = \sqrt[n]{\prod x_i}$,
quadratic mean $Q = \sqrt{\frac1n\sum x_i^2}$ and the power means $M_p$ of positive numbers. For positive numbers
$$H \le G \le A \le Q,$$
with equality exactly when all numbers are equal. `Means.Chain` decides the order **exactly**: it compares
$H^n \le \prod x_i \le A^n$ and $A^2 \le \frac1n\sum x_i^2$, which involve only rationals; the roots themselves are exact
for perfect powers and otherwise accurate to `EvaluationContext.Digits`. `Inequalities` offers the Cauchy–Schwarz
inequality $(\sum a_ib_i)^2 \le \sum a_i^2\sum b_i^2$, Bernoulli's inequality $(1+x)^n \ge 1+nx$ for $x \ge -1$ and the
triangle inequality for sums.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#SumsAndMeans)]

### Closed forms with a symbolic upper bound

`FiniteSums.ClosedForm(f, k, from, n)` returns a `ClosedSum` whose `Value` is an expression in $n$ with
$\sum_{k=\text{from}}^{n} f(k) = \text{Value}$ for every integer $n \ge$ `ValidFrom` (usually `from - 1`, the empty
sum). The summand is a sum of terms $c\,R(k)\,q^k\,\prod_i (a_ik+b_i)!^{\,e_i}$: $c$ is free of $k$, $R$ is a rational
function with rational coefficients, $q$ a number or an expression free of $k$, and $a_i \ge 1$, $b_i$, $e_i$ are
integers. The methods are:

* polynomials: Faulhaber's formula, applied to each power of $k$;
* polynomials $p(k)$ times $q^k$: with $\Delta p(k) = p(k+1) - p(k)$ and $d = \deg p$ the polynomial
  $y(k) = \sum_{j=0}^{d} \dfrac{(-q)^j\,\Delta^j p(k)}{(q-1)^{j+1}}$ satisfies $q\,y(k+1) - y(k) = p(k)$, so
  $\sum_{k=m}^{n} p(k)\,q^k = q^{n+1}y(n+1) - q^m y(m)$ for $q \ne 1$. With a parameter $q$ the case $q = 1$ is listed
  in `Exceptions` together with its own value. With several parameter bases there is one case for every non-empty set of
  them; the case whose `Bases` are exactly the bases equal to $1$ applies (at most four parameter bases);
* all other terms: Gosper's algorithm. The term ratio $t(k+1)/t(k)$, a rational function, is written as
  $\dfrac{a(k)\,c(k+1)}{b(k)\,c(k)}$ with $\gcd(a(k), b(k+h)) = 1$ for all integers $h \ge 0$; a polynomial solution $x$ of
  $a(k)\,x(k+1) - b(k-1)\,x(k) = c(k)$ gives $T(k) = \dfrac{b(k-1)\,x(k)}{c(k)}\,t(k)$ with $T(k+1) - T(k) = t(k)$.
  This identity is verified as an identity of rational functions before $T(n+1) - T(\text{from})$ is returned;
* rational functions without such an antidifference whose poles are integers or half-integers (at most $5000$ in absolute
  value): partial fractions $c/(k+s)^m$, summed with the harmonic numbers $H_n^{(m)} = \sum_{i=1}^{n} i^{-m}$. They appear
  as the functions `harmonic` ($m = 1$) and `harmonic2`, `harmonic3`, ... of $n$ or $2n$, which evaluate exactly; for
  example $\sum_{k=1}^{n}\left(\frac1k + \frac1{k+1}\right) = 2H_n - 1 + \frac1{n+1}$;
* other rational poles and denominators $(qk+p)^m$ with a number $q$ and a parameter $p$: with $s = p/q$,
  $\sum_{k=\text{from}}^{n}\frac{1}{(k+s)^m} = \frac{(-1)^{m-1}}{(m-1)!}\bigl(\psi^{(m-1)}(n+s+1) - \psi^{(m-1)}(\text{from}+s)\bigr)$
  with the functions `digamma`, `polygamma1` (trigamma), ..., `polygamma20` (reference `AxiomSharp.AdvancedFunctions` to evaluate
  them with `digits`), for example $\sum_{k=0}^{n}\frac1{3k+1} = \frac13\bigl(\psi(n+\tfrac43) - \psi(\tfrac13)\bigr)$ and
  $\sum_{k=0}^{n}\frac1{(2k+a)^2} = \frac14\bigl(\psi'(\tfrac a2) - \psi'(n+1+\tfrac a2)\bigr)$.
  The formula is undefined where $k+s$ is a non-positive integer. The coefficient of $k$ may be a parameter if the
  term has a constant part: $c/(ak+b)^m$ is summed as $(c/a^m)/(k+b/a)^m$, so
  $\sum_{k=0}^{n}\frac1{ak+b} = \frac1a\bigl(\psi(n+1+\tfrac ba) - \psi(\tfrac ba)\bigr)$, and
  `ClosedSum.Requirements` states $a \ne 0$;
* rational functions of $k$ with parameters in the denominator, $N(k)/\prod_i(a_ik+b_i)^{m_i}$ with $k$ in $N$ or
  several factors: polynomial division in $k$ and partial fractions over the parameters. The quotient is summed as a
  polynomial, each pole with the digamma and polygamma functions; for example
  $\sum_{k=0}^{n}\frac{k}{2k+a} = \frac{n+1}{2} - \frac a4\bigl(\psi(n+1+\tfrac a2) - \psi(\tfrac a2)\bigr)$. `Requirements`
  states $a_i \ne 0$, and $s \ne t$ for poles $-s$, $-t$ that coincide only for particular values (as for
  $\frac{k}{(k+a)(k+1)}$ at $a = 1$). The infinite series of such a term is summed by `SeriesAnalysis.Sum`
  ([Calculus](calculus.md)) if it converges;
* the same for such denominators written expanded, if they split over the parameters into powers of factors linear in
  $k$: $k^2+2ak+a^2 = (k+a)^2$ or $k^2+(a+b)k+ab = (k+a)(k+b)$. A repeated factor is found at any degree up to $21$;
  what is left of degree $3$ to $6$ is split
  by roots that are affine in the parameters, such as $-a$, $-a-1$ or $-a/2$, until a factor of degree at most $2$ with a
  square discriminant remains: $k^3+(3a+3)k^2+(3a^2+6a+2)k+a(a+1)(a+2) = (k+a)(k+a+1)(k+a+2)$;
* definite sums over binomial coefficients and creative telescoping, see below.

The result is `null` when no formula is found, for example for $\sum k!$, $\sum 2^k/k$. A summand
with a pole at an integer $k \ge$ `from` throws an `ArgumentException`. Values with factorials use the function
`factorial`.

**Binomial sums.** A summand may depend on the upper bound through $\binom nk$, written as
`factorial(n) / (factorial(k) * factorial(n - k))`, or through $\binom{n+k}{k}$, written as
`factorial(n + k) / (factorial(n) * factorial(k))` (in both the factor $n!$ may be missing or be another expression free
of $k$), with a polynomial $p$ and a lower bound from $0$ to $50$. With $(k)_j = k(k-1)\cdots(k-j+1)$ and
$p(k) = \sum_j \frac{\Delta^j p(0)}{j!}(k)_j$ the sums follow from

$$\sum_{k=0}^{n} (k)_j\binom nk x^k y^{n-k} = (n)_j\, x^j (x+y)^{n-j}, \qquad
\sum_{k=0}^{n} (k)_j\binom nk^2 = (n)_j\binom{2n-j}{n},$$

$$\sum_{k=0}^{n} (k)_j\binom{n+k}{k} = \frac{(n+j)!}{n!}\binom{2n+1}{n+j+1}.$$

Here $x$, $y$ are numbers or expressions free of $k$; the second family needs $x = y$. Rational weights:

* with $\binom nk x^k y^{n-k}$ the weight may be $p(k)/d(k)$, where $d$ is a product of distinct factors $k+a$ with
  integers $1 \le a \le 10$, because $\binom nk\frac{1}{(k+1)\cdots(k+j)} = \binom{n+j}{k+j}\frac{1}{(n+1)\cdots(n+j)}$;
* with $\binom nk^2$ and $\binom{n+k}k$ the weight may be $p(k)/(k+1)$, using
  $\sum_{k=0}^n \frac{1}{k+1}\binom nk^2 = \frac{1}{n+1}\binom{2n+1}{n}$ and, for $n \ge 1$,
  $\sum_{k=0}^n \frac{1}{k+1}\binom{n+k}{k} = \frac1n\Bigl(\binom{2n+1}{n}-1\Bigr)$ (`ValidFrom` is then at least $1$).

Two further sums are supported directly with a constant factor:
$\sum_{k=0}^{n}\binom{n+k}{k}2^{-k} = 2^n$, and the alternating squares $\sum_{k=0}^n (-1)^k\binom nk^2$, which is
$(-1)^m\binom{2m}{m}$ for $n = 2m$ and $0$ for odd $n$ (written with `floor`). When $x + y = 0$ the first family holds
from $n > \deg p$ on (`ValidFrom`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#ClosedForms)]

### Recurrences for definite sums (creative telescoping)

`FiniteSums.Telescope(F, k, n)` treats a sum $S(n) = \sum_k F(n,k)$ over all integers $k$, with $1/m! = 0$ for negative
$m$. It returns a `SumRecurrence` with polynomials $c_0,\dots,c_J$ ($J \le 4$, the smallest order found) such that

$$\sum_{j=0}^{J} c_j(n)\,S(n+j) = 0 \quad\text{for every integer } n \ge \texttt{ValidFrom},$$

together with a rational certificate $R(n,k)$ for which $G = R\,F$ satisfies

$$\sum_{j=0}^{J} c_j(n)\,F(n+j,k) = G(n,k+1) - G(n,k).$$

Summing over $k$ makes the right-hand side vanish. $F$ is a product of a polynomial in $n$ and $k$, of $x^k y^n$, and of
factorials $(an+bk+c+p)!^{\pm1}$ with integers $a, b, c$; linear factors may stand in a denominator. Binomial
coefficients are written with `factorial`.

**Parameters.** Up to four further variables may occur: $p$ is a combination of them with integer coefficients, the
bases $x, y$ are rational functions of them and the polynomial may contain them, as in $\binom nk x^k$ or
$\binom ak\binom b{n-k}$. A constant part $c$ of an exponent, positive or negative, is split off as $x^{k+c} = x^c x^k$
(likewise for $y^{n+c}$): the factor $x^c$ does not depend on $n$ or $k$, so the recurrence and the certificate are those
of $x^k$, and $x$ must not vanish. The linear equations are then solved over rational functions in $n$ and the parameters,
`Parameters` lists the names and `ParameterCoefficients` holds the $c_j$ as polynomials in $n$ and the parameters
(`Coefficients`, the univariate form, is empty). The recurrence is an identity in the parameters. It holds at all
parameter values at which every $S(n+j)$ is defined when a quotient such as $a!/(a-k)!$ is read as the product
$a(a-1)\cdots(a-k+1)$, with $0^0 = 1$, so that $\binom ak$ is a polynomial in $a$: a base or a linear factor in a
denominator must not vanish. At particular values the leading coefficient $c_J$ may vanish (for the sum of
$\binom nk x^k$ it does not, $c_1 = 1$), and the recurrence then does not determine $S(n+J)$. Factorials with
parameters do not bound the support, so the other factorials must.

**Letters in exponents.** A power $x^{ak}$ or $x^{an}$ with a letter $a$ is read with a new parameter `w1` for $x^a$.
`Substitutions` lists these names with their values and `Coefficient(j)` gives $c_j$ with the values inserted, so that
$\sum_k\binom nk x^{ak}$ satisfies $S(n+1) = (1+x^a)\,S(n)$. This reads $x^{ak}$ as $(x^a)^k$: $a$ is an integer or
$x$ is positive.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#ExpandedAndLetters)]

**Method.** $F(n+j,k) = H(n,k)\,p_j(n,k)$ with one hypergeometric term $H$ and polynomials $p_j$. The term ratio of $H$
in $k$ splits into linear factors, which gives Gosper's form
$\dfrac{H(k+1)}{H(k)} = \dfrac{a(k)\,c(k+1)}{b(k)\,c(k)}$. The equation

$$a(k)\,x(k+1) - b(k-1)\,x(k) = c(k) \sum_{j=0}^{J} c_j\,p_j(k)$$

is linear in the unknown $c_j$ and in the coefficients of the polynomial $x$, and is solved over $\mathbb{Q}(n)$.
The result is returned only after this equation has been checked as a polynomial identity.

**Natural bounds.** The factorials must make $F(n,k)$, read as a limit of Gamma functions in $k$, zero outside a finite
range of $k$. This is proved from sufficient conditions on the factorial arguments; if the proof fails, the result is
`null`. For example $\binom nk \frac{1}{k+1}$ does not qualify (its limit at $k=-1$ is $\frac1{n+1}$), while
$\frac{n!}{(k+1)!\,(n-k)!}$ does, and its sum includes $k=-1$.

**Sums over the range of the denominators.** For $\binom{n-k}{k} = \frac{(n-k)!}{k!\,(n-2k)!}$ the Gamma limit is not zero
for $k \gt n$. If the denominator arguments confine $k$ to a finite range $[L(n), U(n)]$ on which no numerator argument is
negative, $S(n)$ is the sum over that range, here $0 \le k \le n/2$. The recurrence is returned only if the certificate
identity telescopes on this range, that is, if $a(U) = 0$, $b(L-1) = 0$ and $c$ has no zero in $[L, U]$, for every $n$ from
`ValidFrom` on. This gives $S(n+2) = S(n+1) + S(n)$ for the Fibonacci sum $\sum_k\binom{n-k}k$. Factorials with parameters
are not supported in this case.

**Closed forms.** When a recurrence exists, every term of the sum has $\text{from} \le k \le n$ and the
coefficients split into linear factors with roots whose denominators are $1$, $2$, $3$ or $4$, `FiniteSums.ClosedForm`
solves a recurrence of order one from one value of the sum and returns factorials, as in $\sum_k \binom nk\binom{2n}{k} = \binom{3n}{n}$.

**Recurrences of higher order** (without parameters) are searched for hypergeometric solutions with Petkovšek's algorithm
over $\mathbb{Q}$: every such solution has $y(n+1)/y(n) = z\,\frac{a(n)}{b(n)}\frac{c(n+1)}{c(n)}$, where $a$ divides the
first coefficient $c_0(n)$, $b$ divides the shifted last one $c_J(n-J+1)$, $z$ is a root of a polynomial given by the
leading terms and $c$ is a polynomial. A combination of the solutions that agrees with the sum at $J$ consecutive $n$,
from where $c_J$ has no zero, agrees with it from there on; that is the closed form, such as
$\sum_k\binom n{2k}4^k = \frac{3^n + (-1)^n}{2}$. A result of `null` means that no combination was found: for the Franel
numbers $\sum_k\binom nk^3$ there is no hypergeometric solution. The recurrence itself is always available from
`Telescope`.

Recurrences of order one with parameters are solved the same way. The coefficients must split into factors $an+t$ with
$t$ linear in the parameters with integer coefficients, times factors without $n$. A factor with a parameter becomes a
quotient of gamma functions, $\prod_{m=n_0}^{n-1}(m+s) = \Gamma(n+s)/\Gamma(n_0+s)$ (for $s$ with mostly negative
parameter coefficients, $t=-s$, it is $(-1)^{n-n_0}\,\Gamma(t-n_0+1)/\Gamma(t-n+1)$), so that evaluating needs
`AxiomSharp.AdvancedFunctions`. The initial value is computed exactly; a factorial with a parameter must have a partner
with the same parameter part, so that the pair is a finite product. Examples are
$\sum_k\binom nk\binom m{n-k} = \binom{m+n}{n}$ and $\sum_k\binom ak\binom b{n-k} = \binom{a+b}{n}$. The formula is an
identity in the parameters. It is undefined where an argument of a gamma function is $0,-1,-2,\dots$ (for the second
example where $a+b$ is an integer below $n$, although the sum is $0$ there), and `Requirements` lists where a denominator
must not vanish.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#Telescoping)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#HypergeometricClosedForm)]

**Upper bounds $an+b$.** `FiniteSums.ClosedForm` also takes $an+b$ with integers $1 \le a \le 12$,
$\lvert b\rvert \le 30$ as the upper bound; the value is an expression in $n$, and `Upper` holds the bound. A summand
without a factorial of both $k$ and $n$ is summed up to $m$, then $m = an+b$ is substituted. A definite sum is read
with $1/j! = 0$ for negative $j$, and the bounds must be proved to contain every non-zero term, as in
$\sum_{k=0}^{2n}\binom nk = 2^n$ or $\sum_{k=0}^{2n}(-1)^k\binom{2n}{k}^3 = (-1)^n\frac{(3n)!}{n!^3}$. A bound that
cuts the support, such as $\sum_{k=0}^{n-1}\binom nk$, gives `null`.

**Sines and cosines.** `FiniteSums.ClosedForm` sums terms $c\,k^d$ times sines and cosines of $fk+p$, with $c$, $f$ and $p$
free of $k$, also their products and powers (product-to-sum identities) and together with other summands the method can
close. It uses $\sum p(k)e^{ifk}$ and the finite differences of $p$, so the value divides by powers of $2\sin(f/2)$:

$$\sum_{k=1}^{n}\cos kx = \frac{\sin\big((n+\tfrac12)x\big) - \sin\frac x2}{2\sin\frac x2}, \qquad x\notin 2\pi\mathbb{Z}.$$

For a frequency with letters the excluded values are returned as cases: `AngleCases` holds one value for every non-empty
set of the symbolic frequencies that are multiples of $2\pi$ (up to $4$ frequencies). A frequency without letters must be
a rational number, a rational multiple of a square root or of $\pi$; multiples of $2\pi$ are then summed as polynomials.
Frequencies such as $\pi+1$ give `null`, as do $\sin k/k$, $\sin k^2$ and $2^k\sin k$. Weights have degree at most $30$
and the expanded summand at most $64$ terms.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#TrigonometricSums)]

### Finite and infinite products

`FiniteProducts.ClosedForm(f, k, from, n)` returns a `ClosedProduct` with $\prod_{k=\text{from}}^{n} f(k) = \text{Value}$
for every integer $n \ge$ `ValidFrom`. The factor is a product of a rational function, constants free of $k$, powers
$q^{p(k)}$ with an integer-valued polynomial $p$, and integer powers of linear factors $ak+b$ with parameters in $a$ or
$b$. The zeros and poles of the rational function are rational or zeros of quadratics with a positive discriminant. It
uses $\prod_{k=m}^{n}(k-r) = \Gamma(n+1-r)/\Gamma(m-r)$; gamma values whose arguments differ by integers cancel to a
rational function (telescoping), integer and half-integer $r$ are written with `factorial`, other rational $r$ with
`gamma` (reference `AxiomSharp.AdvancedFunctions` to evaluate it). An irrational real $r$ (a zero of a quadratic, of a cubic with three real zeros, written with cosines, or of a quartic that is biquadratic after a shift and has four real zeros) keeps its own two gamma values,
as in
$$\prod_{k=1}^{n}(k^2-2) = \frac{\Gamma(n+1-\sqrt2)\,\Gamma(n+1+\sqrt2)}{\Gamma(1-\sqrt2)\,\Gamma(1+\sqrt2)}.$$
`ValidFrom` is `from - 1`, the empty product, unless a factor vanishes at $k = z \ge$ `from`: then `Value` is $0$ and
`ValidFrom` is $z$. A pole at an integer $k \ge$ `from` throws an `ArgumentException`. For a parameter $q$ the value
assumes $q \ne 0$ if $p$ takes negative values.

**Telescoping factors of higher degree.** Irreducible factors $p(k)$ and $p(k+s)$ with an integer $s \gt 0$ are reduced to one of them,
whatever their zeros are:
$$\prod_{k=m}^{n}\frac{p(k+s)}{p(k)} = \prod_{j=0}^{s-1}\frac{p(n+1+j)}{p(m+j)}, \qquad\text{for example}\qquad
\prod_{k=1}^{n}\frac{k^2+k+1}{k^2-k+1} = n^2+n+1, \qquad \prod_{k=2}^{n}\frac{k^3-1}{k^3+1} = \frac{2(n^2+n+1)}{3n(n+1)}.$$

**Parameters.** A linear factor with parameters is written as $a\,(k+b/a)$:
$$\prod_{k=m}^{n}(ak+b) = a^{n-m+1}\,\frac{\Gamma(n+1+b/a)}{\Gamma(m+b/a)}, \qquad
a \ne 0, \quad m + \frac ba \notin \{0, -1, -2, \dots\},$$
the Pochhammer symbol $(m+b/a)_{n-m+1}$ times $a^{n-m+1}$. Parameter values are not checked against these conditions
(they appear in the recorded `Steps`); where $m+b/a$ is a non-positive integer a factor vanishes or the quotient of gamma
functions is undefined. A shift $b/a$ that simplifies to a number is treated with the rational function, so that its zeros
and poles are found.

A rational function of $k$ and up to four letters that is not written as such a product is factored over $\mathbb{Q}$ first: $k^2-x^2$ is read as
$(k-x)(k+x)$, factors with letters telescope as above, as in
$\prod_{k=1}^{n}\frac{k^2+x}{(k+1)^2+x} = \frac{1+x}{(n+1)^2+x}$, and $k^2-p$ gives gamma values at $\pm\sqrt p$ if the domain of $p$ shows that
the zeros are real (`Domain.PositiveReals`).

`InfiniteProducts.Evaluate(f, k, from)` treats rational factors $R(k)$. Without a zero factor the product converges to a
limit other than $0$ exactly if $R(k) = 1 + O(k^{-2})$; otherwise `Behaviour` says whether the partial products tend to
$0$, grow without bound or have no limit. A convergent product with rational zeros $a_i$ and poles $b_i$ has the value
$$\prod_{k=m}^{\infty}\prod_i\frac{k-a_i}{k-b_i} = \prod_i\frac{\Gamma(m-b_i)}{\Gamma(m-a_i)},$$
simplified by $\Gamma(x+1) = x\,\Gamma(x)$, $\Gamma(\tfrac12) = \sqrt\pi$ and $\Gamma(x)\Gamma(1-x) = \pi/\sin\pi x$; remaining
gamma values stay in the expression. Every complete set of gamma values with arguments in steps of $\tfrac1n$ and exponents
of one sign is reduced first by Gauss's multiplication formula,
$$\prod_{j=0}^{n-1}\Gamma\Big(z+\frac jn\Big) = (2\pi)^{(n-1)/2}\, n^{1/2-nz}\,\Gamma(nz),$$
so that $\Gamma(\tfrac18)\,\Gamma(\tfrac58) = 2^{3/4}\sqrt\pi\,\Gamma(\tfrac14)$ and a product with the value
$\sqrt\pi\,\Gamma(\tfrac14)/(\Gamma(\tfrac18)\,\Gamma(\tfrac58))$ evaluates to $2^{-3/4}$.

**Irrational and complex zeros.** These are evaluated when the zeros pair up as $c \pm s$ around a centre $c$ with an
integer $2c$: the irreducible factor over $\mathbb{Q}$ is a quadratic $k^2 + pk + q$ with an integer $p$, or a quartic
$(k-c)^4 + a(k-c)^2 + b$. With $N = 2(m-c)$ and $t = s^2$ the pair contributes
$\Gamma(\tfrac N2 - s)\,\Gamma(\tfrac N2 + s)$, which $\Gamma(x+1) = x\,\Gamma(x)$ and the reflection formula turn into a
rational number times
$$\Gamma(1-s)\,\Gamma(1+s) = \frac{\pi s}{\sin \pi s} \quad (N \text{ even}), \qquad
\Gamma(\tfrac12-s)\,\Gamma(\tfrac12+s) = \frac{\pi}{\cos \pi s} \quad (N \text{ odd}).$$
For an imaginary $s$ these are $\sinh$ and $\cosh$. The two values $t, \bar t$ of a quartic may be complex; then
$s = u + iv$ and $\lvert\sin \pi s\rvert^2 = (\cosh 2\pi v - \cos 2\pi u)/2$,
$\lvert\cos \pi s\rvert^2 = (\cosh 2\pi v + \cos 2\pi u)/2$. Examples are
$$\prod_{k\ge1}\Big(1+\frac1{k^2}\Big) = \frac{\sinh\pi}{\pi}, \qquad
\prod_{k\ge1}\Big(1-\frac2{k^2}\Big) = \frac{\sin\sqrt2\,\pi}{\sqrt2\,\pi}, \qquad
\prod_{k\ge1}\Big(1+\frac1{k^4}\Big) = \frac{\cosh\sqrt2\,\pi - \cos\sqrt2\,\pi}{2\pi^2}.$$
**Other irrational and complex zeros.** For a monic irreducible factor $p$ over $\mathbb{Q}$ and its roots $\alpha$,
$$\prod_{k=m}^{n}\lvert p(k)\rvert = \exp\sum_{p(\alpha)=0}\big(\ln\Gamma(n+1-\alpha)-\ln\Gamma(m-\alpha)\big),\qquad
\prod_{k=m}^{\infty}R(k) = \pm\prod_i \lvert\Gamma(m-b_i)\rvert^{\pm1}\exp\Big(\mp\sum_{p_i(\alpha)=0}\ln\Gamma(m-\alpha)\Big).$$
The sum is a root sum of the node `lngamma`, which evaluates to any number of digits; the sign is that of the finitely many
negative factors. `FiniteProducts.ClosedForm` and `InfiniteProducts.Evaluate` use it where no form above applies, up to
degree $16$ per factor:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#AlgebraicProducts)]

With a letter whose sign is open, the infinite product takes the branch $\sinh$ for a sum of squares ($1 + a/k^2$) and
states it in `Requirements` ($a > 0$).

**Letters in the coefficients.** Up to four letters may occur if $R(k) = 1 + O(k^{-2})$ holds for all their values. Numerator and
denominator are factored over $\mathbb{Q}$; zeros and poles with an integer distance telescope, two zeros (or two poles) with an
integer sum are paired as above, and other linear factors leave gamma values:
$$\prod_{k\ge1}\Big(1-\frac{x^2}{k^2}\Big) = \frac{\sin\pi x}{\pi x}, \qquad
\prod_{k\ge1}\Big(1+\frac{4x^2}{(2k-1)^2}\Big) = \cosh\pi x, \qquad
\prod_{k\ge1}\frac{(k+a)(k+b)}{k\,(k+a+b)} = \frac{\Gamma(1+a+b)}{\Gamma(1+a)\,\Gamma(1+b)}.$$
An irreducible quadratic factor needs a discriminant of known sign: a square times a number, or a sign that follows from the domains of
the letters (`Domain.PositiveReals`). The value belongs to general values of the letters: where it reads $0/0$, as at $x = 0$, the limit is
meant, and there is no product where a factor has a pole.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#Products)]

**Telescoping families.** Some products of transcendental or doubly exponential factors have partial products in closed form.
With $\theta_k = a r^k$ and $\theta = \theta_m$ for a product from $k = m$:

| factor | $r$ | value |
|---|---|---|
| $\cos\theta_k$, $\cosh\theta_k$ | $\tfrac12$ | $\sin 2\theta/2\theta$, $\sinh 2\theta/2\theta$ |
| $2\cos\theta_k - 1$, $2\cosh\theta_k - 1$ | $\tfrac12$ | $(2\cos 2\theta + 1)/3$, $(2\cosh 2\theta + 1)/3$ |
| $1 - \tfrac43\sin^2\theta_k$, $1 + \tfrac43\sinh^2\theta_k$ | $\tfrac13$ | $\sin 3\theta/3\theta$, $\sinh 3\theta/3\theta$ |
| $1 - \tan^2\theta_k$, $1 + \tanh^2\theta_k$ | $\tfrac12$ | $2\theta/\tan 2\theta$, $2\theta/\tanh 2\theta$ |

With $y_k = x^{b^k}$, $y = x^{b^m}$, an integer $b \ge 2$, $m \ge 0$ and the convergence condition $\lvert x\rvert \lt 1$,

$$\prod_{k\ge m}\big(1 + y_k + \dots + y_k^{b-1}\big) = \frac1{1-y}, \qquad
\prod_{k\ge m}\big(1 - y_k + y_k^2\big) = \frac1{1+y+y^2} \quad (b = 2).$$

`Requirements` lists what a letter must satisfy: the formula is defined and no factor is zero, so the limit is not $0$
(for example $\sin 2\theta \ne 0$ for $\cos\theta_k$, $\cos 2\theta \ne -\tfrac12$ for $2\cos\theta_k - 1$). A rational $x$ outside $\lvert x\rvert \lt 1$ is classified (diverges, zero
factor, or a limit at $x = \pm1$), and so is a zero factor at a rational multiple of $\pi$. The $\tan^2$ product with a letter
is stated for $\lvert\theta\rvert \lt \pi/2$; other numbers than rationals and rational multiples of $\pi$ give `null`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CombinatoricsExamples.cs#TelescopingFamilies)]

## Combinatorial probability

A *random experiment* has a finite sample space $\Omega$ of outcomes; an *event* is a subset $A \subseteq \Omega$.
A probability measure assigns $P(\{\omega\}) \ge 0$ to every outcome with $\sum_{\omega} P(\{\omega\}) = 1$ and
$P(A) = \sum_{\omega \in A} P(\{\omega\})$. All results below are exact fractions.

**Laplace probability.** If all $\lvert \Omega \rvert$ outcomes are equally likely,

$$
P(A) = \frac{\lvert A \rvert}{\lvert \Omega \rvert} = \frac{\text{number of favourable outcomes}}{\text{number of possible outcomes}},
$$

and both numbers are counted with the formulas above (permutations, variations, combinations). `Laplace(favourable,
possible)` takes the counts, `Laplace(outcomes, predicate)` counts by enumeration.

**Rules.** For events $A$, $B$:

* complement: $P(\bar A) = 1 - P(A)$, so "at least one success in $n$ independent trials" has probability
  $1 - (1 - p)^n$ (`AtLeastOnce`);
* addition rule: $P(A \cup B) = P(A) + P(B) - P(A \cap B)$, which is inclusion–exclusion for two sets (`Union`);
* conditional probability: $P(A \mid B) = \dfrac{P(A \cap B)}{P(B)}$ for $P(B) > 0$ (`Conditional`), equivalently the
  multiplication rule $P(A \cap B) = P(B)\,P(A \mid B)$ (`Intersection`);
* independence: $A$ and $B$ are independent iff $P(A \cap B) = P(A)\,P(B)$ (`AreIndependent`, decided exactly).
  Events $A_1, \dots, A_k$ are *mutually* independent iff $P\bigl(\bigcap_{i \in I} A_i\bigr) = \prod_{i \in I} P(A_i)$ for
  every $I \subseteq \{1, \dots, k\}$ with $\lvert I \rvert \ge 2$; pairwise independence does not imply this.

**Total probability and Bayes' theorem.** If $B_1, \dots, B_k$ partition $\Omega$ (pairwise disjoint,
$\sum_i P(B_i) = 1$), then

$$
P(A) = \sum_{i=1}^{k} P(A \mid B_i)\,P(B_i), \qquad
P(B_j \mid A) = \frac{P(A \mid B_j)\,P(B_j)}{\sum_{i=1}^{k} P(A \mid B_i)\,P(B_i)} .
$$

`TotalProbability(priors, likelihoods)` and `Bayes(priors, likelihoods)` take $P(B_i)$ and $P(A \mid B_i)$;
`Bayes(prior, likelihood, likelihoodIfNot)` is the two-hypothesis form used for diagnostic tests.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ProbabilityExamples.cs#ClassicalProbability)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ProbabilityExamples.cs#BayesTheorem)]

**Urn models.** An urn holds $N$ balls, $M$ of them marked; $n$ balls are drawn and $X$ counts the marked ones.

* *With replacement* the draws are independent with $p = M/N$, and $X$ is binomially distributed:
  $P(X = k) = \binom{n}{k} p^k (1 - p)^{n - k}$ (`UrnWithReplacement`, `Binomial`).
* *Without replacement* every $n$-subset is equally likely, there are $\binom{N}{n}$ of them and
  $\binom{M}{k}\binom{N - M}{n - k}$ favourable ones, so $X$ is hypergeometric:
  $P(X = k) = \dfrac{\binom{M}{k}\binom{N - M}{n - k}}{\binom{N}{n}}$ (`UrnWithoutReplacement`).
* With $r$ colours ($N_i$ balls of colour $i$) the probability of $k_i$ balls of colour $i$ is
  $\dfrac{\prod_i \binom{N_i}{k_i}}{\binom{N}{n}}$ without replacement (`MultivariateHypergeometric`) and
  $\dfrac{n!}{k_1! \cdots k_r!}\, p_1^{k_1} \cdots p_r^{k_r}$ with replacement (`Multinomial`).
* The *birthday problem* is drawing with replacement from $d$ days: all $n$ birthdays differ with probability
  $\frac{d(d-1)\cdots(d-n+1)}{d^n}$ (ordered samples without repetition over all ordered samples), so
  `SharedBirthday(n, d)` returns the complement; for $d = 365$ it exceeds $\tfrac12$ from $n = 23$ on.

For large $N$ the hypergeometric probabilities approach the binomial ones with $p = M/N$; the distributions themselves
(with mean, variance, CDF) are in [Statistics](statistics.md).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ProbabilityExamples.cs#UrnModels)]

**Finite probability spaces.** `FiniteProbabilitySpace<T>` stores the outcomes with their probabilities
(`Uniform(outcomes)` for Laplace experiments, or explicit weights). Events are predicates; the space computes
$P(A)$, $P(A \mid B)$, (mutual) independence, the distribution $P(X = x)$ of a random variable, its expectation
$E[X] = \sum_\omega X(\omega)\,P(\{\omega\})$ and variance $\operatorname{Var}(X) = E[X^2] - (E[X])^2$. `Product` builds the
space of two independent experiments, $P(\{(\omega_1, \omega_2)\}) = P_1(\{\omega_1\})\,P_2(\{\omega_2\})$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ProbabilityExamples.cs#ProbabilitySpaces)]

## Exact vs. approximate

Everything is exact: counts are `BigInteger` (no overflow, no floating point). The price is time and memory
for large arguments: factorials and Fibonacci numbers are computed iteratively in $O(n)$ big-integer
operations, `StirlingSecondKind` fills an $n \times k$ table, and the `Generate*` methods enumerate
exponentially many results.

`Combinatorics` and `DiscreteStructures` overlap: both define factorial, binomial and multinomial coefficients, Stirling,
Bell and Catalan numbers, with identical results (Fibonacci is `FibonacciNumber` in `Combinatorics` and `Fibonacci` in
`DiscreteStructures`). `FiniteProbabilitySpace` enumerates its outcomes, so product spaces grow multiplicatively, and
`AreMutuallyIndependent` checks all $2^k - k - 1$ product conditions, for at most $20$ events; continuous distributions
are in [Statistics](statistics.md). The finite sums and means take `Rational` data: irrational means (geometric, power
means) are approximations to `EvaluationContext.Digits` digits, while the comparison `IsOrdered` is exact.

## Limitations and known issues

The module is exact throughout; its size limits and the overlap of the two classes are described above.

* `ClosedForm` of a definite sum covers the binomial families above sums with a recurrence of order one (with or
  without parameters) and sums without parameters whose recurrence of order at most $4$ has enough solutions that are
  hypergeometric over $\mathbb{Q}$. It returns `null` for the others ($\sum_k\binom nk^3$, or $\sum_k\binom n{2k}5^k$ with its
  irrational ratios) and for definite sums whose bounds are not proved
  to contain the whole support (partial sums such as $\sum_{k=0}^{n-1}\binom nk$). With parameters it also returns `null` if a
  factorial with a parameter has no partner in the summand ($\sum_k\binom nk/(a+k)!$) or a coefficient of the recurrence
  has a factor in $n$ that is not of the form $an+t$; gamma quotients can be undefined where the sum is defined.
  For higher orders the polynomial $c$ is searched up to degree $30$, at most $1024$ choices of $a$ and $b$ are tried, and
  the roots of $a$ and $b$ must be integers, halves, thirds or quarters. A failing search for a recurrence of order up to
  $4$ can take noticeably longer than one of order one. Pinned by `HypergeometricClosedFormTests`.
* `Telescope` accepts at most four parameters, no parameter as a multiple of $n$ or $k$ inside a factorial
  ($(ak)!$ with a letter $a$; numbers such as $(3k)!$ are fine), no letter in an exponent other than a linear multiple
  $x^{ak}$, $x^{2an}$ of $n$ or $k$ ($x^{abk}$, $x^{ak^2}$), no other rational factors than linear
  ones that fit factorials, and only natural bounds or a finite range of the denominators on which no numerator argument
  is negative (then without parameters in factorials). Large systems are abandoned with `null`. The order is at most $4$,
  so $\sum_k(-1)^k\binom nk\binom{ck}n = (-c)^n$, for which this method needs order $c-1$, is found only up to $c=5$. The
  tests for the bounds are sufficient, not necessary, so they may reject a summand with finite support. `ClosedForm` of a
  definite sum uses natural bounds only. The minimality of the order is relative to
  this method. Pinned by `CreativeTelescopingTests`.
* Indefinite summands: factorials times a parameter base ($x^k/k!$),
  poles beyond $5000$ or of order above $21$ (above that no polygamma function is registered), denominator factors with parameters that do not split into powers of linear factors in $k$ ($k/(k^2+a)$, or $1/(k^2+2ak+b)$), expanded denominators with more than two different linear factors if their number exceeds six or all but two of them do not have roots affine in the parameters ($-a^2$, $-1/a$), and results that need other
  functions than harmonic numbers, digamma and polygamma ($\sum 2^k/k$) give `null`. Pinned by `ClosedFormSumTests.Limitations`.
* Terms with different $q$, factorials or constant factors $c$ are summed separately, so factorial or $q^k$ terms that
  only telescope across such groups give `null`. For rational summands the harmonic numbers then stay in the result
  with coefficients that cancel only for particular parameter values.
* A closed form in binomial sums with parameter bases may be undefined where a power $(x+y)^{n-j}$ with a negative
  exponent meets $x + y = 0$, or where $x = 0$ and the summand has a weight $1/(k+a)$.
* A negative exponent shift stays a factor of the formula: for $q^{k-1}$ with a parameter $q$ the value is undefined at
  $q = 0$ (substitute $0$ into the summand instead), and $0^{k-1}$ gives `null`.
* `ValidFrom` concerns the index only: a factor free of $k$ that is undefined at some $n$, as in $\sum k/n$ at $n = 0$,
  stays undefined there.

* Trigonometric sums with symbolic frequencies and another summand whose closed form has exceptional parameter values
  give `null` (one list of cases per result). Pinned by `TrigonometricSumTests.Unsupported`.
* `FiniteProducts.ClosedForm` returns `null` for factors of degree above $16$ without radical zeros that do not telescope,
  for a factor whose zeros are too large to determine the sign (bound above $10^5$), for sums involving powers ($2^k + 1$), for irreducible factors with parameters of
  degree $2$ or more that do not telescope ($k^2+x$; $k^2-x$ without a domain for $x$), also if such a factor contains the upper bound or
  stands beside a power $q^k$, factorials in the factor and non-integer exponents; shifts between
  zeros and poles are limited to $400$. The conditions on parameters are not part of the returned `ClosedProduct`.
  Pinned by `ClosedFormProductTests` and `TelescopingProductTests`.
* `RestrictedPartitions` accepts at most $1000$ different parts (from at most $100000$ items) and $n$ times their number up to
  $5\cdot10^7$. It also throws if the table of counts (or, for compositions, the last $\max S$ counts) would need more than
  about $500$ MB, or if the additions for compositions are too long (parts $1, 2$: $n$ up to about $350000$); `Formula`
  needs $\operatorname{lcm}S\cdot\lvert S\rvert \le 100000$ and at most $60$ parts, and throws otherwise. There is no
  formula for distinct parts or compositions. Pinned by `RestrictedPartitionTests`.
* `InfiniteProducts.Evaluate` returns `null` for anything but the telescoping families above and a rational function whose
  coefficients are rational or contain up to four letters. The families are matched in the written form (ratio $\frac12$ or
  $\frac13$, one power base $x$), with $\lvert m\rvert \le 1000$ and $b^m \le 10^6$; a base $x$ that is an irrational number
  gives `null`. Pinned by `TelescopingFamilyProductTests`. With letters it returns `null`, too, unless the product converges for all their values ($1 + x/k$), and `Value` is
  `null` for irreducible factors of degree $3$ or more and for quadratics whose discriminant has an unknown sign
  ($1 - x/k^2$ without a domain for $x$). Pinned by `InfiniteLetterProductTests`. Gamma values
  are only simplified by complete sets of the Gauss multiplication formula (the largest first) and by the reflection
  formula; other relations between gamma values are not applied. For rational coefficients `Value` is
  `null` for a factor of degree above $16$ without rational zeros and for a factor whose zeros are too large to determine
  the sign. The root sums over `lngamma` are not reduced to elementary functions (a quadratic whose zeros have a non-integer
  sum, a cubic such as $k^3-2$), and `lngamma` cannot be differentiated. Pinned by `AlgebraicProductTests`.

## See also

* API reference: <xref:AxiomSharp.Combinatorics.Combinatorics>, <xref:AxiomSharp.Combinatorics.Permutations>,
  <xref:AxiomSharp.Combinatorics.Variations>, <xref:AxiomSharp.Combinatorics.Combinations>,
  <xref:AxiomSharp.Combinatorics.PascalsTriangle>, <xref:AxiomSharp.Combinatorics.DiscreteStructures>,
  <xref:AxiomSharp.Combinatorics.Probability>, <xref:AxiomSharp.Combinatorics.FiniteProbabilitySpace`1>
* [Statistics](statistics.md): the binomial and hypergeometric distributions are built from these counts.
* [Sets](sets.md) and [Number theory](number-theory.md): subsets, $\varphi$ and partition numbers.
