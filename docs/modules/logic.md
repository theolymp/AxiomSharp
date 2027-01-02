# Logic

`AxiomSharp.Logic` implements classical propositional logic and a symbolic fragment of predicate logic.
Formulas are immutable expression trees (records) that can be evaluated, simplified, rewritten into
normal forms and checked for tautology, contradiction and equivalence by exhaustive truth tables.
It covers propositional logic (Boolean functions, Boolean algebra, normal forms such as DNF and CNF) and
predicate logic with the universal quantifier $\forall$ and the existential quantifier $\exists$.

## Namespaces

```csharp
using AxiomSharp.Logic;                 // BooleanExpression, BooleanAlgebra, PropositionalLogic, predicates
using AxiomSharp.Core.Expressions;      // Expression: terms inside predicates, e.g. Expression.Variable("x")
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.Logic.BooleanExpression> | abstract expression tree; factory methods, connectives, operators, `Evaluate`, `Simplify`, `ToNormalForm` |
| <xref:AxiomSharp.Logic.BooleanAlgebra> | truth tables, canonical DNF/CNF, tautology/contradiction/satisfiability, rewrite by algebraic laws |
| <xref:AxiomSharp.Logic.PropositionalLogic> | functional façade: constructors, equivalence test, satisfying assignments |
| <xref:AxiomSharp.Logic.PredicateExpression> | predicates $P(t_1,\dots,t_n)$ and the quantifiers $\forall$, $\exists$ (also bounded) |
| <xref:AxiomSharp.Logic.FiniteDomain`1>, <xref:AxiomSharp.Logic.QuantifierEvaluator> | interpretation of predicates over a finite domain |
| <xref:AxiomSharp.Logic.Interpretation`1>, <xref:AxiomSharp.Logic.FunctionTerm> | finite first-order structures: evaluation of arbitrary formulas with predicates, functions and constants |
| <xref:AxiomSharp.Logic.PredicateLogic> | free/bound variables, substitution, negation normal form, prenex normal form, Skolemisation |
| <xref:AxiomSharp.Logic.Resolution> | clause form, most general unifiers, resolution proofs of first-order consequences |

## Propositional expressions

A proposition is a tree of <xref:AxiomSharp.Logic.BooleanVariable>, <xref:AxiomSharp.Logic.BooleanConstant>
and the connectives <xref:AxiomSharp.Logic.NotExpression>, <xref:AxiomSharp.Logic.AndExpression>,
<xref:AxiomSharp.Logic.OrExpression>, <xref:AxiomSharp.Logic.XorExpression>,
<xref:AxiomSharp.Logic.ImpliesExpression> and <xref:AxiomSharp.Logic.IffExpression>. The connectives and their
truth tables, with $1$ for true and $0$ for false:

| $p$ | $q$ | $p \wedge q$ | $p \vee q$ | $p \oplus q$ | $p \Rightarrow q$ | $p \Leftrightarrow q$ | $p \uparrow q$ | $p \downarrow q$ |
|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| 0 | 0 | 0 | 0 | 0 | 1 | 1 | 1 | 1 |
| 0 | 1 | 0 | 1 | 1 | 1 | 0 | 1 | 0 |
| 1 | 0 | 0 | 1 | 1 | 0 | 0 | 1 | 0 |
| 1 | 1 | 1 | 1 | 0 | 1 | 1 | 0 | 0 |

The last two columns are the Sheffer stroke $p \uparrow q = \neg(p \wedge q)$ (`Nand`) and the Nicod
function $p \downarrow q = \neg(p \vee q)$ (`Nor`).

Propositions are written the way the formulas read: with operators, or as text that is parsed.

| Connective | Operator (short form) | Method (explicit form) | Text |
|---|---|---|---|
| $\neg p$ | `!p`, `~p`, `-p` | `p.Not()` | `~p`, `!p`, `-p`, `¬p`, `p'`, `not p` |
| $p \wedge q$ | `p & q` (also `p && q`) | `p.And(q)` | `p & q`, `p && q`, `p * q`, `p · q`, `p ∧ q`, `p and q` |
| $p \vee q$ | `p \| q` (also `p \|\| q`) | `p.Or(q)` | `p \| q`, `p \|\| q`, `p + q`, `p ∨ q`, `p or q` |
| $p \oplus q$ | `p ^ q` | `p.Xor(q)` | `p ^ q`, `p ⊕ q`, `p xor q` |
| $p \Rightarrow q$ | `p >> q` | `p.Implies(q)` | `p -> q`, `p => q`, `p → q`, `p ⇒ q` |
| $p \Leftrightarrow q$ | – (`==` stays structural equality) | `p.Iff(q)` | `p <-> q`, `p <=> q`, `p ↔ q`, `p ⇔ q` |
| $p \uparrow q$, $p \downarrow q$ | – | `p.Nand(q)`, `p.Nor(q)` | `p nand q`, `p nor q` |
| $\top$, $\bot$ | `true`, `false` (implicit conversion) | `BooleanExpression.True/False` | `1`, `0`, `true`, `false`, `⊤`, `⊥` |

Several variables are declared at once with `var (a, b, c) = BooleanExpression.Variables("a", "b", "c");`. Values and
variable lists are then given by the variables themselves; dictionaries and lists of names are accepted as a fallback.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#VariableObjects)]

A `string` converts implicitly to a formula (`BooleanExpression p = "p";` is the variable $p$,
`BooleanExpression f = "p -> q";` parses), `BooleanExpression.Parse` / `BooleanParser.TryParse` do the same explicitly with
a `FormatException` carrying the position on a syntax error.

### Text syntax

All spellings can be mixed, words are read in any case. The binding, from loose to tight:

| Level | Connective | Spellings | Grouping |
|:-:|---|---|---|
| 1 | $\Leftrightarrow$ | `<->`, `<=>`, `↔`, `⇔`, `iff` | from the left |
| 2 | $\Rightarrow$ | `->`, `=>`, `→`, `⇒` | from the right |
| 3 | $\vee$, NOR | `\|`, `\|\|`, `+`, `∨`, `or`; `nor` | from the left |
| 4 | $\oplus$ | `^`, `⊕`, `xor` | from the left |
| 5 | $\wedge$, NAND | `&`, `&&`, `*`, `·`, `∧`, `and`, juxtaposition; `nand` | from the left |
| 6 | $\neg$ before | `~`, `!`, `-`, `¬`, `not` | |
| 7 | $\neg$ after | `'`, `’`, `′` | |
| 8 | atoms | `( )`, `0`, `1`, `false`, `true`, `⊥`, `⊤`, variables | |

So `p | q -> p & r` is $(p \vee q) \Rightarrow (p \wedge r)$. A variable starts with a letter or `_` and continues with
letters, digits and `_`; `and`, `or`, `not`, `xor`, `nand`, `nor`, `iff`, `true` and `false` are reserved. A prime is always a
negation, so a variable named `p'` can only be made with `BooleanExpression.Variable`.

* The minus is only a negation. `a - b` is an error, not "$a$ and not $b$"; write `a & -b`.
* A text containing `+`, `*`, `·` or a prime is in *engineering notation*: factors written next to each other are a
  product and a name of letters only is split into letters (`ab' + c` is $a \wedge \neg b \vee c$). Names with digits or
  `_` (`x1`) stay whole. Without such a mark, `ab` is one variable.

In C# code the usual C# precedence applies. In particular the shift operator `>>` binds tighter than `&` and `|`: write
`(p & q) >> r`. There is no binary `+` or `-` on formulas.

### Writing formulas

`ToString()` gives the explicit form `(NOT(a) AND b)`, `(p IFF q)`, which the parser reads back too. `ToString(BooleanStyle)` writes a compact form in symbols, C#
operators or engineering notation with as few parentheses as possible; the parser reads it back to the same tree. C# has
no operator of the right precedence for $\Rightarrow$ and $\Leftrightarrow$, so the C# style writes `->` and `<->`.
Engineering notation needs one-letter names or names with digits or `_`, and throws otherwise. The round trip is for
propositional formulas: predicates and quantifiers are printed but not read.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#Syntax)]

`p && q` and `p || q` build `p & q` and `p | q` (formulas do not short-circuit). A closed formula (no
variables) can be used as a condition: `if (f)` and `f ? a : b` take its truth value. A formula with free variables has no
truth value of its own and counts as not true (`if (p)` takes the else branch), use `Evaluate` with an assignment,
`BooleanAlgebra.IsTautology` or `BooleanAlgebra.IsSatisfiable`. There is no implicit conversion to `bool`, because then
`Console.WriteLine(f)` would pick the `bool` overload and evaluate the formula.
The same operators work on predicate formulas (`PredicateExpression` is a `BooleanExpression`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#OperatorsAndParsing)]

`Evaluate` takes a dictionary of truth values and throws an `ArgumentException` for a variable that is
not assigned. <xref:AxiomSharp.Logic.BooleanAlgebra.GenerateTruthTable*> enumerates all $2^n$ assignments of the
$n$ variables: they are sorted by name and the first variable is the most significant bit.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#TruthTable)]

`PropositionalLogic.GenerateTruthTable` enumerates the rows in the same order (variables sorted by name, first variable
most significant). More than 24 variables are rejected with an `ArgumentException`. With a recording active
(`Steps.Capture`) every row is reported as a step with the value of every compound subexpression:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#TruthTableSteps)]

## Laws, tautologies and equivalence

Two propositions are *equivalent*, $A \equiv B$, if they agree under every assignment; $A$ is a
*tautology* if it is true under every assignment, a *contradiction* if it is false under every
assignment and *satisfiable* otherwise. The module decides all of these by evaluating the
truth table. The laws of Boolean algebra that can be checked this way include:

$$
\begin{aligned}
\neg(p \wedge q) &\equiv \neg p \vee \neg q, & \neg(p \vee q) &\equiv \neg p \wedge \neg q && \text{(De Morgan)}\\
p \wedge (q \vee r) &\equiv (p \wedge q) \vee (p \wedge r), & p \vee (q \wedge r) &\equiv (p \vee q) \wedge (p \vee r) && \text{(distributive)}\\
p \vee (p \wedge q) &\equiv p, & p \wedge (p \vee q) &\equiv p && \text{(absorption)}\\
\neg\neg p &\equiv p, & p \Rightarrow q &\equiv \neg p \vee q && \text{(double negation, implication)}\\
p \vee \neg p &\equiv \top, & p \wedge \neg p &\equiv \bot && \text{(complement)}
\end{aligned}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#LawsAndEquivalence)]

`PropositionalLogic.FindSatisfyingAssignments` returns every model of a formula. It enumerates the whole
truth table in its order, so it is meant for small formulas.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#SatisfyingAssignments)]

## Satisfiability of large formulas

`SatSolver` decides whether a formula can be true without a truth table. `IsTautology`, `IsContradiction`, `IsSatisfiable`
and `AreEquivalent` use it: $f$ is a tautology exactly if $\neg f$ has no model, and $f \equiv g$ exactly if $f \oplus g$ has none.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#Satisfiability)]

For puzzles, schedules and other combinatorial problems the clauses can be given directly. A variable is a number
$v \ge 1$ and $-v$ is its negation:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#Clauses)]

The method is conflict-driven clause learning (CDCL):

1. A formula becomes clauses with one new variable per connective (Tseitin transformation), e.g. $r \Leftrightarrow p \wedge q$ gives
   $(\neg r \vee p) \wedge (\neg r \vee q) \wedge (r \vee \neg p \vee \neg q)$. The size grows linearly, while the
   distributive law can make it grow exponentially.
2. A clause with only one open literal forces this literal (unit propagation).
3. If nothing is forced, the solver guesses the variable that occurred most in recent conflicts.
4. A conflict is resolved backwards to a new clause that excludes its cause, and the search jumps back as far as this clause allows.

`Solve(assumptions)` tests literals for one call only, and clauses can be added between calls.

## Simplification and rewriting

Three different mechanisms exist:

* `Simplify()` (<xref:AxiomSharp.Logic.BooleanNormalForms.Simplify*>) applies bottom-up the identities
  $p \wedge \top \equiv p$, $p \vee \bot \equiv p$, $p \wedge \bot \equiv \bot$, $p \vee \top \equiv \top$, idempotence
  $p \wedge p \equiv p$, the complement laws $p \wedge \neg p \equiv \bot$, $p \vee \neg p \equiv \top$, double negation
  $\neg\neg p \equiv p$ and *absorption*
  $$p \vee (p \wedge q) \equiv p, \qquad p \wedge (p \vee q) \equiv p, \qquad
  p \vee (\neg p \wedge q) \equiv p \vee q, \qquad p \wedge (\neg p \vee q) \equiv p \wedge q.$$
  Chains of $\wedge$ and $\vee$ are treated as sets. The result is equivalent and never larger, but not necessarily
  minimal. Quantifier bodies are simplified too, with $\forall x\, c \equiv \exists x\, c \equiv c$ for a constant $c$ and
  $Q x\, \varphi \equiv \varphi$ if $x$ is not free in $\varphi$ (structures have non-empty domains); a bounded
  $\forall x \in S\, \top$ is $\top$ and $\exists x \in S\, \bot$ is $\bot$ ($S$ may be empty, so nothing more).
* <xref:AxiomSharp.Logic.BooleanAlgebra.ApplyAlgebraicLaws*> rewrites with the local laws plus De Morgan's laws.
* `ToNormalForm()` returns the disjunctive normal form by rewriting (see below).

`Simplify()` and `ToNormalForm()` work inside quantifier bodies but never move quantifiers; that is the job of
`PredicateLogic` (below).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#SimplifyAndLaws)]

## Normal forms

A *literal* is a variable or its negation. A formula in *disjunctive normal form* (DNF) is a disjunction of
conjunctions of literals, in *conjunctive normal form* (CNF) a conjunction of disjunctions.
The canonical forms are read off the truth table of $f$ in the variables $x_1,\dots,x_n$:

$$
\mathrm{DNF}(f) = \bigvee_{a:\,f(a)=1}\ \bigwedge_{i=1}^{n} x_i^{a_i}, \qquad
\mathrm{CNF}(f) = \bigwedge_{a:\,f(a)=0}\ \bigvee_{i=1}^{n} x_i^{1-a_i}, \qquad
x^1 = x,\ x^0 = \neg x
$$

`BooleanAlgebra.ToDNF` builds the min-terms (one per true row), `BooleanAlgebra.ToCNF` the max-terms (one per
false row). For $p \oplus q$ this gives $(\neg p \wedge q) \vee (p \wedge \neg q)$ and
$(p \vee q) \wedge (\neg p \vee \neg q)$. An unsatisfiable formula has the DNF $\bot$, a tautology the CNF $\top$.
The canonical forms have up to $2^n$ terms; they are exact but not minimal.

### Normal forms by rewriting

`BooleanNormalForms` derives the forms by rewriting instead of enumerating the truth table, and reports every rule
through `Steps` (formulas as LaTeX via `BooleanNormalForms.ToLatex`):

1. `ToNegationNormalForm` eliminates $p \Rightarrow q \equiv \neg p \vee q$,
   $p \Leftrightarrow q \equiv (p \wedge q) \vee (\neg p \wedge \neg q)$ and
   $p \oplus q \equiv (p \wedge \neg q) \vee (\neg p \wedge q)$ and pushes negations to the atoms with De Morgan's laws
   $\neg(p \wedge q) \equiv \neg p \vee \neg q$, $\neg(p \vee q) \equiv \neg p \wedge \neg q$.
2. `ToDNF` distributes $\wedge$ over $\vee$, drops contradictory terms ($p \wedge \neg p$) and terms absorbed by shorter
   ones; `ToCNF` is the dual (distribute $\vee$ over $\wedge$, drop tautological clauses). `BooleanExpression.ToNormalForm()`
   and `PropositionalLogic.ToCNF` use them.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#RewritingNormalForms)]

### Minimal forms: Quine–McCluskey

`QuineMcCluskey` finds a *minimal* sum of products (`MinimalDNF`) or product of sums (`MinimalCNF`, the complement's
minimal sum of products negated by De Morgan). Rows of the truth table where $f = 1$ are minterms $m_i$. Phase 1 groups
the implicants by the number of ones and repeatedly merges two implicants that differ in exactly one fixed bit,
$x p \vee x\neg p \equiv x$, writing a dash for the eliminated variable; implicants that cannot be merged any further are
the *prime implicants*. Phase 2 solves the covering problem: an essential prime implicant is the only one covering some
minterm and belongs to every cover; for the rest Petrick's method expands $\prod_{m}\bigl(\sum_{P \ni m} P\bigr)$ with
absorption and picks a product with the fewest implicants and then the fewest literals. Don't-care rows
(`Minimize(variables, minterms, dontCares)`) may be covered but need not be. At most 20 variables are supported.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#QuineMcCluskey)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#NormalForms)]

### Karnaugh maps

A <xref:AxiomSharp.Logic.KarnaughMap> is the truth table of $1$ to $8$ variables arranged so that cells that are
neighbours, also across the edges of the map, differ in exactly one variable. Rows and columns are labelled in Gray code
$g(i) = i \oplus (i \gg 1)$ ($00, 01, 11, 10$), the first variables label the rows, the last ones the columns. Up to
$4$ variables the map is one grid, $5$ to $8$ variables are $2$, $4$, $8$ or $16$ grids of $4$ variables selected by the first
variables in Gray order (cells at the same place of adjacent grids, the last and the first included, are neighbours). A *group* of $2^k$ cells that all contain a $1$ (or a
don't care) and form a rectangle on the torus that may wrap around the edges is a product of the $n-k$ variables that do
not change inside it, because $x p \vee \bar x p \equiv p$. The groups are the prime implicants of Quine–McCluskey and the
cover is the same exact cheapest cover (fewest groups, then fewest literals), so the result is a minimal sum of
products $\mathrm{DNF}$; the groups of the zeros give the minimal product of sums, read off by $\neg$: a group of zeros with the fixed
values $x_i = a_i$ becomes the clause $\bigvee_i x_i^{1-a_i}$. A function can have several equally cheap forms: `MinimalDnfs` and `MinimalCnfs` list all
of them (`MinimizationResult.MinimalCovers` and `MinimalExpressions` for `QuineMcCluskey.Minimize`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#KarnaughMaps)]

`ToString()` prints the grid (`0`, `1`, `-` for don't care) per layer, `ToLatex()` an `array` in which every cell carries the
letters of the groups it belongs to plus a legend of the terms. `ToSvg()` draws the map as a standalone SVG picture with coloured
group outlines; an outline that wraps around is open at the edge of the map and continues on the opposite side.
The same outlines appear in `ToTypst()`, a native `#table` per layer with the lines placed on top (no packages; paste it into a
`.typ` document as it is, not between `$ … $`), and in `ToTikz()`, a `tikzpicture` for LaTeX documents (`\usepackage{tikz}`,
no Karnaugh package). The web renderers of LaTeX formulas cannot draw over an array, so `ToLatex()` marks the groups by their
letters only. The cell values are read with `map[row]` (truth table row) or `map[layer, row, column]`.


## Functional completeness

The Sheffer stroke alone is a complete basis: $\neg p \equiv p \uparrow p$,
$p \wedge q \equiv (p \uparrow q) \uparrow (p \uparrow q)$ and
$p \vee q \equiv (p \uparrow p) \uparrow (q \uparrow q)$. The same holds for the Nicod function.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#FunctionalCompleteness)]

## Predicate logic

Predicate logic adds predicates $P(t_1,\dots,t_n)$ over terms and the quantifiers

$$
\forall x\, \varphi, \qquad \exists x\, \varphi, \qquad \forall x \in S\, \varphi, \qquad \exists x \in S\, \varphi .
$$

Terms are Core <xref:AxiomSharp.Core.Expressions.Expression>s: variables, numbers, arithmetic, and the first-order
function terms $f(t_1, \dots, t_n)$ of <xref:AxiomSharp.Logic.FunctionTerm> (`Term.Function("f", x, y)`; a constant symbol is
`Term.Constant("c")`, a function with no arguments). Formulas are created with
`PredicateExpression.CreatePredicate/ForAll/Exists/ForAllIn/ExistsIn`, the equality atom `PredicateExpression.Equal(s, t)`
or the extension methods `x.ForAll(φ)`, `x.Exists(φ)`, `x.ForAllIn(S, φ)`, `x.ExistsIn(S, φ)`; the body $\varphi$ may be any
formula, including $\wedge, \vee, \neg, \Rightarrow, \Leftrightarrow$. The set $S$ of a bounded quantifier is the name of a
unary predicate.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LogicExamples.cs#Quantifiers)]

### Symbols as objects

Predicate, function and constant symbols are objects with a fixed number of arguments:
`var P = Predicate.New();` (one argument), `var R = Predicate.New(2);`, `var f = FunctionSymbol.New();`,
`var c = ConstantSymbol.New();`. The source generator takes the name from the variable. `P[x]` is the atom, `f[x]` the
term, and a constant is used directly as a term; a wrong number of arguments throws `ArgumentException` where the atom or
term is built. `Interpretation<T>.With` gives a symbol its meaning.

The object is the identity: two symbols of the same name are different symbols, and neither is the one written by name
with `CreatePredicate` or `Term.Function`. Resolution renames symbols that share a name (`P`, `P_2`) before it starts, so
they are never unified. The name-based forms remain for formulas read from text or files.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PredicateLogicExamples.cs#SymbolsAsObjects)]

### Semantics in a finite structure

A structure $\mathcal{M}$ consists of a non-empty domain $D$ and interpretations of the symbols: a relation
$P^{\mathcal{M}} \subseteq D^n$ for every $n$-ary predicate, a function $f^{\mathcal{M}}: D^n \to D$ for every function
symbol and an element $c^{\mathcal{M}} \in D$ for every constant. Under an assignment $\beta$ of the free variables, terms
get the values $x^{\mathcal{M}}[\beta] = \beta(x)$, $f(t_1, \dots, t_n)^{\mathcal{M}}[\beta] = f^{\mathcal{M}}(t_1^{\mathcal{M}}[\beta], \dots)$
and formulas are true or false recursively:

$$
\mathcal{M} \models \forall x\, \varphi\ [\beta] \iff \mathcal{M} \models \varphi\ [\beta(x \mapsto d)] \text{ for every } d \in D,
\qquad
\mathcal{M} \models \exists x\, \varphi\ [\beta] \iff \text{this holds for some } d \in D .
$$

<xref:AxiomSharp.Logic.Interpretation`1> is such a structure over a finite domain of any element type: `WithPredicate`,
`WithRelation`, `WithSubset`, `WithFunction`, `WithConstant`, `WithProposition`. `IsModelOf(sentence)` decides
$\mathcal{M} \models \varphi$, `Evaluate(formula, ("x", d), …)` evaluates under an assignment and `SatisfyingAssignments`
lists the assignments of the free variables that make a formula true. Numbers are mapped into the domain for
`int`, `long`, `BigInteger` and `Rational` domains; over `Rational` arithmetic terms such as $x \cdot x$ are evaluated
exactly. `=` is equality unless redefined. Quantifiers are decided by exhausting $D$, so $k$ nested quantifiers cost
$|D|^k$ evaluations; the decisive counterexample of a $\forall$ or witness of an $\exists$ is reported as a step.
`QuantifierEvaluator.Evaluate(domain, sentence)` evaluates composite formulas over a `FiniteDomain`.
Arithmetic terms (sums, products, Core functions) are evaluated only over `Rational` domains; over other element types use
`FunctionTerm`s with registered functions. A `VariableExpression` that is not bound is syntactically a free variable, even if the
structure defines a constant of that name, so constants are written as `Term.Constant`. `Evaluate` on a single predicate or
quantifier node without a structure throws `InvalidOperationException`: its truth value depends on an interpretation
(`Interpretation<T>`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PredicateLogicExamples.cs#EvaluateInAStructure)]

### Variables, substitution and normal forms

The free variables are defined by $\mathrm{FV}(P(t_1, \dots, t_n)) = \bigcup_i \mathrm{vars}(t_i)$, connectives take unions and
$\mathrm{FV}(Q x\, \varphi) = \mathrm{FV}(\varphi) \setminus \{x\}$; a formula without free variables is a sentence.
`PredicateLogic.Substitute(φ, x, t)` computes $\varphi[x := t]$ without capture: below a quantifier $Q y$ with $y$ free in
$t$ the bound variable is first renamed to a fresh $y_1$, e.g. $(\forall y\, R(x, y))[x := y] = \forall y_1\, R(y, y_1)$.

The rewrites use the equivalences

$$
\neg\forall x\, \varphi \equiv \exists x\, \neg\varphi, \qquad
\neg\exists x\, \varphi \equiv \forall x\, \neg\varphi, \qquad
(Q x\, \varphi) \circ \psi \equiv Q x\, (\varphi \circ \psi) \quad (x \notin \mathrm{FV}(\psi),\ \circ \in \{\wedge, \vee\})
$$

and $\forall x \in S\, \varphi \equiv \forall x\, (\neg S(x) \vee \varphi)$, $\exists x \in S\, \varphi \equiv \exists x\, (S(x) \wedge \varphi)$:

* `ToNegationNormalForm` eliminates $\Rightarrow, \Leftrightarrow, \oplus$ and moves negations to the atoms (De Morgan,
  double negation, quantifier negation);
* `ToPrenexNormalForm` produces $Q_1 x_1 \dots Q_k x_k\, \mu$ with quantifier-free $\mu$: negation normal form, bounded
  quantifiers expanded, bound variables renamed apart (so the side condition $x \notin \mathrm{FV}(\psi)$ always holds), then
  all quantifiers pulled to the front. The result is equivalent to the input;
* `Miniscope` pushes every quantifier as far inward as possible (*miniscoping*), using, besides the rules above,

$$
\forall x\, (\varphi \wedge \psi) \equiv \forall x\, \varphi \wedge \forall x\, \psi, \qquad
\exists x\, (\varphi \vee \psi) \equiv \exists x\, \varphi \vee \exists x\, \psi, \qquad
Q x\, \varphi \equiv \varphi \quad (x \notin \mathrm{FV}(\varphi)), \qquad
Q x\, Q y\, \varphi \equiv Q y\, Q x\, \varphi .
$$

  The two distributive laws hold only in this combination: $\forall x\,(P(x) \vee Q(x))$ and $\exists x\,(P(x) \wedge Q(x))$
  stay as they are. A conjunction or disjunction is flattened, the parts without $x$ are moved out of the scope of $Q x$, and
  two quantifiers of the same kind are exchanged when the inner one can then move further in. The result is equivalent, e.g.
  $\forall x\, \forall y\, (P(x) \vee Q(y)) \equiv \forall x\, P(x) \vee \forall y\, Q(y)$.
  `ToPrenexNormalForm(φ, miniscope: true)` miniscopes first and, when merging the prefixes of the two sides of
  $\wedge$ or $\vee$ (which bind different variables, so every interleaving is equivalent), puts existential quantifiers first;
* `Skolemize` replaces every existential variable $y$ by a new function term $s(x_1, \dots, x_k)$ (a constant if
  $k = 0$), e.g. $\forall x\, \exists y\, R(x, y) \leadsto \forall x\, R(x, \mathrm{sk}_1(x))$, and leaves only universal
  quantifiers. By default the formula is miniscoped first and the arguments $x_1, \dots, x_k$ are the universal variables in
  whose scope $\exists y\, \varphi$ stands *and* that occur free in $\varphi$; the witness for $y$ can only depend on those.
  This gives Skolem functions of smaller arity than the classical construction, which takes the prenex form and all universal
  variables in front of $y$ (`Skolemize(φ, miniscope: false)`):

$$
\forall x\, \exists y\, (P(x) \wedge Q(y)) \leadsto \forall x\, (P(x) \wedge Q(\mathrm{sk}_1))
\quad\text{instead of}\quad \forall x\, (P(x) \wedge Q(\mathrm{sk}_1(x))) .
$$

  The Skolem form is not equivalent but equisatisfiable: it has a model iff the original sentence has one (interpret
  $\mathrm{sk}_1$ as a choice of witnesses). Fewer Skolem arguments mean smaller clauses and more unifiers in the
  resolution prover below, which uses the miniscoped variant.

Every rule application is reported through `Steps`, and `BooleanNormalForms.ToLatex` prints predicates and quantifiers.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PredicateLogicExamples.cs#QuantifierRewriting)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PredicateLogicExamples.cs#Miniscoping)]

### Resolution: validity in all structures

$\Gamma \models \psi$ (every structure that satisfies the premises $\Gamma$ satisfies $\psi$) holds iff $\Gamma \cup \{\neg\psi\}$ is
unsatisfiable. <xref:AxiomSharp.Logic.Resolution> decides this by refutation:

1. **Clause form.** Every formula (free variables read as universally quantified) is Skolemised (miniscoped); the quantifier-free
   matrix is brought into conjunctive normal form by distributing $\vee$ over $\wedge$. Each conjunct is a *clause*, a set
   of literals $L_1 \vee \dots \vee L_k$ whose variables are universal. Skolem symbols are renamed apart across the formulas,
   tautological clauses (containing $A$ and $\neg A$) are dropped (`Resolution.ToClauses`).
2. **Unification.** A substitution $\sigma$ unifies two terms if $s\sigma = t\sigma$. Robinson's algorithm finds the most
   general unifier $\mathrm{mgu}(s, t)$ (every other unifier is $\mathrm{mgu} \circ \tau$) or fails: it binds a variable $x$ to a
   term $t$ only if $x$ does not occur in $t$ (occurs check: $x = f(x)$ has no solution), and decomposes $f(s_1, \dots, s_n) =
   f(t_1, \dots, t_n)$ into $s_i = t_i$; different symbols fail (`Resolution.Unify`).
3. **Rules.** With $\sigma = \mathrm{mgu}(A, B)$ and the clauses renamed apart,

$$
\frac{A \vee C \qquad \neg B \vee D}{(C \vee D)\sigma}\ \text{(resolution)}, \qquad
\frac{A \vee B \vee C}{(A \vee C)\sigma}\ \text{(factoring)} .
$$

Both rules are sound, and the calculus is refutation complete (a theorem about the rules): a clause set is unsatisfiable
iff the empty clause $\square$ can be derived. The implementation keeps the search fair and discards only tautologies and
forward-subsumed clauses, which preserves completeness in principle; it is tested on examples, not formally verified, and
within the step budget a missing proof means "not found", not "not valid". The search is a given-clause loop: the lightest unprocessed clause (fewest symbols, so every
derivable clause is eventually produced) is factored and resolved with every processed clause; new clauses that are
tautologies or are subsumed by a processed clause ($C\theta \subseteq D$ for a substitution $\theta$) are dropped.

`Resolution.Prove(conclusion, premises…)` returns `Proved` with the refutation (input clauses and the resolvents leading to
$\square$, also reported through `Steps`), `NotProvable` when no new clause can be derived (the clause set is then
satisfiable: the conclusion does not follow), or `Unknown` when the clause limit (`maxClauses`, default 20000) is reached.
First-order validity is only semi-decidable, so `Unknown` cannot be avoided in general: $P(a)$, $\forall x\,(P(x) \Rightarrow
P(f(x)))$ produce $P(f(a)), P(f(f(a))), \dots$ forever. `IsValid(φ)` proves $\varphi$ without premises, `Refute(formulas)` tests a set
for unsatisfiability.

**Equality.** If the predicate $=$ occurs, it is built into the calculus (`EqualityHandling.Paramodulation`, the default).
Terms are compared with the *Knuth–Bendix ordering* $\succ$: every symbol and variable has weight 1, $|t|$ is the number of
symbols of $t$, and symbols are ranked by arity, then by name. $s \succ t$ holds iff every variable occurs in $s$ at least as
often as in $t$ and

$$
|s| > |t|, \quad\text{or}\quad |s| = |t| \text{ and } \mathrm{head}(s) > \mathrm{head}(t), \quad\text{or}\quad
s = f(s_1, \dots, s_n),\ t = f(t_1, \dots, t_n),\ s_i \succ t_i \text{ for the first } i \text{ with } s_i \neq t_i ,
$$

and $s \succ x$ for every variable $x$ that occurs in $s \neq x$. This ordering is well-founded, stable under substitution and
compatible with the term structure, so rewriting $l\theta \to r\theta$ only when $l\theta \succ r\theta$ always terminates. E.g.
$(x \cdot y) \cdot z \succ x \cdot (y \cdot z)$ (same weight, first arguments $x \cdot y \succ x$) and $x \cdot x \succ e$.
With $\sigma$ a most general unifier the additional rules are

$$
\frac{s \neq t \vee C}{C\sigma}\ \text{(equality resolution, } \sigma = \mathrm{mgu}(s, t)\text{)}, \qquad
\frac{l = r \vee C \qquad D[u]}{(C \vee D[r])\sigma}\ \text{(paramodulation, } \sigma = \mathrm{mgu}(l, u)\text{)},
$$

where $u$ is a subterm of $D$ that is not a variable and the step is skipped if $r\sigma \succ l\sigma$ (only "large to small"
replacements). Equations are symmetric in resolution and subsumption. As simplification, *demodulation* rewrites new
clauses, and backwards also the processed ones, with the unit equations $l = r$ found so far: an instance $l\theta$ becomes
$r\theta$ whenever $l\theta \succ r\theta$, until no rule applies. Literals $t \neq t$ are deleted and clauses with $t = t$ dropped.
All rules are sound, and ordered paramodulation together with resolution, factoring and equality resolution is refutation
complete for equality without any further axioms. A group in which $x \cdot x = e$ for all $x$ is commutative:
from associativity and $x \cdot x = e$ the prover derives $x \cdot (x \cdot y) = y$, then $x \cdot e = x$ and finally
$b \cdot a = a \cdot b$ after about a hundred generated clauses, whereas the axiom-based search does not finish within
20000. Without the hypothesis $x \cdot x = e$ the search saturates with `NotProvable`, as it must: in the permutation group
of three elements two transpositions do not commute. Likewise the left-hand group axioms $e \cdot x = x$,
$i(x) \cdot x = e$ and associativity give $x \cdot i(x) = e$, $x \cdot e = x$, $i(i(x)) = x$ and
$i(x \cdot y) = i(y) \cdot i(x)$ within a few hundred clauses. Demodulation at the top of a side of a positive equation
$s = t$ is only applied if $t \succ r\theta$ (or if both sides then coincide), which keeps it a redundancy-preserving
simplification. `EqualityHandling.Axioms` adds the equality axioms instead: reflexivity $x = x$, symmetry,
transitivity and substitutivity $x = y \Rightarrow f(\dots x \dots) = f(\dots y \dots)$,
$x = y \wedge P(\dots x \dots) \Rightarrow P(\dots y \dots)$ for every function and predicate symbol and argument position.
Terms other than variables and function terms (numbers, Core arithmetic) are uninterpreted symbols in proofs, so $1 + 1$
does not unify with $2$; arithmetic facts must be stated as premises.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PredicateLogicExamples.cs#ResolutionProof)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PredicateLogicExamples.cs#EquationalProof)]

## State machines

`StateMachine.Moore` and `StateMachine.Mealy` build a machine from its transitions. States, inputs and outputs are objects
of your own types, usually enums. The transition function must be total. `Run` gives the states and outputs of an input
word, `Minimize` merges states that no word tells apart and drops unreachable ones, `Compare` and `DistinguishingWord` give a
shortest input word with different outputs. `Equations` encodes the states (binary, Gray or one-hot) and derives the
next-state, flip-flop input (D, T or JK) and output equations, lists the unused codes and says whether the machine
returns from them. `ToSvg` draws the state diagram. The synthesis into gates and registers is in
[Circuits](circuits.md#synthesis-of-state-machines).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StateMachineExamples.cs#StateMachines)]

## Binary decision diagrams

`Bdd.Of(formula)` is the reduced ordered decision diagram of a formula: for one variable order equal functions give equal
diagrams. Diagrams of one `BddSpace` combine with `&`, `|`, `^`, `!`; `CountModels` is an exact `BigInteger`, `Difference`
gives an assignment on which two functions differ, `Restrict`, `Exists` and `ForAll` fix or quantify variables,
`ToExpression` goes back to a formula. `InOrder` rebuilds in another variable order and `Sifted` moves one variable at a
time to its best place. `ToSvg` draws the diagram (dashed: value 0).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StateMachineExamples.cs#DecisionDiagrams)]

## Exact vs. approximate

Everything in this module is exact: truth values are `bool`, there is no floating-point arithmetic and no
heuristic answers. Truth-table based operations (`GenerateTruthTable`, `PropositionalLogic.ToDNF`, the canonical forms of
`BooleanAlgebra`, `FindSatisfyingAssignments`) visit $2^n$ rows for $n$ variables, so truth tables with more than 24
variables are rejected. `SatSolver` has no such limit, but its running time is exponential in the worst case. Quine–McCluskey accepts at most 20 variables, and Petrick's method can become expensive for
functions with many overlapping prime implicants: beyond 62 candidates an exact branch and bound search replaces it (a greedy cover only if its budget of two million nodes runs out),
and an expansion with more than 200000 products switches to the same search.

Each clause of a resolution proof names its inference rule as a <xref:AxiomSharp.Logic.ClauseRule>.

## Variables named by C#

`var rain = BooleanExpression.Variable();` takes the name of the C# variable. Two variables with the same name are the same statement. A string names a variable where the name is only known at run time.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ReferenceArgumentExamples.cs#BooleanVariable)]

## Limitations and known issues

* A variable is identified by its name: two variables called `p` are the same proposition. Truth tables, models and
  minimisation results report values by name.
* State diagrams of dense machines have crossing arrows; a label without a free place gets a white ground.
* `KarnaughMap`: `ToLatex` (MathJax/KaTeX) marks the groups by letters; outlines are drawn by `ToSvg`, `ToTypst` and `ToTikz`.
* For more than $62$ candidate implicants (or a Petrick product above 200000 terms) `QuineMcCluskey` finds a minimal cover by branch and bound
  and lists every cover of the same cost in `MinimalCovers`; only if the first search exceeds two million nodes does it keep a greedy
  cover that need not be minimal, and only if the second search exceeds the budget does `MinimalCovers` contain just the optimum.
* `Interpretation<T>.SatisfyingAssignments` returns the values keyed by variable name. The set of a bounded quantifier
  is a set variable (`WithSubset`), not a predicate symbol.
* Otherwise only the inherent limits stated above (exponential truth tables, semi-decidability of first-order validity).
* State machines need a transition for every state and input; there are no don't-care entries. `Equations` handles at most
  12 state and input bits together.
* A decision diagram space holds at most 1,000,000 nodes, `ToSvg` draws at most 300. Sifting is a heuristic: the order it
  finds need not be the best one.

## See also

* API reference: <xref:AxiomSharp.Logic.BooleanExpression>, <xref:AxiomSharp.Logic.BooleanAlgebra>,
  <xref:AxiomSharp.Logic.PropositionalLogic>, <xref:AxiomSharp.Logic.PredicateExpression>,
  <xref:AxiomSharp.Logic.QuantifierEvaluator>, <xref:AxiomSharp.Logic.Interpretation`1>, <xref:AxiomSharp.Logic.PredicateLogic>
* [Sets](sets.md): the algebra of sets satisfies the same laws as Boolean algebra
  ($\cup \leftrightarrow \vee$, $\cap \leftrightarrow \wedge$, complement $\leftrightarrow \neg$).
* [Core](core.md): the `Expression` terms used inside predicates.
