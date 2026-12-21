# Sets

`AxiomSharp.Sets` provides sets in two forms: **symbolic set expressions** (trees that can be simplified,
normalized and evaluated for their cardinality) and **algebra on concrete sets** (`ISet<T>`: law checks,
power set, Cartesian product, relations), plus rational **intervals** and **fuzzy sets**. It covers
set operations, relations between sets and their laws (commutative, associative, distributive, De Morgan),
binary relations, intervals and fuzzy sets.

## Namespaces

```csharp
using AxiomSharp.Sets;                  // SetExpression, SetAlgebra, RelationAlgebra, IntervalAlgebra, FuzzySet<T>
using AxiomSharp.Core.Expressions;      // Expression: the elements of symbolic sets
using AxiomSharp.Core.NumberSystems;    // Rational: exact cardinalities and interval bounds
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.Sets.SetExpression> and subclasses | symbolic sets: `FiniteSet`, `Empty`, `Universal`, `Where`, union, intersection, difference, complement, power set, Cartesian product |
| <xref:AxiomSharp.Sets.SetNormalizationEngine>, <xref:AxiomSharp.Sets.SetPatternMatcher>, <xref:AxiomSharp.Sets.SetExpressionAnalyzer> | normalization, pattern matches, structural analysis |
| <xref:AxiomSharp.Sets.SetSimplificationRules> | catalogue of 27 rewrite rules as `ISimplificationRule` (see [status](#setsimplificationrules-status)) |
| <xref:AxiomSharp.Sets.SetAlgebra>, <xref:AxiomSharp.Sets.RelationAlgebra> | laws and relations on `ISet<T>` |
| <xref:AxiomSharp.Sets.IntervalAlgebra.Interval> | intervals with `Rational` bounds |
| <xref:AxiomSharp.Sets.FuzzySet`1> | fuzzy sets with `decimal` membership degrees |

## Set operations

For sets $A, B$ in a universe $U$:

$$
\begin{aligned}
A \cup B &= \{x \mid x \in A \vee x \in B\}, & A \cap B &= \{x \mid x \in A \wedge x \in B\},\\
A \setminus B &= \{x \mid x \in A \wedge x \notin B\}, & A^{c} &= U \setminus A,\\
A \triangle B &= (A \setminus B) \cup (B \setminus A), & \mathcal{P}(A) &= \{X \mid X \subseteq A\},\\
A \times B &= \{(a,b) \mid a \in A,\ b \in B\}.
\end{aligned}
$$

| Operation | Operator (short form) | Method (explicit form) |
|---|---|---|
| $A \cup B$ | `a \| b` | `a.Union(b)` |
| $A \cap B$ | `a & b` | `a.Intersect(b)` |
| $A \setminus B$ | `a - b` | `a.Difference(b)` |
| $A^c$ | `~a` (universe is the symbol `Universe`) | `a.Complement(u)` |
| $A \triangle B$ | `a ^ b` | `a.SymmetricDifference(b)` |
| $A \subseteq B$, $A \subsetneq B$ | `a <= b`, `a < b` (and `>=`, `>` for $\supseteq$, $\supsetneq$) | `a.IsSubsetOf(b)`, `a.IsProperSubsetOf(b)` |
| $x \in A$, $\lvert A \rvert$ | – | `a.Contains(x)`, `a.Cardinality` |
| $\mathcal{P}(A)$, $A \times B$ | – | `a.PowerSet`, `a.CartesianProduct(b)` |

The same operators exist on `Interval` (`a | b`, `a & b`; `null` when the union is not an interval or the intersection
is empty, as with the methods) and on `FuzzySet<T>` (`a | b` maximum, `a & b` minimum). The inclusion operators return the
0/1-valued expression, not a `bool`, because the answer may depend on variables; `Evaluate()` without arguments evaluates
an expression without variables.

Every call only builds an expression tree. `Evaluate` computes the cardinality as an exact `Rational`
whenever the elements of the set can be determined: explicit sets, $\emptyset$, and any nesting of union,
intersection, difference, symmetric difference, complement (in an explicit universe), power set (up to 16 elements)
and Cartesian product of such sets (`SetRewriter.TryEnumerate` returns the elements). The counting rules are

$$
\lvert A \cup B \rvert = \lvert A \rvert + \lvert B \rvert - \lvert A \cap B \rvert, \qquad
\lvert A \times B \rvert = \lvert A \rvert \cdot \lvert B \rvert, \qquad
\lvert \mathcal{P}(A) \rvert = 2^{\lvert A \rvert}.
$$

Membership and inclusion evaluate to $1$ (true) or $0$ (false). Where the answer is not determined by the expression,
`Evaluate` throws `InvalidOperationException` instead of guessing: the cardinality of a universal set, of a set-builder set
that is not cut down to a listed set, membership in a set-builder set whose predicate has further free variables, and
$x \in \{1, 2\}$ for a variable $x$ (explicit elements are compared structurally, so a missing element is a definite "no"
only when no variables are involved). The operator `~a` takes the complement in the symbolic universe `Universe`; to list
the elements of a complement, use `a.Complement(u)` with an explicit universe $u$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#FiniteSetCounting)]

Membership and inclusion are decided from the structure of the set where listing it is impossible or too large
(`SetRewriter.TryContains`, `TrySubset`, `TryProperSubset`):

$$
\begin{aligned}
&x \in A \cup B \iff x \in A \vee x \in B, \quad x \in A \cap B \iff x \in A \wedge x \in B, \quad
x \in A \setminus B \iff x \in A \wedge x \notin B,\\
&X \in \mathcal{P}(A) \iff X \subseteq A, \quad (a, b) \in A \times B \iff a \in A \wedge b \in B, \quad x \in U,
\quad x \in \{v \mid P(v)\} \iff P(x) \ne 0,\\
&A \cup B \subseteq C \iff A \subseteq C \wedge B \subseteq C, \quad A \subseteq B \cap C \iff A \subseteq B \wedge A \subseteq C,
\quad \mathcal{P}(A) \subseteq \mathcal{P}(B) \iff A \subseteq B,
\end{aligned}
$$

and $A \subseteq B$ element by element when $A$ can be listed. A predicate $P$ of a set-builder set (`SetExpression.Where`)
is true where it evaluates to a non-zero number. With these rules an intersection or difference whose left side (for
$\cap$ either side) can be listed is listed too, e.g. $\{1, 2, 3\} \cap \{x \mid x^2 - 4\} = \{1, 3\}$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#MembershipWithoutListing)]

## Simplification and normalization

`Simplify()` of every set expression runs the rewrite engine <xref:AxiomSharp.Sets.SetRewriter>. It works bottom-up with
plain pattern tests on the tree (it does not use the pattern matcher of the core module), treats chains of $\cup$ and
$\cap$ as sets, and reports every rule through `Steps`:

$$
\begin{aligned}
&A \cup \emptyset = A, \quad A \cap U = A, \quad A \cup U = U, \quad A \cap \emptyset = \emptyset, \quad A \cup A = A = A \cap A,\\
&A \cup A^c = U, \quad A \cap A^c = \emptyset, \quad (A^c)^c = A, \quad A \setminus A = \emptyset, \quad A \setminus \emptyset = A,
\quad \emptyset \setminus A = \emptyset,\\
&A \cup (A \cap B) = A, \quad A \cap (A \cup B) = A, \quad A \cup (A \setminus B) = A, \quad (A \setminus B) \cap B = \emptyset .
\end{aligned}
$$

Operations on **explicit sets** are carried out: $\{1,2,3\} \cup \{3,4\}$ becomes $\{1,2,3,4\}$, the same for $\cap$,
$\setminus$ and complements in an explicit universe; $\mathcal{P}(A)$ of an explicit set with at most 10 elements is listed
(the subsets are explicit sets, $\mathcal{P}(\emptyset) = \{\emptyset\}$), and $A \times B$ of explicit sets is the set of
`PairExpression`s. The relations $\subseteq$, $\subset$, $\in$ and the cardinality $\lvert A \rvert$ simplify to constants
on explicit sets. Explicit sets are equal iff they have the same elements (`{1,2} == {2,1}`), their `ToString()` is
`{1, 2}` with sorted elements and `SetRewriter.ToLatex` renders any set expression.

`SetNormalizationEngine.Normalize` additionally flattens nested unions and intersections, applies
distributive laws and De Morgan's laws
$(A \cup B)^c = A^c \cap B^c$, orders the operands canonically and iterates until a fixed point is reached
(`NormalizationOptions.Default`, `.Conservative`, `.Aggressive` select how far it goes).
`Simplify()` deliberately applies only the laws listed above, which never make an expression larger; distributivity
and De Morgan's laws can enlarge it, so they belong to `Normalize`.
`SetNormalizationUtilities.AreNormalizedEquivalent` compares two expressions after normalization;
`SetExpressionAnalyzer.Analyze` and `SetNormalizationUtilities.GenerateTransformationReport` report
complexity, depth and applicable patterns.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#SymbolicSimplification)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#SetRewriting)]

### SetSimplificationRules status

`SetSimplificationRules.GetAllRules()` is compiled and public and returns 27 `ISimplificationRule` instances that
encode the laws above for the core `SimplificationEngine`. The rule classes are `internal` and the core pattern class has
no set operations, so they are **not** used by `Simplify()`. Set simplification is done by `SetRewriter`, which lives in
this module and needs no change to the core module.

## Laws on concrete sets

`SetAlgebra.Verify*Law` check the laws of set algebra on given `ISet<T>` instances (useful as property
tests):

$$
\begin{aligned}
A \cup B &= B \cup A, & A \cap B &= B \cap A && \text{(commutative)}\\
(A \cup B) \cup C &= A \cup (B \cup C) && && \text{(associative)}\\
A \cap (B \cup C) &= (A \cap B) \cup (A \cap C), & A \cup (B \cap C) &= (A \cup B) \cap (A \cup C) && \text{(distributive)}\\
(A \cap B)^c &= A^c \cup B^c, & (A \cup B)^c &= A^c \cap B^c && \text{(De Morgan)}\\
A \cap (A \cup B) &= A, & A \cup (A \cap B) &= A && \text{(absorption)}
\end{aligned}
$$

`SetAlgebra.PowerSet` and `SetAlgebra.CartesianProduct` enumerate $\mathcal{P}(A)$ and $A \times B$; `PowerSet` materializes all $2^n$ subsets and accepts at most 26 elements, `EnumeratePowerSet` yields them lazily (up to 62 elements).
The correspondence with the connectives of [Logic](logic.md) is $\cup \leftrightarrow \vee$,
$\cap \leftrightarrow \wedge$, $A^c \leftrightarrow \neg$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#SetLawsOnConcreteSets)]

## Relations

A binary relation $R \subseteq A \times A$ is *reflexive* if $(x,x) \in R$ for all $x \in A$,
*symmetric* if $(x,y) \in R \Rightarrow (y,x) \in R$, *antisymmetric* if
$(x,y), (y,x) \in R \Rightarrow x = y$ and *transitive* if $(x,y), (y,z) \in R \Rightarrow (x,z) \in R$.
An *equivalence relation* is reflexive, symmetric and transitive; an *order relation* is reflexive,
antisymmetric and transitive. `RelationAlgebra` tests exactly these properties
(`IsReflexive`, `IsSymmetric`, `IsAntisymmetric`, `IsTransitive`, `IsEquivalenceRelation`, `IsOrderRelation`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#Relations)]

## Intervals

<xref:AxiomSharp.Sets.IntervalAlgebra.Interval> models $[a,b]$, $(a,b)$, $[a,b)$ and $(a,b]$ with exact
`Rational` bounds. Factory methods are `Closed`, `Open`, `OpenClosed` (a,b] and `ClosedOpen` [a,b) (the same names as `RealInterval` in Core); further members are
`Contains`, `Length` $= b - a$, `IsEmpty` ($a > b$, or $a = b$ with an excluded endpoint) and:

* `Intersection` returns $A \cap B$ or `null` if it is empty. An endpoint belongs to the result only if it belongs to
  both intervals: $[0,2] \cap (0,1) = (0,1)$, $[0,1] \cap [1,2] = [1,1]$, $[0,1) \cap [1,2] = \emptyset$.
* `Union` returns $A \cup B$ if that is again an interval, otherwise `null`: the intervals overlap, or touch at a point
  that one of them contains. $[0,1] \cup (1,2) = [0,2)$, but $(0,1) \cup (1,2)$ is not an interval (the point $1$ is
  missing).
* `Difference` returns $A \setminus B$ as a list of at most two disjoint intervals, `IsSubsetOf` tests inclusion.

`ToString()` prints the usual bracket notation.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#Intervals)]

## Fuzzy sets

A fuzzy set $A$ over $X$ is described by its membership function $m_A: X \to [0,1]$.
<xref:AxiomSharp.Sets.FuzzySet`1> implements the standard (Zadeh) operations and characteristics (membership degrees
outside $[0,1]$ are rejected with an `ArgumentOutOfRangeException`):

$$
m_{A \cup B}(x) = \max\bigl(m_A(x), m_B(x)\bigr), \quad
m_{A \cap B}(x) = \min\bigl(m_A(x), m_B(x)\bigr), \quad
m_{A^c}(x) = 1 - m_A(x),
$$

$$
\operatorname{supp}(A) = \{x \mid m_A(x) > 0\}, \qquad
\operatorname{hgt}(A) = \sup_{x \in X} m_A(x), \qquad
\operatorname{card}(A) = \sum_{x \in X} m_A(x).
$$

The universe must be passed to `Complement`, because elements that are not stored have degree $0$ and
complement to $1$. Other triangular norms and conorms are available through `Intersection(other, tNorm)` and
`Union(other, tConorm)` with `TNorms` (minimum, product $ab$, Łukasiewicz $\max(0, a+b-1)$, drastic) and `TConorms`
(maximum, probabilistic sum $a + b - ab$, bounded sum $\min(1, a+b)$, drastic); `AlphaCut(alpha)` returns
$\{x \mid m_A(x) \ge \alpha\}$. The degrees are `decimal` numbers: $\max$, $\min$, $1 - m$, the Łukasiewicz and bounded
operations and the cardinality are exact for decimal inputs; products ($ab$, $a + b - ab$) are rounded after 28 significant digits.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SetsExamples.cs#FuzzySets)]

## Exact vs. approximate

Cardinalities (`Rational`), interval bounds (`Rational`) and all set operations are exact. Fuzzy membership
degrees are `decimal`: decimal fractions such as $0.1$ are represented exactly, but the values are not
`Rational` and a conversion is needed to mix them with the exact types.

## Limitations and known issues

No open limitations: the cases that cannot be decided from a set expression, and the split between `Simplify()` and
`SetNormalizationEngine`, are described above.

## See also

* API reference: <xref:AxiomSharp.Sets.SetExpression>, <xref:AxiomSharp.Sets.SetAlgebra>,
  <xref:AxiomSharp.Sets.RelationAlgebra>, <xref:AxiomSharp.Sets.IntervalAlgebra.Interval>,
  <xref:AxiomSharp.Sets.FuzzySet`1>, <xref:AxiomSharp.Sets.SetNormalizationEngine>
* [Logic](logic.md): Boolean algebra; [Combinatorics](combinatorics.md): counting subsets, partitions and relations.
