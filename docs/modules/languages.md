# Languages

`AxiomSharp.Languages` treats formal languages as exact mathematics: finite automata, grammars, pushdown automata and Turing machines whose states, letters
and nonterminals are objects.

## Installation / namespaces

```bash
dotnet add package AxiomSharp.Languages
```

Namespace `AxiomSharp.Languages`.

## Automata

`FiniteAutomaton<TSymbol>` reads letters of any type: a `char`, an enum or a record of your own. States are objects handed out by
`AutomatonBuilder<TSymbol>`; names are only for display. Moves are added with `On`, `Empty` (without a letter) or the indexer
`builder[from, letter] = to`; a second target makes the automaton nondeterministic.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Automata)]

* `Accepts`, and `Run` with the set of states before the first and after each letter.
* `Determinize` (subset construction, with the set behind each state) and `Minimize` (Hopcroft on the determinised automaton,
  with the merged classes and, up to 64 states, every split of a block). `Canonical` numbers the minimal automaton breadth first.
* `Complement`, `Union`, `Intersect`, `Except`, `Concat`, `Star`, `Reverse`, `IsEmpty`, `IsFinite`, `ShortestWord`.
* `EquivalentTo` and `IsSubsetOf` return a `LanguageComparison`: if the answer is no, the counterexample is a shortest word, the
  first of its length in the order of the alphabet.

The alphabet belongs to the automaton, since the complement depends on it; two automata are combined only if their alphabets
hold the same letters. Every construction that can grow exponentially takes a `LanguageLimit` (number of states, cancellation)
and throws `StateLimitException` instead of returning a partial result.

## Regular expressions

`RegularExpression<TSymbol>` is an object: `a + b` is the union, `a * b` the concatenation, `Star()`, `Plus()`, `Optional()` and
`Power(n)` repeat. `Regular` creates letters, words and (for `char`) reads the usual notation with `Parse`. `ToString` sets only
the brackets that are needed, `ToLatex` writes $\mid$, $\varepsilon$ and $\emptyset$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Expressions)]

`ToAutomaton` builds the position automaton (Glushkov) without empty moves. `ToRegularExpression` removes states one by one and
`Simplify` applies laws of Kleene algebra such as $(x^*)^*=x^*$ and $(\varepsilon\mid x)^*=x^*$; neither searches for a shortest
expression. `Equals` compares the form, `EquivalentTo` the language.

## Counting words

The counts $a_n$ of accepted words of length $n$ are taken from the deterministic automaton, so a word counts once however many
paths read it. They satisfy a linear recurrence with integer coefficients of order at most the number of states.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Counting)]

`CountWords` iterates up to length 20 000 and then takes powers of $x$ modulo the characteristic polynomial. `Recurrence` and
`GeneratingFunction` use Berlekamp-Massey on the first $2d$ counts of the $d$-state minimal automaton. `ClosedForm` writes $a_n$
as a sum of terms $c\,n^j\lambda^n$ and returns `null` if the roots $\lambda$ do not lie in one quadratic extension.
`GrowthRate` is $\limsup a_n^{1/n}$, the largest real root, as a square root expression or a `RootOfExpression`. `Words` lists
the language by length and then alphabetically; `RandomWord` draws uniformly from the words of one length.

## State diagrams

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Diagrams)]

`ToSvg` places the states on a circle (at most 40) and draws in `currentColor`, the text colour of the page; `ToDot` writes the DOT language for a layout program.

## Grammars

A `Grammar<T>` is context-free: nonterminals are objects (`Nonterminal.New()`), a right-hand side is a collection of letters and
nonterminals, `[]` is the empty word, and `|` joins alternatives.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Grammars)]

* `Check(GrammarShape.RightLinear)` and the other shapes name the first rule that does not fit. Right-linear grammars and
  finite automata convert into each other (`ToAutomaton`, `Grammar<T>.From`).
* `RemoveUseless`, `Clean` and `ChomskyNormalForm` keep the language and return the grammar after every stage.
* `Parse` is a tabular analysis in the manner of Cocke, Younger and Kasami (CYK) on the rules as they are, in time
  $O(n^3 |G|)$. The number of parse trees is exact; a cycle $A \Rightarrow^+ A$ gives `ParseCount.Infinite`.
* Ambiguity is undecidable. `CheckAmbiguity` answers `Ambiguous` with a witness word, `ProvedUnambiguous` only for a grammar
  whose useful part is LL(1), and `NotDecided` otherwise, which is not a claim of unambiguity.
* `CountWords` counts parse trees only for a grammar proved unambiguous and lists distinct words otherwise; the result says
  which (`WordCountMethod`). `IsEmpty`, `IsFinite` and `ShortestWord` are decided exactly.

Sizes in Chomsky normal form (rules, symbols): arithmetic expressions 6 rules of size 18 give 20 of size 52; one rule with
$k$ optional letters grows quadratically, 17 rules of size 33 give 44 of size 115 for $k=8$ and 33 of size 65 give 152 of
size 423 for $k=16$. Parsing times measured once on a heavily loaded machine (.NET 10, Release, so only the order of
magnitude counts): expressions of 49, 101 and 201 letters took 3, 4 and 32 ms; the worst case `s → s s | a` with 50, 100 and
200 letters took 31, 194 and 432 ms, with a tree count of 117 digits for the last.

## Pushdown automata

`PushdownAutomaton<T, TStack>` is nondeterministic and accepts by final state or by empty stack (`PushdownAcceptance`).
`PushdownBuilder` adds moves by hand; `Grammar<T>.ToPushdownAutomaton` builds the top-down automaton of a grammar.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Pushdown)]

The outcome is `Accepted`, `Rejected` or `LimitReached`. `Rejected` means that every run was followed to its end.

## Turing machines

`TuringMachine<T>` is deterministic, with one tape infinite in both directions and letters of any type. A missing rule halts
and rejects, entering an accepting state accepts.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LanguagesExamples.cs#Turing)]

A reached step limit is `LimitReached`, never a rejection. `Loops` is returned only when a configuration repeats, which proves
that the machine never halts.

## Limitations and known issues

* No context-sensitive or unrestricted grammars, no LR analysis, no conversion of a pushdown automaton into a grammar.
* `Parse` needs a table of $(n+1)^2 |G|$ entries, at most 20 million. Removing empty rules without `ChomskyNormalForm` is
  refused above 4096 rules for one right-hand side.
* `Words`, and with it `CheckAmbiguity` and counting for grammars not proved unambiguous, lists words and stops with
  `StateLimitException` at the `LanguageLimit`.
* The automaton of a grammar can grow its stack without end through rules for the empty word and then answers
  `LimitReached`; the automaton of the Chomsky normal form always ends.
* Turing machines: one tape, deterministic; a machine that runs away along the tape never repeats and is not detected.
* Determinisation and with it complement, the other set operations and comparisons can need $2^n$ states.
* State elimination can produce very long expressions; `Parse` exists for `char` only and reads no character classes.
* `Recurrence`, `GeneratingFunction`, `ClosedForm` and `GrowthRate` need a minimal automaton of at most 400 states.
* For larger automata `CountWords` iterates: 10 000 states and length 10 000 take about a minute.
* The circle drawing does not avoid crossings.

## See also

* [Logic](logic.md)
* [Feature index](../articles/feature-index.md#languages)
