# Combinatorics

`AxiomSharp.Combinatorics` counts and enumerates arrangements: factorials, binomial and multinomial
coefficients, permutations, variations and combinations (with and without repetition), Pascal's triangle,
Stirling, Bell, Catalan, Fibonacci and Lucas numbers, integer partitions, compositions, derangements,
inclusion–exclusion, linear recurrences and lattice paths, finite sums (Faulhaber), means and inequalities between means,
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

No open limitations: the module is exact throughout; its size limits and the overlap of the two classes are described above.

## See also

* API reference: <xref:AxiomSharp.Combinatorics.Combinatorics>, <xref:AxiomSharp.Combinatorics.Permutations>,
  <xref:AxiomSharp.Combinatorics.Variations>, <xref:AxiomSharp.Combinatorics.Combinations>,
  <xref:AxiomSharp.Combinatorics.PascalsTriangle>, <xref:AxiomSharp.Combinatorics.DiscreteStructures>,
  <xref:AxiomSharp.Combinatorics.Probability>, <xref:AxiomSharp.Combinatorics.FiniteProbabilitySpace`1>
* [Statistics](statistics.md): the binomial and hypergeometric distributions are built from these counts.
* [Sets](sets.md) and [Number theory](number-theory.md): subsets, $\varphi$ and partition numbers.
